using EarTrumpet.Interop;
using Microsoft.Win32;
using System;
using System.Collections.Generic;
using System.Linq;
using System.Management;
using System.Threading;
using System.Threading.Tasks;

namespace EarTrumpet.DataModel.Brightness
{
    public sealed class BrightnessManager : IDisposable
    {
        private readonly SemaphoreSlim _refreshLock = new SemaphoreSlim(1, 1);
        private readonly object _snapshotLock = new object();
        private readonly Timer _displayChangedDebounceTimer;
        private List<MonitorBrightnessItem> _monitors = new List<MonitorBrightnessItem>();
        private bool _initialized;
        private bool _disposed;

        public IReadOnlyList<MonitorBrightnessItem> Monitors
        {
            get
            {
                lock (_snapshotLock)
                {
                    return _monitors.ToList();
                }
            }
        }

        public event Action MonitorsChanged;
        public event Action<MonitorBrightnessItem, int> MonitorBrightnessChanged;

        public BrightnessManager()
        {
            _displayChangedDebounceTimer = new Timer(_ => _ = RefreshMonitorsAsync(), null, Timeout.Infinite, Timeout.Infinite);
        }

        public Task InitializeAsync()
        {
            if (!_initialized)
            {
                _initialized = true;
                SystemEvents.DisplaySettingsChanged += OnDisplaySettingsChanged;
            }

            return RefreshMonitorsAsync();
        }

        private void OnDisplaySettingsChanged(object sender, EventArgs e)
        {
            if (_disposed) return;
            _displayChangedDebounceTimer.Change(500, Timeout.Infinite);
        }

        public async Task RefreshMonitorsAsync()
        {
            if (_disposed) return;

            await _refreshLock.WaitAsync().ConfigureAwait(false);
            try
            {
                if (_disposed) return;

                var discovered = await Task.Run((Func<List<MonitorBrightnessItem>>)DiscoverMonitors).ConfigureAwait(false);
                if (_disposed)
                {
                    foreach (var item in discovered)
                    {
                        item.Dispose();
                    }
                    return;
                }

                List<MonitorBrightnessItem> oldMonitors;
                lock (_snapshotLock)
                {
                    oldMonitors = _monitors;
                    _monitors = discovered;
                }

                foreach (var oldItem in oldMonitors)
                {
                    oldItem.BrightnessChanged -= OnItemBrightnessChanged;
                    oldItem.Dispose();
                }

                foreach (var newItem in discovered)
                {
                    newItem.BrightnessChanged += OnItemBrightnessChanged;
                }

                MonitorsChanged?.Invoke();
            }
            finally
            {
                _refreshLock.Release();
            }
        }

        public async Task RefreshCurrentLevelsAsync()
        {
            if (_disposed) return;

            var snapshot = Monitors;
            if (snapshot.Count == 0)
            {
                await RefreshMonitorsAsync().ConfigureAwait(false);
                return;
            }

            await Task.Run(() =>
            {
                foreach (var item in snapshot)
                {
                    if (_disposed) break;
                    var refreshed = item.RefreshFromHardware();
                    if (refreshed.HasValue)
                    {
                        MonitorBrightnessChanged?.Invoke(item, refreshed.Value);
                    }
                }
            }).ConfigureAwait(false);
        }

        public MonitorBrightnessItem GetMonitorAtCursor()
        {
            var snapshot = Monitors;
            if (snapshot.Count == 0) return null;

            var hMonitor = DisplayConfig.GetMonitorHandleAtCursor();
            if (hMonitor != IntPtr.Zero)
            {
                var exact = snapshot.FirstOrDefault(m => m.HMonitor == hMonitor);
                if (exact != null) return exact;
            }

            return snapshot.FirstOrDefault(m => m.IsPrimary) ?? snapshot[0];
        }

        public void SetAllMonitorsBrightness(int percent)
        {
            var snapshot = Monitors;
            foreach (var item in snapshot)
            {
                item.SetBrightness(percent);
            }
        }

        private void OnItemBrightnessChanged(MonitorBrightnessItem item, int brightness)
        {
            MonitorBrightnessChanged?.Invoke(item, brightness);
        }

        private sealed class WmiMonitorEntry
        {
            public string InstanceName;
            public int CurrentBrightness;
            public byte[] Levels;
            public bool Consumed;
        }

        private List<MonitorBrightnessItem> DiscoverMonitors()
        {
            var result = new List<MonitorBrightnessItem>();
            var wmiEntries = QueryWmiMonitors();
            var activeMonitors = DisplayConfig.EnumerateActiveMonitors();

            int externalCounter = 0;

            foreach (var mon in activeMonitors)
            {
                // 1. Try WMI match first for internal displays or matching device path.
                var wmiMatch = FindMatchingWmiEntry(wmiEntries, mon);
                if (wmiMatch != null)
                {
                    wmiMatch.Consumed = true;
                    var name = !string.IsNullOrWhiteSpace(mon.FriendlyName)
                        ? mon.FriendlyName
                        : "内置显示器";

                    result.Add(new MonitorBrightnessItem(
                        id: !string.IsNullOrEmpty(mon.GdiDeviceName) ? mon.GdiDeviceName : wmiMatch.InstanceName,
                        friendlyName: name,
                        gdiDeviceName: mon.GdiDeviceName,
                        hMonitor: mon.HMonitor,
                        isPrimary: mon.IsPrimary,
                        initialBrightness: wmiMatch.CurrentBrightness,
                        wmiInstanceName: wmiMatch.InstanceName,
                        wmiLevels: wmiMatch.Levels));
                    continue;
                }

                // 2. Otherwise probe DDC/CI via dxva2.dll (never calling GetMonitorCapabilities).
                if (mon.HMonitor != IntPtr.Zero &&
                    Dxva2.GetNumberOfPhysicalMonitorsFromHMONITOR(mon.HMonitor, out uint count) &&
                    count > 0)
                {
                    var physicalMonitors = new Dxva2.PHYSICAL_MONITOR[count];
                    if (Dxva2.GetPhysicalMonitorsFromHMONITOR(mon.HMonitor, count, physicalMonitors))
                    {
                        bool matchedDdc = false;

                        for (int i = 0; i < physicalMonitors.Length; i++)
                        {
                            var handle = physicalMonitors[i].hPhysicalMonitor;
                            var desc = physicalMonitors[i].szPhysicalMonitorDescription;

                            if (Dxva2.GetMonitorBrightness(handle, out uint min, out uint cur, out uint max) && max > min)
                            {
                                externalCounter++;
                                int percent = (int)Math.Round((cur - min) * 100.0 / (max - min));
                                var name = ResolveMonitorName(mon.FriendlyName, desc, mon.IsInternal, externalCounter);

                                result.Add(new MonitorBrightnessItem(
                                    id: !string.IsNullOrEmpty(mon.GdiDeviceName) ? mon.GdiDeviceName : $"DDC_{mon.HMonitor}",
                                    friendlyName: name,
                                    gdiDeviceName: mon.GdiDeviceName,
                                    hMonitor: mon.HMonitor,
                                    isPrimary: mon.IsPrimary,
                                    backendType: BrightnessBackendType.DdcHighLevel,
                                    initialBrightness: percent,
                                    physicalMonitors: physicalMonitors,
                                    physicalHandle: handle,
                                    minValue: min,
                                    maxValue: max));
                                matchedDdc = true;
                                break;
                            }

                            if (Dxva2.GetVCPFeatureAndVCPFeatureReply(handle, Dxva2.VcpCodeLuminance, out _, out uint vcpCur, out uint vcpMax) && vcpMax > 0)
                            {
                                externalCounter++;
                                int percent = (int)Math.Round(vcpCur * 100.0 / vcpMax);
                                var name = ResolveMonitorName(mon.FriendlyName, desc, mon.IsInternal, externalCounter);

                                result.Add(new MonitorBrightnessItem(
                                    id: !string.IsNullOrEmpty(mon.GdiDeviceName) ? mon.GdiDeviceName : $"DDC_{mon.HMonitor}",
                                    friendlyName: name,
                                    gdiDeviceName: mon.GdiDeviceName,
                                    hMonitor: mon.HMonitor,
                                    isPrimary: mon.IsPrimary,
                                    backendType: BrightnessBackendType.DdcVcp,
                                    initialBrightness: percent,
                                    physicalMonitors: physicalMonitors,
                                    physicalHandle: handle,
                                    minValue: 0,
                                    maxValue: vcpMax));
                                matchedDdc = true;
                                break;
                            }
                        }

                        if (!matchedDdc)
                        {
                            try
                            {
                                Dxva2.DestroyPhysicalMonitors(count, physicalMonitors);
                            }
                            catch
                            {
                                // Ignore cleanup errors on unsupported monitors.
                            }
                        }
                    }
                }
            }

            // Fallback: only expose an unmatched WMI internal panel when no active monitor list exists or an internal display is active.
            if (!result.Any(r => r.BackendType == BrightnessBackendType.Wmi) &&
                (activeMonitors.Count == 0 || activeMonitors.Any(m => m.IsInternal)))
            {
                var unconsumedWmi = wmiEntries.FirstOrDefault(w => !w.Consumed);
                if (unconsumedWmi != null)
                {
                    unconsumedWmi.Consumed = true;
                    result.Insert(0, new MonitorBrightnessItem(
                        id: unconsumedWmi.InstanceName,
                        friendlyName: "内置显示器",
                        gdiDeviceName: string.Empty,
                        hMonitor: IntPtr.Zero,
                        isPrimary: true,
                        initialBrightness: unconsumedWmi.CurrentBrightness,
                        wmiInstanceName: unconsumedWmi.InstanceName,
                        wmiLevels: unconsumedWmi.Levels));
                }
            }

            return result;
        }

        private static List<WmiMonitorEntry> QueryWmiMonitors()
        {
            var list = new List<WmiMonitorEntry>();
            try
            {
                var scope = new ManagementScope(@"\\.\root\wmi");
                scope.Connect();
                using (var searcher = new ManagementObjectSearcher(scope, new ObjectQuery("SELECT InstanceName, CurrentBrightness, Level FROM WmiMonitorBrightness")))
                using (var results = searcher.Get())
                {
                    foreach (ManagementObject obj in results)
                    {
                        using (obj)
                        {
                            var instanceName = obj["InstanceName"] as string;
                            if (string.IsNullOrWhiteSpace(instanceName)) continue;

                            int current = Convert.ToInt32(obj["CurrentBrightness"]);
                            var levels = obj["Level"] as byte[];
                            list.Add(new WmiMonitorEntry
                            {
                                InstanceName = instanceName,
                                CurrentBrightness = current,
                                Levels = levels
                            });
                        }
                    }
                }
            }
            catch (Exception ex)
            {
                System.Diagnostics.Trace.WriteLine($"BrightnessManager QueryWmiMonitors failed: {ex.Message}");
            }

            return list;
        }

        private static WmiMonitorEntry FindMatchingWmiEntry(List<WmiMonitorEntry> wmiEntries, DisplayMonitorInfo mon)
        {
            if (wmiEntries.Count == 0) return null;

            if (!string.IsNullOrWhiteSpace(mon.DevicePath))
            {
                foreach (var entry in wmiEntries)
                {
                    if (entry.Consumed) continue;

                    // WmiMonitorBrightness.InstanceName typically looks like "DISPLAY\BOE0912\4&12345&0&UID8388688_0"
                    var hardwareKey = ExtractWmiHardwareSegment(entry.InstanceName);
                    if (!string.IsNullOrEmpty(hardwareKey) &&
                        mon.DevicePath.IndexOf(hardwareKey, StringComparison.OrdinalIgnoreCase) >= 0)
                    {
                        return entry;
                    }
                }
            }

            if (mon.IsInternal)
            {
                return wmiEntries.FirstOrDefault(w => !w.Consumed);
            }

            return null;
        }

        private static string ExtractWmiHardwareSegment(string instanceName)
        {
            if (string.IsNullOrWhiteSpace(instanceName)) return null;
            var parts = instanceName.Split('\\');
            return parts.Length >= 2 ? parts[1] : null;
        }

        private static string ResolveMonitorName(string displayConfigName, string physicalDesc, bool isInternal, int index)
        {
            if (!string.IsNullOrWhiteSpace(displayConfigName))
            {
                return displayConfigName.Trim();
            }

            if (!string.IsNullOrWhiteSpace(physicalDesc))
            {
                var trimmed = physicalDesc.Trim();
                if (!string.Equals(trimmed, "Generic PnP Monitor", StringComparison.OrdinalIgnoreCase) &&
                    !string.Equals(trimmed, "通用即插即用监视器", StringComparison.OrdinalIgnoreCase))
                {
                    return trimmed;
                }
            }

            return isInternal ? "内置显示器" : $"显示器 {index}";
        }

        public void Dispose()
        {
            if (_disposed) return;
            _disposed = true;

            if (_initialized)
            {
                SystemEvents.DisplaySettingsChanged -= OnDisplaySettingsChanged;
            }

            _displayChangedDebounceTimer.Dispose();

            List<MonitorBrightnessItem> oldMonitors;
            lock (_snapshotLock)
            {
                oldMonitors = _monitors;
                _monitors = new List<MonitorBrightnessItem>();
            }

            foreach (var item in oldMonitors)
            {
                item.BrightnessChanged -= OnItemBrightnessChanged;
                item.Dispose();
            }

            _refreshLock.Dispose();
        }
    }
}
