using EarTrumpet.DataModel.Audio;
using EarTrumpet.Extensions;
using EarTrumpet.UI.Helpers;
using System;
using System.ComponentModel;
using System.Windows;
using System.Windows.Input;

namespace EarTrumpet.UI.ViewModels
{
    public enum OsdMode
    {
        AudioDevice,
        Brightness
    }

    public class DeviceSwitchOsdViewModel : BindableBase
    {
        private IAudioDevice _device;
        private bool _isRecording;
        private OsdMode _mode = OsdMode.AudioDevice;
        private string _brightnessDisplayName;
        private int _brightnessPercent;
        private Action<int> _onBrightnessAdjust;

        public OsdMode Mode => _mode;
        public string DisplayName => _mode == OsdMode.Brightness ? (_brightnessDisplayName ?? "") : (_device?.DisplayName ?? "");
        public bool IsMuted => _mode == OsdMode.AudioDevice && (_device?.IsMuted ?? false);
        public bool IsRecording => _mode == OsdMode.AudioDevice && _isRecording;

        public int Volume
        {
            get
            {
                if (_mode == OsdMode.Brightness)
                {
                    return _brightnessPercent;
                }
                return _device != null ? _device.Volume.ToVolumeInt() : 0;
            }
            set
            {
                var clamped = Math.Max(0, Math.Min(100, value));
                if (_mode == OsdMode.Brightness)
                {
                    if (_brightnessPercent != clamped)
                    {
                        _brightnessPercent = clamped;
                        RaisePropertyChanged(nameof(Volume));
                        _onBrightnessAdjust?.Invoke(clamped);
                    }
                    return;
                }

                if (_device != null)
                {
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
                if (_mode == OsdMode.Brightness)
                {
                    return "Brightness";
                }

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
                if (_mode == OsdMode.AudioDevice && _device != null)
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

            _mode = OsdMode.AudioDevice;
            _onBrightnessAdjust = null;
            _device = device;
            _isRecording = isRecording;

            if (_device != null)
            {
                _device.PropertyChanged += OnDevicePropertyChanged;
            }

            RaiseAllProperties();
        }

        public void SetBrightness(string displayName, int percent, Action<int> onAdjust)
        {
            if (_device != null)
            {
                _device.PropertyChanged -= OnDevicePropertyChanged;
                _device = null;
            }

            _mode = OsdMode.Brightness;
            _isRecording = false;
            _brightnessDisplayName = displayName;
            _brightnessPercent = Math.Max(0, Math.Min(100, percent));
            _onBrightnessAdjust = onAdjust;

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
            RaisePropertyChanged(nameof(Mode));
            RaisePropertyChanged(nameof(DisplayName));
            RaisePropertyChanged(nameof(IsMuted));
            RaisePropertyChanged(nameof(IsRecording));
            RaisePropertyChanged(nameof(Volume));
            RaisePropertyChanged(nameof(IconType));
        }
    }
}
