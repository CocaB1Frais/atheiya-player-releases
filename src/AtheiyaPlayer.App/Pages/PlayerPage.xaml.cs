using AtheiyaPlayer_App.ViewModels;
using Microsoft.UI.Xaml.Controls;
using Microsoft.UI.Xaml.Navigation;

namespace AtheiyaPlayer_App.Pages;

public sealed partial class PlayerPage : Page
{
    public PlayerPage() => InitializeComponent();

    protected override void OnNavigatedTo(NavigationEventArgs e) => Message.Text = ((PlayerArgs)e.Parameter).Title;
}
