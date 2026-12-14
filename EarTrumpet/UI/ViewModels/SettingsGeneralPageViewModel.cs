using EarTrumpet.Interop.Helpers;

namespace EarTrumpet.UI.ViewModels
{
    public class SettingsGeneralPageViewModel : SettingsPageViewModel
    {
        private readonly AppSettings _settings;

        public bool RunAtStartup
        {
            get => StartupHelper.IsRunAtStartupEnabled();
            set
            {
                StartupHelper.SetRunAtStartup(value);
                RaisePropertyChanged(nameof(RunAtStartup));
            }
        }

        public bool ShowMediaFlyout
        {
            get => _settings.ShowMediaFlyout;
            set
            {
                if (_settings.ShowMediaFlyout != value)
                {
                    _settings.ShowMediaFlyout = value;
                    RaisePropertyChanged(nameof(ShowMediaFlyout));
                }
            }
        }

        public bool UseLogarithmicVolume
        {
            get => _settings.UseLogarithmicVolume;
            set
            {
                if (_settings.UseLogarithmicVolume != value)
                {
                    _settings.UseLogarithmicVolume = value;
                    RaisePropertyChanged(nameof(UseLogarithmicVolume));
                }
            }
        }

        public bool UseScrollWheelInTray
        {
            get => _settings.UseScrollWheelInTray;
            set
            {
                if (_settings.UseScrollWheelInTray != value)
                {
                    _settings.UseScrollWheelInTray = value;
                    RaisePropertyChanged(nameof(UseScrollWheelInTray));
                }
            }
        }

        public bool UseGlobalMouseWheelHook
        {
            get => _settings.UseGlobalMouseWheelHook;
            set
            {
                if (_settings.UseGlobalMouseWheelHook != value)
                {
                    _settings.UseGlobalMouseWheelHook = value;
                    RaisePropertyChanged(nameof(UseGlobalMouseWheelHook));
                }
            }
        }

        public SettingsGeneralPageViewModel(AppSettings settings) : base(null)
        {
            _settings = settings;
            Title = "常规";
            Glyph = "\xE713";
        }
    }
}
