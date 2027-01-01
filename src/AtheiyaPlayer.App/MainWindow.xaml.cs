using System.Diagnostics;
using AtheiyaPlayer.Core;
using AtheiyaPlayer_App.Pages;
using AtheiyaPlayer_App.Services;
using Microsoft.UI.Xaml;
using Microsoft.UI.Xaml.Controls;

namespace AtheiyaPlayer_App;

public sealed partial class MainWindow : Window
{
    bool startupRecorded;

    public MainWindow()
    {
        Appearance.Apply(); // before anything is drawn
        InitializeComponent();
        ExtendsContentIntoTitleBar = true;
        SetTitleBar(AppTitleBar);
        AppWindow.SetIcon("Assets/AppIcon.ico");
        // Narrower, the tabs push the search and account buttons out of the window. The presenter counts in screen pixels.
        RootFrame.Loaded += (_, _) =>
        {
            if (AppWindow.Presenter is not Microsoft.UI.Windowing.OverlappedPresenter window) return;
            var scale = RootFrame.XamlRoot.RasterizationScale;
            (window.PreferredMinimumWidth, window.PreferredMinimumHeight) = ((int)(960 * scale), (int)(560 * scale));
        };
        FrameMeter.StartIfRequested();
        Navigation.Window = this;
        Closed += (_, _) => Updater.InstallAfterExit();
        Navigation.SessionExpired = SignOutAndShowLogin;
        Navigation.SignOutRequested = SignOutAndShowLogin;
        _ = StartAsync();
    }

    async Task StartAsync()
    {
        try
        {
            if (await AppServices.Auth.RestoreAsync(CancellationToken.None) is null) ShowLogin();
            else ShowShell();
        }
        catch (ServerUnreachableException) { ShowUnreachable(); }
    }

    void SignOutAndShowLogin()
    {
        AppServices.SignOut();
        ShowLogin();
    }

    void ShowLogin()
    {
        var page = new LoginPage();
        page.SignedIn += ShowShell;
        Show(page);
    }

    void ShowShell() => Show(new ShellPage());

    // Review focus: server down at launch gives a clear message and a Retry button, never an empty window.
    void ShowUnreachable()
    {
        var retry = new Button { Content = Fr.Retry, Style = (Style)Application.Current.Resources["PillButton"], HorizontalAlignment = HorizontalAlignment.Center, Width = 200 };
        retry.Click += (_, _) => _ = StartAsync();
        var panel = new StackPanel
        {
            Spacing = 20, HorizontalAlignment = HorizontalAlignment.Center, VerticalAlignment = VerticalAlignment.Center,
            Children = { new TextBlock { Text = Fr.ServerUnreachable, FontSize = 22, HorizontalAlignment = HorizontalAlignment.Center }, retry },
        };
        // What was downloaded plays without the server: offer it when there is something.
        if (File.Exists(Path.Combine(DownloadManager.Folder, "downloads.json")))
        {
            var downloads = new Button { Content = Fr.OfflineDownloads, Style = (Style)Application.Current.Resources["GhostPillButton"], HorizontalAlignment = HorizontalAlignment.Center, Width = 200 };
            downloads.Click += (_, _) => Show(new ShellPage(offline: true));
            panel.Children.Add(downloads);
        }
        Show(panel);
    }

    void Show(FrameworkElement view)
    {
        RootFrame.Content = view;
        if (startupRecorded) return;
        startupRecorded = true;
        // Cold-start measure (design target: under 2 s): process start to first page loaded.
        view.Loaded += (_, _) =>
        {
            var ms = (DateTime.Now - Process.GetCurrentProcess().StartTime).TotalMilliseconds;
            File.AppendAllText(Path.Combine(AppServices.DataDir, "startup-ms.txt"), $"{DateTime.Now:s} {ms:F0}\n");
        };
    }
}
