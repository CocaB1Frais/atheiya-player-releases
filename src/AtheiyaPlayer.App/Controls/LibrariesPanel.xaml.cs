using AtheiyaPlayer.Core;
using AtheiyaPlayer_App.Services;
using AtheiyaPlayer_App.ViewModels;
using Microsoft.UI.Xaml;
using Microsoft.UI.Xaml.Controls;

namespace AtheiyaPlayer_App.Controls;

/// <summary>The Bibliothèques panel: one tile per library of the server, plus Favoris.</summary>
public sealed partial class LibrariesPanel : UserControl
{
    /// <summary>Raised with the chosen library (the Favoris tile is <see cref="Navigation.FavoritesLibrary"/>).</summary>
    public event Action<Library>? Chosen;

    public LibrariesPanel()
    {
        InitializeComponent();
        Loaded += async (_, _) =>
        {
            leaving = new CancellationTokenSource();
            await LoadAsync();
        };
        Unloaded += (_, _) => leaving.Cancel(); // the menu closed: stop fetching pictures nobody sees
    }

    CancellationTokenSource leaving = new();

    async Task LoadAsync()
    {
        MessageText.Visibility = Visibility.Collapsed;
        Busy.Visibility = Visibility.Visible;
        IReadOnlyList<Library> libs = [];
        var ok = await Navigation.RunAsync(async () => libs = await AppServices.GetLibrariesAsync(CancellationToken.None), text =>
        {
            MessageText.Text = text;
            MessageText.Visibility = Visibility.Visible;
        });
        Busy.Visibility = Visibility.Collapsed;
        if (!ok) return;
        var tiles = libs.Append(Navigation.FavoritesLibrary).Select(l => new LibraryTileVm(l)).ToList();
        Tiles.ItemsSource = tiles;
        foreach (var tile in tiles) _ = LoadPictureAsync(tile, leaving.Token);
    }

    /// <summary>Draws a title at random in the library and shows its backdrop; a few draws, since not every title has one. Any failure keeps the gradient.</summary>
    static async Task LoadPictureAsync(LibraryTileVm tile, CancellationToken ct)
    {
        try
        {
            var favorites = tile.Library.Id == Navigation.FavoritesLibrary.Id;
            for (var attempt = 0; attempt < 3 && !ct.IsCancellationRequested; attempt++)
            {
                if (await AppServices.Client.GetRandomAsync(tile.Library, onlyUnplayed: false, onlyFavorites: favorites, ct) is not { } item) return; // empty library
                if (AppServices.Client.ImageUrl(item.Id, ImageKind.Backdrop, 480) is not { } url) continue;
                var path = await AppServices.Images.GetPathAsync(url, ct);
                if (path is null || ct.IsCancellationRequested) return;
                tile.Image = CardVm.Load(path, 168);
                return;
            }
        }
        catch (Exception) { /* cancelled, offline or refused: the gradient stays */ }
    }

    void Tile_Click(object sender, RoutedEventArgs e) => Chosen?.Invoke(((LibraryTileVm)((FrameworkElement)sender).Tag).Library);
}
