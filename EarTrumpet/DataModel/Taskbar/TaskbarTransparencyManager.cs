using System;
using System.Collections.Generic;
using System.Windows.Threading;

namespace EarTrumpet.DataModel.Taskbar
{
    public sealed class TaskbarTransparencyManager : IDisposable
    {
        private sealed class AppliedSnapshot
        {
            public TaskbarAppearanceMode Mode;
            public string AccentColorHex;
            public bool ShowTaskbarBorder;
            public bool ShowAeroPeekButton;
            public int BlurRadius;

            public bool Matches(TaskbarRuleConfig rule, int blurRadius)
            {
                return Mode == rule.Mode &&
                       string.Equals(AccentColorHex, rule.AccentColorHex, StringComparison.OrdinalIgnoreCase) &&
                       ShowTaskbarBorder == rule.ShowTaskbarBorder &&
                       ShowAeroPeekButton == rule.ShowAeroPeekButton &&
                       BlurRadius == blurRadius;
            }
        }

        private readonly AppSettings _settings;
        private readonly Dictionary<IntPtr, AppliedSnapshot> _lastApplied = new Dictionary<IntPtr, AppliedSnapshot>();
        private readonly DispatcherTimer _swcaGuardTimer;

        private TaskbarTransparencySettings _currentConfig;
        private List<TaskbarWindowInfo> _taskbars = new List<TaskbarWindowInfo>();
        private ITaskbarRenderer _renderer;
        private TaskbarStateMonitor _monitor;
        private bool _started;
        private bool _disposed;

        public event Action StatusChanged;

        public bool IsEnabled => _currentConfig?.IsEnabled ?? false;
        public TaskbarEngineKind EngineKind => _renderer?.EngineKind ?? TaskbarEngineKind.None;
        public string EngineStatusText { get; private set; } = "未启动";

        public TaskbarTransparencyManager(AppSettings settings)
        {
            _settings = settings;
            _currentConfig = _settings.TaskbarTransparency;

            _swcaGuardTimer = new DispatcherTimer(DispatcherPriority.Background)
            {
                Interval = TimeSpan.FromMilliseconds(350)
            };
            _swcaGuardTimer.Tick += (_, __) => ReapplySwcaIfNeeded();
        }

        public void Start()
        {
            if (_disposed || _started) return;
            _started = true;

            _settings.TaskbarTransparencySettingsChanged += OnSettingsChanged;

            if (_currentConfig.IsEnabled)
            {
                EnableEngine();
            }
            else
            {
                EngineStatusText = "已关闭";
                StatusChanged?.Invoke();
            }
        }

        public void ForceRefresh()
        {
            if (_disposed) return;

            _currentConfig = _settings.TaskbarTransparency;
            if (!_currentConfig.IsEnabled)
            {
                DisableEngine(restoreTaskbars: true);
                return;
            }

            if (_renderer == null || _monitor == null)
            {
                EnableEngine();
                return;
            }

            _taskbars = TaskbarWindowEnumerator.EnumerateTaskbars();
            _lastApplied.Clear();
            EvaluateAndApply(forceApply: true);
        }

        public void RestoreDefaults()
        {
            if (_disposed) return;
            _settings.TaskbarTransparency = TaskbarTransparencySettings.CreateDefault();
        }

        private void OnSettingsChanged()
        {
            if (_disposed) return;

            _currentConfig = _settings.TaskbarTransparency;
            if (_currentConfig.IsEnabled)
            {
                if (_renderer == null)
                {
                    EnableEngine();
                }
                else
                {
                    _lastApplied.Clear();
                    EvaluateAndApply(forceApply: true);
                }
            }
            else
            {
                DisableEngine(restoreTaskbars: true);
            }
        }

        private void EnableEngine()
        {
            DisableEngine(restoreTaskbars: false);

            _taskbars = TaskbarWindowEnumerator.EnumerateTaskbars();
            IntPtr primaryHwnd = _taskbars.Count > 0 ? _taskbars[0].Hwnd : IntPtr.Zero;

            bool isModernXaml = TaskbarWindowEnumerator.HasModernXamlTaskbar(primaryHwnd);
            if (isModernXaml)
            {
                if (XamlTapTaskbarRenderer.IsHostAvailable())
                {
                    var xamlRenderer = new XamlTapTaskbarRenderer();
                    if (xamlRenderer.Initialize())
                    {
                        _renderer = xamlRenderer;
                    }
                    else
                    {
                        xamlRenderer.Dispose();
                    }
                }

                if (_renderer == null)
                {
                    _renderer = new SwcaTaskbarRenderer(isFallback: true);
                    _renderer.Initialize();
                }
            }
            else
            {
                _renderer = new SwcaTaskbarRenderer(isFallback: false);
                _renderer.Initialize();
            }

            _monitor = new TaskbarStateMonitor();
            _monitor.StateInvalidated += () => EvaluateAndApply(forceApply: false);
            _monitor.TaskbarRecreated += OnTaskbarRecreated;
            _monitor.DisplayChanged += OnDisplayChanged;
            _monitor.Start();

            if (_renderer.EngineKind == TaskbarEngineKind.Swca ||
                _renderer.EngineKind == TaskbarEngineKind.SwcaFallback)
            {
                _swcaGuardTimer.Start();
            }

            EngineStatusText = _renderer.StatusText;
            _lastApplied.Clear();
            EvaluateAndApply(forceApply: true);
            StatusChanged?.Invoke();
        }

        private void DisableEngine(bool restoreTaskbars)
        {
            _swcaGuardTimer.Stop();

            if (_monitor != null)
            {
                _monitor.Dispose();
                _monitor = null;
            }

            if (_renderer != null)
            {
                if (restoreTaskbars)
                {
                    _taskbars = TaskbarWindowEnumerator.EnumerateTaskbars();
                    _renderer.RestoreAll(_taskbars);
                }

                _renderer.Dispose();
                _renderer = null;
            }

            _lastApplied.Clear();
            EngineStatusText = "已关闭";
            StatusChanged?.Invoke();
        }

        private void OnTaskbarRecreated()
        {
            if (_disposed || !_currentConfig.IsEnabled) return;
            EnableEngine();
        }

        private void OnDisplayChanged()
        {
            if (_disposed || !_currentConfig.IsEnabled) return;
            _taskbars = TaskbarWindowEnumerator.EnumerateTaskbars();
            _lastApplied.Clear();
            EvaluateAndApply(forceApply: true);
        }

        private void EvaluateAndApply(bool forceApply)
        {
            if (_disposed || _renderer == null || _monitor == null || !_currentConfig.IsEnabled)
            {
                return;
            }

            if (_taskbars.Count == 0)
            {
                _taskbars = TaskbarWindowEnumerator.EnumerateTaskbars();
                if (_taskbars.Count == 0) return;
            }

            var evals = _monitor.Evaluate(_currentConfig, _taskbars);
            foreach (var tb in _taskbars)
            {
                if (!evals.TryGetValue(tb.Hwnd, out var eval) || eval.Rule == null)
                {
                    continue;
                }

                if (!forceApply &&
                    _lastApplied.TryGetValue(tb.Hwnd, out var prev) &&
                    prev.Matches(eval.Rule, _currentConfig.BlurRadius))
                {
                    continue;
                }

                _renderer.Apply(tb.Hwnd, eval.Rule, _currentConfig.BlurRadius, tb.IsPrimary);
                _lastApplied[tb.Hwnd] = new AppliedSnapshot
                {
                    Mode = eval.Rule.Mode,
                    AccentColorHex = eval.Rule.AccentColorHex,
                    ShowTaskbarBorder = eval.Rule.ShowTaskbarBorder,
                    ShowAeroPeekButton = eval.Rule.ShowAeroPeekButton,
                    BlurRadius = _currentConfig.BlurRadius
                };
            }
        }

        private void ReapplySwcaIfNeeded()
        {
            if (_disposed || _renderer == null || _monitor == null || !_currentConfig.IsEnabled)
            {
                return;
            }

            if (_renderer.EngineKind != TaskbarEngineKind.Swca &&
                _renderer.EngineKind != TaskbarEngineKind.SwcaFallback)
            {
                return;
            }

            foreach (var tb in _taskbars)
            {
                if (_lastApplied.TryGetValue(tb.Hwnd, out var snap) && snap.Mode != TaskbarAppearanceMode.Normal)
                {
                    var rule = new TaskbarRuleConfig
                    {
                        Enabled = true,
                        Mode = snap.Mode,
                        AccentColorHex = snap.AccentColorHex,
                        ShowTaskbarBorder = snap.ShowTaskbarBorder,
                        ShowAeroPeekButton = snap.ShowAeroPeekButton
                    };
                    _renderer.Apply(tb.Hwnd, rule, snap.BlurRadius, tb.IsPrimary);
                }
            }
        }

        public void Dispose()
        {
            if (_disposed) return;
            _disposed = true;

            if (_started)
            {
                _settings.TaskbarTransparencySettingsChanged -= OnSettingsChanged;
            }

            bool shouldRestore = _currentConfig?.RestoreOnExit ?? true;
            DisableEngine(restoreTaskbars: shouldRestore);
        }
    }
}
