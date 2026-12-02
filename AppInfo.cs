// App name/version (shown in file Properties and in Windows "Installed apps") and the
// "start with Windows" setting, shared by the app and the installer.
using System;
using System.Reflection;
using Microsoft.Win32;

[assembly: AssemblyTitle("Crosshair Overlay")]
[assembly: AssemblyProduct("Crosshair Overlay")]
[assembly: AssemblyDescription("Customizable desktop crosshair overlay for Windows")]
[assembly: AssemblyCompany("Crosshair Overlay")]
[assembly: AssemblyCopyright("Crosshair Overlay")]
[assembly: AssemblyVersion("1.0.0.0")]
[assembly: AssemblyFileVersion("1.0.0.0")]
[assembly: AssemblyInformationalVersion("1.0.0")]

namespace CrosshairOverlay
{
    public static class AppInfo
    {
        public const string Name = "Crosshair Overlay";
        // Bump this (and the three assembly versions above) for every release.
        public const string Version = "1.0.0";
        // GitHub repository ("owner/name") whose Releases deliver updates. Empty = update check off.
        public const string UpdateRepo = "Dobyzzz/crosshair-overlay";
        public const string ExeName = "CrosshairOverlay.exe";
        public const string UninstallKey = @"Software\Microsoft\Windows\CurrentVersion\Uninstall\CrosshairOverlay";
        const string RunKey = @"Software\Microsoft\Windows\CurrentVersion\Run";
        const string RunValue = "CrosshairOverlay";

        // message the second copy of the app sends to the running one: "show your window"
        public const string ShowMessageName = "CrosshairOverlay_ShowWindow";

        public static bool StartupEnabled()
        {
            using (RegistryKey k = Registry.CurrentUser.OpenSubKey(RunKey))
                return k != null && k.GetValue(RunValue) != null;
        }

        // exePath: the app to start; it starts in the tray (no window) when Windows starts
        public static void SetStartup(bool on, string exePath)
        {
            using (RegistryKey k = Registry.CurrentUser.CreateSubKey(RunKey))
            {
                if (on) k.SetValue(RunValue, "\"" + exePath + "\" --tray");
                else if (k.GetValue(RunValue) != null) k.DeleteValue(RunValue);
            }
        }
    }
}
