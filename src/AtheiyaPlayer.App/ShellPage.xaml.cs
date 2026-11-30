using AtheiyaPlayer_App.Pages;
using AtheiyaPlayer_App.Services;
using Microsoft.UI.Xaml;
using Microsoft.UI.Xaml.Controls;
using Microsoft.UI.Xaml.Media;
using Microsoft.UI.Xaml.Media.Animation;

namespace AtheiyaPlayer_App;

/// <summary>The signed-in frame: pill navigation on top, the current page below.</summary>
public sealed partial class ShellPage : Page
{
    // Films, Series, Requests and Downloads pages belong to later plans: they show a placeholder for now.
    static readonly (string Label, Type Page)[] Items =
    [
        (Fr.NavHome, typeof(HomePage)),
        (Fr.NavMovies, typeof(ComingSoonPage)),
        (Fr.NavSeries, typeof(ComingSoonPage)),
        (Fr.NavRequests, typeof(ComingSoonPage)),
        (Fr.NavDownloads, typeof(ComingSoonPage)),
    ];

    readonly List<Button> buttons = [];

    public ShellPage()
    {
        InitializeComponent();
        SignOutItem.Text = Fr.SignOut;
        Navigation.Content = ContentFrame;
        // The player is full screen: no navigation bar over the picture.
        ContentFrame.Navigated += (_, e) => NavBar.Visibility = e.SourcePageType == typeof(PlayerPage) ? Visibility.Collapsed : Visibility.Visible;
        for (var i = 0; i < Items.Length; i++)
        {
            var index = i;
            var button = new Button { Content = Items[i].Label, Style = (Style)Application.Current.Resources["NavItemButton"] };
            button.Click += (_, _) => Select(index);
            buttons.Add(button);
            NavItems.Children.Add(button);
        }
        Select(0);
    }

    void Select(int index)
    {
        for (var i = 0; i < buttons.Count; i++)
        {
            var on = i == index;
            buttons[i].Background = new SolidColorBrush(on ? Microsoft.UI.Colors.White : Microsoft.UI.Colors.Transparent);
            buttons[i].Foreground = new SolidColorBrush(on ? Windows.UI.Color.FromArgb(255, 17, 17, 17) : Windows.UI.Color.FromArgb(255, 166, 168, 187));
        }
        ContentFrame.BackStack.Clear();
        ContentFrame.Navigate(Items[index].Page, Items[index].Label, new SuppressNavigationTransitionInfo());
    }

    void SignOut_Click(object sender, RoutedEventArgs e) => Navigation.SignOutRequested?.Invoke();
}
