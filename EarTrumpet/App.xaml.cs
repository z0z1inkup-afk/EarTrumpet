using EarTrumpet.DataModel.Audio;
using EarTrumpet.DataModel.Brightness;
using EarTrumpet.DataModel.Media;
using EarTrumpet.DataModel.Taskbar;
using EarTrumpet.DataModel.WindowsAudio;
using EarTrumpet.Diagnosis;
using EarTrumpet.Extensibility;
using EarTrumpet.Extensibility.Hosting;
using EarTrumpet.Extensions;
using EarTrumpet.Interop;
using EarTrumpet.Interop.Helpers;
using EarTrumpet.UI.Helpers;
using EarTrumpet.UI.ViewModels;
using EarTrumpet.UI.Views;
using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.Linq;
using System.Threading;
using System.Windows;
using System.Windows.Input;
using System.Windows.Interop;
using System.Windows.Media;

namespace EarTrumpet
{
    public partial class App
    {
        public static bool IsShuttingDown { get; private set; }
        public static bool HasIdentity { get; private set; }
        public static bool HasDevIdentity { get; private set; }
        public static string PackageName { get; private set; }
        public static Version PackageVersion { get; private set; }
        public static TimeSpan Duration => s_appTimer.Elapsed;

        public FlyoutWindow FlyoutWindow { get; private set; }
        public DeviceCollectionViewModel CollectionViewModel { get; private set; }

        private static readonly Stopwatch s_appTimer = Stopwatch.StartNew();
        private FlyoutViewModel _flyoutViewModel;

        private ShellNotifyIcon _trayIcon;
        private WindowHolder _mixerWindow;
        private WindowHolder _settingsWindow;
        private ErrorReporter _errorReporter;
        private IAudioDeviceManager _playbackDeviceManager;
        private IAudioDeviceManager _recordingDeviceManager;
        private DeviceSwitchOsdWindow _deviceSwitchOsd;
        private SmtcMediaService _smtcMediaService;
        private MediaFlyoutWindow _mediaFlyoutWindow;
        private BrightnessManager _brightnessManager;
        private TaskbarTransparencyManager _taskbarTransparencyManager;

        public static AppSettings Settings { get; private set; }

        private void OnAppStartup(object sender, StartupEventArgs e)
        {
            RenderOptions.ProcessRenderMode = RenderMode.SoftwareOnly;

            Exit += (_, __) => IsShuttingDown = true;
            HasIdentity = PackageHelper.CheckHasIdentity();
            HasDevIdentity = PackageHelper.HasDevIdentity();
            PackageVersion = PackageHelper.GetVersion(HasIdentity);
            PackageName = PackageHelper.GetFamilyName(HasIdentity);

            Settings = new AppSettings();
            _errorReporter = new ErrorReporter(Settings);

            if (SingleInstanceAppMutex.TakeExclusivity())
            {
                Exit += (_, __) => SingleInstanceAppMutex.ReleaseExclusivity();

                try
                {
                    ContinueStartup();
                }
                catch (Exception ex) when (IsCriticalFontLoadFailure(ex))
                {
                    ErrorReporter.LogWarning(ex);
                    OnCriticalFontLoadFailure();
                }
            }
            else
            {
                Shutdown();
            }
        }

        private void ContinueStartup()
        {
            ((UI.Themes.Manager)Resources["ThemeManager"]).Load();

            var deviceManager = WindowsAudioFactory.Create(AudioDeviceKind.Playback);
            _playbackDeviceManager = deviceManager;
            deviceManager.Loaded += (_, __) => CompleteStartup();
            CollectionViewModel = new DeviceCollectionViewModel(deviceManager, Settings);

            _trayIcon = new ShellNotifyIcon(new TaskbarIconSource(CollectionViewModel, Settings));
            Exit += (_, __) => _trayIcon.IsVisible = false;
            CollectionViewModel.TrayPropertyChanged += () => _trayIcon.SetTooltip(CollectionViewModel.GetTrayToolTip());

            _smtcMediaService = new SmtcMediaService();
            var mediaViewModel = new MediaFlyoutViewModel(_smtcMediaService);
            _mediaFlyoutWindow = new MediaFlyoutWindow(mediaViewModel);

            _brightnessManager = new BrightnessManager();
            Exit += (_, __) => _brightnessManager?.Dispose();

            _flyoutViewModel = new FlyoutViewModel(
                CollectionViewModel,
                () => _trayIcon.SetFocus(),
                Settings,
                () =>
                {
                    if (_mediaFlyoutWindow != null && User32.GetForegroundWindow() == _mediaFlyoutWindow.GetHandle())
                    {
                        Dispatcher.BeginInvoke((Action)(() =>
                        {
                            if (FlyoutWindow != null && _flyoutViewModel.State == FlyoutViewState.Open)
                            {
                                User32.SetForegroundWindow(FlyoutWindow.GetHandle());
                                FlyoutWindow.Activate();
                            }
                        }));
                        return true;
                    }
                    return false;
                },
                _brightnessManager);
            FlyoutWindow = new FlyoutWindow(_flyoutViewModel, _mediaFlyoutWindow);
            // Initialize the FlyoutWindow last because its Show/Hide cycle will pump messages, causing UI frames
            // to be executed, breaking the assumption that startup is complete.
            FlyoutWindow.Initialize();
            _mediaFlyoutWindow.Initialize();
        }

        private void CompleteStartup()
        {
            AddonManager.Load(shouldLoadInternalAddons: HasDevIdentity);
            Exit += (_, __) => AddonManager.Shutdown();
#if DEBUG
            DebugHelpers.Add();
#endif
            _mixerWindow = new WindowHolder(CreateMixerExperience);
            _settingsWindow = new WindowHolder(CreateSettingsExperience);
            _recordingDeviceManager = WindowsAudioFactory.Create(AudioDeviceKind.Recording);
            _deviceSwitchOsd = new DeviceSwitchOsdWindow(Settings);
            _deviceSwitchOsd.Initialize();
            _ = _brightnessManager.InitializeAsync();
            _ = _smtcMediaService.InitializeAsync();
            Settings.ShowMediaFlyoutChanged += enabled =>
            {
                if (enabled)
                {
                    _ = _smtcMediaService?.RefreshMediaInfoAsync();
                }
            };

            Settings.FlyoutHotkeyTyped += () => _flyoutViewModel.OpenFlyout(InputType.Keyboard);
            Settings.MixerHotkeyTyped += () => _mixerWindow.OpenOrClose();
            Settings.SettingsHotkeyTyped += () => _settingsWindow.OpenOrBringToFront();
            Settings.AbsoluteVolumeUpHotkeyTyped += AbsoluteVolumeIncrement;
            Settings.AbsoluteVolumeDownHotkeyTyped += AbsoluteVolumeDecrement;
            Settings.SwitchPlaybackDeviceHotkeyTyped += () => CycleDefaultDevice(_playbackDeviceManager, isRecording: false);
            Settings.SwitchRecordingDeviceHotkeyTyped += () => CycleDefaultDevice(_recordingDeviceManager, isRecording: true);
            Settings.BrightnessUpHotkeyTyped += () => AdjustBrightnessByHotkey(Settings.BrightnessStep);
            Settings.BrightnessDownHotkeyTyped += () => AdjustBrightnessByHotkey(-Settings.BrightnessStep);
            Settings.RegisterHotkeys();
            StartupHelper.SyncStartupPathIfEnabled();

            _taskbarTransparencyManager = new TaskbarTransparencyManager(Settings);
            Exit += (_, __) => _taskbarTransparencyManager?.Dispose();
            SessionEnding += (_, __) => _taskbarTransparencyManager?.Dispose();
            _taskbarTransparencyManager.Start();

            _trayIcon.PrimaryInvoke += (_, type) => _flyoutViewModel.OpenFlyout(type);
            _trayIcon.SecondaryInvoke += (_, args) => _trayIcon.ShowContextMenu(GetTrayContextMenuItems(), args.Point);
            _trayIcon.TertiaryInvoke += (_, __) => CollectionViewModel.Default?.ToggleMute.Execute(null);
            _trayIcon.Scrolled += trayIconScrolled;
            _trayIcon.SetTooltip(CollectionViewModel.GetTrayToolTip());
            _trayIcon.IsVisible = true;

            DisplayFirstRunExperience();
        }

        private void trayIconScrolled(object _, int wheelDelta)
        {
            if (Settings.UseScrollWheelInTray && (!Settings.UseGlobalMouseWheelHook || _flyoutViewModel.State == FlyoutViewState.Hidden))
            {
                var hWndTray = WindowsTaskbar.GetTrayToolbarWindowHwnd();
                var hWndTooltip = User32.SendMessage(hWndTray, User32.TB_GETTOOLTIPS, IntPtr.Zero, IntPtr.Zero);
                User32.SendMessage(hWndTooltip, User32.TTM_POPUP, IntPtr.Zero, IntPtr.Zero);
                
                CollectionViewModel.Default?.IncrementVolume(Math.Sign(wheelDelta) * 2);
            }
        }

        private void DisplayFirstRunExperience()
        {
            if (!Settings.HasShownFirstRun
#if DEBUG
                || Keyboard.IsKeyDown(Key.LeftCtrl)
#endif
                )
            {
                Trace.WriteLine($"App DisplayFirstRunExperience Showing welcome dialog");
                Settings.HasShownFirstRun = true;

                var dialog = new DialogWindow { DataContext = new WelcomeViewModel(Settings) };
                dialog.Show();
                dialog.RaiseWindow();
            }
        }

        private bool IsCriticalFontLoadFailure(Exception ex)
        {
            return ex.StackTrace.Contains("MS.Internal.Text.TextInterface.FontFamily.GetFirstMatchingFont") ||
                   ex.StackTrace.Contains("MS.Internal.Text.Line.Format");
        }

        private void OnCriticalFontLoadFailure()
        {
            Trace.WriteLine($"App OnCriticalFontLoadFailure");

            new Thread(() =>
            {
                if (MessageBox.Show(
                    EarTrumpet.Properties.Resources.CriticalFailureFontLookupHelpText,
                    EarTrumpet.Properties.Resources.CriticalFailureDialogHeaderText,
                    MessageBoxButton.OKCancel,
                    MessageBoxImage.Error,
                    MessageBoxResult.OK) == MessageBoxResult.OK)
                {
                    Trace.WriteLine($"App OnCriticalFontLoadFailure OK");
                    ProcessHelper.StartNoThrow("https://eartrumpet.app/jmp/fixfonts");
                }
                Environment.Exit(0);
            }).Start();

            // Stop execution because callbacks to the UI thread will likely cause another cascading font error.
            new AutoResetEvent(false).WaitOne();
        }

        private IEnumerable<ContextMenuItem> GetTrayContextMenuItems()
        {
            var ret = new List<ContextMenuItem>
            {
                new ContextMenuHeader { DisplayName = "输出设备" }
            };

            var outputItems = CollectionViewModel.AllDevices.OrderBy(x => x.DisplayName).Select(dev => new ContextMenuItem
            {
                DisplayName = dev.DisplayName,
                IsChecked = dev.Id == CollectionViewModel.Default?.Id,
                Command = new RelayCommand(() => dev.MakeDefaultDevice()),
            }).ToList();

            if (outputItems.Any())
            {
                ret.AddRange(outputItems);
            }
            else
            {
                ret.Add(new ContextMenuItem
                {
                    DisplayName = EarTrumpet.Properties.Resources.ContextMenuNoDevices,
                    IsEnabled = false,
                });
            }

            ret.Add(new ContextMenuSeparator());
            ret.Add(new ContextMenuHeader { DisplayName = "输入设备" });

            var inputItems = _recordingDeviceManager?.Devices?
                .OrderBy(x => x.DisplayName)
                .Select(dev => new ContextMenuItem
                {
                    DisplayName = dev.DisplayName,
                    IsChecked = dev.Id == _recordingDeviceManager.Default?.Id,
                    Command = new RelayCommand(() =>
                    {
                        if (_recordingDeviceManager != null)
                        {
                            _recordingDeviceManager.Default = dev;
                        }
                    }),
                })
                .ToList();

            if (inputItems != null && inputItems.Any())
            {
                ret.AddRange(inputItems);
            }
            else
            {
                ret.Add(new ContextMenuItem
                {
                    DisplayName = "无可用输入设备",
                    IsEnabled = false,
                });
            }

            ret.AddRange(new List<ContextMenuItem>
                {
                    new ContextMenuSeparator(),
                    new ContextMenuItem
                    {
                        DisplayName = EarTrumpet.Properties.Resources.WindowsLegacyMenuText,
                        Children = new List<ContextMenuItem>
                        {
                            new ContextMenuItem { DisplayName = EarTrumpet.Properties.Resources.LegacyVolumeMixerText, Command =  new RelayCommand(LegacyControlPanelHelper.StartLegacyAudioMixer) },
                            new ContextMenuItem { DisplayName = EarTrumpet.Properties.Resources.PlaybackDevicesText, Command = new RelayCommand(() => LegacyControlPanelHelper.Open("playback")) },
                            new ContextMenuItem { DisplayName = EarTrumpet.Properties.Resources.RecordingDevicesText, Command = new RelayCommand(() => LegacyControlPanelHelper.Open("recording")) },
                            new ContextMenuItem { DisplayName = EarTrumpet.Properties.Resources.SoundsControlPanelText, Command = new RelayCommand(() => LegacyControlPanelHelper.Open("sounds")) },
                            new ContextMenuItem { DisplayName = EarTrumpet.Properties.Resources.OpenSoundSettingsText, Command = new RelayCommand(() => SettingsPageHelper.Open("sound")) },
                            new ContextMenuItem {
                                DisplayName = Environment.OSVersion.IsAtLeast(OSVersions.Windows11) ?
                                    EarTrumpet.Properties.Resources.OpenAppsVolume_Windows11_Text
                                    : EarTrumpet.Properties.Resources.OpenAppsVolume_Windows10_Text, Command = new RelayCommand(() => SettingsPageHelper.Open("apps-volume")) },
                        },
                    },
                    new ContextMenuSeparator(),
                });

            var addonItems = AddonManager.Host.TrayContextMenuItems?.OrderBy(x => x.NotificationAreaContextMenuItems.FirstOrDefault()?.DisplayName).SelectMany(ext => ext.NotificationAreaContextMenuItems);
            if (addonItems != null && addonItems.Any())
            {
                ret.AddRange(addonItems);
                ret.Add(new ContextMenuSeparator());
            }

            ret.AddRange(new List<ContextMenuItem>
                {
                    new ContextMenuItem { DisplayName = EarTrumpet.Properties.Resources.SettingsWindowText, Command = new RelayCommand(_settingsWindow.OpenOrBringToFront) },
                    new ContextMenuItem { DisplayName = EarTrumpet.Properties.Resources.ContextMenuExitTitle, Command = new RelayCommand(Shutdown) },
                });
            return ret;
        }

        private Window CreateSettingsExperience()
        {
            var pages = new List<SettingsPageViewModel>
            {
                new SettingsGeneralPageViewModel(Settings),
                new SettingsBrightnessPageViewModel(_brightnessManager, Settings),
                new SettingsOsdPageViewModel(
                    Settings,
                    previewAudioOsd: () => _deviceSwitchOsd?.ShowForDevice(_playbackDeviceManager?.Default, false),
                    previewBrightnessOsd: () =>
                    {
                        var monitor = _brightnessManager?.GetMonitorAtCursor() ?? _brightnessManager?.Monitors.FirstOrDefault();
                        if (monitor != null)
                        {
                            _deviceSwitchOsd?.ShowForBrightness(monitor.FriendlyName, monitor.CurrentBrightness, val => monitor.SetBrightness(val));
                        }
                        else
                        {
                            _deviceSwitchOsd?.ShowForBrightness("主显示器（预览）", 75, null);
                        }
                    }),
                new EarTrumpetShortcutsPageViewModel(Settings),
                new SettingsTaskbarPageViewModel(_taskbarTransparencyManager, Settings),
                new SettingsAboutSystemPageViewModel(() => _errorReporter.DisplayDiagnosticData(), Settings)
            };

            if (AddonManager.Host.SettingsItems != null)
            {
                foreach (var addonItem in AddonManager.Host.SettingsItems)
                {
                    var category = CreateAddonSettingsPage(addonItem);
                    if (category?.Pages != null)
                    {
                        pages.AddRange(category.Pages);
                    }
                }
            }

            var viewModel = new SettingsViewModel("ToneLux 设置", pages);
            return new SettingsWindow { DataContext = viewModel };
        }

        private SettingsCategoryViewModel CreateAddonSettingsPage(IEarTrumpetAddonSettingsPage addonSettingsPage)
        {
            var addon = (EarTrumpetAddon)addonSettingsPage;
            var category = addonSettingsPage.GetSettingsCategory();

            if (!addon.IsInternal())
            {
                category.Pages.Add(new AddonAboutPageViewModel(addon));
            }
            return category;
        }

        private Window CreateMixerExperience() => new FullWindow { DataContext = new FullWindowViewModel(CollectionViewModel) };

        private void AbsoluteVolumeIncrement()
        {
            foreach (var device in CollectionViewModel.AllDevices.Where(d => !d.IsMuted || d.IsAbsMuted))
            {
                // in any case this device is not abs muted anymore
                device.IsAbsMuted = false;
                device.IncrementVolume(2);
            }
        }

        private void AbsoluteVolumeDecrement()
        {
            foreach (var device in CollectionViewModel.AllDevices.Where(d => !d.IsMuted))
            {
                // if device is not muted but will be muted by 
                bool wasMuted = device.IsMuted;
                // device.IncrementVolume(-2);
                device.Volume -= 2;
                // if device is muted by this absolute down
                // .IsMuted is not already updated
                if (!wasMuted == (device.Volume <= 0))
                {
                    device.IsAbsMuted = true;
                }
            }
        }

        private void CycleDefaultDevice(IAudioDeviceManager manager, bool isRecording)
        {
            if (manager == null || manager.Devices.Count == 0) return;

            var excluded = Settings.ExcludedSwitchDeviceIds;
            var candidates = manager.Devices
                .Where(d => !excluded.Contains(d.Id))
                .ToList();

            if (candidates.Count == 0)
            {
                candidates = manager.Devices.ToList();
            }

            int currentIndex = candidates.FindIndex(d => d.Id == manager.Default?.Id);
            int nextIndex = (currentIndex + 1) % candidates.Count;
            var nextDevice = candidates[nextIndex];

            manager.Default = nextDevice;
            _deviceSwitchOsd?.ShowForDevice(nextDevice, isRecording);
        }

        private void AdjustBrightnessByHotkey(int delta)
        {
            var monitors = _brightnessManager?.Monitors;
            if (monitors == null || monitors.Count == 0) return;

            if (Settings.BrightnessSyncEnabled && monitors.Count > 1)
            {
                var baseMonitor = _brightnessManager.GetMonitorAtCursor() ?? monitors[0];
                int target = Math.Max(0, Math.Min(100, baseMonitor.CurrentBrightness + delta));
                _brightnessManager.SetAllMonitorsBrightness(target);
                _deviceSwitchOsd?.ShowForBrightness("所有显示器", target, newVal => _brightnessManager.SetAllMonitorsBrightness(newVal));
            }
            else
            {
                var targetMonitor = _brightnessManager.GetMonitorAtCursor();
                if (targetMonitor == null) return;

                int target = Math.Max(0, Math.Min(100, targetMonitor.CurrentBrightness + delta));
                targetMonitor.SetBrightness(target);
                _deviceSwitchOsd?.ShowForBrightness(targetMonitor.FriendlyName, target, newVal => targetMonitor.SetBrightness(newVal));
            }
        }
    }
}
