using EarTrumpet.DataModel.Storage;
using EarTrumpet.DataModel.Taskbar;
using EarTrumpet.Interop.Helpers;
using EarTrumpet.UI.Helpers;
using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.Linq;
using static EarTrumpet.Interop.User32;

namespace EarTrumpet
{
    public class AppSettings
    {
        public event EventHandler<bool> UseLegacyIconChanged;
        public event Action FlyoutHotkeyTyped;
        public event Action MixerHotkeyTyped;
        public event Action SettingsHotkeyTyped;
        public event Action AbsoluteVolumeUpHotkeyTyped;
        public event Action AbsoluteVolumeDownHotkeyTyped;
        public event Action SwitchPlaybackDeviceHotkeyTyped;
        public event Action SwitchRecordingDeviceHotkeyTyped;
        public event Action AppDisplayPreferencesChanged;
        public event Action<bool> ShowMediaFlyoutChanged;
        public event Action BrightnessUpHotkeyTyped;
        public event Action BrightnessDownHotkeyTyped;
        public event Action<bool> ShowBrightnessInFlyoutChanged;
        public event Action<bool> BrightnessSyncEnabledChanged;
        public event Action TaskbarTransparencySettingsChanged;

        private ISettingsBag _settings = StorageFactory.GetSettings();

        public void RegisterHotkeys()
        {
            HotkeyManager.Current.Register(FlyoutHotkey);
            HotkeyManager.Current.Register(MixerHotkey);
            HotkeyManager.Current.Register(SettingsHotkey);
            HotkeyManager.Current.Register(AbsoluteVolumeUpHotkey);
            HotkeyManager.Current.Register(AbsoluteVolumeDownHotkey);
            HotkeyManager.Current.Register(SwitchPlaybackDeviceHotkey);
            HotkeyManager.Current.Register(SwitchRecordingDeviceHotkey);
            HotkeyManager.Current.Register(BrightnessUpHotkey);
            HotkeyManager.Current.Register(BrightnessDownHotkey);

            HotkeyManager.Current.KeyPressed += (hotkey) =>
            {
                if (hotkey.Equals(FlyoutHotkey))
                {
                    Trace.WriteLine("AppSettings FlyoutHotkeyTyped");
                    FlyoutHotkeyTyped?.Invoke();
                }
                else if (hotkey.Equals(SettingsHotkey))
                {
                    Trace.WriteLine("AppSettings SettingsHotkeyTyped");
                    SettingsHotkeyTyped?.Invoke();
                }
                else if (hotkey.Equals(MixerHotkey))
                {
                    Trace.WriteLine("AppSettings MixerHotkeyTyped");
                    MixerHotkeyTyped?.Invoke();
                }
                else if (hotkey.Equals(AbsoluteVolumeUpHotkey))
                {
                    Trace.WriteLine("AppSettings AbsoluteVolumeUpHotkeyTyped");
                    AbsoluteVolumeUpHotkeyTyped?.Invoke();
                }
                else if (hotkey.Equals(AbsoluteVolumeDownHotkey))
                {
                    Trace.WriteLine("AppSettings AbsoluteVolumeDownHotkeyTyped");
                    AbsoluteVolumeDownHotkeyTyped?.Invoke();
                }
                else if (hotkey.Equals(SwitchPlaybackDeviceHotkey))
                {
                    Trace.WriteLine("AppSettings SwitchPlaybackDeviceHotkeyTyped");
                    SwitchPlaybackDeviceHotkeyTyped?.Invoke();
                }
                else if (hotkey.Equals(SwitchRecordingDeviceHotkey))
                {
                    Trace.WriteLine("AppSettings SwitchRecordingDeviceHotkeyTyped");
                    SwitchRecordingDeviceHotkeyTyped?.Invoke();
                }
                else if (hotkey.Equals(BrightnessUpHotkey))
                {
                    Trace.WriteLine("AppSettings BrightnessUpHotkeyTyped");
                    BrightnessUpHotkeyTyped?.Invoke();
                }
                else if (hotkey.Equals(BrightnessDownHotkey))
                {
                    Trace.WriteLine("AppSettings BrightnessDownHotkeyTyped");
                    BrightnessDownHotkeyTyped?.Invoke();
                }
            };
        }

        public HotkeyData FlyoutHotkey
        {
            get => _settings.Get("Hotkey", new HotkeyData { });
            set
            {
                HotkeyManager.Current.Unregister(FlyoutHotkey);
                _settings.Set("Hotkey", value);
                HotkeyManager.Current.Register(FlyoutHotkey);
            }
        }

        public HotkeyData MixerHotkey
        {
            get => _settings.Get("MixerHotkey", new HotkeyData { });
            set
            {
                HotkeyManager.Current.Unregister(MixerHotkey);
                _settings.Set("MixerHotkey", value);
                HotkeyManager.Current.Register(MixerHotkey);
            }
        }

        public HotkeyData SettingsHotkey
        {
            get => _settings.Get("SettingsHotkey", new HotkeyData { });
            set
            {
                HotkeyManager.Current.Unregister(SettingsHotkey);
                _settings.Set("SettingsHotkey", value);
                HotkeyManager.Current.Register(SettingsHotkey);
            }
        }

        public HotkeyData AbsoluteVolumeUpHotkey
        {
            get => _settings.Get("AbsoluteVolumeUpHotkey", new HotkeyData { });
            set
            {
                HotkeyManager.Current.Unregister(AbsoluteVolumeUpHotkey);
                _settings.Set("AbsoluteVolumeUpHotkey", value);
                HotkeyManager.Current.Register(AbsoluteVolumeUpHotkey);
            }
        }

        public HotkeyData AbsoluteVolumeDownHotkey
        {
            get => _settings.Get("AbsoluteVolumeDownHotkey", new HotkeyData { });
            set
            {
                HotkeyManager.Current.Unregister(AbsoluteVolumeDownHotkey);
                _settings.Set("AbsoluteVolumeDownHotkey", value);
                HotkeyManager.Current.Register(AbsoluteVolumeDownHotkey);
            }
        }

        public HotkeyData SwitchPlaybackDeviceHotkey
        {
            get => _settings.Get("SwitchPlaybackDeviceHotkey", new HotkeyData { });
            set
            {
                HotkeyManager.Current.Unregister(SwitchPlaybackDeviceHotkey);
                _settings.Set("SwitchPlaybackDeviceHotkey", value);
                HotkeyManager.Current.Register(SwitchPlaybackDeviceHotkey);
            }
        }

        public HotkeyData SwitchRecordingDeviceHotkey
        {
            get => _settings.Get("SwitchRecordingDeviceHotkey", new HotkeyData { });
            set
            {
                HotkeyManager.Current.Unregister(SwitchRecordingDeviceHotkey);
                _settings.Set("SwitchRecordingDeviceHotkey", value);
                HotkeyManager.Current.Register(SwitchRecordingDeviceHotkey);
            }
        }

        public OsdPosition DeviceSwitchOsdPosition
        {
            get => _settings.Get("DeviceSwitchOsdPosition", OsdPosition.BottomCenter);
            set => _settings.Set("DeviceSwitchOsdPosition", value);
        }

        public OsdScreenMode DeviceSwitchOsdScreenMode
        {
            get => _settings.Get("DeviceSwitchOsdScreenMode", OsdScreenMode.PrimaryScreen);
            set => _settings.Set("DeviceSwitchOsdScreenMode", value);
        }

        public int DeviceSwitchOsdDurationMs
        {
            get => _settings.Get("DeviceSwitchOsdDurationMs", 2500);
            set => _settings.Set("DeviceSwitchOsdDurationMs", value);
        }

        public List<string> ExcludedSwitchDeviceIds
        {
            get => _settings.Get("ExcludedSwitchDeviceIds", new List<string>());
            set => _settings.Set("ExcludedSwitchDeviceIds", value ?? new List<string>());
        }

        public List<string> AppOrderList
        {
            get => _settings.Get("AppOrderList", new List<string>());
            set
            {
                _settings.Set("AppOrderList", value ?? new List<string>());
                AppDisplayPreferencesChanged?.Invoke();
            }
        }

        public List<string> HiddenAppIds
        {
            get => _settings.Get("HiddenAppIds", new List<string>());
            set
            {
                _settings.Set("HiddenAppIds", value ?? new List<string>());
                AppDisplayPreferencesChanged?.Invoke();
            }
        }

        public bool ShowMediaFlyout
        {
            get => _settings.Get("ShowMediaFlyout", true);
            set
            {
                _settings.Set("ShowMediaFlyout", value);
                ShowMediaFlyoutChanged?.Invoke(value);
            }
        }

        public bool ShowBrightnessInFlyout
        {
            get => _settings.Get("ShowBrightnessInFlyout", true);
            set
            {
                _settings.Set("ShowBrightnessInFlyout", value);
                ShowBrightnessInFlyoutChanged?.Invoke(value);
            }
        }

        public bool BrightnessSyncEnabled
        {
            get => _settings.Get("BrightnessSyncEnabled", true);
            set
            {
                _settings.Set("BrightnessSyncEnabled", value);
                BrightnessSyncEnabledChanged?.Invoke(value);
            }
        }

        public bool BrightnessSectionExpanded
        {
            get => _settings.Get("BrightnessSectionExpanded", false);
            set => _settings.Set("BrightnessSectionExpanded", value);
        }

        public int BrightnessStep
        {
            get => Math.Max(1, Math.Min(20, _settings.Get("BrightnessStep", 5)));
            set => _settings.Set("BrightnessStep", Math.Max(1, Math.Min(20, value)));
        }

        public HotkeyData BrightnessUpHotkey
        {
            get => _settings.Get("BrightnessUpHotkey", new HotkeyData { });
            set
            {
                HotkeyManager.Current.Unregister(BrightnessUpHotkey);
                _settings.Set("BrightnessUpHotkey", value);
                HotkeyManager.Current.Register(BrightnessUpHotkey);
            }
        }

        public HotkeyData BrightnessDownHotkey
        {
            get => _settings.Get("BrightnessDownHotkey", new HotkeyData { });
            set
            {
                HotkeyManager.Current.Unregister(BrightnessDownHotkey);
                _settings.Set("BrightnessDownHotkey", value);
                HotkeyManager.Current.Register(BrightnessDownHotkey);
            }
        }

        public TaskbarTransparencySettings TaskbarTransparency
        {
            get
            {
                var value = _settings.Get("TaskbarTransparency", TaskbarTransparencySettings.CreateDefault());
                return (value ?? TaskbarTransparencySettings.CreateDefault()).Normalize();
            }
            set
            {
                var normalized = (value ?? TaskbarTransparencySettings.CreateDefault()).Normalize();
                _settings.Set("TaskbarTransparency", normalized);
                TaskbarTransparencySettingsChanged?.Invoke();
            }
        }

        public bool UseLegacyIcon
        {
            get
            {
                // Note: Legacy compat, we used to write string bools.
                var ret = _settings.Get("UseLegacyIcon", "False");
                bool.TryParse(ret, out bool isUseLegacyIcon);
                return isUseLegacyIcon;
            }
            set
            {
                _settings.Set("UseLegacyIcon", value.ToString());
                UseLegacyIconChanged?.Invoke(null, UseLegacyIcon);
            }
        }

        public bool IsExpanded
        {
            get => _settings.Get("IsExpanded", false);
            set => _settings.Set("IsExpanded", value);
        }

        public bool UseScrollWheelInTray
        {
            get => _settings.Get("UseScrollWheelInTray", true);
            set => _settings.Set("UseScrollWheelInTray", value);
        }

        public bool UseGlobalMouseWheelHook
        {
            get => _settings.Get("UseGlobalMouseWheelHook", false);
            set => _settings.Set("UseGlobalMouseWheelHook", value);
        }

        public bool HasShownFirstRun
        {
            get => _settings.HasKey("hasShownFirstRun");
            set => _settings.Set("hasShownFirstRun", value);
        }

        public bool IsTelemetryEnabled
        {
            get
            {
                return _settings.Get("IsTelemetryEnabled", IsTelemetryEnabledByDefault());
            }
            set => _settings.Set("IsTelemetryEnabled", value);
        }

        public bool UseLogarithmicVolume
        {
            get => _settings.Get("UseLogarithmicVolume", false);
            set => _settings.Set("UseLogarithmicVolume", value);
        }

        public WINDOWPLACEMENT? FullMixerWindowPlacement
        {
            get => _settings.Get("FullMixerWindowPlacement", default(WINDOWPLACEMENT?));
            set => _settings.Set("FullMixerWindowPlacement", value);
        }

        public WINDOWPLACEMENT? SettingsWindowPlacement
        {
            get => _settings.Get("SettingsWindowPlacement", default(WINDOWPLACEMENT?));
            set => _settings.Set("SettingsWindowPlacement", value);
        }

        private bool IsTelemetryEnabledByDefault()
        {
            // Discussion on what to include:
            // https://gist.github.com/henrik/1688572
            var europeanUnionRegions = new string[]
            {
                // EU 28
                "AT", // Austria
                "BE", // Belgium
                "BG", // Bulgaria
                "HR", // Croatia
                "CY", // Cyprus
                "CZ", // Czech Republic
                "DK", // Denmark
                "EE", // Estonia
                "FI", // Finland
                "FR", // France
                "DE", // Germany
                "GR", // Greece
                "HU", // Hungary
                "IE", // Ireland, Republic of (EIRE)
                "IT", // Italy
                "LV", // Latvia
                "LT", // Lithuania
                "LU", // Luxembourg
                "MT", // Malta
                "NL", // Netherlands
                "PL", // Poland
                "PT", // Portugal
                "RO", // Romania
                "SK", // Slovakia
                "SI", // Slovenia
                "ES", // Spain
                "SE", // Sweden
                "GB", // United Kingdom (Great Britain)

                // Outermost Regions (OMR)
                "GF", // French Guiana
                "GP", // Guadeloupe
                "MQ", // Martinique
                "ME", // Montenegro
                "YT", // Mayotte
                "RE", // Réunion
                "MF", // Saint Martin

                // Special Cases: Part of EU
                "GI", // Gibraltar
                "AX", // Åland Islands

                // Overseas Countries and Territories (OCT)
                "PM", // Saint Pierre and Miquelon
                "GL", // Greenland
                "BL", // Saint Bartelemey
                "SX", // Sint Maarten
                "AW", // Aruba
                "CW", // Curacao
                "WF", // Wallis and Futuna
                "PF", // French Polynesia
                "NC", // New Caledonia
                "TF", // French Southern Territories
                "AI", // Anguilla
                "BM", // Bermuda
                "IO", // British Indian Ocean Territory
                "VG", // Virgin Islands, British
                "KY", // Cayman Islands
                "FK", // Falkland Islands (Malvinas)
                "MS", // Montserrat
                "PN", // Pitcairn
                "SH", // Saint Helena
                "GS", // South Georgia and the South Sandwich Islands
                "TC", // Turks and Caicos Islands

                // Microstates
                "AD", // Andorra
                "LI", // Liechtenstein
                "MC", // Monaco
                "SM", // San Marino
                "VA", // Vatican City

                // Other
                "JE", // Jersey
                "GG", // Guernsey
            };
            var region = new Windows.Globalization.GeographicRegion();
            return !europeanUnionRegions.Contains(region.CodeTwoLetter);
        }
    }
}