using System;
using System.Collections.Generic;
using System.Runtime.InteropServices;

namespace EarTrumpet.Interop
{
    internal sealed class DisplayMonitorInfo
    {
        public IntPtr HMonitor { get; set; }
        public string GdiDeviceName { get; set; }
        public bool IsPrimary { get; set; }
        public string FriendlyName { get; set; }
        public string DevicePath { get; set; }
        public bool IsInternal { get; set; }
    }

    internal static class DisplayConfig
    {
        private const uint MONITOR_DEFAULTTONEAREST = 0x00000002;
        private const uint MONITORINFOF_PRIMARY = 0x00000001;
        private const uint QDC_ONLY_ACTIVE_PATHS = 0x00000002;

        private const int DISPLAYCONFIG_DEVICE_INFO_GET_SOURCE_NAME = 1;
        private const int DISPLAYCONFIG_DEVICE_INFO_GET_TARGET_NAME = 2;

        private const uint DISPLAYCONFIG_OUTPUT_TECHNOLOGY_LVDS = 6;
        private const uint DISPLAYCONFIG_OUTPUT_TECHNOLOGY_DISPLAYPORT_EMBEDDED = 11;
        private const uint DISPLAYCONFIG_OUTPUT_TECHNOLOGY_UDI_EMBEDDED = 13;
        private const uint DISPLAYCONFIG_OUTPUT_TECHNOLOGY_INTERNAL = 0x80000000;

        private delegate bool MonitorEnumProc(IntPtr hMonitor, IntPtr hdcMonitor, ref RECT lprcMonitor, IntPtr dwData);

        [StructLayout(LayoutKind.Sequential, CharSet = CharSet.Unicode)]
        public struct MONITORINFOEX
        {
            public int cbSize;
            public RECT rcMonitor;
            public RECT rcWork;
            public uint dwFlags;
            [MarshalAs(UnmanagedType.ByValTStr, SizeConst = 32)]
            public string szDevice;
        }

        [StructLayout(LayoutKind.Sequential)]
        public struct LUID
        {
            public uint LowPart;
            public int HighPart;
        }

        [StructLayout(LayoutKind.Sequential)]
        public struct DISPLAYCONFIG_RATIONAL
        {
            public uint Numerator;
            public uint Denominator;
        }

        [StructLayout(LayoutKind.Sequential)]
        public struct DISPLAYCONFIG_PATH_SOURCE_INFO
        {
            public LUID adapterId;
            public uint id;
            public uint modeInfoIdx;
            public uint statusFlags;
        }

        [StructLayout(LayoutKind.Sequential)]
        public struct DISPLAYCONFIG_PATH_TARGET_INFO
        {
            public LUID adapterId;
            public uint id;
            public uint modeInfoIdx;
            public uint outputTechnology;
            public uint rotation;
            public uint scaling;
            public DISPLAYCONFIG_RATIONAL refreshRate;
            public uint scanLineOrdering;
            [MarshalAs(UnmanagedType.Bool)]
            public bool targetAvailable;
            public uint statusFlags;
        }

        [StructLayout(LayoutKind.Sequential)]
        public struct DISPLAYCONFIG_PATH_INFO
        {
            public DISPLAYCONFIG_PATH_SOURCE_INFO sourceInfo;
            public DISPLAYCONFIG_PATH_TARGET_INFO targetInfo;
            public uint flags;
        }

        [StructLayout(LayoutKind.Sequential)]
        public struct DISPLAYCONFIG_MODE_INFO
        {
            public uint infoType;
            public uint id;
            public LUID adapterId;
            public uint d0;
            public uint d1;
            public uint d2;
            public uint d3;
            public uint d4;
            public uint d5;
            public uint d6;
            public uint d7;
            public uint d8;
            public uint d9;
            public uint d10;
            public uint d11;
        }

        [StructLayout(LayoutKind.Sequential)]
        public struct DISPLAYCONFIG_DEVICE_INFO_HEADER
        {
            public int type;
            public uint size;
            public LUID adapterId;
            public uint id;
        }

        [StructLayout(LayoutKind.Sequential, CharSet = CharSet.Unicode)]
        public struct DISPLAYCONFIG_SOURCE_DEVICE_NAME
        {
            public DISPLAYCONFIG_DEVICE_INFO_HEADER header;
            [MarshalAs(UnmanagedType.ByValTStr, SizeConst = 32)]
            public string viewGdiDeviceName;
        }

        [StructLayout(LayoutKind.Sequential, CharSet = CharSet.Unicode)]
        public struct DISPLAYCONFIG_TARGET_DEVICE_NAME
        {
            public DISPLAYCONFIG_DEVICE_INFO_HEADER header;
            public uint flags;
            public uint outputTechnology;
            public ushort edidManufactureId;
            public ushort edidProductCodeId;
            public uint connectorInstance;
            [MarshalAs(UnmanagedType.ByValTStr, SizeConst = 64)]
            public string monitorFriendlyDeviceName;
            [MarshalAs(UnmanagedType.ByValTStr, SizeConst = 128)]
            public string monitorDevicePath;
        }

        [DllImport("user32.dll", SetLastError = true)]
        [return: MarshalAs(UnmanagedType.Bool)]
        private static extern bool GetCursorPos(out User32.POINT lpPoint);

        [DllImport("user32.dll")]
        private static extern IntPtr MonitorFromPoint(User32.POINT pt, uint dwFlags);

        [DllImport("user32.dll")]
        [return: MarshalAs(UnmanagedType.Bool)]
        private static extern bool EnumDisplayMonitors(IntPtr hdc, IntPtr lprcClip, MonitorEnumProc lpfnEnum, IntPtr dwData);

        [DllImport("user32.dll", CharSet = CharSet.Unicode, SetLastError = true)]
        [return: MarshalAs(UnmanagedType.Bool)]
        private static extern bool GetMonitorInfoW(IntPtr hMonitor, ref MONITORINFOEX lpmi);

        [DllImport("user32.dll")]
        private static extern int GetDisplayConfigBufferSizes(
            uint flags,
            out uint numPathArrayElements,
            out uint numModeInfoArrayElements);

        [DllImport("user32.dll")]
        private static extern int QueryDisplayConfig(
            uint flags,
            ref uint numPathArrayElements,
            [Out] DISPLAYCONFIG_PATH_INFO[] pathArray,
            ref uint numModeInfoArrayElements,
            [Out] DISPLAYCONFIG_MODE_INFO[] modeInfoArray,
            IntPtr currentTopologyId);

        [DllImport("user32.dll")]
        private static extern int DisplayConfigGetDeviceInfo(ref DISPLAYCONFIG_SOURCE_DEVICE_NAME requestPacket);

        [DllImport("user32.dll")]
        private static extern int DisplayConfigGetDeviceInfo(ref DISPLAYCONFIG_TARGET_DEVICE_NAME requestPacket);

        public static IntPtr GetMonitorHandleAtCursor()
        {
            if (GetCursorPos(out var pt))
            {
                return MonitorFromPoint(pt, MONITOR_DEFAULTTONEAREST);
            }
            return IntPtr.Zero;
        }

        public static List<DisplayMonitorInfo> EnumerateActiveMonitors()
        {
            var result = new List<DisplayMonitorInfo>();
            var configMap = BuildDisplayConfigMap();

            EnumDisplayMonitors(IntPtr.Zero, IntPtr.Zero, (IntPtr hMonitor, IntPtr hdc, ref RECT rect, IntPtr data) =>
            {
                var info = new MONITORINFOEX
                {
                    cbSize = Marshal.SizeOf(typeof(MONITORINFOEX))
                };

                if (GetMonitorInfoW(hMonitor, ref info))
                {
                    var gdiName = info.szDevice ?? string.Empty;
                    var item = new DisplayMonitorInfo
                    {
                        HMonitor = hMonitor,
                        GdiDeviceName = gdiName,
                        IsPrimary = (info.dwFlags & MONITORINFOF_PRIMARY) != 0,
                    };

                    if (configMap.TryGetValue(gdiName, out var cfg))
                    {
                        item.FriendlyName = cfg.FriendlyName;
                        item.DevicePath = cfg.DevicePath;
                        item.IsInternal = cfg.IsInternal;
                    }

                    result.Add(item);
                }

                return true;
            }, IntPtr.Zero);

            return result;
        }

        private sealed class ConfigEntry
        {
            public string FriendlyName;
            public string DevicePath;
            public bool IsInternal;
        }

        private static Dictionary<string, ConfigEntry> BuildDisplayConfigMap()
        {
            var map = new Dictionary<string, ConfigEntry>(StringComparer.OrdinalIgnoreCase);

            try
            {
                uint pathCount;
                uint modeCount;
                if (GetDisplayConfigBufferSizes(QDC_ONLY_ACTIVE_PATHS, out pathCount, out modeCount) != 0 || pathCount == 0)
                {
                    return map;
                }

                var paths = new DISPLAYCONFIG_PATH_INFO[pathCount];
                var modes = new DISPLAYCONFIG_MODE_INFO[modeCount];
                if (QueryDisplayConfig(QDC_ONLY_ACTIVE_PATHS, ref pathCount, paths, ref modeCount, modes, IntPtr.Zero) != 0)
                {
                    return map;
                }

                for (int i = 0; i < pathCount; i++)
                {
                    var path = paths[i];
                    var sourceName = new DISPLAYCONFIG_SOURCE_DEVICE_NAME
                    {
                        header = new DISPLAYCONFIG_DEVICE_INFO_HEADER
                        {
                            type = DISPLAYCONFIG_DEVICE_INFO_GET_SOURCE_NAME,
                            size = (uint)Marshal.SizeOf(typeof(DISPLAYCONFIG_SOURCE_DEVICE_NAME)),
                            adapterId = path.sourceInfo.adapterId,
                            id = path.sourceInfo.id
                        }
                    };

                    if (DisplayConfigGetDeviceInfo(ref sourceName) != 0 || string.IsNullOrWhiteSpace(sourceName.viewGdiDeviceName))
                    {
                        continue;
                    }

                    var targetName = new DISPLAYCONFIG_TARGET_DEVICE_NAME
                    {
                        header = new DISPLAYCONFIG_DEVICE_INFO_HEADER
                        {
                            type = DISPLAYCONFIG_DEVICE_INFO_GET_TARGET_NAME,
                            size = (uint)Marshal.SizeOf(typeof(DISPLAYCONFIG_TARGET_DEVICE_NAME)),
                            adapterId = path.targetInfo.adapterId,
                            id = path.targetInfo.id
                        }
                    };

                    if (DisplayConfigGetDeviceInfo(ref targetName) != 0)
                    {
                        continue;
                    }

                    var tech = targetName.outputTechnology;
                    bool isInternal =
                        tech == DISPLAYCONFIG_OUTPUT_TECHNOLOGY_INTERNAL ||
                        tech == DISPLAYCONFIG_OUTPUT_TECHNOLOGY_DISPLAYPORT_EMBEDDED ||
                        tech == DISPLAYCONFIG_OUTPUT_TECHNOLOGY_UDI_EMBEDDED ||
                        tech == DISPLAYCONFIG_OUTPUT_TECHNOLOGY_LVDS;

                    if (!map.ContainsKey(sourceName.viewGdiDeviceName))
                    {
                        map[sourceName.viewGdiDeviceName] = new ConfigEntry
                        {
                            FriendlyName = targetName.monitorFriendlyDeviceName?.Trim(),
                            DevicePath = targetName.monitorDevicePath?.Trim(),
                            IsInternal = isInternal
                        };
                    }
                }
            }
            catch
            {
                // Ignore DisplayConfig failures and fall back to generic monitor names.
            }

            return map;
        }
    }
}
