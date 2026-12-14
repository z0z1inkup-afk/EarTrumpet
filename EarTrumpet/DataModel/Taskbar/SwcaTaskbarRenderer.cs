using EarTrumpet.Interop;
using System;
using System.Collections.Generic;

namespace EarTrumpet.DataModel.Taskbar
{
    public sealed class SwcaTaskbarRenderer : ITaskbarRenderer
    {
        private readonly bool _isFallback;
        private readonly bool _isWindows11;
        private bool? _lastAeroPeekVisible;

        public TaskbarEngineKind EngineKind => _isFallback ? TaskbarEngineKind.SwcaFallback : TaskbarEngineKind.Swca;

        public string StatusText
        {
            get
            {
                if (_isFallback)
                {
                    return "降级模式 · 未检测到 x64 XAML 模块，已回退合成引擎";
                }

                return _isWindows11
                    ? "运行中 · 经典合成引擎"
                    : "运行中 · Windows 10 合成引擎";
            }
        }

        public SwcaTaskbarRenderer(bool isFallback = false)
        {
            _isFallback = isFallback;
            _isWindows11 = TaskbarComposition.GetOsBuildNumber() >= 22000;
        }

        public bool Initialize()
        {
            return true;
        }

        public void Apply(IntPtr taskbarHwnd, TaskbarRuleConfig rule, int blurRadius, bool isPrimaryTaskbar)
        {
            if (taskbarHwnd == IntPtr.Zero || !TaskbarComposition.IsWindow(taskbarHwnd) || rule == null)
            {
                return;
            }

            if (rule.Mode == TaskbarAppearanceMode.Normal)
            {
                RestoreAccentOnly(taskbarHwnd);
                UpdateAeroPeekButton(taskbarHwnd, isPrimaryTaskbar, rule.ShowAeroPeekButton);
                return;
            }

            if (!TaskbarTransparencySettings.ParseArgbHex(rule.AccentColorHex, out byte a, out byte r, out byte g, out byte b))
            {
                a = 0;
                r = 0;
                g = 0;
                b = 0;
            }

            TaskbarComposition.AccentState accentState;
            int flags = 2;

            switch (rule.Mode)
            {
                case TaskbarAppearanceMode.Opaque:
                    accentState = TaskbarComposition.AccentState.ACCENT_ENABLE_GRADIENT;
                    a = 255;
                    break;
                case TaskbarAppearanceMode.Clear:
                    accentState = TaskbarComposition.AccentState.ACCENT_ENABLE_TRANSPARENTGRADIENT;
                    break;
                case TaskbarAppearanceMode.Blur:
                    accentState = TaskbarComposition.AccentState.ACCENT_ENABLE_BLURBEHIND;
                    break;
                case TaskbarAppearanceMode.Acrylic:
                    accentState = TaskbarComposition.AccentState.ACCENT_ENABLE_ACRYLICBLURBEHIND;
                    if (a == 0)
                    {
                        a = 1;
                    }
                    break;
                default:
                    accentState = TaskbarComposition.AccentState.ACCENT_DISABLED;
                    flags = 0;
                    break;
            }

            uint abgr = TaskbarTransparencySettings.ToAbgr(a, r, g, b);
            TaskbarComposition.SetAccentPolicy(taskbarHwnd, accentState, flags, abgr);
            UpdateAeroPeekButton(taskbarHwnd, isPrimaryTaskbar, rule.ShowAeroPeekButton);
        }

        public void Restore(IntPtr taskbarHwnd, bool isPrimaryTaskbar)
        {
            if (taskbarHwnd == IntPtr.Zero || !TaskbarComposition.IsWindow(taskbarHwnd))
            {
                return;
            }

            RestoreAccentOnly(taskbarHwnd);
            UpdateAeroPeekButton(taskbarHwnd, isPrimaryTaskbar, true);
        }

        public void RestoreAll(IEnumerable<TaskbarWindowInfo> taskbars)
        {
            if (taskbars == null) return;

            foreach (var tb in taskbars)
            {
                Restore(tb.Hwnd, tb.IsPrimary);
            }
        }

        private static void RestoreAccentOnly(IntPtr taskbarHwnd)
        {
            TaskbarComposition.SetAccentPolicy(
                taskbarHwnd,
                TaskbarComposition.AccentState.ACCENT_DISABLED,
                0,
                0);
            TaskbarComposition.SendNotifyMessage(
                taskbarHwnd,
                TaskbarComposition.WM_DWMCOMPOSITIONCHANGED,
                IntPtr.Zero,
                IntPtr.Zero);
        }

        private void UpdateAeroPeekButton(IntPtr primaryTaskbarHwnd, bool isPrimaryTaskbar, bool showButton)
        {
            if (!isPrimaryTaskbar || _isWindows11)
            {
                return;
            }

            if (_lastAeroPeekVisible.HasValue && _lastAeroPeekVisible.Value == showButton)
            {
                return;
            }

            IntPtr trayNotify = User32.FindWindowEx(primaryTaskbarHwnd, IntPtr.Zero, "TrayNotifyWnd", IntPtr.Zero);
            if (trayNotify == IntPtr.Zero) return;

            IntPtr showDesktop = User32.FindWindowEx(trayNotify, IntPtr.Zero, "TrayShowDesktopButtonWClass", IntPtr.Zero);
            if (showDesktop == IntPtr.Zero) return;

            TaskbarComposition.ShowWindow(
                showDesktop,
                showButton ? TaskbarComposition.SW_SHOW : TaskbarComposition.SW_HIDE);
            _lastAeroPeekVisible = showButton;
        }

        public void Dispose()
        {
        }
    }
}
