using AtheiyaPlayer.Core;
using AtheiyaPlayer_App.Services;
using Microsoft.UI;
using Microsoft.UI.Xaml;
using Microsoft.UI.Xaml.Controls;
using Microsoft.UI.Xaml.Input;
using Microsoft.UI.Xaml.Media;
using Microsoft.UI.Xaml.Shapes;
using Windows.System;

namespace AtheiyaPlayer_App.Pages;

public sealed partial class LoginPage : Page
{
    enum View { Start, Busy, Failed, Code }

    static readonly (double A, double B)[] Hues = [(222, 300), (18, 350), (160, 210), (40, 10), (270, 320), (200, 250), (340, 20), (120, 180), (300, 230), (10, 40)];
    CancellationTokenSource? codeCts;

    /// <summary>Raised once a session is saved and set on the client.</summary>
    public event Action? SignedIn;

    public LoginPage()
    {
        InitializeComponent();
        TitleText.Text = Fr.AppName;
        TaglineText.Text = Fr.AppTagline;
        AtheiyaLabel.Text = Fr.SignInWithAtheiya;
        BusyText.Text = Fr.SigningIn;
        UserBox.PlaceholderText = Fr.Username;
        PasswordBox.PlaceholderText = Fr.Password;
        PasswordButton.Content = Fr.SignIn;
        OrText.Text = Fr.Or;
        RetryButton.Content = Fr.RetryAtheiya;
        CodeLink.Content = Fr.UseCode;
        CodeTitle.Text = Fr.CodeTitle;
        CodeHelp.Text = Fr.CodeHelp;
        CancelButton.Content = Fr.Cancel;
        BuildMosaic();
    }

    void BuildMosaic()
    {
        for (var r = 0; r < 5; r++)
            for (var c = 0; c < 10; c++)
            {
                var (a, b) = Hues[(r * 3 + c) % Hues.Length];
                var tile = new Rectangle
                {
                    Width = 170, Height = 255, RadiusX = 16, RadiusY = 16,
                    Fill = new LinearGradientBrush
                    {
                        StartPoint = new(0.2, 0), EndPoint = new(0.8, 1),
                        GradientStops = { new GradientStop { Color = Hsl(a, .70, .42), Offset = 0 }, new GradientStop { Color = Hsl(b, .65, .18), Offset = 1 } },
                    },
                };
                Canvas.SetLeft(tile, c * 184 + (r % 2) * 90 - 60);
                Canvas.SetTop(tile, r * 269 - 40);
                Mosaic.Children.Add(tile);
            }
    }

    static Windows.UI.Color Hsl(double h, double s, double l)
    {
        double k(double n) => (n + h / 30) % 12;
        var a = s * Math.Min(l, 1 - l);
        double f(double n) => l - a * Math.Max(-1, Math.Min(Math.Min(k(n) - 3, 9 - k(n)), 1));
        return ColorHelper.FromArgb(255, (byte)(f(0) * 255), (byte)(f(8) * 255), (byte)(f(4) * 255));
    }

    void Show(View v)
    {
        StartPanel.Visibility = v == View.Start ? Visibility.Visible : Visibility.Collapsed;
        BusyPanel.Visibility = v == View.Busy ? Visibility.Visible : Visibility.Collapsed;
        FailPanel.Visibility = v == View.Failed ? Visibility.Visible : Visibility.Collapsed;
        CodePanel.Visibility = v == View.Code ? Visibility.Visible : Visibility.Collapsed;
    }

    void Fail(string message)
    {
        ErrorText.Text = message;
        Show(View.Failed);
    }

    async void Atheiya_Click(object sender, RoutedEventArgs e)
    {
        Show(View.Busy);
        var outcome = await AppServices.Auth.SignInWithAtheiyaAsync(() => SsoWindow.RunAsync(CancellationToken.None), CancellationToken.None);
        switch (outcome)
        {
            case SignInOutcome.Success: SignedIn?.Invoke(); break;
            case SignInOutcome.Cancelled: Show(View.Start); break; // window closed on purpose: no error
            default: Fail(Fr.AtheiyaFailed); break;
        }
    }

    void Field_KeyDown(object sender, KeyRoutedEventArgs e)
    {
        if (e.Key == VirtualKey.Enter) Password_Click(sender, e);
    }

    async void Password_Click(object sender, RoutedEventArgs e)
    {
        if (string.IsNullOrWhiteSpace(UserBox.Text) || PasswordBox.Password.Length == 0) { Fail(Fr.WrongCredentials); return; }
        Show(View.Busy);
        var outcome = await AppServices.Auth.SignInWithPasswordAsync(UserBox.Text.Trim(), PasswordBox.Password, CancellationToken.None);
        PasswordBox.Password = "";
        if (outcome == SignInOutcome.Success) SignedIn?.Invoke();
        else Fail(Fr.WrongCredentials);
    }

    async void Code_Click(object sender, RoutedEventArgs e)
    {
        codeCts = new CancellationTokenSource();
        CodeText.Text = "······";
        Show(View.Code);
        var outcome = await AppServices.Auth.SignInWithQuickConnectAsync(code => { CodeText.Text = code; return Task.CompletedTask; }, codeCts.Token);
        switch (outcome)
        {
            case SignInOutcome.Success: SignedIn?.Invoke(); break;
            case SignInOutcome.Cancelled: Show(View.Failed); break;
            default: Fail(Fr.ServerFailed); break;
        }
    }

    void CancelCode_Click(object sender, RoutedEventArgs e) => codeCts?.Cancel();
}
