using EarTrumpet.DataModel.Audio;
using EarTrumpet.Extensions;
using EarTrumpet.UI.Helpers;
using System;
using System.ComponentModel;
using System.Windows;
using System.Windows.Input;

namespace EarTrumpet.UI.ViewModels
{
    public class DeviceSwitchOsdViewModel : BindableBase
    {
        private IAudioDevice _device;
        private bool _isRecording;

        public string DisplayName => _device?.DisplayName ?? "";
        public bool IsMuted => _device?.IsMuted ?? false;
        public bool IsRecording => _isRecording;

        public int Volume
        {
            get => _device != null ? _device.Volume.ToVolumeInt() : 0;
            set
            {
                if (_device != null)
                {
                    var clamped = Math.Max(0, Math.Min(100, value));
                    _device.Volume = clamped / 100f;
                    RaisePropertyChanged(nameof(Volume));
                    RaisePropertyChanged(nameof(IconType));
                }
            }
        }

        public string IconType
        {
            get
            {
                if (_isRecording)
                {
                    return IsMuted ? "MicMuted" : "Mic";
                }

                if (IsMuted || Volume == 0)
                {
                    return "SpeakerMuted";
                }

                var name = DisplayName ?? "";
                if (name.IndexOf("耳机", StringComparison.OrdinalIgnoreCase) >= 0 ||
                    name.IndexOf("Headphone", StringComparison.OrdinalIgnoreCase) >= 0 ||
                    name.IndexOf("Headset", StringComparison.OrdinalIgnoreCase) >= 0 ||
                    name.IndexOf("WH-", StringComparison.OrdinalIgnoreCase) >= 0 ||
                    name.IndexOf("AirPods", StringComparison.OrdinalIgnoreCase) >= 0 ||
                    name.IndexOf("Earbud", StringComparison.OrdinalIgnoreCase) >= 0)
                {
                    return "Headphone";
                }

                return "Speaker";
            }
        }

        public ICommand ToggleMute { get; }

        public DeviceSwitchOsdViewModel()
        {
            ToggleMute = new RelayCommand(() =>
            {
                if (_device != null)
                {
                    _device.IsMuted = !_device.IsMuted;
                }
            });
        }

        public void SetDevice(IAudioDevice device, bool isRecording)
        {
            if (_device != null)
            {
                _device.PropertyChanged -= OnDevicePropertyChanged;
            }

            _device = device;
            _isRecording = isRecording;

            if (_device != null)
            {
                _device.PropertyChanged += OnDevicePropertyChanged;
            }

            RaiseAllProperties();
        }

        public void IncrementVolume(int delta)
        {
            Volume += delta;
        }

        private void OnDevicePropertyChanged(object sender, PropertyChangedEventArgs e)
        {
            if (e.PropertyName == nameof(IAudioDevice.Volume) ||
                e.PropertyName == nameof(IAudioDevice.IsMuted) ||
                e.PropertyName == nameof(IAudioDevice.DisplayName))
            {
                var dispatcher = Application.Current?.Dispatcher;
                if (dispatcher != null && !dispatcher.CheckAccess())
                {
                    dispatcher.BeginInvoke((Action)RaiseAllProperties);
                }
                else
                {
                    RaiseAllProperties();
                }
            }
        }

        private void RaiseAllProperties()
        {
            RaisePropertyChanged(nameof(DisplayName));
            RaisePropertyChanged(nameof(IsMuted));
            RaisePropertyChanged(nameof(IsRecording));
            RaisePropertyChanged(nameof(Volume));
            RaisePropertyChanged(nameof(IconType));
        }
    }
}
