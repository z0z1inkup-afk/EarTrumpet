using System;
using System.Diagnostics;
using System.IO;
using System.Threading.Tasks;
using System.Windows.Media.Imaging;
using Windows.Media.Control;

namespace EarTrumpet.DataModel.Media
{
    public class SmtcMediaInfo
    {
        public bool HasSession { get; set; }
        public string Title { get; set; }
        public string Artist { get; set; }
        public string SourceAppId { get; set; }
        public bool IsPlaying { get; set; }
        public bool CanPrevious { get; set; }
        public bool CanNext { get; set; }
        public BitmapImage Thumbnail { get; set; }
    }

    public class SmtcMediaService
    {
        public event Action<SmtcMediaInfo> MediaInfoChanged;

        private GlobalSystemMediaTransportControlsSessionManager _manager;
        private GlobalSystemMediaTransportControlsSession _currentSession;

        public async Task InitializeAsync()
        {
            try
            {
                _manager = await GlobalSystemMediaTransportControlsSessionManager.RequestAsync();
                if (_manager == null) return;

                _manager.CurrentSessionChanged += OnCurrentSessionChanged;
                AttachSession(_manager.GetCurrentSession());
            }
            catch (Exception ex)
            {
                Trace.WriteLine($"SmtcMediaService InitializeAsync failed: {ex}");
            }
        }

        private void OnCurrentSessionChanged(GlobalSystemMediaTransportControlsSessionManager sender, CurrentSessionChangedEventArgs args)
        {
            AttachSession(sender.GetCurrentSession());
        }

        private void AttachSession(GlobalSystemMediaTransportControlsSession session)
        {
            if (_currentSession != null)
            {
                _currentSession.MediaPropertiesChanged -= OnSessionChanged;
                _currentSession.PlaybackInfoChanged -= OnSessionChanged;
            }

            _currentSession = session;

            if (_currentSession != null)
            {
                _currentSession.MediaPropertiesChanged += OnSessionChanged;
                _currentSession.PlaybackInfoChanged += OnSessionChanged;
            }

            FireAndForget(RefreshMediaInfoAsync());
        }

        private void OnSessionChanged(GlobalSystemMediaTransportControlsSession sender, object args)
        {
            FireAndForget(RefreshMediaInfoAsync());
        }

        public async Task RefreshMediaInfoAsync()
        {
            var session = _currentSession;
            if (session == null)
            {
                MediaInfoChanged?.Invoke(new SmtcMediaInfo { HasSession = false });
                return;
            }

            try
            {
                var props = await session.TryGetMediaPropertiesAsync();
                var playback = session.GetPlaybackInfo();
                BitmapImage thumbnail = null;

                if (props?.Thumbnail != null)
                {
                    using (var stream = await props.Thumbnail.OpenReadAsync())
                    using (var netStream = stream.AsStreamForRead())
                    {
                        var ms = new MemoryStream();
                        await netStream.CopyToAsync(ms);
                        ms.Position = 0;

                        var bmp = new BitmapImage();
                        bmp.BeginInit();
                        bmp.CacheOption = BitmapCacheOption.OnLoad;
                        bmp.StreamSource = ms;
                        bmp.EndInit();
                        bmp.Freeze();
                        thumbnail = bmp;
                    }
                }

                MediaInfoChanged?.Invoke(new SmtcMediaInfo
                {
                    HasSession = !string.IsNullOrWhiteSpace(props?.Title),
                    Title = props?.Title ?? "",
                    Artist = props?.Artist ?? "",
                    SourceAppId = session.SourceAppUserModelId ?? "",
                    IsPlaying = playback?.PlaybackStatus == GlobalSystemMediaTransportControlsSessionPlaybackStatus.Playing,
                    CanPrevious = playback?.Controls?.IsPreviousEnabled ?? true,
                    CanNext = playback?.Controls?.IsNextEnabled ?? true,
                    Thumbnail = thumbnail
                });
            }
            catch (Exception ex)
            {
                Trace.WriteLine($"SmtcMediaService RefreshMediaInfoAsync error: {ex}");
            }
        }

        public async Task TogglePlayPauseAsync()
        {
            try
            {
                if (_currentSession != null) await _currentSession.TryTogglePlayPauseAsync();
            }
            catch (Exception ex)
            {
                Trace.WriteLine($"SmtcMediaService TogglePlayPauseAsync error: {ex}");
            }
        }

        public async Task SkipNextAsync()
        {
            try
            {
                if (_currentSession != null) await _currentSession.TrySkipNextAsync();
            }
            catch (Exception ex)
            {
                Trace.WriteLine($"SmtcMediaService SkipNextAsync error: {ex}");
            }
        }

        public async Task SkipPreviousAsync()
        {
            try
            {
                if (_currentSession != null) await _currentSession.TrySkipPreviousAsync();
            }
            catch (Exception ex)
            {
                Trace.WriteLine($"SmtcMediaService SkipPreviousAsync error: {ex}");
            }
        }

        private static void FireAndForget(Task task)
        {
            _ = task;
        }
    }
}
