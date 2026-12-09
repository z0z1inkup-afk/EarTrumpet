using EarTrumpet.Interop.Helpers;

namespace EarTrumpet.UI.ViewModels
{
    public class EarTrumpetCommunitySettingsPageViewModel : SettingsPageViewModel
    {
        private readonly AppSettings _settings;
        public bool UseLogarithmicVolume
        {
            get => _settings.UseLogarithmicVolume;
            set => _settings.UseLogarithmicVolume = value;
        }

        public bool ShowMediaFlyout
        {
            get => _settings.ShowMediaFlyout;
            set => _settings.ShowMediaFlyout = value;
        }

        public bool RunAtStartup
        {
            get => StartupHelper.IsRunAtStartupEnabled();
            set
            {
                StartupHelper.SetRunAtStartup(value);
                RaisePropertyChanged(nameof(RunAtStartup));
            }
        }
        
        public EarTrumpetCommunitySettingsPageViewModel(AppSettings settings) : base(null)
        {
            _settings = settings;
            Title = Properties.Resources.CommunitySettingsPageText;
            Glyph = "\xE902";
        }
    }
}