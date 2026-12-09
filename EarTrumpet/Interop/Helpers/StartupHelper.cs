using Microsoft.Win32;
using System;
using System.Diagnostics;

namespace EarTrumpet.Interop.Helpers
{
    public static class StartupHelper
    {
        private const string RunKeyPath = @"SOFTWARE\Microsoft\Windows\CurrentVersion\Run";
        private const string AppValueName = "EarTrumpet";

        public static bool IsRunAtStartupEnabled()
        {
            try
            {
                using (var key = Registry.CurrentUser.OpenSubKey(RunKeyPath, writable: false))
                {
                    var val = key?.GetValue(AppValueName) as string;
                    return !string.IsNullOrWhiteSpace(val);
                }
            }
            catch (Exception ex)
            {
                Trace.WriteLine($"StartupHelper IsRunAtStartupEnabled failed: {ex}");
                return false;
            }
        }

        public static void SetRunAtStartup(bool enable)
        {
            try
            {
                using (var key = Registry.CurrentUser.OpenSubKey(RunKeyPath, writable: true) ??
                                 Registry.CurrentUser.CreateSubKey(RunKeyPath))
                {
                    if (key == null) return;

                    if (enable)
                    {
                        var exePath = Process.GetCurrentProcess().MainModule?.FileName;
                        if (!string.IsNullOrWhiteSpace(exePath))
                        {
                            key.SetValue(AppValueName, $"\"{exePath}\"", RegistryValueKind.String);
                        }
                    }
                    else
                    {
                        key.DeleteValue(AppValueName, throwOnMissingValue: false);
                    }
                }
            }
            catch (Exception ex)
            {
                Trace.WriteLine($"StartupHelper SetRunAtStartup failed: {ex}");
            }
        }
    }
}
