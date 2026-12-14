using Microsoft.Win32;
using System;
using System.Diagnostics;

namespace EarTrumpet.Interop.Helpers
{
    public static class StartupHelper
    {
        private const string RunKeyPath = @"SOFTWARE\Microsoft\Windows\CurrentVersion\Run";
        private const string StartupApprovedRunKeyPath = @"SOFTWARE\Microsoft\Windows\CurrentVersion\Explorer\StartupApproved\Run";
        private const string AppValueName = "ToneLux";
        private const string LegacyValueName = "EarTrumpet";

        private static string GetCurrentExeCommand()
        {
            var exePath = Process.GetCurrentProcess().MainModule?.FileName;
            return string.IsNullOrWhiteSpace(exePath) ? null : $"\"{exePath}\"";
        }

        private static bool IsDisabledByStartupApproved(string valueName)
        {
            try
            {
                using (var key = Registry.CurrentUser.OpenSubKey(StartupApprovedRunKeyPath, writable: false))
                {
                    if (key == null) return false;
                    if (key.GetValue(valueName) is byte[] bytes && bytes.Length >= 1)
                    {
                        return (bytes[0] & 0x01) != 0;
                    }
                }
            }
            catch (Exception ex)
            {
                Trace.WriteLine($"StartupHelper IsDisabledByStartupApproved failed: {ex}");
            }

            return false;
        }

        private static void ClearStartupApprovedDisabled(string valueName)
        {
            try
            {
                using (var key = Registry.CurrentUser.OpenSubKey(StartupApprovedRunKeyPath, writable: true))
                {
                    if (key == null) return;

                    key.DeleteValue(LegacyValueName, throwOnMissingValue: false);

                    if (key.GetValue(valueName) is byte[] bytes && bytes.Length >= 1 && (bytes[0] & 0x01) != 0)
                    {
                        key.SetValue(valueName, new byte[] { 0x02, 0, 0, 0, 0, 0, 0, 0, 0, 0, 0, 0 }, RegistryValueKind.Binary);
                    }
                }
            }
            catch (Exception ex)
            {
                Trace.WriteLine($"StartupHelper ClearStartupApprovedDisabled failed: {ex}");
            }
        }

        public static void SyncStartupPathIfEnabled()
        {
            try
            {
                using (var key = Registry.CurrentUser.OpenSubKey(RunKeyPath, writable: true))
                {
                    if (key == null) return;

                    var val = key.GetValue(AppValueName) as string;
                    var legacyVal = key.GetValue(LegacyValueName) as string;
                    bool hasEntry = !string.IsNullOrWhiteSpace(val) || !string.IsNullOrWhiteSpace(legacyVal);
                    if (!hasEntry) return;

                    var expected = GetCurrentExeCommand();
                    if (string.IsNullOrWhiteSpace(expected)) return;

                    bool needsUpdate = !string.IsNullOrWhiteSpace(legacyVal) ||
                                       !string.Equals(val?.Trim(), expected, StringComparison.OrdinalIgnoreCase);
                    if (!needsUpdate) return;

                    if (!IsDisabledByStartupApproved(AppValueName))
                    {
                        SetRunAtStartup(true);
                    }
                    else
                    {
                        key.DeleteValue(LegacyValueName, throwOnMissingValue: false);
                        key.SetValue(AppValueName, expected, RegistryValueKind.String);
                    }
                }
            }
            catch (Exception ex)
            {
                Trace.WriteLine($"StartupHelper SyncStartupPathIfEnabled failed: {ex}");
            }
        }

        public static bool IsRunAtStartupEnabled()
        {
            try
            {
                using (var key = Registry.CurrentUser.OpenSubKey(RunKeyPath, writable: false))
                {
                    if (key == null) return false;

                    var val = key.GetValue(AppValueName) as string;
                    var legacyVal = key.GetValue(LegacyValueName) as string;
                    bool hasEntry = !string.IsNullOrWhiteSpace(val) || !string.IsNullOrWhiteSpace(legacyVal);
                    if (!hasEntry) return false;

                    if (IsDisabledByStartupApproved(AppValueName))
                    {
                        return false;
                    }

                    var expected = GetCurrentExeCommand();
                    if (!string.IsNullOrWhiteSpace(expected) &&
                        (!string.IsNullOrWhiteSpace(legacyVal) || !string.Equals(val?.Trim(), expected, StringComparison.OrdinalIgnoreCase)))
                    {
                        SetRunAtStartup(true);
                    }

                    return true;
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

                    // Always clean up legacy EarTrumpet startup entry.
                    key.DeleteValue(LegacyValueName, throwOnMissingValue: false);

                    if (enable)
                    {
                        var cmd = GetCurrentExeCommand();
                        if (!string.IsNullOrWhiteSpace(cmd))
                        {
                            key.SetValue(AppValueName, cmd, RegistryValueKind.String);
                            ClearStartupApprovedDisabled(AppValueName);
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
