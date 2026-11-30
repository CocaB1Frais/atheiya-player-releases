using Microsoft.UI.Dispatching;
using Microsoft.UI.Xaml;
using Velopack;

namespace AtheiyaPlayer_App;

/// <summary>The same entry point WinUI generates, with Velopack first: it answers the installer's and updater's own launches and exits.</summary>
public static class Program
{
    [STAThread]
    static void Main(string[] args)
    {
        VelopackApp.Build().OnBeforeUninstallFastCallback(_ => AtheiyaPlayer_App.Services.DesktopMenu.Remove()).Run();
        WinRT.ComWrappersSupport.InitializeComWrappers();
        Application.Start(p =>
        {
            SynchronizationContext.SetSynchronizationContext(new DispatcherQueueSynchronizationContext(DispatcherQueue.GetForCurrentThread()));
            new App();
        });
    }
}
