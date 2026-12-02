using AtheiyaPlayer.Core;
using AtheiyaPlayer_App.ViewModels;
using Microsoft.UI.Xaml;
using Microsoft.UI.Xaml.Controls;
using Microsoft.UI.Xaml.Input;
using Microsoft.UI.Xaml.Media;

namespace AtheiyaPlayer_App.Services;

/// <summary>
/// The right-click menu of a poster, wherever it is (home, library, search, similar titles): open, favorite, "À regarder", watched, download.
/// One listener on the content frame finds the poster under the pointer, so no page has to wire it.
/// </summary>
static class CardMenu
{
    public static void Install(UIElement root) =>
        root.AddHandler(UIElement.RightTappedEvent, new RightTappedEventHandler(OnRightTapped), true);

    static void OnRightTapped(object sender, RightTappedRoutedEventArgs e)
    {
        for (var node = e.OriginalSource as DependencyObject; node is not null; node = VisualTreeHelper.GetParent(node))
        {
            if (node is not Button { Tag: CardVm card } button) continue;
            e.Handled = true;
            Build(card).ShowAt(button, new Microsoft.UI.Xaml.Controls.Primitives.FlyoutShowOptions { Position = e.GetPosition(button) });
            return;
        }
    }

    static MenuFlyout Build(CardVm card)
    {
        var item = card.Item;
        var menu = new MenuFlyout();
        menu.Items.Add(Entry(Fr.MenuOpen, "\uE768", () => Navigation.OpenItem(card.Item)));
        menu.Items.Add(new MenuFlyoutSeparator());

        menu.Items.Add(Entry(item.IsFavorite ? Fr.MenuRemoveFavorite : Fr.MenuAddFavorite, item.IsFavorite ? "\uEB52" : "\uEB51", async () =>
        {
            var want = !card.Item.IsFavorite;
            if (!await Run(() => AppServices.Client.SetFavoriteAsync(card.Id, want, CancellationToken.None))) return;
            card.Apply(card.Item with { IsFavorite = want });
            Navigation.Toast(want ? Fr.ToastFavoriteOn : Fr.ToastFavoriteOff);
            Navigation.NotifyLibraryChanged();
        }));

        var queued = AppServices.Watchlist.Contains(card.Id);
        menu.Items.Add(Entry(queued ? Fr.MenuRemoveWatchlist : Fr.MenuAddWatchlist, queued ? "\uE74D" : "\uE710", () =>
        {
            var on = AppServices.Watchlist.Toggle(card.Id);
            Navigation.Toast(on ? Fr.ToastWatchlistOn : Fr.ToastWatchlistOff);
            Navigation.NotifyLibraryChanged();
        }));

        menu.Items.Add(Entry(item.Played ? Fr.MenuMarkUnplayed : Fr.MenuMarkPlayed, "\uE73E", async () =>
        {
            var want = !card.Item.Played;
            if (!await Run(() => AppServices.Client.SetPlayedAsync(card.Id, want, CancellationToken.None))) return;
            card.Apply(card.Item with { Played = want });
            Navigation.Toast(want ? Fr.ToastPlayedOn : Fr.ToastPlayedOff);
        }));

        menu.Items.Add(new MenuFlyoutSeparator());
        if (item.Kind == "Series")
            menu.Items.Add(Entry(Fr.MenuDownloadSeries, "\uE896", () => Navigation.OpenItem(card.Item))); // episodes are chosen on the series page
        else if (DownloadManager.Find(card.Id) is not null)
            menu.Items.Add(Entry(Fr.MenuDownloaded, "\uE896", Navigation.OpenDownloads));
        else
            menu.Items.Add(Entry(Fr.MenuDownload, "\uE896", async () =>
            {
                ItemDetail? detail = null;
                if (!await Run(async () => detail = await AppServices.Client.GetDetailAsync(card.Id, CancellationToken.None)) || detail is null) return;
                if (detail.MediaSourceId.Length == 0) { Navigation.Toast(Fr.DownloadNoFile); return; }
                await DownloadManager.AddAsync(detail);
                Navigation.Toast(Fr.ToastDownloadStarted);
            }));
        return menu;
    }

    static MenuFlyoutItem Entry(string text, string glyph, Action click)
    {
        var entry = new MenuFlyoutItem { Text = text, Icon = new FontIcon { Glyph = glyph } };
        entry.Click += (_, _) => click();
        return entry;
    }

    static MenuFlyoutItem Entry(string text, string glyph, Func<Task> click)
    {
        var entry = new MenuFlyoutItem { Text = text, Icon = new FontIcon { Glyph = glyph } };
        entry.Click += async (_, _) => await click();
        return entry;
    }

    /// <summary>Runs a server call; a failure becomes a message at the bottom of the window instead of an error page.</summary>
    static Task<bool> Run(Func<Task> work) => Navigation.RunAsync(work, Navigation.Toast);
}
