using System;
using System.Collections.Generic;
using System.Globalization;
using System.Linq;

namespace EarTrumpet.DataModel.Taskbar
{
    public enum TaskbarAppearanceMode
    {
        Normal = 0,
        Opaque = 1,
        Clear = 2,
        Blur = 3,
        Acrylic = 4
    }

    public enum TaskbarDynamicState
    {
        Desktop = 0,
        VisibleWindow = 1,
        MaximizedWindow = 2,
        StartOpened = 3,
        SearchOpened = 4,
        TaskViewOpened = 5,
        BatterySaver = 6
    }

    [Serializable]
    public class TaskbarRuleConfig
    {
        public bool Enabled { get; set; }
        public TaskbarAppearanceMode Mode { get; set; } = TaskbarAppearanceMode.Clear;
        public string AccentColorHex { get; set; } = "#00000000";
        public bool ShowTaskbarBorder { get; set; }
        public bool ShowAeroPeekButton { get; set; } = true;

        public TaskbarRuleConfig Clone()
        {
            return (TaskbarRuleConfig)MemberwiseClone();
        }
    }

    [Serializable]
    public class TaskbarTransparencySettings
    {
        public static readonly string[] DefaultIgnoredProcesses =
        {
            "wallpaper32",
            "wallpaper64",
            "Lively",
            "ToneLux"
        };

        public bool IsEnabled { get; set; } = true;
        public bool PerMonitorEvaluation { get; set; } = true;
        public int BlurRadius { get; set; } = 12;
        public bool RestoreOnExit { get; set; } = true;

        public TaskbarRuleConfig Desktop { get; set; }
        public TaskbarRuleConfig VisibleWindow { get; set; }
        public TaskbarRuleConfig MaximizedWindow { get; set; }
        public TaskbarRuleConfig StartOpened { get; set; }
        public TaskbarRuleConfig SearchOpened { get; set; }
        public TaskbarRuleConfig TaskViewOpened { get; set; }
        public TaskbarRuleConfig BatterySaver { get; set; }

        // Keep null by default so XmlSerializer does not append duplicates during deserialization.
        public List<string> IgnoredProcessNames { get; set; }

        public static TaskbarTransparencySettings CreateDefault()
        {
            var settings = new TaskbarTransparencySettings
            {
                IsEnabled = true,
                PerMonitorEvaluation = true,
                BlurRadius = 12,
                RestoreOnExit = true,
                IgnoredProcessNames = new List<string>(DefaultIgnoredProcesses)
            };
            return settings.Normalize();
        }

        public TaskbarTransparencySettings Normalize()
        {
            if (BlurRadius < 0) BlurRadius = 0;
            if (BlurRadius > 40) BlurRadius = 40;

            Desktop = EnsureRule(Desktop, enabled: true, TaskbarAppearanceMode.Clear, "#00000000", showBorder: false, showPeek: true);
            Desktop.Enabled = true;

            VisibleWindow = EnsureRule(VisibleWindow, enabled: false, TaskbarAppearanceMode.Acrylic, "#66202020", showBorder: true, showPeek: true);
            MaximizedWindow = EnsureRule(MaximizedWindow, enabled: false, TaskbarAppearanceMode.Acrylic, "#B31C1C1C", showBorder: true, showPeek: true);
            StartOpened = EnsureRule(StartOpened, enabled: false, TaskbarAppearanceMode.Normal, "#CC202020", showBorder: true, showPeek: true);
            SearchOpened = EnsureRule(SearchOpened, enabled: false, TaskbarAppearanceMode.Normal, "#CC202020", showBorder: true, showPeek: true);
            TaskViewOpened = EnsureRule(TaskViewOpened, enabled: true, TaskbarAppearanceMode.Normal, "#CC202020", showBorder: true, showPeek: true);
            BatterySaver = EnsureRule(BatterySaver, enabled: false, TaskbarAppearanceMode.Opaque, "#FF1C1C1C", showBorder: true, showPeek: true);

            if (IgnoredProcessNames == null)
            {
                IgnoredProcessNames = new List<string>(DefaultIgnoredProcesses);
            }
            else
            {
                var seen = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
                var cleaned = new List<string>();
                foreach (var entry in IgnoredProcessNames)
                {
                    var trimmed = (entry ?? string.Empty).Trim();
                    if (trimmed.EndsWith(".exe", StringComparison.OrdinalIgnoreCase))
                    {
                        trimmed = trimmed.Substring(0, trimmed.Length - 4).Trim();
                    }
                    if (!string.IsNullOrEmpty(trimmed) && seen.Add(trimmed))
                    {
                        cleaned.Add(trimmed);
                    }
                }
                IgnoredProcessNames = cleaned;
            }

            return this;
        }

        public TaskbarTransparencySettings Clone()
        {
            Normalize();
            return new TaskbarTransparencySettings
            {
                IsEnabled = IsEnabled,
                PerMonitorEvaluation = PerMonitorEvaluation,
                BlurRadius = BlurRadius,
                RestoreOnExit = RestoreOnExit,
                Desktop = Desktop.Clone(),
                VisibleWindow = VisibleWindow.Clone(),
                MaximizedWindow = MaximizedWindow.Clone(),
                StartOpened = StartOpened.Clone(),
                SearchOpened = SearchOpened.Clone(),
                TaskViewOpened = TaskViewOpened.Clone(),
                BatterySaver = BatterySaver.Clone(),
                IgnoredProcessNames = new List<string>(IgnoredProcessNames)
            };
        }

        public TaskbarRuleConfig GetRule(TaskbarDynamicState state)
        {
            switch (state)
            {
                case TaskbarDynamicState.VisibleWindow: return VisibleWindow;
                case TaskbarDynamicState.MaximizedWindow: return MaximizedWindow;
                case TaskbarDynamicState.StartOpened: return StartOpened;
                case TaskbarDynamicState.SearchOpened: return SearchOpened;
                case TaskbarDynamicState.TaskViewOpened: return TaskViewOpened;
                case TaskbarDynamicState.BatterySaver: return BatterySaver;
                default: return Desktop;
            }
        }

        public static bool ParseArgbHex(string hex, out byte a, out byte r, out byte g, out byte b)
        {
            a = 0;
            r = 0;
            g = 0;
            b = 0;

            if (string.IsNullOrWhiteSpace(hex))
            {
                return false;
            }

            var s = hex.Trim();
            if (s.StartsWith("#", StringComparison.Ordinal))
            {
                s = s.Substring(1);
            }

            if (s.Length == 6 && uint.TryParse(s, NumberStyles.HexNumber, CultureInfo.InvariantCulture, out uint rgb))
            {
                a = 255;
                r = (byte)((rgb >> 16) & 0xFF);
                g = (byte)((rgb >> 8) & 0xFF);
                b = (byte)(rgb & 0xFF);
                return true;
            }

            if (s.Length == 8 && uint.TryParse(s, NumberStyles.HexNumber, CultureInfo.InvariantCulture, out uint argb))
            {
                a = (byte)((argb >> 24) & 0xFF);
                r = (byte)((argb >> 16) & 0xFF);
                g = (byte)((argb >> 8) & 0xFF);
                b = (byte)(argb & 0xFF);
                return true;
            }

            return false;
        }

        public static string FormatArgbHex(byte a, byte r, byte g, byte b)
        {
            return $"#{a:X2}{r:X2}{g:X2}{b:X2}";
        }

        public static uint ToAbgr(byte a, byte r, byte g, byte b)
        {
            return ((uint)a << 24) | ((uint)b << 16) | ((uint)g << 8) | r;
        }

        private static TaskbarRuleConfig EnsureRule(
            TaskbarRuleConfig existing,
            bool enabled,
            TaskbarAppearanceMode mode,
            string hex,
            bool showBorder,
            bool showPeek)
        {
            if (existing == null)
            {
                return new TaskbarRuleConfig
                {
                    Enabled = enabled,
                    Mode = mode,
                    AccentColorHex = hex,
                    ShowTaskbarBorder = showBorder,
                    ShowAeroPeekButton = showPeek
                };
            }

            if (!ParseArgbHex(existing.AccentColorHex, out byte a, out byte r, out byte g, out byte b))
            {
                existing.AccentColorHex = hex;
            }
            else
            {
                existing.AccentColorHex = FormatArgbHex(a, r, g, b);
            }

            return existing;
        }
    }
}
