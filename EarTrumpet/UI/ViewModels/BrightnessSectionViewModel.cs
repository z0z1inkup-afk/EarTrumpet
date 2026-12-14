using EarTrumpet.DataModel.Brightness;
using EarTrumpet.Extensions;
using System;
using System.Collections.ObjectModel;
using System.Linq;
using System.Windows;

namespace EarTrumpet.UI.ViewModels
{
    public class BrightnessSectionViewModel : BindableBase
    {
        private readonly BrightnessManager _brightnessManager;
        private readonly AppSettings _settings;
        private bool _isSyncing;
        private int _masterBrightness;

        public event Action LayoutInvalidated;

        public ObservableCollection<MonitorBrightnessViewModel> Monitors { get; } = new ObservableCollection<MonitorBrightnessViewModel>();

        public bool IsWindows11 { get; } = Environment.OSVersion.IsAtLeast(OSVersions.Windows11);

        public bool IsVisible => _settings.ShowBrightnessInFlyout && Monitors.Count > 0;
        public bool IsSingleMonitor => Monitors.Count == 1;
        public bool IsMultiMonitor => Monitors.Count > 1;
        public bool ShowCompactSlider => IsSingleMonitor || (IsMultiMonitor && !IsExpanded);
        public bool ShowExpandedList => IsMultiMonitor && IsExpanded;
        public string HeaderTitle => $"显示器亮度 ({Monitors.Count})";

        public string CompactTooltip => IsSingleMonitor && Monitors.Count > 0
            ? Monitors[0].DisplayName
            : "全部显示器亮度（滚动鼠标滚轮微调）";

        public bool IsLinked
        {
            get => _settings.BrightnessSyncEnabled;
            set
            {
                if (_settings.BrightnessSyncEnabled != value)
                {
                    _settings.BrightnessSyncEnabled = value;
                    RaisePropertyChanged(nameof(IsLinked));
                }
            }
        }

        public bool IsExpanded
        {
            get => _settings.BrightnessSectionExpanded;
            set
            {
                if (_settings.BrightnessSectionExpanded != value)
                {
                    _settings.BrightnessSectionExpanded = value;
                    RaisePropertyChanged(nameof(IsExpanded));
                    RaisePropertyChanged(nameof(ShowCompactSlider));
                    RaisePropertyChanged(nameof(ShowExpandedList));
                    LayoutInvalidated?.Invoke();
                }
            }
        }

        public int MasterBrightness
        {
            get => _masterBrightness;
            set
            {
                var clamped = Clamp(value);
                if (_masterBrightness != clamped)
                {
                    _masterBrightness = clamped;
                    RaisePropertyChanged(nameof(MasterBrightness));

                    if (!_isSyncing)
                    {
                        ApplyMasterBrightnessToAll(clamped);
                    }
                }
            }
        }

        public BrightnessSectionViewModel(BrightnessManager brightnessManager, AppSettings settings)
        {
            _brightnessManager = brightnessManager;
            _settings = settings;

            _brightnessManager.MonitorsChanged += OnMonitorsChanged;
            _brightnessManager.MonitorBrightnessChanged += OnMonitorBrightnessChanged;
            _settings.ShowBrightnessInFlyoutChanged += OnShowBrightnessSettingChanged;
            _settings.BrightnessSyncEnabledChanged += OnSyncEnabledSettingChanged;

            RebuildMonitors();
        }

        private void OnShowBrightnessSettingChanged(bool _)
        {
            RunOnUiThread(() =>
            {
                RaisePropertyChanged(nameof(IsVisible));
                LayoutInvalidated?.Invoke();
            });
        }

        private void OnSyncEnabledSettingChanged(bool _)
        {
            RunOnUiThread(() => RaisePropertyChanged(nameof(IsLinked)));
        }

        private void OnMonitorsChanged()
        {
            RunOnUiThread(RebuildMonitors);
        }

        private void OnMonitorBrightnessChanged(MonitorBrightnessItem item, int newValue)
        {
            RunOnUiThread(() =>
            {
                var vm = Monitors.FirstOrDefault(m => m.Model == item);
                if (vm == null) return;

                _isSyncing = true;
                try
                {
                    vm.SyncBrightnessFromBackend(newValue);
                    UpdateMasterBrightnessFromMonitors();
                }
                finally
                {
                    _isSyncing = false;
                }
            });
        }

        private void RebuildMonitors()
        {
            _isSyncing = true;
            try
            {
                Monitors.Clear();
                foreach (var item in _brightnessManager.Monitors)
                {
                    Monitors.Add(new MonitorBrightnessViewModel(item, OnMonitorUserBrightnessChanged));
                }

                UpdateMasterBrightnessFromMonitors();
            }
            finally
            {
                _isSyncing = false;
            }

            RaisePropertyChanged(nameof(IsVisible));
            RaisePropertyChanged(nameof(IsSingleMonitor));
            RaisePropertyChanged(nameof(IsMultiMonitor));
            RaisePropertyChanged(nameof(ShowCompactSlider));
            RaisePropertyChanged(nameof(ShowExpandedList));
            RaisePropertyChanged(nameof(HeaderTitle));
            RaisePropertyChanged(nameof(CompactTooltip));
            LayoutInvalidated?.Invoke();
        }

        private void ApplyMasterBrightnessToAll(int target)
        {
            _isSyncing = true;
            try
            {
                foreach (var vm in Monitors)
                {
                    vm.SyncBrightnessFromBackend(target);
                    vm.Model.SetBrightness(target);
                }
            }
            finally
            {
                _isSyncing = false;
            }
        }

        private void OnMonitorUserBrightnessChanged(MonitorBrightnessViewModel sourceVm, int value)
        {
            if (_isSyncing) return;

            _isSyncing = true;
            try
            {
                sourceVm.Model.SetBrightness(value);

                if (IsLinked && IsMultiMonitor)
                {
                    foreach (var vm in Monitors)
                    {
                        if (vm != sourceVm)
                        {
                            vm.SyncBrightnessFromBackend(value);
                            vm.Model.SetBrightness(value);
                        }
                    }
                    _masterBrightness = value;
                    RaisePropertyChanged(nameof(MasterBrightness));
                }
                else
                {
                    UpdateMasterBrightnessFromMonitors();
                }
            }
            finally
            {
                _isSyncing = false;
            }
        }

        private void UpdateMasterBrightnessFromMonitors()
        {
            int next = Monitors.Count > 0 ? (int)Math.Round(Monitors.Average(m => m.Brightness)) : 0;
            if (_masterBrightness != next)
            {
                _masterBrightness = next;
                RaisePropertyChanged(nameof(MasterBrightness));
            }
        }

        public void IncrementMasterBrightness(int wheelDirection)
        {
            if (Monitors.Count == 0) return;
            MasterBrightness += Math.Sign(wheelDirection) * _settings.BrightnessStep;
        }

        public void IncrementMonitorBrightness(MonitorBrightnessViewModel monitor, int wheelDirection)
        {
            if (monitor == null) return;
            monitor.IncrementBrightness(Math.Sign(wheelDirection) * _settings.BrightnessStep);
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

        private static int Clamp(int value)
        {
            if (value < 0) return 0;
            if (value > 100) return 100;
            return value;
        }
    }
}
