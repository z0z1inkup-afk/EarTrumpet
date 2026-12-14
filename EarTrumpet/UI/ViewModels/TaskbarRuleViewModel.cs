using EarTrumpet.DataModel.Taskbar;
using EarTrumpet.Extensions;
using EarTrumpet.UI.Helpers;
using System;
using System.Collections.Generic;
using System.Windows;
using System.Windows.Input;
using System.Windows.Media;

namespace EarTrumpet.UI.ViewModels
{
    public class TaskbarRuleViewModel : BindableBase
    {
        private readonly TaskbarRuleConfig _model;
        private readonly Action _onChanged;
        private bool _isExpanded;
        private bool _isSyncing;

        public TaskbarDynamicState State { get; }
        public string Title { get; }
        public string Description { get; }
        public string Glyph { get; }
        public bool CanDisable { get; }
        public bool IsWindows11 { get; } = Environment.OSVersion.IsAtLeast(OSVersions.Windows11);
        public bool IsWindows10 => !IsWindows11;

        public List<OsdOption<TaskbarAppearanceMode>> ModeOptions { get; }
        public ICommand ToggleExpandCommand { get; }
        public ICommand ApplyPresetColorCommand { get; }

        public bool IsExpanded
        {
            get => _isExpanded;
            set
            {
                if (_isExpanded != value)
                {
                    _isExpanded = value;
                    RaisePropertyChanged(nameof(IsExpanded));
                }
            }
        }

        public bool Enabled
        {
            get => CanDisable ? _model.Enabled : true;
            set
            {
                if (!CanDisable) return;
                if (_model.Enabled != value)
                {
                    _model.Enabled = value;
                    RaisePropertyChanged(nameof(Enabled));
                    RaisePropertyChanged(nameof(SummaryText));
                    NotifyChanged();
                }
            }
        }

        public TaskbarAppearanceMode SelectedMode
        {
            get => _model.Mode;
            set
            {
                if (_model.Mode != value)
                {
                    _model.Mode = value;
                    RaisePropertyChanged(nameof(SelectedMode));
                    RaisePropertyChanged(nameof(IsColorEditable));
                    RaisePropertyChanged(nameof(SummaryText));
                    NotifyChanged();
                }
            }
        }

        public bool IsColorEditable => _model.Mode != TaskbarAppearanceMode.Normal;

        public string AccentColorHex
        {
            get => _model.AccentColorHex;
            set
            {
                string trimmed = (value ?? string.Empty).Trim();
                if (!TaskbarTransparencySettings.ParseArgbHex(trimmed, out byte a, out byte r, out byte g, out byte b))
                {
                    RaisePropertyChanged(nameof(AccentColorHex));
                    return;
                }

                string formatted = TaskbarTransparencySettings.FormatArgbHex(a, r, g, b);
                if (!string.Equals(_model.AccentColorHex, formatted, StringComparison.OrdinalIgnoreCase))
                {
                    _model.AccentColorHex = formatted;
                    RaisePropertyChanged(nameof(AccentColorHex));
                    RaisePropertyChanged(nameof(OpacityPercent));
                    RaisePropertyChanged(nameof(PreviewColorBrush));
                    RaisePropertyChanged(nameof(SummaryText));
                    NotifyChanged();
                }
            }
        }

        public int OpacityPercent
        {
            get
            {
                if (TaskbarTransparencySettings.ParseArgbHex(_model.AccentColorHex, out byte a, out _, out _, out _))
                {
                    return (int)Math.Round(a * 100.0 / 255.0);
                }
                return 0;
            }
            set
            {
                int clamped = Math.Max(0, Math.Min(100, value));
                byte newAlpha = (byte)Math.Round(clamped * 255.0 / 100.0);
                if (!TaskbarTransparencySettings.ParseArgbHex(_model.AccentColorHex, out _, out byte r, out byte g, out byte b))
                {
                    r = 32;
                    g = 32;
                    b = 32;
                }

                string formatted = TaskbarTransparencySettings.FormatArgbHex(newAlpha, r, g, b);
                if (!string.Equals(_model.AccentColorHex, formatted, StringComparison.OrdinalIgnoreCase))
                {
                    _model.AccentColorHex = formatted;
                    RaisePropertyChanged(nameof(OpacityPercent));
                    RaisePropertyChanged(nameof(AccentColorHex));
                    RaisePropertyChanged(nameof(PreviewColorBrush));
                    RaisePropertyChanged(nameof(SummaryText));
                    NotifyChanged();
                }
            }
        }

        public Brush PreviewColorBrush
        {
            get
            {
                if (TaskbarTransparencySettings.ParseArgbHex(_model.AccentColorHex, out byte a, out byte r, out byte g, out byte b))
                {
                    var brush = new SolidColorBrush(Color.FromArgb(a, r, g, b));
                    brush.Freeze();
                    return brush;
                }
                return Brushes.Transparent;
            }
        }

        public bool ShowTaskbarBorder
        {
            get => _model.ShowTaskbarBorder;
            set
            {
                if (_model.ShowTaskbarBorder != value)
                {
                    _model.ShowTaskbarBorder = value;
                    RaisePropertyChanged(nameof(ShowTaskbarBorder));
                    NotifyChanged();
                }
            }
        }

        public bool ShowAeroPeekButton
        {
            get => _model.ShowAeroPeekButton;
            set
            {
                if (_model.ShowAeroPeekButton != value)
                {
                    _model.ShowAeroPeekButton = value;
                    RaisePropertyChanged(nameof(ShowAeroPeekButton));
                    NotifyChanged();
                }
            }
        }

        public string SummaryText
        {
            get
            {
                if (CanDisable && !_model.Enabled)
                {
                    return "已关闭";
                }

                string modeName;
                switch (_model.Mode)
                {
                    case TaskbarAppearanceMode.Normal:
                        return "正常（系统原生）";
                    case TaskbarAppearanceMode.Opaque:
                        modeName = "不透明";
                        break;
                    case TaskbarAppearanceMode.Clear:
                        modeName = "全透明";
                        break;
                    case TaskbarAppearanceMode.Blur:
                        modeName = "模糊";
                        break;
                    case TaskbarAppearanceMode.Acrylic:
                        modeName = "亚克力";
                        break;
                    default:
                        modeName = "全透明";
                        break;
                }

                return $"{modeName} · 不透明度 {OpacityPercent}%";
            }
        }

        public TaskbarRuleViewModel(
            TaskbarDynamicState state,
            string title,
            string description,
            string glyph,
            bool canDisable,
            TaskbarRuleConfig model,
            Action onChanged)
        {
            State = state;
            Title = title;
            Description = description;
            Glyph = glyph;
            CanDisable = canDisable;
            _model = model;
            _onChanged = onChanged;

            ModeOptions = new List<OsdOption<TaskbarAppearanceMode>>
            {
                new OsdOption<TaskbarAppearanceMode> { Value = TaskbarAppearanceMode.Clear, Label = "全透明 (Clear)" },
                new OsdOption<TaskbarAppearanceMode> { Value = TaskbarAppearanceMode.Acrylic, Label = "亚克力 (Acrylic)" },
                new OsdOption<TaskbarAppearanceMode> { Value = TaskbarAppearanceMode.Blur, Label = "模糊 (Blur)" },
                new OsdOption<TaskbarAppearanceMode> { Value = TaskbarAppearanceMode.Opaque, Label = "不透明 (Opaque)" },
                new OsdOption<TaskbarAppearanceMode> { Value = TaskbarAppearanceMode.Normal, Label = "正常（系统原生）" },
            };

            ToggleExpandCommand = new RelayCommand(() => IsExpanded = !IsExpanded);
            ApplyPresetColorCommand = new RelayCommand<string>(ApplyPresetColor);
        }

        public void RefreshFromModel()
        {
            _isSyncing = true;
            try
            {
                RaisePropertyChanged(nameof(Enabled));
                RaisePropertyChanged(nameof(SelectedMode));
                RaisePropertyChanged(nameof(IsColorEditable));
                RaisePropertyChanged(nameof(AccentColorHex));
                RaisePropertyChanged(nameof(OpacityPercent));
                RaisePropertyChanged(nameof(PreviewColorBrush));
                RaisePropertyChanged(nameof(ShowTaskbarBorder));
                RaisePropertyChanged(nameof(ShowAeroPeekButton));
                RaisePropertyChanged(nameof(SummaryText));
            }
            finally
            {
                _isSyncing = false;
            }
        }

        private void ApplyPresetColor(string preset)
        {
            if (string.IsNullOrEmpty(preset)) return;

            switch (preset)
            {
                case "transparent":
                    AccentColorHex = "#00000000";
                    break;
                case "dark":
                    AccentColorHex = "#801C1C1C";
                    break;
                case "light":
                    AccentColorHex = "#66F2F2F2";
                    break;
                case "accent":
                    var accent = SystemParameters.WindowGlassColor;
                    byte alpha = 0xAA;
                    if (TaskbarTransparencySettings.ParseArgbHex(_model.AccentColorHex, out byte curA, out _, out _, out _) && curA > 0)
                    {
                        alpha = curA;
                    }
                    AccentColorHex = TaskbarTransparencySettings.FormatArgbHex(alpha, accent.R, accent.G, accent.B);
                    break;
            }
        }

        private void NotifyChanged()
        {
            if (!_isSyncing)
            {
                _onChanged?.Invoke();
            }
        }
    }
}
