using AtheiyaPlayer.Core;
using AtheiyaPlayer_App.Pages;
using AtheiyaPlayer_App.Services;
using Microsoft.UI.Xaml;
using Microsoft.UI.Xaml.Controls;

namespace AtheiyaPlayer_App;

public sealed partial class MainWindow : Window
{
    public MainWindow()
    {
        InitializeComponent();
        ExtendsContentIntoTitleBar = true;
        SetTitleBar(AppTitleBar);
        AppWindow.SetIcon("Assets/AppIcon.ico");
        _ = StartAsync();
    }

    async Task StartAsync()
    {
        try
        {
            if (await AppServices.Auth.RestoreAsync(CancellationToken.None) is null) ShowLogin();
            else ShowSignedIn();
        }
        catch (ServerUnreachableException) { ShowMessage(Fr.ServerUnreachable); }
    }

    void ShowLogin()
    {
        var page = new LoginPage();
        page.SignedIn += ShowSignedIn;
        RootFrame.Content = page;
    }

    // Placeholder until the shell and the home page exist (plan task 6 and 7).
    void ShowSignedIn() => ShowMessage(Fr.SignedInAs);

    void ShowMessage(string text) => RootFrame.Content = new TextBlock
    {
        Text = text, FontSize = 24, HorizontalAlignment = HorizontalAlignment.Center, VerticalAlignment = VerticalAlignment.Center,
    };
}
