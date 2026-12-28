using System;
using System.Diagnostics;
using System.IO;
using System.Runtime.InteropServices;

namespace ZapretTray.Core
{
    // Owned by one worker. The UI only sets a volatile cancellation flag.
    // Keep the job through the probe: PowerShell can exit before its descendants.
    public sealed class EngineAttempt : IDisposable
    {
        public const int DefaultLimitMs = 120000;
        private readonly Func<bool> _cancel;
        private readonly Func<long> _elapsed;
        private readonly int _limitMs;
        private IntPtr _job;
        public bool TimedOut { get; private set; }
        public bool Cancelled { get; private set; }

        public EngineAttempt(Func<bool> cancel, int limitMs = DefaultLimitMs, Func<long> elapsed = null)
        {
            _cancel = cancel;
            _limitMs = limitMs;
            Stopwatch watch = Stopwatch.StartNew();
            long origin = elapsed == null ? 0 : elapsed();
            _elapsed = elapsed == null ? (Func<long>)(() => watch.ElapsedMilliseconds) : () => elapsed() - origin;
        }

        public bool StopRequested()
        {
            if (!Cancelled && _cancel != null) Cancelled = _cancel();
            if (!Cancelled && _elapsed() >= _limitMs) TimedOut = true;
            return Cancelled || TimedOut;
        }

        internal void Attach(Process process)
        {
            _job = CreateJobObject(IntPtr.Zero, null);
            if (_job != IntPtr.Zero && !AssignProcessToJobObject(_job, process.Handle))
            {
                CloseHandle(_job);
                _job = IntPtr.Zero;
            }
        }

        internal void StopTree(Process process)
        {
            if (_job != IntPtr.Zero && TerminateJobObject(_job, 1)) return;
            if (process.HasExited) return;
            // Some hosts prohibit nested jobs. Target only our wrapper PID.
            try
            {
                ProcessStartInfo info = new ProcessStartInfo(Path.Combine(Environment.SystemDirectory, "taskkill.exe"),
                    "/PID " + process.Id + " /T /F");
                info.UseShellExecute = false;
                info.CreateNoWindow = true;
                using (Process killer = Process.Start(info))
                    if (!killer.WaitForExit(2000)) killer.Kill();
            }
            finally
            {
                if (!process.HasExited) process.Kill();
            }
        }

        public void Dispose()
        {
            if (_job == IntPtr.Zero) return;
            if (Cancelled || TimedOut) TerminateJobObject(_job, 1);
            CloseHandle(_job);
            _job = IntPtr.Zero;
        }

        [DllImport("kernel32.dll", CharSet = CharSet.Unicode)]
        private static extern IntPtr CreateJobObject(IntPtr attributes, string name);
        [DllImport("kernel32.dll")]
        private static extern bool AssignProcessToJobObject(IntPtr job, IntPtr process);
        [DllImport("kernel32.dll")]
        private static extern bool TerminateJobObject(IntPtr job, uint exitCode);
        [DllImport("kernel32.dll")]
        private static extern bool CloseHandle(IntPtr handle);
    }
}
