using EarTrumpet.Interop;
using System;
using System.Diagnostics;
using System.Management;
using System.Threading;
using System.Threading.Tasks;

namespace EarTrumpet.DataModel.Brightness
{
    public sealed class MonitorBrightnessItem : IDisposable
    {
        private readonly object _ioLock = new object();
        private readonly string _wmiInstanceName;
        private readonly byte[] _wmiLevels;
        private Dxva2.PHYSICAL_MONITOR[] _physicalMonitors;
        private readonly IntPtr _physicalHandle;
        private readonly uint _minValue;
        private readonly uint _maxValue;

        private int _pendingTarget = -1;
        private int _isDraining;
        private bool _disposed;
        private long _lastWriteTicks;

        public string Id { get; }
        public string FriendlyName { get; }
        public string GdiDeviceName { get; }
        public IntPtr HMonitor { get; }
        public bool IsPrimary { get; }
        public BrightnessBackendType BackendType { get; }
        public int CurrentBrightness { get; private set; }

        public event Action<MonitorBrightnessItem, int> BrightnessChanged;

        public MonitorBrightnessItem(
            string id,
            string friendlyName,
            string gdiDeviceName,
            IntPtr hMonitor,
            bool isPrimary,
            int initialBrightness,
            string wmiInstanceName,
            byte[] wmiLevels)
        {
            Id = id;
            FriendlyName = friendlyName;
            GdiDeviceName = gdiDeviceName;
            HMonitor = hMonitor;
            IsPrimary = isPrimary;
            BackendType = BrightnessBackendType.Wmi;
            CurrentBrightness = Clamp(initialBrightness);
            _wmiInstanceName = wmiInstanceName;
            _wmiLevels = wmiLevels;
        }

        internal MonitorBrightnessItem(
            string id,
            string friendlyName,
            string gdiDeviceName,
            IntPtr hMonitor,
            bool isPrimary,
            BrightnessBackendType backendType,
            int initialBrightness,
            Dxva2.PHYSICAL_MONITOR[] physicalMonitors,
            IntPtr physicalHandle,
            uint minValue,
            uint maxValue)
        {
            Id = id;
            FriendlyName = friendlyName;
            GdiDeviceName = gdiDeviceName;
            HMonitor = hMonitor;
            IsPrimary = isPrimary;
            BackendType = backendType;
            CurrentBrightness = Clamp(initialBrightness);
            _physicalMonitors = physicalMonitors;
            _physicalHandle = physicalHandle;
            _minValue = minValue;
            _maxValue = maxValue;
        }

        public void SetBrightness(int percent)
        {
            var clamped = Clamp(percent);
            if (_disposed) return;

            CurrentBrightness = clamped;
            BrightnessChanged?.Invoke(this, clamped);

            Interlocked.Exchange(ref _pendingTarget, clamped);
            if (Interlocked.CompareExchange(ref _isDraining, 1, 0) == 0)
            {
                Task.Run((Action)DrainLoop);
            }
        }

        private void DrainLoop()
        {
            try
            {
                while (true)
                {
                    Thread.Sleep(35);

                    int target = Interlocked.Exchange(ref _pendingTarget, -1);
                    if (target < 0)
                    {
                        break;
                    }

                    WriteToHardware(target);
                }
            }
            finally
            {
                Interlocked.Exchange(ref _isDraining, 0);

                // Check once more to ensure no queued update was missed right before clearing _isDraining.
                if (!_disposed && Volatile.Read(ref _pendingTarget) >= 0 &&
                    Interlocked.CompareExchange(ref _isDraining, 1, 0) == 0)
                {
                    Task.Run((Action)DrainLoop);
                }
            }
        }

        private void WriteToHardware(int percent)
        {
            lock (_ioLock)
            {
                if (_disposed) return;

                try
                {
                    switch (BackendType)
                    {
                        case BrightnessBackendType.Wmi:
                            WriteWmiBrightness(percent);
                            break;
                        case BrightnessBackendType.DdcHighLevel:
                            WriteDdcHighLevel(percent);
                            break;
                        case BrightnessBackendType.DdcVcp:
                            WriteDdcVcp(percent);
                            break;
                    }

                    Interlocked.Exchange(ref _lastWriteTicks, DateTime.UtcNow.Ticks);
                }
                catch (Exception ex)
                {
                    Trace.WriteLine($"MonitorBrightnessItem WriteToHardware failed ({BackendType}): {ex.Message}");
                }
            }
        }

        private void WriteWmiBrightness(int percent)
        {
            if (string.IsNullOrEmpty(_wmiInstanceName)) return;

            byte levelToSet = (byte)percent;
            if (_wmiLevels != null && _wmiLevels.Length > 0)
            {
                byte closest = _wmiLevels[0];
                int minDiff = Math.Abs(closest - percent);
                for (int i = 1; i < _wmiLevels.Length; i++)
                {
                    int diff = Math.Abs(_wmiLevels[i] - percent);
                    if (diff < minDiff)
                    {
                        minDiff = diff;
                        closest = _wmiLevels[i];
                    }
                }
                levelToSet = closest;
            }

            var scope = new ManagementScope(@"\\.\root\wmi");
            scope.Connect();
            using (var searcher = new ManagementObjectSearcher(scope, new ObjectQuery("SELECT * FROM WmiMonitorBrightnessMethods")))
            using (var results = searcher.Get())
            {
                ManagementObject matched = null;
                ManagementObject singleFallback = null;
                int count = 0;

                foreach (ManagementObject obj in results)
                {
                    count++;
                    var inst = obj["InstanceName"] as string;
                    if (string.Equals(inst, _wmiInstanceName, StringComparison.OrdinalIgnoreCase))
                    {
                        matched = obj;
                        if (singleFallback != null)
                        {
                            singleFallback.Dispose();
                            singleFallback = null;
                        }
                        break;
                    }

                    if (count == 1)
                    {
                        singleFallback = obj;
                    }
                    else
                    {
                        obj.Dispose();
                    }
                }

                var target = matched ?? (count == 1 ? singleFallback : null);
                if (target != null)
                {
                    using (target)
                    using (var inParams = target.GetMethodParameters("WmiSetBrightness"))
                    {
                        inParams["Timeout"] = (uint)1;
                        inParams["Brightness"] = levelToSet;
                        target.InvokeMethod("WmiSetBrightness", inParams, null);
                    }
                }
                else
                {
                    singleFallback?.Dispose();
                }
            }
        }

        private void WriteDdcHighLevel(int percent)
        {
            if (_physicalMonitors == null || _physicalMonitors.Length == 0 || _maxValue <= _minValue) return;

            uint raw = _minValue + (uint)Math.Round(percent / 100.0 * (_maxValue - _minValue));
            if (!Dxva2.SetMonitorBrightness(_physicalHandle, raw))
            {
                Thread.Sleep(30);
                if (!Dxva2.SetMonitorBrightness(_physicalHandle, raw))
                {
                    Dxva2.SetVCPFeature(_physicalHandle, Dxva2.VcpCodeLuminance, raw);
                }
            }
        }

        private void WriteDdcVcp(int percent)
        {
            if (_physicalMonitors == null || _physicalMonitors.Length == 0 || _maxValue == 0) return;

            uint raw = (uint)Math.Round(percent / 100.0 * _maxValue);
            if (!Dxva2.SetVCPFeature(_physicalHandle, Dxva2.VcpCodeLuminance, raw))
            {
                Thread.Sleep(30);
                Dxva2.SetVCPFeature(_physicalHandle, Dxva2.VcpCodeLuminance, raw);
            }
        }

        public int? RefreshFromHardware()
        {
            if (_disposed || Volatile.Read(ref _isDraining) == 1)
            {
                return null;
            }

            var elapsed = TimeSpan.FromTicks(DateTime.UtcNow.Ticks - Interlocked.Read(ref _lastWriteTicks));
            if (elapsed.TotalMilliseconds < 400)
            {
                return null;
            }

            lock (_ioLock)
            {
                if (_disposed) return null;

                try
                {
                    int? readPercent = null;
                    switch (BackendType)
                    {
                        case BrightnessBackendType.Wmi:
                            readPercent = ReadWmiBrightness();
                            break;
                        case BrightnessBackendType.DdcHighLevel:
                            if (_physicalMonitors != null && _physicalMonitors.Length > 0 &&
                                Dxva2.GetMonitorBrightness(_physicalHandle, out uint min, out uint cur, out uint max) && max > min)
                            {
                                readPercent = Clamp((int)Math.Round((cur - min) * 100.0 / (max - min)));
                            }
                            break;
                        case BrightnessBackendType.DdcVcp:
                            if (_physicalMonitors != null && _physicalMonitors.Length > 0 &&
                                Dxva2.GetVCPFeatureAndVCPFeatureReply(_physicalHandle, Dxva2.VcpCodeLuminance, out _, out uint vcpCur, out uint vcpMax) && vcpMax > 0)
                            {
                                readPercent = Clamp((int)Math.Round(vcpCur * 100.0 / vcpMax));
                            }
                            break;
                    }

                    if (readPercent.HasValue)
                    {
                        CurrentBrightness = readPercent.Value;
                        return readPercent.Value;
                    }
                }
                catch (Exception ex)
                {
                    Trace.WriteLine($"MonitorBrightnessItem RefreshFromHardware failed ({BackendType}): {ex.Message}");
                }
            }

            return null;
        }

        private int? ReadWmiBrightness()
        {
            if (string.IsNullOrEmpty(_wmiInstanceName)) return null;

            var scope = new ManagementScope(@"\\.\root\wmi");
            scope.Connect();
            using (var searcher = new ManagementObjectSearcher(scope, new ObjectQuery("SELECT InstanceName, CurrentBrightness FROM WmiMonitorBrightness")))
            using (var results = searcher.Get())
            {
                foreach (ManagementObject obj in results)
                {
                    using (obj)
                    {
                        var inst = obj["InstanceName"] as string;
                        if (string.Equals(inst, _wmiInstanceName, StringComparison.OrdinalIgnoreCase))
                        {
                            var curObj = obj["CurrentBrightness"];
                            if (curObj != null)
                            {
                                return Clamp(Convert.ToInt32(curObj));
                            }
                        }
                    }
                }
            }

            return null;
        }

        public void Dispose()
        {
            lock (_ioLock)
            {
                if (_disposed) return;
                _disposed = true;

                if (_physicalMonitors != null && _physicalMonitors.Length > 0)
                {
                    try
                    {
                        Dxva2.DestroyPhysicalMonitors((uint)_physicalMonitors.Length, _physicalMonitors);
                    }
                    catch
                    {
                        // Ignore cleanup failures.
                    }
                    _physicalMonitors = null;
                }
            }
        }

        private static int Clamp(int value)
        {
            if (value < 0) return 0;
            if (value > 100) return 100;
            return value;
        }
    }
}
