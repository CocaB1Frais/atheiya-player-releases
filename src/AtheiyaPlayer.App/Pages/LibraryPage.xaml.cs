using AtheiyaPlayer.Core;
using Microsoft.UI.Xaml.Controls;
using Microsoft.UI.Xaml.Navigation;

namespace AtheiyaPlayer_App.Pages;

/// <summary>The navigation parameter is a <see cref="Library"/>.</summary>
public sealed partial class LibraryPage : Page
{
    public LibraryPage() => InitializeComponent();

    protected override void OnNavigatedTo(NavigationEventArgs e) => Message.Text = ((Library)e.Parameter).Name;
}
