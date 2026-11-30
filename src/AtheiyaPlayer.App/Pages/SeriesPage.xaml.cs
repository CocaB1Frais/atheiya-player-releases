using Microsoft.UI.Xaml.Controls;
using Microsoft.UI.Xaml.Navigation;

namespace AtheiyaPlayer_App.Pages;

/// <summary>The navigation parameter is the series id.</summary>
public sealed partial class SeriesPage : Page
{
    public SeriesPage() => InitializeComponent();

    protected override void OnNavigatedTo(NavigationEventArgs e) => Message.Text = $"Série {e.Parameter}";
}
