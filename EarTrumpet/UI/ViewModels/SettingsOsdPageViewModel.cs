using EarTrumpet.UI.Helpers;
using System;
using System.Collections.Generic;
using System.Windows.Input;

namespace EarTrumpet.UI.ViewModels
{
    public class OsdOption<T>
    {
        public T Value { get; set; }
        public string Label { get; set; }
    }

    public class SettingsOsdPageViewModel : SettingsPageViewModel
    {
        private readonly AppSettings _settings;

        public List<OsdOption<OsdPosition>> OsdPositionOptions { get; }
        public List<OsdOption<OsdScreenMode>> OsdScreenModeOptions { get; }

        public OsdPosition SelectedOsdPosition
        {
            get => _settings.DeviceSwitchOsdPosition;
            set
            {
                if (_settings.DeviceSwitchOsdPosition != value)
                {
                    _settings.DeviceSwitchOsdPosition = value;
                    RaisePropertyChanged(nameof(SelectedOsdPosition));
                }
            }
        }

        public OsdScreenMode SelectedOsdScreenMode
        {
            get => _settings.DeviceSwitchOsdScreenMode;
            set
            {
                if (_settings.DeviceSwitchOsdScreenMode != value)
                {
                    _settings.DeviceSwitchOsdScreenMode = value;
                    RaisePropertyChanged(nameof(SelectedOsdScreenMode));
                }
            }
        }

        public ICommand PreviewAudioOsdCommand { get; }
        public ICommand PreviewBrightnessOsdCommand { get; }

        public SettingsOsdPageViewModel(
            AppSettings settings,
            Action previewAudioOsd = null,
            Action previewBrightnessOsd = null) : base(null)
        {
            _settings = settings;
            Title = "悬浮提示 (OSD)";
            Glyph = "\xE7F4";

            OsdPositionOptions = new List<OsdOption<OsdPosition>>
            {
                new OsdOption<OsdPosition> { Value = OsdPosition.TopLeft, Label = "左上角" },
                new OsdOption<OsdPosition> { Value = OsdPosition.TopCenter, Label = "顶部居中" },
                new OsdOption<OsdPosition> { Value = OsdPosition.TopRight, Label = "右上角" },
                new OsdOption<OsdPosition> { Value = OsdPosition.BottomLeft, Label = "左下角" },
                new OsdOption<OsdPosition> { Value = OsdPosition.BottomCenter, Label = "底部居中" },
                new OsdOption<OsdPosition> { Value = OsdPosition.BottomRight, Label = "右下角" },
            };

            OsdScreenModeOptions = new List<OsdOption<OsdScreenMode>>
            {
                new OsdOption<OsdScreenMode> { Value = OsdScreenMode.PrimaryScreen, Label = "主屏幕" },
                new OsdOption<OsdScreenMode> { Value = OsdScreenMode.CursorScreen, Label = "鼠标所在屏幕" },
            };

            PreviewAudioOsdCommand = new RelayCommand(() => previewAudioOsd?.Invoke());
            PreviewBrightnessOsdCommand = new RelayCommand(() => previewBrightnessOsd?.Invoke());
        }
    }
}
