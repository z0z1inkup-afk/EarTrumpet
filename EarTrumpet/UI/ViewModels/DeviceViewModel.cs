using EarTrumpet.DataModel.Audio;
using EarTrumpet.DataModel.WindowsAudio;
using EarTrumpet.Extensions;
using EarTrumpet.UI.Helpers;
using System;
using System.Collections.Generic;
using System.Collections.ObjectModel;
using System.Diagnostics;
using System.Linq;
using System.Windows.Input;

namespace EarTrumpet.UI.ViewModels
{
    public class DeviceViewModel : AudioSessionViewModel, IDeviceViewModel
    {
        public class DisplayNameComparer : IComparer<DeviceViewModel>
        {
            public int Compare(DeviceViewModel one, DeviceViewModel two)
            {
                return string.Compare(one.DisplayName, two.DisplayName, StringComparison.CurrentCultureIgnoreCase);
            }
        }

        public static readonly DisplayNameComparer CompareByDisplayName = new DisplayNameComparer();

        public enum DeviceIconKind
        {
            Mute,
            Bar0,
            Bar1,
            Bar2,
            Bar3,
            Microphone,
        }

        public string DisplayName => _device.DisplayName;
        public string AccessibleName => IsMuted ? Properties.Resources.AppOrDeviceMutedFormatAccessibleText.Replace("{Name}", DisplayName) :
            Properties.Resources.AppOrDeviceFormatAccessibleText.Replace("{Name}", DisplayName).Replace("{Volume}", Volume.ToString());
        public string DeviceDescription => ((IAudioDeviceWindowsAudio)_device).DeviceDescription;
        public string EnumeratorName => ((IAudioDeviceWindowsAudio)_device).EnumeratorName;
        public string InterfaceName => ((IAudioDeviceWindowsAudio)_device).InterfaceName;
        public ObservableCollection<IAppItemViewModel> Apps { get; }
        public ObservableCollection<IAppItemViewModel> VisibleApps { get; } = new ObservableCollection<IAppItemViewModel>();
        public ObservableCollection<IAppItemViewModel> HiddenApps { get; } = new ObservableCollection<IAppItemViewModel>();

        private bool _isHiddenExpanded;
        public bool IsHiddenExpanded
        {
            get => _isHiddenExpanded;
            set
            {
                if (_isHiddenExpanded != value)
                {
                    _isHiddenExpanded = value;
                    RaisePropertyChanged(nameof(IsHiddenExpanded));
                }
            }
        }

        public bool HasHiddenApps => HiddenApps.Count > 0;
        public int HiddenAppsCount => HiddenApps.Count;
        public ICommand ToggleHiddenAppsCommand { get; }

        public bool IsDisplayNameVisible
        {
            get => _isDisplayNameVisible;
            set
            {
                if (_isDisplayNameVisible != value)
                {
                    _isDisplayNameVisible = value;
                    RaisePropertyChanged(nameof(IsDisplayNameVisible));
                }
            }
        }

        public DeviceIconKind IconKind
        {
            get => _iconKind;
            set
            {
                if (_iconKind != value)
                {
                    _iconKind = value;
                    RaisePropertyChanged(nameof(IconKind));
                }
            }
        }

        protected readonly IAudioDevice _device;
        protected readonly IAudioDeviceManager _deviceManager;
        protected readonly WeakReference<DeviceCollectionViewModel> _parent;
        private bool _isDisplayNameVisible;
        private DeviceIconKind _iconKind;
        private bool _isUpdatingPreferences;

        public DeviceViewModel(DeviceCollectionViewModel parent, IAudioDeviceManager deviceManager, IAudioDevice device) : base(device)
        {
            _deviceManager = deviceManager;
            _device = device;
            _parent = new WeakReference<DeviceCollectionViewModel>(parent);
            Apps = new ObservableCollection<IAppItemViewModel>();

            ToggleHiddenAppsCommand = new RelayCommand(() => IsHiddenExpanded = !IsHiddenExpanded);
            HiddenApps.CollectionChanged += (_, __) =>
            {
                RaisePropertyChanged(nameof(HasHiddenApps));
                RaisePropertyChanged(nameof(HiddenAppsCount));
            };

            if (App.Settings != null)
            {
                App.Settings.AppDisplayPreferencesChanged += OnAppDisplayPreferencesChanged;
            }

            _device.PropertyChanged += OnPropertyChanged;
            _device.Groups.CollectionChanged += OnCollectionChanged;

            foreach (var session in _device.Groups)
            {
                var vm = new AppItemViewModel(this, session);
                Apps.AddSorted(vm, AppItemViewModel.CompareByExeName);
                InsertIntoVisibleOrHidden(vm);
            }

            UpdateMasterVolumeIcon();
        }

        ~DeviceViewModel()
        {
            if (App.Settings != null)
            {
                App.Settings.AppDisplayPreferencesChanged -= OnAppDisplayPreferencesChanged;
            }
            _device.PropertyChanged -= OnPropertyChanged;
            _device.Groups.CollectionChanged -= OnCollectionChanged;
        }

        private void OnPropertyChanged(object sender, System.ComponentModel.PropertyChangedEventArgs e)
        {
            if (e.PropertyName == nameof(_device.IsMuted) ||
                e.PropertyName == nameof(_device.Volume))
            {
                UpdateMasterVolumeIcon();
                RaisePropertyChanged(nameof(AccessibleName));
            }
            else if (e.PropertyName == nameof(_device.DisplayName))
            {
                RaisePropertyChanged(nameof(DisplayName));
                RaisePropertyChanged(nameof(AccessibleName));
            }
        }

        public override void UpdatePeakValueForeground()
        {
            base.UpdatePeakValueForeground();

            foreach (var app in Apps)
            {
                app.UpdatePeakValueForeground();
            }
        }

        private void UpdateMasterVolumeIcon()
        {
            if (_device.Parent.Kind == AudioDeviceKind.Recording.ToString())
            {
                IconKind = DeviceIconKind.Microphone;
            }
            else
            {
                var isOnWindows11 = Environment.OSVersion.IsAtLeast(OSVersions.Windows11);
                if (_device.IsMuted)
                {
                    IconKind = DeviceIconKind.Mute;
                }
                else if (isOnWindows11 && _device.Volume > 0.66f)
                {
                    IconKind = DeviceIconKind.Bar3;
                }
                else if (!isOnWindows11 && _device.Volume >= 0.66f)
                {
                    IconKind = DeviceIconKind.Bar3;
                }
                else if (isOnWindows11 && _device.Volume > 0.33f)
                {
                    IconKind = DeviceIconKind.Bar2;
                }
                else if (!isOnWindows11 && _device.Volume >= 0.33f)
                {
                    IconKind = DeviceIconKind.Bar2;
                }
                else if (_device.Volume > 0.00f)
                {
                    IconKind = DeviceIconKind.Bar1;
                }
                else
                {
                    IconKind = DeviceIconKind.Bar0;
                }
            }
        }

        private void OnCollectionChanged(object sender, System.Collections.Specialized.NotifyCollectionChangedEventArgs e)
        {
            switch (e.Action)
            {
                case System.Collections.Specialized.NotifyCollectionChangedAction.Add:
                    Debug.Assert(e.NewItems.Count == 1);
                    AddSession((IAudioDeviceSession)e.NewItems[0]);
                    break;

                case System.Collections.Specialized.NotifyCollectionChangedAction.Remove:
                    Debug.Assert(e.OldItems.Count == 1);
                    var existing = Apps.FirstOrDefault(x => x.Id == ((IAudioDeviceSession)e.OldItems[0]).Id);
                    if (existing != null)
                    {
                        Apps.Remove(existing);
                        RemoveFromVisibleAndHidden(existing);
                    }
                    break;

                default:
                    throw new NotImplementedException();
            }
        }

        private void AddSession(IAudioDeviceSession session)
        {
            var newSession = new AppItemViewModel(this, session);

            foreach (var app in Apps)
            {
                if (app.DoesGroupWith(newSession))
                {
                    // Remove the fake app entry after copying any changes the user did.
                    newSession.Volume = app.Volume;
                    newSession.IsMuted = app.IsMuted;
                    Apps.Remove(app);
                    RemoveFromVisibleAndHidden(app);
                    break;
                }
            }

            Apps.AddSorted(newSession, AppItemViewModel.CompareByExeName);
            InsertIntoVisibleOrHidden(newSession);
        }

        public void AppMovingToThisDevice(TemporaryAppItemViewModel app)
        {
            app.Expired += OnAppExpired;

            foreach (var childApp in app.ChildApps)
            {
                ((IAudioDeviceManagerWindowsAudio)_deviceManager).UnhideSessionsForProcessId(_device.Id, childApp.ProcessId);
            }

            bool hasExistingAppGroup = false;
            foreach (var a in Apps)
            {
                if (a.DoesGroupWith(app))
                {
                    hasExistingAppGroup = true;
                    break;
                }
            }

            if (!hasExistingAppGroup)
            {
                Apps.AddSorted(app, AppItemViewModel.CompareByExeName);
                InsertIntoVisibleOrHidden(app);
            }
        }

        private void OnAppExpired(object sender, EventArgs e)
        {
            var app = (TemporaryAppItemViewModel)sender;
            if (Apps.Contains(app))
            {
                app.Expired -= OnAppExpired;
                Apps.Remove(app);
                RemoveFromVisibleAndHidden(app);
            }
        }

        internal void AppLeavingFromThisDevice(IAppItemViewModel app)
        {
            if (app is TemporaryAppItemViewModel)
            {
                Apps.Remove(app);
                RemoveFromVisibleAndHidden(app);
            }
        }

        private static string GetAppKey(IAppItemViewModel app)
        {
            return !string.IsNullOrEmpty(app.AppId) ? app.AppId : app.ExeName;
        }

        private int CompareAppsByCustomOrder(IAppItemViewModel a, IAppItemViewModel b)
        {
            var order = App.Settings?.AppOrderList;
            if (order != null && order.Count > 0)
            {
                int idxA = order.IndexOf(GetAppKey(a));
                int idxB = order.IndexOf(GetAppKey(b));
                if (idxA >= 0 && idxB >= 0) return idxA.CompareTo(idxB);
                if (idxA >= 0) return -1;
                if (idxB >= 0) return 1;
            }
            return AppItemViewModel.CompareByExeName.Compare(a, b);
        }

        private void InsertIntoVisibleOrHidden(IAppItemViewModel item)
        {
            var key = GetAppKey(item);
            bool isHidden = App.Settings?.HiddenAppIds?.Contains(key) == true;
            var target = isHidden ? HiddenApps : VisibleApps;
            if (!target.Contains(item))
            {
                InsertSorted(target, item);
            }
        }

        private void InsertSorted(ObservableCollection<IAppItemViewModel> list, IAppItemViewModel item)
        {
            for (int i = 0; i < list.Count; i++)
            {
                if (CompareAppsByCustomOrder(item, list[i]) < 0)
                {
                    list.Insert(i, item);
                    return;
                }
            }
            list.Add(item);
        }

        private void RemoveFromVisibleAndHidden(IAppItemViewModel item)
        {
            VisibleApps.Remove(item);
            HiddenApps.Remove(item);
        }

        public void ReorderVisibleApp(IAppItemViewModel source, IAppItemViewModel target)
        {
            if (source == null || target == null || ReferenceEquals(source, target)) return;

            int oldIndex = VisibleApps.IndexOf(source);
            int newIndex = VisibleApps.IndexOf(target);
            if (oldIndex < 0 || newIndex < 0) return;

            VisibleApps.Move(oldIndex, newIndex);

            if (App.Settings != null)
            {
                _isUpdatingPreferences = true;
                try
                {
                    var order = new List<string>(App.Settings.AppOrderList);
                    var visibleKeys = VisibleApps.Select(GetAppKey).ToList();
                    order.RemoveAll(k => visibleKeys.Contains(k));
                    order.InsertRange(0, visibleKeys);
                    App.Settings.AppOrderList = order;
                }
                finally
                {
                    _isUpdatingPreferences = false;
                }
            }
        }

        public bool IsAppHidden(IAppItemViewModel app)
        {
            if (app == null || App.Settings?.HiddenAppIds == null) return false;
            return App.Settings.HiddenAppIds.Contains(GetAppKey(app));
        }

        public void SetAppHidden(IAppItemViewModel app, bool hide)
        {
            if (app == null) return;

            var key = GetAppKey(app);
            if (App.Settings != null)
            {
                _isUpdatingPreferences = true;
                try
                {
                    var hidden = new List<string>(App.Settings.HiddenAppIds);
                    if (hide)
                    {
                        if (!hidden.Contains(key)) hidden.Add(key);
                        VisibleApps.Remove(app);
                        if (!HiddenApps.Contains(app)) InsertSorted(HiddenApps, app);
                    }
                    else
                    {
                        hidden.Remove(key);
                        HiddenApps.Remove(app);
                        if (!VisibleApps.Contains(app)) InsertSorted(VisibleApps, app);
                    }
                    App.Settings.HiddenAppIds = hidden;
                }
                finally
                {
                    _isUpdatingPreferences = false;
                }
            }
        }

        private void OnAppDisplayPreferencesChanged()
        {
            if (_isUpdatingPreferences) return;

            VisibleApps.Clear();
            HiddenApps.Clear();
            foreach (var app in Apps)
            {
                InsertIntoVisibleOrHidden(app);
            }
        }

        public void MakeDefaultDevice() => _deviceManager.Default = _device;
        public void RefreshSessionsIfEmpty() => (_device as IAudioDeviceWindowsAudio)?.RefreshSessionsIfEmpty();
        public void IncrementVolume(int delta) => Volume += delta;
        public override string ToString() => AccessibleName;
    }
}
