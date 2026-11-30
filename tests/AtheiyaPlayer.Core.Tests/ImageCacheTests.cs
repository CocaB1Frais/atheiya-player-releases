using System.Net;

namespace AtheiyaPlayer.Core.Tests;

public sealed class ImageCacheTests : IDisposable
{
    readonly string dir = Path.Combine(Path.GetTempPath(), "atheiya-cache-" + Guid.NewGuid().ToString("N"));

    public void Dispose()
    {
        if (Directory.Exists(dir)) Directory.Delete(dir, true);
    }

    ImageCache Cache(FakeServer server) => new(new HttpClient(server) { BaseAddress = new Uri("https://jf.test") }, dir);

    static readonly Uri A = new("https://jf.test/Items/a/Images/Primary?maxHeight=300&tag=t1");

    [Fact]
    public async Task GetPathAsync_downloads_once_then_reads_from_disk()
    {
        var server = new FakeServer().On("GET", "/Items/a/Images/Primary", "imgbytes");
        var cache = Cache(server);

        var first = await cache.GetPathAsync(A, CancellationToken.None);
        var second = await cache.GetPathAsync(A, CancellationToken.None);

        Assert.Equal(first, second);
        Assert.Equal("imgbytes", File.ReadAllText(first!));
        Assert.Single(server.Requests);
    }

    [Fact]
    public async Task GetPathAsync_returns_null_on_http_error_and_leaves_no_file()
    {
        var server = new FakeServer().On("GET", "/Items/a/Images/Primary", "", HttpStatusCode.InternalServerError);

        Assert.Null(await Cache(server).GetPathAsync(A, CancellationToken.None));
        Assert.Empty(Directory.Exists(dir) ? Directory.GetFiles(dir) : []);
    }

    [Fact]
    public async Task GetPathAsync_returns_null_when_server_unreachable()
    {
        Assert.Null(await Cache(new FakeServer { Refuse = true }).GetPathAsync(A, CancellationToken.None));
    }

    [Fact]
    public async Task GetPathAsync_returns_null_for_a_null_url_without_any_request()
    {
        var server = new FakeServer();

        Assert.Null(await Cache(server).GetPathAsync(null, CancellationToken.None));
        Assert.Empty(server.Requests);
    }

    [Fact]
    public async Task GetPathAsync_downloads_once_for_simultaneous_requests()
    {
        var server = new FakeServer().On("GET", "/Items/a/Images/Primary", "imgbytes");
        var cache = Cache(server);

        var paths = await Task.WhenAll(Enumerable.Range(0, 10).Select(_ => cache.GetPathAsync(A, CancellationToken.None)));

        Assert.All(paths, p => Assert.Equal(paths[0], p));
        Assert.Single(server.Requests);
    }

    [Fact]
    public async Task GetPathAsync_uses_another_file_when_the_image_tag_changes()
    {
        var server = new FakeServer().On("GET", "/Items/a/Images/Primary", "imgbytes");
        var cache = Cache(server);

        var v1 = await cache.GetPathAsync(A, CancellationToken.None);
        var v2 = await cache.GetPathAsync(new Uri("https://jf.test/Items/a/Images/Primary?maxHeight=300&tag=t2"), CancellationToken.None);

        Assert.NotEqual(v1, v2);
        Assert.Equal(2, server.Requests.Count);
    }
}
