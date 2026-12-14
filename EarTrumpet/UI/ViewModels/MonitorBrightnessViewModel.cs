using EarTrumpet.DataModel.Brightness;
using System;

namespace EarTrumpet.UI.ViewModels
{
    public class MonitorBrightnessViewModel : BindableBase
    {
        private readonly Action<MonitorBrightnessViewModel, int> _onUserBrightnessChanged;
        private int _brightness;

        public MonitorBrightnessItem Model { get; }
        public string Id => Model.Id;
        public string DisplayName => Model.FriendlyName;
        public string Tooltip => $"{Model.FriendlyName} ({Brightness}%)";

        public int Brightness
        {
            get => _brightness;
            set
            {
                var clamped = Clamp(value);
                if (_brightness != clamped)
                {
                    _brightness = clamped;
                    RaisePropertyChanged(nameof(Brightness));
                    RaisePropertyChanged(nameof(Tooltip));
                    _onUserBrightnessChanged?.Invoke(this, clamped);
                }
            }
        }

        public MonitorBrightnessViewModel(
            MonitorBrightnessItem model,
            Action<MonitorBrightnessViewModel, int> onUserBrightnessChanged)
        {
            Model = model;
            _onUserBrightnessChanged = onUserBrightnessChanged;
            _brightness = Clamp(model.CurrentBrightness);
        }

        public void SyncBrightnessFromBackend(int value)
        {
            var clamped = Clamp(value);
            if (_brightness != clamped)
            {
                _brightness = clamped;
                RaisePropertyChanged(nameof(Brightness));
                RaisePropertyChanged(nameof(Tooltip));
            }
        }

        public void IncrementBrightness(int delta)
        {
            Brightness += delta;
        }

        private static int Clamp(int value)
        {
            if (value < 0) return 0;
            if (value > 100) return 100;
            return value;
        }
    }
}
