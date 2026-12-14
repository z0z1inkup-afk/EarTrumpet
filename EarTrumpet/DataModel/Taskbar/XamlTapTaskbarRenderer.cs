using Newtonsoft.Json;
using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.IO;
using System.IO.Pipes;
using System.Text;

namespace EarTrumpet.DataModel.Taskbar
{
    public sealed class XamlTapTaskbarRenderer : ITaskbarRenderer
    {
        private readonly string _pipeName;
        private Process _hostProcess;
        private NamedPipeClientStream _pipe;
        private StreamWriter _writer;
        private bool _disposed;

        public TaskbarEngineKind EngineKind => TaskbarEngineKind.XamlTap;
        public string StatusText => "运行中 · Windows 11 XAML 引擎";

        public XamlTapTaskbarRenderer()
        {
            _pipeName = $"ToneLux.TaskbarTap.{Process.GetCurrentProcess().Id}";
        }

        public static bool IsHostAvailable()
        {
            string dir = Path.Combine(AppDomain.CurrentDomain.BaseDirectory, "TaskbarTap");
            string hostExe = Path.Combine(dir, "ToneLux.TaskbarHost.x64.exe");
            string tapDll = Path.Combine(dir, "ToneLux.TaskbarTap.x64.dll");
            return File.Exists(hostExe) && File.Exists(tapDll);
        }

        public bool Initialize()
        {
            if (_disposed || !IsHostAvailable())
            {
                return false;
            }

            try
            {
                string dir = Path.Combine(AppDomain.CurrentDomain.BaseDirectory, "TaskbarTap");
                string hostExe = Path.Combine(dir, "ToneLux.TaskbarHost.x64.exe");
                int pid = Process.GetCurrentProcess().Id;

                var startInfo = new ProcessStartInfo
                {
                    FileName = hostExe,
                    Arguments = $"--parent-pid {pid} --pipe {_pipeName}",
                    WorkingDirectory = dir,
                    UseShellExecute = false,
                    CreateNoWindow = true,
                    WindowStyle = ProcessWindowStyle.Hidden
                };

                _hostProcess = Process.Start(startInfo);
                if (_hostProcess == null)
                {
                    return false;
                }

                _pipe = new NamedPipeClientStream(".", _pipeName, PipeDirection.Out);
                _pipe.Connect(2500);
                _writer = new StreamWriter(_pipe, new UTF8Encoding(false)) { AutoFlush = true };

                SendJson(new { cmd = "ping" });
                return true;
            }
            catch (Exception ex)
            {
                Trace.WriteLine($"XamlTapTaskbarRenderer Initialize failed: {ex.Message}");
                Dispose();
                return false;
            }
        }

        public void Apply(IntPtr taskbarHwnd, TaskbarRuleConfig rule, int blurRadius, bool isPrimaryTaskbar)
        {
            if (_disposed || _writer == null || taskbarHwnd == IntPtr.Zero || rule == null)
            {
                return;
            }

            SendJson(new
            {
                cmd = "apply",
                hwnd = taskbarHwnd.ToInt64(),
                mode = (int)rule.Mode,
                argb = rule.AccentColorHex ?? "#00000000",
                border = rule.ShowTaskbarBorder,
                blurRadius = blurRadius
            });
        }

        public void Restore(IntPtr taskbarHwnd, bool isPrimaryTaskbar)
        {
            if (_disposed || _writer == null || taskbarHwnd == IntPtr.Zero)
            {
                return;
            }

            SendJson(new
            {
                cmd = "restore",
                hwnd = taskbarHwnd.ToInt64()
            });
        }

        public void RestoreAll(IEnumerable<TaskbarWindowInfo> taskbars)
        {
            if (_disposed || _writer == null)
            {
                return;
            }

            SendJson(new { cmd = "restore_all" });
        }

        private void SendJson(object payload)
        {
            try
            {
                if (_writer != null && _pipe != null && _pipe.IsConnected)
                {
                    _writer.WriteLine(JsonConvert.SerializeObject(payload));
                }
            }
            catch (Exception ex)
            {
                Trace.WriteLine($"XamlTapTaskbarRenderer SendJson failed: {ex.Message}");
            }
        }

        public void Dispose()
        {
            if (_disposed) return;
            _disposed = true;

            try
            {
                if (_writer != null && _pipe != null && _pipe.IsConnected)
                {
                    _writer.WriteLine("{\"cmd\":\"restore_all\"}");
                }
            }
            catch
            {
                // Ignore pipe errors during shutdown.
            }

            try { _writer?.Dispose(); } catch { }
            try { _pipe?.Dispose(); } catch { }

            if (_hostProcess != null)
            {
                try
                {
                    if (!_hostProcess.HasExited && !_hostProcess.WaitForExit(400))
                    {
                        _hostProcess.Kill();
                    }
                }
                catch
                {
                    // Ignore process cleanup failures.
                }
                _hostProcess.Dispose();
                _hostProcess = null;
            }
        }
    }
}
