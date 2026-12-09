using EarTrumpet.Interop.Helpers;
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

    internal class EarTrumpetShortcutsPageViewModel : SettingsPageViewModel
    {
        private static readonly string s_hotkeyNoneText = new HotkeyData().ToString();
        private readonly AppSettings _settings;

        public HotkeyViewModel OpenFlyoutHotkey { get; }
        public string DefaultHotKey => s_hotkeyNoneText;

        public HotkeyViewModel OpenMixerHotkey { get; }
        public string DefaultMixerHotKey => s_hotkeyNoneText;

        public HotkeyViewModel OpenSettingsHotkey { get; }
        public string DefaultSettingsHotKey => s_hotkeyNoneText;

        public HotkeyViewModel AbsoluteVolumeUpHotkey { get; }
        public string DefaultAbsoluteVolumeUpHotkey => s_hotkeyNoneText;

        public HotkeyViewModel AbsoluteVolumeDownHotkey { get; }
        public string DefaultAbsoluteVolumeDownHotkey => s_hotkeyNoneText;

        public HotkeyViewModel SwitchPlaybackDeviceHotkey { get; }
        public string DefaultSwitchPlaybackDeviceHotkey => s_hotkeyNoneText;

        public HotkeyViewModel SwitchRecordingDeviceHotkey { get; }
        public string DefaultSwitchRecordingDeviceHotkey => s_hotkeyNoneText;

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

        public ICommand PreviewOsdCommand { get; }

        public EarTrumpetShortcutsPageViewModel(AppSettings settings, Action previewOsd = null) : base(null)
        {
            _settings = settings;
            Title = Properties.Resources.ShortcutsPageText;
            Glyph = "\xE765";

            OpenFlyoutHotkey = new HotkeyViewModel(settings.FlyoutHotkey, (newHotkey) => settings.FlyoutHotkey = newHotkey);
            OpenMixerHotkey = new HotkeyViewModel(settings.MixerHotkey, (newHotkey) => settings.MixerHotkey = newHotkey);
            OpenSettingsHotkey = new HotkeyViewModel(settings.SettingsHotkey, (newHotkey) => settings.SettingsHotkey = newHotkey);
            AbsoluteVolumeUpHotkey = new HotkeyViewModel(settings.AbsoluteVolumeUpHotkey, (newHotkey) => settings.AbsoluteVolumeUpHotkey = newHotkey);
            AbsoluteVolumeDownHotkey = new HotkeyViewModel(settings.AbsoluteVolumeDownHotkey, (newHotkey) => settings.AbsoluteVolumeDownHotkey = newHotkey);
            SwitchPlaybackDeviceHotkey = new HotkeyViewModel(settings.SwitchPlaybackDeviceHotkey, (newHotkey) => settings.SwitchPlaybackDeviceHotkey = newHotkey);
            SwitchRecordingDeviceHotkey = new HotkeyViewModel(settings.SwitchRecordingDeviceHotkey, (newHotkey) => settings.SwitchRecordingDeviceHotkey = newHotkey);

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

            PreviewOsdCommand = new RelayCommand(() => previewOsd?.Invoke());
        }
    }
}