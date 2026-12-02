using AtheiyaPlayer.Core;
using AtheiyaPlayer_App.Services;
using AtheiyaPlayer_App.Theme;
using Microsoft.UI.Xaml;
using Microsoft.UI.Xaml.Controls;
using Microsoft.UI.Xaml.Navigation;

namespace AtheiyaPlayer_App.Pages;

/// <summary>
/// The dice, as a tab of its own: tick the categories to draw in (none ticked = everything in the app), maybe only unwatched titles
/// or favorites, then roll. The result comes out as a case opening.
/// </summary>
public sealed partial class DicePage : Page
{
    readonly HashSet<string> chosen = [];
    readonly Dictionary<string, Library> libraries = [];
    CancellationTokenSource leaving = new();
    bool onlyUnplayed, onlyFavorites, wired;

    public DicePage()
    {
        InitializeComponent();
        HeadlineText.Text = Fr.DiceHeadline;
        HelpText.Text = Fr.DiceHelp;
        CategoriesLabel.Text = Fr.DiceCategories;
        RollButton.Content = Fr.DiceRoll;
        var unplayed = Chip(Fr.FilterUnplayed, on => onlyUnplayed = on);
        var favorites = Chip(Fr.FilterFavorites, on => onlyFavorites = on);
        FilterChips.Children.Add(unplayed);
        FilterChips.Children.Add(favorites);
    }

    protected override async void OnNavigatedTo(NavigationEventArgs e)
    {
        leaving = new CancellationTokenSource();
        IReadOnlyList<Library> libs = [];
        var ok = await Navigation.RunAsync(async () => libs = await AppServices.GetLibrariesAsync(leaving.Token), text => Say(text));
        Busy.Visibility = Visibility.Collapsed;
        if (!ok || leaving.IsCancellationRequested) return;
        LibraryChips.Children.Clear();
        foreach (var library in libs)
        {
            libraries[library.Id] = library;
            LibraryChips.Children.Add(Chip(library.Name, on => { if (on) chosen.Add(library.Id); else chosen.Remove(library.Id); }));
        }
    }

    protected override void OnNavigatedFrom(NavigationEventArgs e)
    {
        leaving.Cancel();
        Draw.Hide();
    }

    /// <summary>A chip that toggles on click (white when on, like the filters of a library).</summary>
    static Button Chip(string label, Action<bool> changed)
    {
        var on = false;
        var chip = new Button { Content = label, Style = (Style)Application.Current.Resources["ChipButton"], Padding = new Thickness(20, 9, 20, 9), FontSize = 14 };
        chip.Click += (_, _) =>
        {
            on = !on;
            Theme.Chip.Highlight(chip, on);
            changed(on);
            Motion.Pop(chip);
        };
        return chip;
    }

    void Say(string text)
    {
        MessageText.Text = text;
        MessageText.Visibility = Visibility.Visible;
    }

    async void Roll_Click(object sender, RoutedEventArgs e) => await RollAsync();

    async Task RollAsync()
    {
        if (!wired)
        {
            wired = true;
            Draw.Opened += Navigation.OpenItem;
            Draw.Reroll += async () => await RollAsync();
        }
        MessageText.Visibility = Visibility.Collapsed;
        RollButton.IsEnabled = false;
        // Nothing ticked, or everything ticked: the whole server in one go, so every title has the same chance.
        var picked = chosen.Count == libraries.Count ? [] : chosen.Select(id => libraries[id]).ToList();
        IReadOnlyList<MediaItem> pool = [];
        var ok = await Navigation.RunAsync(async () => pool = await AppServices.Client.GetRandomPoolAsync(picked, onlyUnplayed, onlyFavorites, 40, leaving.Token), Say);
        RollButton.IsEnabled = true;
        if (!ok || leaving.IsCancellationRequested) return;
        if (pool.Count == 0) Say(Fr.NoTitles);
        else await Draw.ShowAsync(pool);
    }
}
