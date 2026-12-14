using EarTrumpet.Interop;
using System;
using System.Collections.Generic;

namespace EarTrumpet.DataModel.Taskbar
{
    public sealed class TaskbarWindowInfo
    {
        public IntPtr Hwnd { get; set; }
        public IntPtr HMonitor { get; set; }
        public bool IsPrimary { get; set; }
    }

    public static class TaskbarWindowEnumerator
    {
        public static List<TaskbarWindowInfo> EnumerateTaskbars()
        {
            var result = new List<TaskbarWindowInfo>();

            IntPtr primary = User32.FindWindow("Shell_TrayWnd", null);
            if (primary != IntPtr.Zero && TaskbarComposition.IsWindow(primary))
            {
                result.Add(new TaskbarWindowInfo
                {
                    Hwnd = primary,
                    HMonitor = TaskbarComposition.MonitorFromWindow(primary, TaskbarComposition.MONITOR_DEFAULTTONEAREST),
                    IsPrimary = true
                });
            }

            IntPtr secondary = IntPtr.Zero;
            while (true)
            {
                secondary = User32.FindWindowEx(IntPtr.Zero, secondary, "Shell_SecondaryTrayWnd", IntPtr.Zero);
                if (secondary == IntPtr.Zero)
                {
                    break;
                }

                if (TaskbarComposition.IsWindow(secondary))
                {
                    result.Add(new TaskbarWindowInfo
                    {
                        Hwnd = secondary,
                        HMonitor = TaskbarComposition.MonitorFromWindow(secondary, TaskbarComposition.MONITOR_DEFAULTTONEAREST),
                        IsPrimary = false
                    });
                }
            }

            return result;
        }

        public static bool HasModernXamlTaskbar(IntPtr primaryTaskbarHwnd)
        {
            if (TaskbarComposition.GetOsBuildNumber() < 22621)
            {
                return false;
            }

            if (primaryTaskbarHwnd == IntPtr.Zero || !TaskbarComposition.IsWindow(primaryTaskbarHwnd))
            {
                return false;
            }

            bool found = false;
            TaskbarComposition.EnumChildWindows(primaryTaskbarHwnd, (childHwnd, _) =>
            {
                string cls = TaskbarComposition.GetWindowClassName(childHwnd);
                if (string.Equals(cls, "Windows.UI.Input.InputSite.WindowClass", StringComparison.Ordinal) ||
                    string.Equals(cls, "DesktopWindowContentBridge", StringComparison.Ordinal))
                {
                    found = true;
                    return false;
                }
                return true;
            }, IntPtr.Zero);

            return found;
        }
    }
}
