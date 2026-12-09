using EarTrumpet.DataModel.Audio;
using EarTrumpet.Interop.MMDeviceAPI;
using System;
using System.Collections.Generic;
using System.Collections.ObjectModel;
using System.Diagnostics;
using System.Linq;
using System.Threading;
using System.Threading.Tasks;
using System.Windows.Threading;

namespace EarTrumpet.DataModel.WindowsAudio.Internal
{
    class AudioDeviceSessionCollection : IAudioSessionNotification
    {
        public ObservableCollection<IAudioDeviceSession> Sessions => _sessions;

        private readonly Dispatcher _dispatcher;
        private readonly ObservableCollection<IAudioDeviceSession> _sessions = new ObservableCollection<IAudioDeviceSession>();
        private readonly List<IAudioDeviceSession> _movedSessions = new List<IAudioDeviceSession>();
        private IAudioSessionManager2 _sessionManager;
        private WeakReference<IAudioDevice> _parent;
        private IMMDevice _device;
        private readonly object _rebuildLock = new object();
        private CancellationTokenSource _rebuildCts;
        private bool _isRebuilding;

        public AudioDeviceSessionCollection(IAudioDevice parent, IMMDevice device, Dispatcher foregroundDispatcher)
        {
            _parent = new WeakReference<IAudioDevice>(parent);
            _device = device;
            _dispatcher = foregroundDispatcher;
            InitializeSessionManager();
        }

        private void InitializeSessionManager()
        {
            try
            {
                _sessionManager = _device.Activate<IAudioSessionManager2>();
                _sessionManager.RegisterSessionNotification(this);
                EnumerateCurrentSessions();
            }
            catch (Exception ex)
            {
                Trace.WriteLine($"AudioDeviceSessionCollection Create dev={_device?.GetId()} {ex}");
            }
        }

        private void EnumerateCurrentSessions()
        {
            if (_sessionManager == null) return;

            var enumerator = _sessionManager.GetSessionEnumerator();
            int count = enumerator.GetCount();
            for (int i = 0; i < count; i++)
            {
                CreateAndAddSession(enumerator.GetSession(i));
            }
        }

        public void UpdateDevice(IMMDevice newDevice)
        {
            if (newDevice != null)
            {
                _device = newDevice;
            }
        }

        public void ScheduleRebuild(int delayMs = 450)
        {
            CancellationToken token;
            lock (_rebuildLock)
            {
                _rebuildCts?.Cancel();
                _rebuildCts?.Dispose();
                _rebuildCts = new CancellationTokenSource();
                token = _rebuildCts.Token;
            }

            Task.Run(async () =>
            {
                try
                {
                    await Task.Delay(delayMs, token);
                    if (token.IsCancellationRequested) return;
                    RebuildSessionManager();
                }
                catch (TaskCanceledException)
                {
                }
                catch (Exception ex)
                {
                    Trace.WriteLine($"AudioDeviceSessionCollection ScheduleRebuild failed: {ex}");
                }
            });
        }

        public void RebuildSessionManager()
        {
            lock (_rebuildLock)
            {
                if (_isRebuilding || _device == null) return;
                _isRebuilding = true;
            }

            try
            {
                Trace.WriteLine($"AudioDeviceSessionCollection RebuildSessionManager dev={_device.GetId()}");

                try
                {
                    _sessionManager?.UnregisterSessionNotification(this);
                }
                catch (Exception ex)
                {
                    Trace.WriteLine($"UnregisterSessionNotification ignored: {ex.Message}");
                }

                _dispatcher.Invoke((Action)(() =>
                {
                    foreach (var leaf in _sessions.OfType<AudioDeviceSessionGroup>()
                        .SelectMany(g => g.Sessions.OfType<AudioDeviceSessionGroup>())
                        .SelectMany(sg => sg.Sessions)
                        .ToArray())
                    {
                        leaf.PropertyChanged -= Session_PropertyChanged;
                        if (leaf is AudioDeviceSession ads)
                        {
                            ads.SessionResetRequested -= OnSessionResetRequested;
                        }
                    }

                    foreach (var session in _movedSessions.ToArray())
                    {
                        session.PropertyChanged -= MovedSession_PropertyChanged;
                        if (session is AudioDeviceSession ads)
                        {
                            ads.SessionResetRequested -= OnSessionResetRequested;
                        }
                    }
                    _movedSessions.Clear();

                    while (_sessions.Count > 0)
                    {
                        _sessions.RemoveAt(_sessions.Count - 1);
                    }
                }));

                if (_device.GetState() == DeviceState.ACTIVE)
                {
                    InitializeSessionManager();
                }
            }
            catch (Exception ex)
            {
                Trace.WriteLine($"AudioDeviceSessionCollection RebuildSessionManager error: {ex}");
            }
            finally
            {
                lock (_rebuildLock)
                {
                    _isRebuilding = false;
                }
            }
        }

        public void RefreshIfEmpty()
        {
            if (_sessions.Count == 0 && _device != null && _device.GetState() == DeviceState.ACTIVE)
            {
                ScheduleRebuild(50);
            }
        }

        private void OnSessionResetRequested(AudioSessionDisconnectReason reason) => ScheduleRebuild();

        ~AudioDeviceSessionCollection()
        {
            foreach (var leaf in _sessions.OfType<AudioDeviceSessionGroup>()
                .SelectMany(g => g.Sessions.OfType<AudioDeviceSessionGroup>())
                .SelectMany(sg => sg.Sessions))
            {
                leaf.PropertyChanged -= Session_PropertyChanged;
                if (leaf is AudioDeviceSession ads)
                {
                    ads.SessionResetRequested -= OnSessionResetRequested;
                }
            }

            foreach (var session in _movedSessions)
            {
                session.PropertyChanged -= MovedSession_PropertyChanged;
                if (session is AudioDeviceSession ads)
                {
                    ads.SessionResetRequested -= OnSessionResetRequested;
                }
            }

            try
            {
                _sessionManager?.UnregisterSessionNotification(this);
            }
            catch (Exception ex)
            {
                Trace.WriteLine($"AudioDeviceSessionCollection dtor Failed: {ex}");
            }
        }

        private void CreateAndAddSession(IAudioSessionControl session)
        {
            try
            {
                if (!_parent.TryGetTarget(out IAudioDevice parent))
                {
                    throw new Exception("Device session parent is invalid but device is still notifying.");
                }

                var newSession = new AudioDeviceSession(parent, session, _dispatcher);
                newSession.SessionResetRequested += OnSessionResetRequested;
                _dispatcher.BeginInvoke((Action)(() =>
                {
                    if (newSession.State == SessionState.Moved)
                    {
                        _movedSessions.Add(newSession);
                        newSession.PropertyChanged += MovedSession_PropertyChanged;
                    }
                    else if (newSession.State != SessionState.Expired)
                    {
                        AddSession(newSession);
                    }
                }));
            }
            catch (Exception ex)
            {
                Trace.WriteLine($"AudioDeviceSessionCollection CreateAndAddSession {ex}");
            }
        }

        void IAudioSessionNotification.OnSessionCreated(IAudioSessionControl NewSession)
        {
            Trace.WriteLine($"AudioDeviceSessionCollection OnSessionCreated");
            CreateAndAddSession(NewSession);
        }

        private void AddSession(IAudioDeviceSession session)
        {
            if (_sessions.OfType<AudioDeviceSessionGroup>()
                .SelectMany(g => g.Sessions.OfType<AudioDeviceSessionGroup>())
                .SelectMany(sg => sg.Sessions)
                .Any(s => s.Id == session.Id))
            {
                return;
            }

            Trace.WriteLine($"AudioDeviceSessionCollection AddSession {session.ExeName} {session.Id}");

            session.PropertyChanged += Session_PropertyChanged;

            if (_parent.TryGetTarget(out var parent))
            {
                foreach (AudioDeviceSessionGroup appGroup in _sessions)
                {
                    if (appGroup.AppId == session.AppId)
                    {
                        foreach (AudioDeviceSessionGroup appSessionGroup in appGroup.Sessions)
                        {
                            if (appSessionGroup.GroupingParam == ((IAudioDeviceSessionInternal)session).GroupingParam)
                            {
                                // If there is a session in the same process, inherit safely.
                                // (Avoids a minesweeper ad playing at max volume when app should be muted)
                                session.IsMuted = session.IsMuted || appSessionGroup.IsMuted;
                                appSessionGroup.AddSession(session);
                                return;
                            }
                        }

                        session.IsMuted = session.IsMuted || appGroup.IsMuted;
                        appGroup.AddSession(new AudioDeviceSessionGroup(parent, session));
                        return;
                    }
                }

                _sessions.Add(new AudioDeviceSessionGroup(parent, new AudioDeviceSessionGroup(parent, session)));
            }
        }

        internal void UnHideSessionsForProcessId(int processId)
        {
            foreach (var session in _movedSessions.ToArray())  // Use snapshot since enumeration will be modified.
            {
                if (session.ProcessId == processId)
                {
                    _movedSessions.Remove(session);
                    session.PropertyChanged -= MovedSession_PropertyChanged;

                    ((IAudioDeviceSessionInternal)session).UnHide();

                    AddSession(session);
                }
            }
        }

        public void MoveHiddenAppsToDevice(string appId, string id)
        {
            foreach (var session in _movedSessions)
            {
                if (session.AppId == appId)
                {
                    ((IAudioDeviceSessionInternal)session).MoveToDevice(id, false);
                }
            }
        }

        private void RemoveSession(IAudioDeviceSession session)
        {
            Trace.WriteLine($"AudioDeviceSessionCollection RemoveSession {session.ExeName} {session.Id}");

            session.PropertyChanged -= Session_PropertyChanged;

            foreach (AudioDeviceSessionGroup appGroup in _sessions)
            {
                foreach (AudioDeviceSessionGroup appSessionGroup in appGroup.Sessions)
                {
                    if (appSessionGroup.Sessions.Contains(session))
                    {
                        appSessionGroup.RemoveSession(session);

                        // Delete the now-empty app session group.
                        if (!appSessionGroup.Sessions.Any())
                        {
                            appGroup.RemoveSession(appSessionGroup);
                            break;
                        }
                    }
                }

                // Delete the now-empty app.
                if (!appGroup.Sessions.Any())
                {
                    _sessions.Remove(appGroup);
                    break;
                }
            }
        }

        private void Session_PropertyChanged(object sender, System.ComponentModel.PropertyChangedEventArgs e)
        {
            var session = (IAudioDeviceSession)sender;

            if (e.PropertyName == nameof(session.State))
            {
                if (session.State == SessionState.Expired)
                {
                    RemoveSession(session);
                }
                else if (session.State == SessionState.Moved)
                {
                    RemoveSession(session);
                    _movedSessions.Add(session);
                    session.PropertyChanged += MovedSession_PropertyChanged;
                }
            }
        }

        private void MovedSession_PropertyChanged(object sender, System.ComponentModel.PropertyChangedEventArgs e)
        {
            var session = (IAudioDeviceSession)sender;

            if (e.PropertyName == nameof(session.State) && session.State == SessionState.Active)
            {
                _movedSessions.Remove(session);
                session.PropertyChanged -= MovedSession_PropertyChanged;

                AddSession(session);
            }
        }
    }
}
