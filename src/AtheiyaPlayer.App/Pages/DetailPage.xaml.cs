using Microsoft.UI.Xaml.Controls;
using Microsoft.UI.Xaml.Navigation;

namespace AtheiyaPlayer_App.Pages;

/// <summary>The navigation parameter is the item id.</summary>
public sealed partial class DetailPage : Page
{
    public DetailPage() => InitializeComponent();

    protected override void OnNavigatedTo(NavigationEventArgs e) => Message.Text = $"Fiche {e.Parameter}";
}
