using AtheiyaPlayer.Core;
using Microsoft.UI.Xaml.Controls;
using Microsoft.UI.Xaml.Media.Animation;

namespace AtheiyaPlayer_App.Services;

/// <summary>Page navigation inside the shell, and the one place that decides what an error means for the whole app.</summary>
static class Navigation
{
    /// <summary>The shell's content frame.</summary>
    public static Frame? Content { get; set; }

    /// <summary>The main window (the player needs it for full screen).</summary>
    public static Microsoft.UI.Xaml.Window? Window { get; set; }

    /// <summary>The token was refused: the app goes back to the sign-in screen.</summary>
    public static Action? SessionExpired { get; set; }

    public static Action? SignOutRequested { get; set; }

    public static void Open(Type page, object? parameter = null) =>
        Content?.Navigate(page, parameter, new DrillInNavigationTransitionInfo());

    public static bool Back()
    {
        if (Content is not { CanGoBack: true }) return false;
        Content.GoBack();
        return true;
    }

    /// <summary>Runs a server call. Returns false when it failed; the page shows <paramref name="showMessage"/> for network errors.</summary>
    public static async Task<bool> RunAsync(Func<Task> work, Action<string> showMessage)
    {
        try { await work(); return true; }
        catch (SessionExpiredException) { SessionExpired?.Invoke(); }
        catch (ServerUnreachableException) { showMessage(Fr.ServerUnreachable); }
        catch (HttpRequestException) { showMessage(Fr.ServerFailed); }
        return false;
    }
}
