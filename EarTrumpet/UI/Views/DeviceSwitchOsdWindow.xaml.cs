using EarTrumpet.DataModel.Audio;
using EarTrumpet.Extensions;
using EarTrumpet.Interop;
using EarTrumpet.Interop.Helpers;
using EarTrumpet.UI.Helpers;
using EarTrumpet.UI.ViewModels;
using System;
using System.Windows;
using System.Windows.Input;
using System.Windows.Interop;
using System.Windows.Media;
using System.Windows.Media.Animation;
using System.Windows.Media.Effects;
using System.Windows.Threading;

namespace EarTrumpet.UI.Views
{
    public partial class DeviceSwitchOsdWindow : Window
    {
        private const int WS_EX_NOACTIVATE = 0x08000000;
        private const int WM_MOUSEACTIVATE = 0x0021;
        private const int MA_NOACTIVATE = 3;
        private static readonly bool s_isWindows11 = Environment.OSVersion.IsAtLeast(OSVersions.Windows11);
        private readonly DeviceSwitchOsdViewModel _viewModel;
        private readonly AppSettings _settings;
        private readonly DispatcherTimer _hideTimer;
        private bool _isPointerInside;
        private bool _isDraggingSlider;
        private bool _isInitialized;
        private bool _hookAttached;

        public DeviceSwitchOsdWindow(AppSettings settings)
        {
            _settings = settings;
            _viewModel = new DeviceSwitchOsdViewModel();
            DataContext = _viewModel;

            InitializeComponent();
            ApplyOsdVisualStyle();

            _hideTimer = new DispatcherTimer();
            _hideTimer.Tick += (_, __) => BeginFadeOut();

            SourceInitialized += (_, __) =>
            {
                this.ApplyExtendedWindowStyle(User32.WS_EX_TOOLWINDOW | WS_EX_NOACTIVATE);
                this.EnableRoundedCornersIfApplicable();
                if (!_hookAttached && HwndSource.FromVisual(this) is HwndSource source)
                {
                    source.AddHook(WndProc);
                    _hookAttached = true;
                }
            };

            Themes.Manager.Current.ThemeChanged += () =>
            {
                if (s_isWindows11 && IsVisible)
                {
                    AccentPolicyLibrary.EnableAcrylic(
                        this,
                        Themes.Manager.Current.ResolveRef(this, "AcrylicColor_Flyout"),
                        User32.AccentFlags.None);
                }
            };
        }

        private void ApplyOsdVisualStyle()
        {
            if (!s_isWindows11)
            {
                Width = 348;
                Height = 92;
                OsdCardBorder.Margin = new Thickness(12);
                OsdCardBorder.CornerRadius = new CornerRadius(14);
                OsdCardBorder.BorderThickness = new Thickness(1);
                Themes.Brush.SetBackground(OsdCardBorder, "Light=#F2F5F5F5, Dark=#EB242424, HighContrast=Window");
                Themes.Brush.SetBorderBrush(OsdCardBorder, "Light=#22000000, Dark=#26FFFFFF, HighContrast=WindowText");
                OsdCardBorder.Effect = new DropShadowEffect
                {
                    Color = Colors.Black,
                    Direction = 270,
                    ShadowDepth = 3,
                    BlurRadius = 16,
                    Opacity = 0.35,
                    RenderingBias = RenderingBias.Performance
                };
            }
            else
            {
                Width = 324;
                Height = 68;
            }
        }

        public void Initialize()
        {
            if (_isInitialized) return;
            _isInitialized = true;
            Opacity = 0;
            Show();
            this.ApplyExtendedWindowStyle(User32.WS_EX_TOOLWINDOW | WS_EX_NOACTIVATE);
            this.EnableRoundedCornersIfApplicable();
            Hide();
            Opacity = 1;
        }

        public void ShowForDevice(IAudioDevice device, bool isRecording)
        {
            if (device == null) return;

            _viewModel.SetDevice(device, isRecording);
            ShowAndPosition();
        }

        public void ShowForBrightness(string displayName, int percent, Action<int> onAdjust)
        {
            _viewModel.SetBrightness(displayName, percent, onAdjust);
            ShowAndPosition();
        }

        private void ShowAndPosition()
        {
            if (!_isInitialized)
            {
                Initialize();
            }

            if (!IsVisible)
            {
                Opacity = 0;
                Show();
            }

            PositionWindow();
            if (s_isWindows11)
            {
                AccentPolicyLibrary.EnableAcrylic(
                    this,
                    Themes.Manager.Current.ResolveRef(this, "AcrylicColor_Flyout"),
                    User32.AccentFlags.None);
            }

            BeginAnimation(OpacityProperty, new DoubleAnimation(1.0, TimeSpan.FromMilliseconds(120)));
            ResetHideTimer();
        }

        private void PositionWindow()
        {
            var targetScreen = _settings.DeviceSwitchOsdScreenMode == OsdScreenMode.CursorScreen
                ? System.Windows.Forms.Screen.FromPoint(System.Windows.Forms.Cursor.Position)
                : System.Windows.Forms.Screen.PrimaryScreen;

            var wa = targetScreen.WorkingArea;
            double dpiX = this.DpiX();
            double dpiY = this.DpiY();
            double wPx = Width * dpiX;
            double hPx = Height * dpiY;
            double marginPx = s_isWindows11 ? 24 : 12;
            double marginX = marginPx * dpiX;
            double marginY = marginPx * dpiY;

            double left = wa.Left + (wa.Width - wPx) / 2.0;
            double top = wa.Bottom - hPx - marginY;

            switch (_settings.DeviceSwitchOsdPosition)
            {
                case OsdPosition.TopLeft:
                    left = wa.Left + marginX;
                    top = wa.Top + marginY;
                    break;
                case OsdPosition.TopCenter:
                    left = wa.Left + (wa.Width - wPx) / 2.0;
                    top = wa.Top + marginY;
                    break;
                case OsdPosition.TopRight:
                    left = wa.Right - wPx - marginX;
                    top = wa.Top + marginY;
                    break;
                case OsdPosition.BottomLeft:
                    left = wa.Left + marginX;
                    top = wa.Bottom - hPx - marginY;
                    break;
                case OsdPosition.BottomCenter:
                    left = wa.Left + (wa.Width - wPx) / 2.0;
                    top = wa.Bottom - hPx - marginY;
                    break;
                case OsdPosition.BottomRight:
                    left = wa.Right - wPx - marginX;
                    top = wa.Bottom - hPx - marginY;
                    break;
            }

            User32.SetWindowPos(
                this.GetHandle(),
                User32.HWND_TOPMOST,
                (int)left,
                (int)top,
                (int)wPx,
                (int)hPx,
                User32.WindowPosFlags.SWP_NOACTIVATE | User32.WindowPosFlags.SWP_SHOWWINDOW);
        }

        private void ResetHideTimer()
        {
            _hideTimer.Stop();
            if (_isPointerInside || _isDraggingSlider) return;

            _hideTimer.Interval = TimeSpan.FromMilliseconds(Math.Max(800, _settings.DeviceSwitchOsdDurationMs));
            _hideTimer.Start();
        }

        private void BeginFadeOut()
        {
            _hideTimer.Stop();
            if (_isPointerInside || _isDraggingSlider) return;

            var fade = new DoubleAnimation(0.0, TimeSpan.FromMilliseconds(180));
            fade.Completed += (_, __) =>
            {
                if (!_isPointerInside && !_isDraggingSlider && Opacity <= 0.01)
                {
                    if (s_isWindows11)
                    {
                        AccentPolicyLibrary.DisableAcrylic(this);
                    }
                    Hide();
                }
            };
            BeginAnimation(OpacityProperty, fade);
        }

        private void Window_MouseEnter(object sender, MouseEventArgs e)
        {
            _isPointerInside = true;
            _hideTimer.Stop();
            BeginAnimation(OpacityProperty, null);
            Opacity = 1.0;
        }

        private void Window_MouseLeave(object sender, MouseEventArgs e)
        {
            _isPointerInside = false;
            ResetHideTimer();
        }

        private void Slider_PreviewMouseDown(object sender, MouseButtonEventArgs e)
        {
            _isDraggingSlider = true;
            _hideTimer.Stop();
        }

        private void Slider_PreviewMouseUp(object sender, MouseButtonEventArgs e)
        {
            _isDraggingSlider = false;
            ResetHideTimer();
        }

        private void Window_PreviewMouseWheel(object sender, MouseWheelEventArgs e)
        {
            int step = _viewModel.Mode == OsdMode.Brightness ? _settings.BrightnessStep : 2;
            _viewModel.IncrementVolume(Math.Sign(e.Delta) * step);
            ResetHideTimer();
            e.Handled = true;
        }

        private IntPtr WndProc(IntPtr hwnd, int msg, IntPtr wParam, IntPtr lParam, ref bool handled)
        {
            if (msg == WM_MOUSEACTIVATE)
            {
                handled = true;
                return new IntPtr(MA_NOACTIVATE);
            }
            return IntPtr.Zero;
        }
    }
}
