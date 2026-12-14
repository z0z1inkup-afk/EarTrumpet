using EarTrumpet.Interop.Helpers;
using EarTrumpet.UI.Helpers;
using System;
using System.Diagnostics;
using System.Windows.Input;

namespace EarTrumpet.UI.ViewModels
{
    public class SettingsAboutSystemPageViewModel : SettingsPageViewModel
    {
        private readonly Action _openDiagnostics;
        private readonly AppSettings _settings;

        public string VersionText { get; }

        public bool UseLegacyIcon
        {
            get => _settings.UseLegacyIcon;
            set
            {
                if (_settings.UseLegacyIcon != value)
                {
                    _settings.UseLegacyIcon = value;
                    RaisePropertyChanged(nameof(UseLegacyIcon));
                }
            }
        }

        public bool IsTelemetryEnabled
        {
            get => _settings.IsTelemetryEnabled;
            set
            {
                if (_settings.IsTelemetryEnabled != value)
                {
                    _settings.IsTelemetryEnabled = value;
                    RaisePropertyChanged(nameof(IsTelemetryEnabled));
                }
            }
        }

        public ICommand OpenSoundsControlPanelCommand { get; }
        public ICommand OpenPlaybackDevicesCommand { get; }
        public ICommand OpenRecordingDevicesCommand { get; }
        public ICommand OpenLegacyMixerCommand { get; }
        public ICommand OpenForkRepoCommand { get; }
        public ICommand OpenUpstreamRepoCommand { get; }
        public ICommand OpenPrivacyPolicyCommand { get; }
        public ICommand OpenDiagnosticsCommand { get; }

        public SettingsAboutSystemPageViewModel(Action openDiagnostics, AppSettings settings) : base(null)
        {
            _openDiagnostics = openDiagnostics;
            _settings = settings;

            Title = "关于与系统";
            Glyph = "\xE946";
            VersionText = $"ToneLux {App.PackageVersion}";

            OpenSoundsControlPanelCommand = new RelayCommand(() => LegacyControlPanelHelper.Open("sounds"));
            OpenPlaybackDevicesCommand = new RelayCommand(() => LegacyControlPanelHelper.Open("playback"));
            OpenRecordingDevicesCommand = new RelayCommand(() => LegacyControlPanelHelper.Open("recording"));
            OpenLegacyMixerCommand = new RelayCommand(LegacyControlPanelHelper.StartLegacyAudioMixer);

            OpenForkRepoCommand = new RelayCommand(() => ProcessHelper.StartNoThrow("https://github.com/z0z1inkup-afk/EarTrumpet"));
            OpenUpstreamRepoCommand = new RelayCommand(() => ProcessHelper.StartNoThrow("https://github.com/File-New-Project/EarTrumpet"));
            OpenPrivacyPolicyCommand = new RelayCommand(() => ProcessHelper.StartNoThrow("https://github.com/File-New-Project/EarTrumpet/blob/master/PRIVACY.md"));
            OpenDiagnosticsCommand = new RelayCommand(OpenDiagnostics);
        }

        private void OpenDiagnostics()
        {
            if (Keyboard.IsKeyDown(Key.LeftShift) && Keyboard.IsKeyDown(Key.LeftCtrl))
            {
                Trace.WriteLine("SettingsAboutSystemPageViewModel OpenDiagnostics - CRASH");
                throw new Exception("This is an intentional crash.");
            }

            _openDiagnostics?.Invoke();
        }
    }
}
