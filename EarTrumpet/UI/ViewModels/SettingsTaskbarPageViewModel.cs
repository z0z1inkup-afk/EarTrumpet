using EarTrumpet.DataModel.Taskbar;
using EarTrumpet.UI.Helpers;
using System;
using System.Collections.Generic;
using System.Collections.ObjectModel;
using System.Windows.Input;
using System.Windows.Threading;

namespace EarTrumpet.UI.ViewModels
{
    public class SettingsTaskbarPageViewModel : SettingsPageViewModel, IDisposable
    {
        private readonly TaskbarTransparencyManager _manager;
        private readonly AppSettings _settings;
        private readonly DispatcherTimer _saveDebounceTimer;

        private TaskbarTransparencySettings _workingCopy;
        private bool _isSyncing;
        private bool _disposed;

        public TaskbarRuleViewModel DesktopRule { get; private set; }
        public ObservableCollection<TaskbarRuleViewModel> DynamicRules { get; } = new ObservableCollection<TaskbarRuleViewModel>();

        public ICommand ForceRefreshCommand { get; }
        public ICommand ResetDefaultsCommand { get; }

        public string EngineStatusText => _manager?.EngineStatusText ?? "未启动";
        public bool IsEngineRunning => _manager != null && _manager.EngineKind != TaskbarEngineKind.None;
        public bool IsBlurRadiusEditable => _manager != null && _manager.EngineKind == TaskbarEngineKind.XamlTap;

        public bool IsEnabled
        {
            get => _workingCopy.IsEnabled;
            set
            {
                if (_workingCopy.IsEnabled != value)
                {
                    _workingCopy.IsEnabled = value;
                    RaisePropertyChanged(nameof(IsEnabled));
                    SchedulePersist();
                }
            }
        }

        public bool PerMonitorEvaluation
        {
            get => _workingCopy.PerMonitorEvaluation;
            set
            {
                if (_workingCopy.PerMonitorEvaluation != value)
                {
                    _workingCopy.PerMonitorEvaluation = value;
                    RaisePropertyChanged(nameof(PerMonitorEvaluation));
                    SchedulePersist();
                }
            }
        }

        public int BlurRadius
        {
            get => _workingCopy.BlurRadius;
            set
            {
                int clamped = Math.Max(0, Math.Min(40, value));
                if (_workingCopy.BlurRadius != clamped)
                {
                    _workingCopy.BlurRadius = clamped;
                    RaisePropertyChanged(nameof(BlurRadius));
                    SchedulePersist();
                }
            }
        }

        public bool RestoreOnExit
        {
            get => _workingCopy.RestoreOnExit;
            set
            {
                if (_workingCopy.RestoreOnExit != value)
                {
                    _workingCopy.RestoreOnExit = value;
                    RaisePropertyChanged(nameof(RestoreOnExit));
                    SchedulePersist();
                }
            }
        }

        public string IgnoredProcessesText
        {
            get => string.Join(", ", _workingCopy.IgnoredProcessNames ?? new List<string>());
            set
            {
                var parsed = new List<string>();
                if (!string.IsNullOrWhiteSpace(value))
                {
                    foreach (var part in value.Split(new[] { ',', '，', '\r', '\n', ';' }, StringSplitOptions.RemoveEmptyEntries))
                    {
                        var trimmed = part.Trim();
                        if (!string.IsNullOrEmpty(trimmed))
                        {
                            parsed.Add(trimmed);
                        }
                    }
                }

                _workingCopy.IgnoredProcessNames = parsed;
                _workingCopy.Normalize();
                RaisePropertyChanged(nameof(IgnoredProcessesText));
                SchedulePersist();
            }
        }

        public SettingsTaskbarPageViewModel(TaskbarTransparencyManager manager, AppSettings settings) : base(null)
        {
            _manager = manager;
            _settings = settings;

            Title = "任务栏透明";
            Glyph = "\xE737";

            _saveDebounceTimer = new DispatcherTimer
            {
                Interval = TimeSpan.FromMilliseconds(30)
            };
            _saveDebounceTimer.Tick += (_, __) =>
            {
                _saveDebounceTimer.Stop();
                PersistNow();
            };

            ForceRefreshCommand = new RelayCommand(() => _manager?.ForceRefresh());
            ResetDefaultsCommand = new RelayCommand(ExecuteResetDefaults);

            if (_manager != null)
            {
                _manager.StatusChanged += OnManagerStatusChanged;
            }

            LoadFromSettings();
        }

        private void LoadFromSettings()
        {
            _isSyncing = true;
            try
            {
                _workingCopy = (_settings.TaskbarTransparency ?? TaskbarTransparencySettings.CreateDefault()).Clone();

                DesktopRule = new TaskbarRuleViewModel(
                    TaskbarDynamicState.Desktop,
                    "在桌面时（基础外观）",
                    "未命中下方任何动态场景时生效的基础样式",
                    "\xE7F4",
                    canDisable: false,
                    _workingCopy.Desktop,
                    SchedulePersist);

                DynamicRules.Clear();
                DynamicRules.Add(new TaskbarRuleViewModel(
                    TaskbarDynamicState.MaximizedWindow,
                    "窗口最大化时",
                    "当前显示器存在最大化普通窗口时触发",
                    "\xE740",
                    canDisable: true,
                    _workingCopy.MaximizedWindow,
                    SchedulePersist));
                DynamicRules.Add(new TaskbarRuleViewModel(
                    TaskbarDynamicState.VisibleWindow,
                    "打开任何窗口时",
                    "当前显示器存在可见非最大化窗口时触发",
                    "\xE737",
                    canDisable: true,
                    _workingCopy.VisibleWindow,
                    SchedulePersist));
                DynamicRules.Add(new TaskbarRuleViewModel(
                    TaskbarDynamicState.StartOpened,
                    "打开开始菜单时",
                    "系统开始菜单打开且处于前台时触发",
                    "\xE700",
                    canDisable: true,
                    _workingCopy.StartOpened,
                    SchedulePersist));
                DynamicRules.Add(new TaskbarRuleViewModel(
                    TaskbarDynamicState.SearchOpened,
                    "打开搜索菜单时",
                    "系统搜索面板打开且处于前台时触发",
                    "\xE721",
                    canDisable: true,
                    _workingCopy.SearchOpened,
                    SchedulePersist));
                DynamicRules.Add(new TaskbarRuleViewModel(
                    TaskbarDynamicState.TaskViewOpened,
                    "打开任务视图时",
                    "按下 Win + Tab 打开多任务视图时触发",
                    "\xE7C4",
                    canDisable: true,
                    _workingCopy.TaskViewOpened,
                    SchedulePersist));
                DynamicRules.Add(new TaskbarRuleViewModel(
                    TaskbarDynamicState.BatterySaver,
                    "开启节电模式时",
                    "系统处于省电模式时最高优先级覆盖外观",
                    "\xEBB5",
                    canDisable: true,
                    _workingCopy.BatterySaver,
                    SchedulePersist));

                RaisePropertyChanged(nameof(DesktopRule));
                RaisePropertyChanged(nameof(IsEnabled));
                RaisePropertyChanged(nameof(PerMonitorEvaluation));
                RaisePropertyChanged(nameof(BlurRadius));
                RaisePropertyChanged(nameof(RestoreOnExit));
                RaisePropertyChanged(nameof(IgnoredProcessesText));
            }
            finally
            {
                _isSyncing = false;
            }
        }

        private void ExecuteResetDefaults()
        {
            _saveDebounceTimer.Stop();
            _manager?.RestoreDefaults();
            LoadFromSettings();
            OnManagerStatusChanged();
        }

        private void SchedulePersist()
        {
            if (_isSyncing || _disposed) return;
            _saveDebounceTimer.Stop();
            _saveDebounceTimer.Start();
        }

        private void PersistNow()
        {
            if (_disposed) return;
            _settings.TaskbarTransparency = _workingCopy.Clone();
        }

        private void OnManagerStatusChanged()
        {
            RaisePropertyChanged(nameof(EngineStatusText));
            RaisePropertyChanged(nameof(IsEngineRunning));
            RaisePropertyChanged(nameof(IsBlurRadiusEditable));
        }

        public void Dispose()
        {
            if (_disposed) return;
            _disposed = true;

            if (_saveDebounceTimer.IsEnabled)
            {
                _saveDebounceTimer.Stop();
                _settings.TaskbarTransparency = _workingCopy.Clone();
            }

            if (_manager != null)
            {
                _manager.StatusChanged -= OnManagerStatusChanged;
            }
        }
    }
}
