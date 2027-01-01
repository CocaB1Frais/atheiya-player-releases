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

    /// <summary>Set by the shell: shows a library as a section of its own (it highlights Bibliothèques and clears the back stack).</summary>
    public static Action<Library>? LibraryOpener { get; set; }

    /// <summary>Set by the shell: shows the downloads as a section of its own.</summary>
    public static Action? DownloadsOpener { get; set; }

    public static void OpenDownloads() => DownloadsOpener?.Invoke();

    /// <summary>Raised after a favorite or an "À regarder" changed, so the pages that list them can refresh.</summary>
    public static event Action? LibraryChanged;

    public static void NotifyLibraryChanged() => LibraryChanged?.Invoke();

    /// <summary>The "À regarder" tab and page: the same list page, fed by the user's own list.</summary>
    public static readonly Library WatchlistLibrary = new(Library.WatchlistId, Fr.NavWatchlist, "");

    /// <summary>Set by the shell: shows a short message at the bottom of the window.</summary>
    public static Action<string>? ToastShower { get; set; }

    public static void Toast(string text) => ToastShower?.Invoke(text);

    /// <summary>Moves forward in the history (the mouse's side button). False when there is nowhere to go.</summary>
    public static bool Forward()
    {
        if (Content is not { CanGoForward: true }) return false;
        Content.GoForward();
        return true;
    }

    /// <summary>The Favoris tile and page: the same list page as a library, filtered on favorites.</summary>
    public static readonly Library FavoritesLibrary = new(Library.FavoritesId, Fr.NavFavorites, "");

    static bool opening; // a second click while the page is leaving must not navigate twice

    public static void Open(Type page, object? parameter = null)
    {
        if (Content is not { } frame || opening) return;
        opening = true;
        // The page that is left swells and fades; the one that arrives is drawn by Motion.PageEnter.
        Motion.PageExit(frame.Content as Microsoft.UI.Xaml.UIElement, () =>
        {
            opening = false;
            frame.Navigate(page, parameter, new SuppressNavigationTransitionInfo());
        });
    }

    /// <summary>A series opens its seasons and episodes, anything else its detail page. The parameter is the item id.</summary>
    public static void OpenItem(MediaItem item) => Open(item.Kind == "Series" ? typeof(Pages.SeriesPage) : typeof(Pages.DetailPage), item.Id);

    public static void OpenLibrary(Library library) => LibraryOpener?.Invoke(library);

    public static void OpenSearch() => Open(typeof(Pages.SearchPage));

    public static bool Back()
    {
        if (Content is not { CanGoBack: true }) return false;
        Content.GoBack();
        return true;
    }

    /// <summary>Leaves the player for this page: back to it when it is where we came from, else forward, without keeping the player in the history.</summary>
    public static void LeavePlayerFor(Type page, object parameter)
    {
        if (Content is not { } frame) return;
        if (frame.BackStack.LastOrDefault() is { } last && last.SourcePageType == page && Equals(last.Parameter, parameter)) { frame.GoBack(); return; }
        frame.Navigate(page, parameter, new SuppressNavigationTransitionInfo());
        frame.BackStack.RemoveAt(frame.BackStack.Count - 1);
    }

    /// <summary>Runs a server call. Returns false when it failed; the page shows <paramref name="showMessage"/> for network errors.</summary>
    public static async Task<bool> RunAsync(Func<Task> work, Action<string> showMessage)
    {
        try { await work(); return true; }
        catch (OperationCanceledException) { /* the page was left while loading: nothing to show */ }
        catch (SessionExpiredException) { SessionExpired?.Invoke(); }
        catch (ServerUnreachableException) { showMessage(Fr.ServerUnreachable); }
        catch (HttpRequestException) { showMessage(Fr.ServerFailed); }
        return false;
    }
}
