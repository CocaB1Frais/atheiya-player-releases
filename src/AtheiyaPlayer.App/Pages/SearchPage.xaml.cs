using System.Collections.ObjectModel;
using AtheiyaPlayer.Core;
using AtheiyaPlayer_App.Services;
using AtheiyaPlayer_App.ViewModels;
using Microsoft.UI.Dispatching;
using Microsoft.UI.Xaml;
using Microsoft.UI.Xaml.Controls;
using Microsoft.UI.Xaml.Navigation;

namespace AtheiyaPlayer_App.Pages;

/// <summary>Search over every library: movies and series that match what is typed, shown as the same poster grid.</summary>
public sealed partial class SearchPage : Page
{
    const int PageSize = 60;

    readonly CancellationTokenSource leaving = new();
    readonly ObservableCollection<CardVm> items = [];
    readonly HashSet<string> ids = [];
    readonly DispatcherQueueTimer debounce;
    string term = "";
    bool loading;
    int total, generation;

    public SearchPage()
    {
        InitializeComponent();
        PosterGrid.ItemsSource = items;
        Appearance.SizePosters(PosterLayout);
        TitleText.Text = Fr.Search;
        SearchBox.PlaceholderText = Fr.SearchPlaceholder;
        Microsoft.UI.Xaml.Automation.AutomationProperties.SetName(SearchBox, Fr.Search);
        debounce = DispatcherQueue.CreateTimer();
        debounce.Interval = TimeSpan.FromMilliseconds(350);
        debounce.IsRepeating = false;
        debounce.Tick += async (_, _) => await ReloadAsync();
    }

    void Page_Loaded(object sender, RoutedEventArgs e) => SearchBox.Focus(FocusState.Programmatic);

    protected override void OnNavigatedFrom(NavigationEventArgs e)
    {
        leaving.Cancel();
        debounce.Stop();
    }

    void SearchBox_TextChanged(object sender, TextChangedEventArgs e)
    {
        debounce.Stop(); // each key restarts the wait: one request once the typing pauses
        debounce.Start();
    }

    async Task ReloadAsync()
    {
        generation++;
        loading = false;
        items.Clear();
        ids.Clear();
        total = 0;
        term = SearchBox.Text.Trim();
        MessageText.Visibility = Visibility.Collapsed;
        GridScroll.ChangeView(0, 0, null, true);
        if (term.Length == 0) { Busy.Visibility = Visibility.Collapsed; return; }
        await LoadMoreAsync();
    }

    async Task LoadMoreAsync()
    {
        if (loading || term.Length == 0 || (items.Count > 0 && items.Count >= total)) return;
        loading = true;
        var mine = generation;
        Busy.Visibility = items.Count == 0 ? Visibility.Visible : Visibility.Collapsed;
        var query = new ItemQuery(SearchTerm: term, Types: ["Movie", "Series"], StartIndex: items.Count, Limit: PageSize);
        ItemPage? page = null;
        var ok = await Navigation.RunAsync(async () => page = await AppServices.Client.GetItemsAsync(query, leaving.Token), ShowMessage);
        if (mine != generation) return; // the text changed meanwhile: a newer search replaced this one
        loading = false;
        Busy.Visibility = Visibility.Collapsed;
        if (!ok || page is null || leaving.IsCancellationRequested) return;

        total = page.Items.Count == 0 ? items.Count : page.Total;
        if (items.Count == 0) Motion.Stagger(PosterGrid);
        foreach (var item in page.Items)
        {
            if (!ids.Add(item.Id)) continue;
            var card = new CardVm(item);
            items.Add(card);
            _ = LoadPictureAsync(card);
        }
        if (items.Count == 0) ShowMessage(Fr.NoResults);
        FrameMeter.Note($"search '{term}' items={items.Count} total={total}");
    }

    async Task LoadPictureAsync(CardVm card)
    {
        try
        {
            var path = await AppServices.Images.GetPathAsync(AppServices.Client.ImageUrl(card.Id, ImageKind.Primary, Appearance.PosterPixels), leaving.Token);
            if (path is not null && !leaving.IsCancellationRequested) card.Image = CardVm.Load(path, Appearance.PosterPixels);
        }
        catch (OperationCanceledException) { /* left the page */ }
    }

    void ShowMessage(string text)
    {
        Busy.Visibility = Visibility.Collapsed;
        MessageText.Text = text;
        MessageText.Visibility = Visibility.Visible;
    }

    void PosterGrid_ElementPrepared(ItemsRepeater sender, ItemsRepeaterElementPreparedEventArgs args)
    {
        if (args.Index >= items.Count - 12) _ = LoadMoreAsync();
    }

    void Card_Click(object sender, RoutedEventArgs e) => Navigation.OpenItem(((CardVm)((FrameworkElement)sender).Tag).Item);
}
