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
        Loaded += async (_, _) => await LoadAsync();
    }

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
        Tiles.ItemsSource = libs.Append(Navigation.FavoritesLibrary).Select(l => new LibraryTileVm(l)).ToList();
    }

    void Tile_Click(object sender, RoutedEventArgs e) => Chosen?.Invoke(((LibraryTileVm)((FrameworkElement)sender).Tag).Library);
}
