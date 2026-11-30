using System.Text.Json;
using Microsoft.UI.Xaml;
using Microsoft.UI.Xaml.Controls;
using Microsoft.Web.WebView2.Core;

namespace AtheiyaPlayer_App.Services;

/// <summary>
/// The Atheiya sign-in window (design: "Se connecter avec Atheiya Auth"). Opens the Jellyfin SSO start page, the user signs in
/// on authentik, then the Jellyfin web page writes the session in localStorage (docs/spikes/login.md).
/// </summary>
static class SsoWindow
{
    /// <returns>The credentials JSON, "" if the page never produced one, null if the user closed the window.</returns>
    public static async Task<string?> RunAsync(CancellationToken ct)
    {
        var result = new TaskCompletionSource<string?>();
        var web = new WebView2();
        var window = new Window { Title = Fr.SsoWindowTitle, Content = web };
        window.AppWindow.Resize(new Windows.Graphics.SizeInt32(540, 760));
        var closed = false;
        window.Closed += (_, _) => { closed = true; result.TrySetResult(null); };
        using var _ = ct.Register(() => window.DispatcherQueue.TryEnqueue(window.Close));
        window.Activate();

        var server = new Uri(AppServices.ServerUrl);
        try
        {
            var env = await CoreWebView2Environment.CreateWithOptionsAsync(null, Path.Combine(AppServices.DataDir, "webview"), new CoreWebView2EnvironmentOptions());
            await web.EnsureCoreWebView2Async(env);
        }
        catch when (closed) { return null; } // closed before the page was ready: the user cancelled, not a failure
        var reading = false;
        web.CoreWebView2.NavigationCompleted += async (_, _) =>
        {
            var u = new Uri(web.CoreWebView2.Source);
            if (reading || u.Host != server.Host || !u.AbsolutePath.StartsWith("/web/")) return;
            reading = true;
            string? credentials = null;
            try
            {
                for (var i = 0; i < 15 && credentials is null && !result.Task.IsCompleted; i++)
                {
                    using var d = JsonDocument.Parse(await web.CoreWebView2.ExecuteScriptAsync("localStorage.getItem('jellyfin_credentials')"));
                    credentials = d.RootElement.ValueKind == JsonValueKind.String ? d.RootElement.GetString() : null;
                    if (credentials is null) await Task.Delay(1000);
                }
            }
            catch (Exception) { /* the window was closed while reading: Closed already answered null; anything else is "no credentials" */ }
            result.TrySetResult(credentials ?? "");
            if (!closed) window.Close();
        };
        web.CoreWebView2.Navigate(new Uri(server, "/sso/OID/start/atheiya").ToString());
        return await result.Task;
    }
}
