using System.Runtime.InteropServices;
using Microsoft.Win32;

namespace AtheiyaPlayer_App.Services;

/// <summary>
/// The optional "Ouvrir Atheiya Player" entry in the Windows desktop right-click menu (same idea as Nexus).
/// Written under HKCU only (this Windows account, no admin rights). Off by default, switched in the account menu, removed at uninstall.
/// On Windows 11 it shows under "Afficher plus d'options".
/// </summary>
static class DesktopMenu
{
    const string KeyPath = @"Software\Classes\DesktopBackground\Shell\AtheiyaPlayer";
    static string OnFlag => Path.Combine(AppServices.DataDir, "desktop-menu-on");

    public static bool Enabled => File.Exists(OnFlag);

    public static void SetEnabled(bool on)
    {
        if (on) { File.WriteAllText(OnFlag, ""); Write(); }
        else { File.Delete(OnFlag); Remove(); }
    }

    /// <summary>At launch: when the entry is switched on, point it at the exe that is running (it moves when the app is reinstalled elsewhere).</summary>
    public static void Refresh()
    {
        if (Enabled) Write();
    }

    /// <summary>Also called by the uninstaller, which must not leave a dead entry in the right-click menu.</summary>
    public static void Remove()
    {
        try { Registry.CurrentUser.DeleteSubKeyTree(KeyPath, throwOnMissingSubKey: false); } catch (Exception) { /* nothing to remove, or no access */ }
        Notify();
    }

    static void Write()
    {
        try
        {
            var exe = Environment.ProcessPath;
            if (exe is null) return;
            using var key = Registry.CurrentUser.CreateSubKey(KeyPath);
            key.SetValue(null, Fr.OpenFromDesktop);
            key.SetValue("Icon", exe);
            using var command = key.CreateSubKey("command");
            command.SetValue(null, $"\"{exe}\"");
            Notify();
        }
        catch (Exception) { /* no access to the registry: the switch stays on but the menu has no entry */ }
    }

    // Without this, Explorer can keep the old desktop menu until it restarts.
    static void Notify() => SHChangeNotify(0x08000000, 0, IntPtr.Zero, IntPtr.Zero);

    [DllImport("shell32.dll")]
    static extern void SHChangeNotify(int eventId, int flags, IntPtr item1, IntPtr item2);
}
