using System.Net;
using System.Text;

namespace AtheiyaPlayer.Core.Tests;

/// <summary>Stands in for the Jellyfin server: answers by HTTP method and path, records what it received.</summary>
sealed class FakeServer : HttpMessageHandler
{
    readonly Dictionary<string, (HttpStatusCode Status, string Json)> routes = new();
    public List<HttpRequestMessage> Requests { get; } = new();
    public List<string> Bodies { get; } = new();
    public bool Refuse { get; set; }
    /// <summary>Files are always sent whole, as a server that does not support Range does.</summary>
    public bool IgnoreRange { get; set; }

    public FakeServer On(string method, string path, string json, HttpStatusCode status = HttpStatusCode.OK)
    {
        routes[method + " " + path] = (status, json);
        return this;
    }

    /// <summary>Answers each call with the next JSON, repeating the last one.</summary>
    public FakeServer Sequence(string method, string path, params string[] jsons)
    {
        var i = 0;
        sequences[method + " " + path] = () => jsons[Math.Min(i++, jsons.Length - 1)];
        return this;
    }

    readonly Dictionary<string, Func<string>> sequences = new();
    readonly Dictionary<string, (byte[] Data, string? FileName)> files = new();

    /// <summary>A file the server hands out whole, or from the byte a Range header asks for (206), like Jellyfin does.</summary>
    public FakeServer OnFile(string method, string path, byte[] data, string? fileName = null)
    {
        files[method + " " + path] = (data, fileName);
        return this;
    }

    protected override async Task<HttpResponseMessage> SendAsync(HttpRequestMessage request, CancellationToken ct)
    {
        ct.ThrowIfCancellationRequested(); // a real HttpClient does too
        if (Refuse) throw new HttpRequestException("connection refused");
        Requests.Add(request);
        Bodies.Add(request.Content is null ? "" : await request.Content.ReadAsStringAsync(ct));
        var key = request.Method.Method + " " + request.RequestUri!.AbsolutePath;
        if (files.TryGetValue(key, out var file))
        {
            var from = IgnoreRange ? 0 : request.Headers.Range?.Ranges.FirstOrDefault()?.From ?? 0;
            var res = new HttpResponseMessage(from > 0 ? HttpStatusCode.PartialContent : HttpStatusCode.OK) { Content = new ByteArrayContent(file.Data[(int)from..]) };
            if (from > 0) res.Content.Headers.ContentRange = new System.Net.Http.Headers.ContentRangeHeaderValue(from, file.Data.Length - 1, file.Data.Length);
            if (file.FileName is not null) res.Content.Headers.ContentDisposition = new System.Net.Http.Headers.ContentDispositionHeaderValue("attachment") { FileName = file.FileName };
            return res;
        }
        if (sequences.TryGetValue(key, out var next))
            return new HttpResponseMessage(HttpStatusCode.OK) { Content = new StringContent(next(), Encoding.UTF8, "application/json") };
        if (!routes.TryGetValue(key, out var r))
            return new HttpResponseMessage(HttpStatusCode.NotFound);
        return new HttpResponseMessage(r.Status) { Content = new StringContent(r.Json, Encoding.UTF8, "application/json") };
    }

    public static JellyfinClient Client(FakeServer server) =>
        new(new HttpClient(server) { BaseAddress = new Uri("https://jf.test") }, "dev1");
}
