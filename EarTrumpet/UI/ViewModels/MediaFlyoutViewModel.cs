using EarTrumpet.DataModel.Media;
using EarTrumpet.UI.Helpers;
using System;
using System.Windows;
using System.Windows.Input;
using System.Windows.Media.Imaging;

namespace EarTrumpet.UI.ViewModels
{
    public class MediaFlyoutViewModel : BindableBase
    {
        private readonly SmtcMediaService _service;
        private bool _hasSession;
        private string _title;
        private string _artist;
        private bool _isPlaying;
        private bool _canPrevious = true;
        private bool _canNext = true;
        private BitmapImage _thumbnail;

        public bool HasSession
        {
            get => _hasSession;
            private set
            {
                if (_hasSession != value)
                {
                    _hasSession = value;
                    RaisePropertyChanged(nameof(HasSession));
                }
            }
        }

        public string Title
        {
            get => _title;
            private set
            {
                if (_title != value)
                {
                    _title = value;
                    RaisePropertyChanged(nameof(Title));
                }
            }
        }

        public string Artist
        {
            get => _artist;
            private set
            {
                if (_artist != value)
                {
                    _artist = value;
                    RaisePropertyChanged(nameof(Artist));
                }
            }
        }

        public bool IsPlaying
        {
            get => _isPlaying;
            private set
            {
                if (_isPlaying != value)
                {
                    _isPlaying = value;
                    RaisePropertyChanged(nameof(IsPlaying));
                    RaisePropertyChanged(nameof(PlayPauseGlyph));
                }
            }
        }

        public bool CanPrevious
        {
            get => _canPrevious;
            private set
            {
                if (_canPrevious != value)
                {
                    _canPrevious = value;
                    RaisePropertyChanged(nameof(CanPrevious));
                }
            }
        }

        public bool CanNext
        {
            get => _canNext;
            private set
            {
                if (_canNext != value)
                {
                    _canNext = value;
                    RaisePropertyChanged(nameof(CanNext));
                }
            }
        }

        public BitmapImage Thumbnail
        {
            get => _thumbnail;
            private set
            {
                if (!ReferenceEquals(_thumbnail, value))
                {
                    _thumbnail = value;
                    RaisePropertyChanged(nameof(Thumbnail));
                }
            }
        }

        public string PlayPauseGlyph => IsPlaying ? "\xE769" : "\xE768";

        public ICommand PlayPauseCommand { get; }
        public ICommand NextCommand { get; }
        public ICommand PreviousCommand { get; }

        public MediaFlyoutViewModel(SmtcMediaService service)
        {
            _service = service;
            _service.MediaInfoChanged += OnMediaInfoChanged;

            PlayPauseCommand = new RelayCommand(() => { var _ = _service.TogglePlayPauseAsync(); });
            NextCommand = new RelayCommand(() => { var _ = _service.SkipNextAsync(); });
            PreviousCommand = new RelayCommand(() => { var _ = _service.SkipPreviousAsync(); });
        }

        private void OnMediaInfoChanged(SmtcMediaInfo info)
        {
            Application.Current?.Dispatcher?.BeginInvoke((Action)(() =>
            {
                HasSession = info.HasSession;
                Title = info.Title;
                Artist = info.Artist;
                IsPlaying = info.IsPlaying;
                CanPrevious = info.CanPrevious;
                CanNext = info.CanNext;
                Thumbnail = info.Thumbnail;
            }));
        }
    }
}
