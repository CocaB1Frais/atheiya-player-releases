using Microsoft.UI.Xaml.Controls;

namespace AtheiyaPlayer_App.Pages;

public sealed partial class SearchPage : Page
{
    public SearchPage()
    {
        InitializeComponent();
        Message.Text = Fr.Search;
    }
}
