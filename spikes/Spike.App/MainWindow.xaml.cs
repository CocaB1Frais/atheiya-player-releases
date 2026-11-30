using System.Net.Http;
using System.Text.Json;
using Microsoft.UI.Xaml;
using Microsoft.Web.WebView2.Core;

namespace Spike_App;

// Throwaway test (plan task 2): can the app read the Jellyfin session after the Atheiya SSO page?
// Logs paths and key names only, never tokens or query strings.
public sealed partial class MainWindow : Window
{
    const string Server = "https://jellyfin.atheiya.com";
    readonly string logPath = Path.Combine(Path.GetTempPath(), "spike-login.txt");
    bool probing, done;

    public MainWindow()
    {
        InitializeComponent();
        File.WriteAllText(logPath, "");
        _ = Start();
    }

    void Log(string s)
    {
        File.AppendAllText(logPath, s + "\n");
        Status.Text = s;
    }

    async Task Start()
    {
        try
        {
            var dir = Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData), "AtheiyaPlayerSpike", "webview");
            var env = await CoreWebView2Environment.CreateWithOptionsAsync(null, dir, new CoreWebView2EnvironmentOptions());
            await Web.EnsureCoreWebView2Async(env);
            Web.CoreWebView2.NavigationCompleted += async (_, e) =>
            {
                var u = new Uri(Web.CoreWebView2.Source);
                Log($"nav {u.Host}{u.AbsolutePath} ok={e.IsSuccess}");
                if (!done && !probing && u.Host == "jellyfin.atheiya.com" && u.AbsolutePath.StartsWith("/web/")) await Probe();
            };
            Log("start " + DateTime.Now.ToString("HH:mm:ss"));
            Web.CoreWebView2.Navigate(Server + "/sso/OID/start/atheiya");
        }
        catch (Exception ex) { Log("ERROR start: " + ex.GetType().Name + " " + ex.Message); }
    }

    async Task<string?> ReadCredentials()
    {
        var json = await Web.CoreWebView2.ExecuteScriptAsync("localStorage.getItem('jellyfin_credentials')");
        using var d = JsonDocument.Parse(json);
        return d.RootElement.ValueKind == JsonValueKind.String ? d.RootElement.GetString() : null;
    }

    async Task Probe()
    {
        probing = true;
        try
        {
            string? raw = null;
            for (var i = 0; i < 15 && raw is null; i++)
            {
                raw = await ReadCredentials();
                if (raw is null) await Task.Delay(1000);
            }
            if (raw is null)
            {
                var keys = await Web.CoreWebView2.ExecuteScriptAsync("JSON.stringify(Object.keys(localStorage))");
                Log("NO jellyfin_credentials after 15 s. localStorage keys: " + keys);
                return;
            }
            using var doc = JsonDocument.Parse(raw);
            Log("root keys: " + string.Join(",", doc.RootElement.EnumerateObject().Select(p => p.Name)));
            var servers = doc.RootElement.GetProperty("Servers");
            Log("servers: " + servers.GetArrayLength());
            var s = servers[0];
            foreach (var p in s.EnumerateObject())
                Log($"  {p.Name}: {p.Value.ValueKind}" + (p.Value.ValueKind == JsonValueKind.String ? $" (len {p.Value.GetString()!.Length})" : ""));
            var token = s.GetProperty("AccessToken").GetString();
            using var http = new HttpClient { BaseAddress = new Uri(Server) };
            http.DefaultRequestHeaders.Add("Authorization", $"MediaBrowser Client=\"Spike\", Device=\"PC\", DeviceId=\"spike\", Version=\"0\", Token=\"{token}\"");
            var res = await http.GetAsync("/Users/Me");
            Log("GET /Users/Me -> " + (int)res.StatusCode);
            done = true;
            Log("DONE");
        }
        catch (Exception ex) { Log("ERROR probe: " + ex.GetType().Name + " " + ex.Message); }
        finally { probing = false; }
    }
}
