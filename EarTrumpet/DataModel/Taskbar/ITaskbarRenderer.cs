using System;
using System.Collections.Generic;

namespace EarTrumpet.DataModel.Taskbar
{
    public enum TaskbarEngineKind
    {
        None = 0,
        Swca = 1,
        XamlTap = 2,
        SwcaFallback = 3
    }

    public interface ITaskbarRenderer : IDisposable
    {
        TaskbarEngineKind EngineKind { get; }
        string StatusText { get; }

        bool Initialize();
        void Apply(IntPtr taskbarHwnd, TaskbarRuleConfig rule, int blurRadius, bool isPrimaryTaskbar);
        void Restore(IntPtr taskbarHwnd, bool isPrimaryTaskbar);
        void RestoreAll(IEnumerable<TaskbarWindowInfo> taskbars);
    }
}
