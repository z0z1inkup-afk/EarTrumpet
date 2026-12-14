using EarTrumpet.DataModel.Brightness;
using EarTrumpet.UI.Helpers;
using System;
using System.Collections.Generic;
using System.Collections.ObjectModel;
using System.Linq;
using System.Windows;
using System.Windows.Input;

namespace EarTrumpet.UI.ViewModels
{
    public class DetectedMonitorStatusItem : BindableBase
    {
        private string _brightnessText;

        public MonitorBrightnessItem Model { get; }
        public string FriendlyName { get; }
        public string BackendLabel { get; }
        public bool IsPrimary { get; }

        public string BrightnessText
        {
            get => _brightnessText;
            set
            {
                if (_brightnessText != value)
                {
                    _brightnessText = value;
                    RaisePropertyChanged(nameof(BrightnessText));
                }
            }
        }

        public DetectedMonitorStatusItem(MonitorBrightnessItem model)
        {
            Model = model;
            FriendlyName = model.FriendlyName;
            IsPrimary = model.IsPrimary;
            _brightnessText = $"{model.CurrentBrightness}%";

            switch (model.BackendType)
            {
                case BrightnessBackendType.Wmi:
                    BackendLabel = "WMI 内置屏";
                    break;
                case BrightnessBackendType.DdcHighLevel:
                    BackendLabel = "DDC/CI";
                    break;
                case BrightnessBackendType.DdcVcp:
                    BackendLabel = "DDC/CI (VCP)";
                    break;
                default:
                    BackendLabel = "未知";
                    break;
            }
        }
    }

    public class SettingsBrightnessPageViewModel : SettingsPageViewModel, IDisposable
    {
        private readonly BrightnessManager _brightnessManager;
        private readonly AppSettings _settings;
        private bool _isRefreshing;
        private bool _disposed;

        public ObservableCollection<DetectedMonitorStatusItem> DetectedMonitors { get; } = new ObservableCollection<DetectedMonitorStatusItem>();
        public List<OsdOption<int>> BrightnessStepOptions { get; }
        public ICommand RefreshMonitorsCommand { get; }

        public bool HasMonitors => DetectedMonitors.Count > 0;
        public bool HasNoMonitors => DetectedMonitors.Count == 0;

        public bool IsRefreshing
        {
            get => _isRefreshing;
            private set
            {
                if (_isRefreshing != value)
                {
                    _isRefreshing = value;
                    RaisePropertyChanged(nameof(IsRefreshing));
                }
            }
        }

        public bool ShowBrightnessInFlyout
        {
            get => _settings.ShowBrightnessInFlyout;
            set
            {
                if (_settings.ShowBrightnessInFlyout != value)
                {
                    _settings.ShowBrightnessInFlyout = value;
                    RaisePropertyChanged(nameof(ShowBrightnessInFlyout));
                }
            }
        }

        public bool BrightnessSyncEnabled
        {
            get => _settings.BrightnessSyncEnabled;
            set
            {
                if (_settings.BrightnessSyncEnabled != value)
                {
                    _settings.BrightnessSyncEnabled = value;
                    RaisePropertyChanged(nameof(BrightnessSyncEnabled));
                }
            }
        }

        public int SelectedBrightnessStep
        {
            get => _settings.BrightnessStep;
            set
            {
                if (_settings.BrightnessStep != value)
                {
                    _settings.BrightnessStep = value;
                    RaisePropertyChanged(nameof(SelectedBrightnessStep));
                }
            }
        }

        public SettingsBrightnessPageViewModel(BrightnessManager brightnessManager, AppSettings settings) : base(null)
        {
            _brightnessManager = brightnessManager;
            _settings = settings;

            Title = "显示器亮度";
            Glyph = "\xE706";

            BrightnessStepOptions = new List<OsdOption<int>>
            {
                new OsdOption<int> { Value = 1, Label = "1%" },
                new OsdOption<int> { Value = 5, Label = "5%" },
                new OsdOption<int> { Value = 10, Label = "10%" },
            };

            RefreshMonitorsCommand = new RelayCommand(ExecuteRefreshMonitors);

            if (_brightnessManager != null)
            {
                _brightnessManager.MonitorsChanged += OnMonitorsChanged;
                _brightnessManager.MonitorBrightnessChanged += OnMonitorBrightnessChanged;
                RebuildMonitors();
            }
        }

        private async void ExecuteRefreshMonitors()
        {
            if (_brightnessManager == null || _isRefreshing || _disposed) return;

            IsRefreshing = true;
            try
            {
                await _brightnessManager.RefreshMonitorsAsync();
            }
            catch
            {
                // Ignore transient refresh failures.
            }
            finally
            {
                IsRefreshing = false;
            }
        }

        private void OnMonitorsChanged()
        {
            RunOnUiThread(RebuildMonitors);
        }

        private void OnMonitorBrightnessChanged(MonitorBrightnessItem item, int newValue)
        {
            RunOnUiThread(() =>
            {
                var entry = DetectedMonitors.FirstOrDefault(m => m.Model == item);
                if (entry != null)
                {
                    entry.BrightnessText = $"{newValue}%";
                }
            });
        }

        private void RebuildMonitors()
        {
            if (_disposed || _brightnessManager == null) return;

            DetectedMonitors.Clear();
            foreach (var item in _brightnessManager.Monitors)
            {
                DetectedMonitors.Add(new DetectedMonitorStatusItem(item));
            }

            RaisePropertyChanged(nameof(HasMonitors));
            RaisePropertyChanged(nameof(HasNoMonitors));
        }

        private static void RunOnUiThread(Action action)
        {
            var dispatcher = Application.Current?.Dispatcher;
            if (dispatcher == null || dispatcher.CheckAccess())
            {
                action();
            }
            else
            {
                dispatcher.BeginInvoke(action);
            }
        }

        public void Dispose()
        {
            if (_disposed) return;
            _disposed = true;

            if (_brightnessManager != null)
            {
                _brightnessManager.MonitorsChanged -= OnMonitorsChanged;
                _brightnessManager.MonitorBrightnessChanged -= OnMonitorBrightnessChanged;
            }
        }
    }
}
