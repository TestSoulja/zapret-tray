using System;
using System.Diagnostics;
using System.IO;
using System.Text;
using System.Xml;

namespace ZapretTray.Core
{
    public enum AutostartState
    {
        Disabled,
        Enabled,
        OtherPath,
        Unknown
    }

    public sealed class AutostartStatus
    {
        public AutostartState State { get; set; }
        public string TaskName { get; set; }
        public string TaskExecutePath { get; set; }
        public string TaskArguments { get; set; }
        public string TaskRunLevel { get; set; }
        public string Trigger { get; set; }
        public string CurrentExePath { get; set; }
        public string Message { get; set; }

        public AutostartStatus()
        {
            State = AutostartState.Unknown;
            TaskName = "";
            TaskExecutePath = "";
            TaskArguments = "";
            TaskRunLevel = "";
            Trigger = "";
            CurrentExePath = "";
            Message = "";
        }
    }

    public sealed class ScheduledTaskInfo
    {
        public bool Available { get; set; }
        public bool Exists { get; set; }
        public string Execute { get; set; }
        public string Arguments { get; set; }
        public string RunLevel { get; set; }
        public string Trigger { get; set; }
        public string Error { get; set; }

        public ScheduledTaskInfo()
        {
            Available = true;
            Execute = "";
            Arguments = "";
            RunLevel = "";
            Trigger = "";
            Error = "";
        }
    }

    /// <summary>Абстракция планировщика задач: в тестах подменяется фейком, реальный системный планировщик не трогается.</summary>
    public interface IScheduledTaskManager
    {
        ScheduledTaskInfo Query(string taskName);
        void CreateLogonTask(string taskName, string exePath, string arguments, bool highest);
        void Delete(string taskName);
    }

    public sealed class SchTasksResult
    {
        public int ExitCode { get; set; }
        public string StdOut { get; set; }
        public string StdErr { get; set; }
        public string LaunchError { get; set; }

        public SchTasksResult()
        {
            StdOut = "";
            StdErr = "";
            LaunchError = "";
        }
    }

    public interface ISchTasksRunner
    {
        SchTasksResult Run(string arguments);
    }

    /// <summary>Запуск системного schtasks.exe без shell, с таймаутом и захватом вывода.</summary>
    public sealed class SchTasksRunner : ISchTasksRunner
    {
        public const int DefaultTimeoutMs = 30000;
        private readonly string _exePath;
        private readonly int _timeoutMs;

        public SchTasksRunner() : this(null, DefaultTimeoutMs) { }

        public SchTasksRunner(string exePath, int timeoutMs)
        {
            if (string.IsNullOrEmpty(exePath))
            {
                string systemRoot = Environment.GetEnvironmentVariable("SystemRoot");
                if (string.IsNullOrEmpty(systemRoot)) systemRoot = @"C:\Windows";
                exePath = Path.Combine(systemRoot, @"System32\schtasks.exe");
            }
            _exePath = exePath;
            _timeoutMs = timeoutMs > 0 ? timeoutMs : DefaultTimeoutMs;
        }

        private int Remaining(Stopwatch elapsed)
        {
            return (int)Math.Max(0L, _timeoutMs - elapsed.ElapsedMilliseconds);
        }

        private static System.Threading.Tasks.Task<string> Drain(StreamReader reader)
        {
            var task = reader.ReadToEndAsync();
            // The owner can time out before a descendant closes an inherited pipe.
            task.ContinueWith(t => { t.Exception.Handle(ex => true); },
                System.Threading.Tasks.TaskContinuationOptions.OnlyOnFaulted);
            return task;
        }

        public SchTasksResult Run(string arguments)
        {
            SchTasksResult result = new SchTasksResult();
            try
            {
                if (!File.Exists(_exePath))
                {
                    result.ExitCode = -1;
                    result.LaunchError = Strings.AutostartSchTasksMissingFormat.Replace("{0}", _exePath);
                    return result;
                }
                Stopwatch deadline = Stopwatch.StartNew();
                ProcessStartInfo info = new ProcessStartInfo();
                info.FileName = _exePath;
                info.Arguments = arguments ?? "";
                info.UseShellExecute = false;
                info.CreateNoWindow = true;
                info.RedirectStandardOutput = true;
                info.RedirectStandardError = true;
                info.StandardOutputEncoding = Encoding.UTF8;
                info.StandardErrorEncoding = Encoding.UTF8;
                using (Process process = new Process())
                {
                    process.StartInfo = info;
                    process.Start();
                    // Both pipes must drain while the child runs. A descendant may keep
                    // a pipe open after the direct child exits, so EOF shares its deadline.
                    using (StreamReader stdout = process.StandardOutput)
                    using (StreamReader stderr = process.StandardError)
                    {
                        var output = Drain(stdout);
                        var errors = Drain(stderr);
                        if (!process.WaitForExit(Remaining(deadline)) || !output.Wait(Remaining(deadline)) ||
                            !errors.Wait(Remaining(deadline)) || deadline.ElapsedMilliseconds >= _timeoutMs)
                        {
                            try { if (!process.HasExited) process.Kill(); }
                            catch (InvalidOperationException) { }
                            catch (System.ComponentModel.Win32Exception ex) { result.StdErr = ex.Message; }
                            result.ExitCode = -1;
                            result.LaunchError = Strings.AutostartTimeout;
                        }
                        else
                        {
                            result.ExitCode = process.ExitCode;
                            result.StdOut = output.Result;
                            result.StdErr = errors.Result;
                        }
                    }
                    return result;
                }
            }
            catch (Exception ex)
            {
                result.ExitCode = -1;
                result.LaunchError = ex.Message ?? "";
                return result;
            }
        }
    }

    /// <summary>Планировщик через schtasks.exe: одна задача «Zapret Tray», ONLOGON, RunLevel Highest, аргумент --chain.</summary>
    public sealed class SchTasksScheduledTaskManager : IScheduledTaskManager
    {
        private readonly ISchTasksRunner _runner;

        public SchTasksScheduledTaskManager() : this(new SchTasksRunner()) { }

        public SchTasksScheduledTaskManager(ISchTasksRunner runner)
        {
            if (runner == null) throw new ArgumentNullException("runner");
            _runner = runner;
        }

        public static string QueryArguments(string taskName)
        {
            return "/Query /TN " + ArgumentQuoter.Quote(taskName ?? "") + " /XML";
        }

        public static string QueryListArguments(string taskName)
        {
            return "/Query /TN " + ArgumentQuoter.Quote(taskName ?? "") + " /FO LIST";
        }

        public static string CreateArguments(string taskName, string exePath, string arguments)
        {
            string taskRun = "\"" + (exePath ?? "") + "\"" + (string.IsNullOrEmpty(arguments) ? "" : " " + arguments);
            return "/Create /TN " + ArgumentQuoter.Quote(taskName ?? "") +
                " /TR " + ArgumentQuoter.Quote(taskRun) +
                " /SC ONLOGON /RL HIGHEST /F";
        }

        public static string DeleteArguments(string taskName)
        {
            return "/Delete /TN " + ArgumentQuoter.Quote(taskName ?? "") + " /F";
        }

        public ScheduledTaskInfo Query(string taskName)
        {
            ScheduledTaskInfo info = new ScheduledTaskInfo();
            SchTasksResult result = _runner.Run(QueryArguments(taskName));
            if (result == null)
            {
                info.Available = false;
                info.Error = Strings.AutostartNoResponse;
                return info;
            }
            if (result.ExitCode == 0)
            {
                info.Available = true;
                info.Exists = true;
                ParseXml(result.StdOut ?? "", info);
                return info;
            }
            if (IsNotFoundOutput(result))
            {
                info.Available = true;
                info.Exists = false;
                return info;
            }
            info.Available = false;
            info.Error = DescribeFailure(result);
            return info;
        }

        // Задача создаётся от имени текущего пользователя (без /RU), с триггером ONLOGON и /RL HIGHEST.
        public void CreateLogonTask(string taskName, string exePath, string arguments, bool highest)
        {
            if (string.IsNullOrEmpty(exePath)) throw new ArgumentException("exePath");
            SchTasksResult result = _runner.Run(CreateArguments(taskName, exePath, arguments));
            if (result == null) throw new InvalidOperationException(Strings.AutostartNoResponse);
            if (result.ExitCode != 0) throw new InvalidOperationException(DescribeFailure(result));
        }

        public void Delete(string taskName)
        {
            SchTasksResult result = _runner.Run(DeleteArguments(taskName));
            if (result == null) throw new InvalidOperationException(Strings.AutostartNoResponse);
            if (result.ExitCode == 0) return;
            if (IsNotFoundOutput(result)) return;
            throw new InvalidOperationException(DescribeFailure(result));
        }

        private static bool IsNotFoundOutput(SchTasksResult result)
        {
            string text = ((result.StdOut ?? "") + "\n" + (result.StdErr ?? "")).ToLowerInvariant();
            if (text.IndexOf("cannot find", StringComparison.Ordinal) >= 0) return true;
            if (text.IndexOf("does not exist", StringComparison.Ordinal) >= 0) return true;
            if (text.IndexOf("не удается найти", StringComparison.Ordinal) >= 0) return true;
            if (text.IndexOf("не удалось найти", StringComparison.Ordinal) >= 0) return true;
            if (text.IndexOf("не существует", StringComparison.Ordinal) >= 0) return true;
            if (text.IndexOf("не найдена", StringComparison.Ordinal) >= 0) return true;
            return false;
        }

        private static string DescribeFailure(SchTasksResult result)
        {
            if (!string.IsNullOrEmpty(result.LaunchError)) return result.LaunchError;
            string detail = ((result.StdErr ?? "") + " " + (result.StdOut ?? "")).Trim();
            if (detail.Length > 400) detail = detail.Substring(0, 400);
            if (detail.Length == 0) return string.Format(Strings.AutostartExitCodeFormat, result.ExitCode);
            return string.Format(Strings.AutostartExitCodeDetailFormat, result.ExitCode, detail);
        }

        private static void ParseXml(string xml, ScheduledTaskInfo info)
        {
            try
            {
                XmlDocument doc = new XmlDocument();
                doc.XmlResolver = null;
                doc.LoadXml(xml);
                info.Execute = FirstText(doc, "Command");
                info.Arguments = FirstText(doc, "Arguments");
                info.RunLevel = FirstText(doc, "RunLevel");
                bool hasLogon = doc.GetElementsByTagName("LogonTrigger").Count > 0;
                info.Trigger = hasLogon ? "LogonTrigger" : "";
            }
            catch (Exception ex)
            {
                info.Available = false;
                info.Error = Strings.AutostartXmlErrorFormat.Replace("{0}", ex.Message ?? "");
            }
        }

        private static string FirstText(XmlDocument doc, string name)
        {
            XmlNodeList nodes = doc.GetElementsByTagName(name);
            if (nodes == null || nodes.Count == 0) return "";
            return (nodes[0].InnerText ?? "").Trim();
        }
    }

    /// <summary>Безопасный планировщик по умолчанию для тестовых/несконфигурированных контроллеров: не запускает schtasks.exe.</summary>
    public sealed class UnavailableScheduledTaskManager : IScheduledTaskManager
    {
        public ScheduledTaskInfo Query(string taskName)
        {
            ScheduledTaskInfo info = new ScheduledTaskInfo();
            info.Available = false;
            info.Error = Strings.AutostartSchedulerUnavailable;
            return info;
        }

        public void CreateLogonTask(string taskName, string exePath, string arguments, bool highest)
        {
            throw new InvalidOperationException(Strings.AutostartSchedulerUnavailable);
        }

        public void Delete(string taskName)
        {
            throw new InvalidOperationException(Strings.AutostartSchedulerUnavailable);
        }
    }

    public interface IAutostartManager
    {
        AutostartStatus GetStatus(bool autoConnectOnStart);
        /// <summary>Создаёт/пересоздаёт задачу для текущего exe. null — успех, иначе понятный текст ошибки.</summary>
        string Enable(bool autoConnectOnStart);
        /// <summary>Удаляет только задачу «Zapret Tray». null — успех, иначе понятный текст ошибки.</summary>
        string Disable();
    }

    /// <summary>
    /// Автозапуск через одну задачу планировщика. Источник истины — сама задача;
    /// никаких ключей Run, папки автозагрузки или служб.
    /// </summary>
    public sealed class AutostartManager : IAutostartManager
    {
        public const string TaskName = "Zapret Tray";
        public const string ChainArgument = "--chain";

        private readonly IScheduledTaskManager _tasks;
        private readonly Func<string> _exePathProvider;

        public AutostartManager(IScheduledTaskManager tasks) : this(tasks, null) { }

        public AutostartManager(IScheduledTaskManager tasks, Func<string> exePathProvider)
        {
            if (tasks == null) throw new ArgumentNullException("tasks");
            _tasks = tasks;
            _exePathProvider = exePathProvider ?? (() => Process.GetCurrentProcess().MainModule.FileName);
        }

        public string CurrentExePath
        {
            get
            {
                try { return Path.GetFullPath((_exePathProvider() ?? "").Trim().Trim('"')); }
                catch (Exception) { return ""; }
            }
        }

        public static bool HasChainArgument(string arguments)
        {
            if (string.IsNullOrEmpty(arguments)) return false;
            string[] parts = arguments.Split(new[] { ' ', '\t', '\r', '\n' }, StringSplitOptions.RemoveEmptyEntries);
            foreach (string part in parts)
            {
                if (string.Equals(part.Trim('"'), ChainArgument, StringComparison.OrdinalIgnoreCase)) return true;
            }
            return false;
        }

        public static bool SamePath(string left, string right)
        {
            if (string.IsNullOrEmpty(left) || string.IsNullOrEmpty(right)) return false;
            try
            {
                string a = Path.GetFullPath(left.Trim().Trim('"'));
                string b = Path.GetFullPath(right.Trim().Trim('"'));
                return string.Equals(a, b, StringComparison.OrdinalIgnoreCase);
            }
            catch (Exception)
            {
                return false;
            }
        }

        public AutostartStatus GetStatus()
        {
            return GetStatus(true);
        }

        public AutostartStatus GetStatus(bool autoConnectOnStart)
        {
            AutostartStatus status = new AutostartStatus();
            status.TaskName = TaskName;
            status.CurrentExePath = CurrentExePath;
            ScheduledTaskInfo info;
            try { info = _tasks.Query(TaskName); }
            catch (Exception ex)
            {
                status.State = AutostartState.Unknown;
                status.Message = string.Format(Strings.AutostartUnknownFormat, ex.Message ?? "");
                return status;
            }
            if (info == null)
            {
                status.State = AutostartState.Unknown;
                status.Message = string.Format(Strings.AutostartUnknownFormat, Strings.AutostartNoResponse);
                return status;
            }
            if (!info.Available)
            {
                status.State = AutostartState.Unknown;
                status.Message = string.Format(Strings.AutostartUnknownFormat,
                    string.IsNullOrEmpty(info.Error) ? Strings.AutostartNoResponse : info.Error);
                return status;
            }
            if (!info.Exists)
            {
                status.State = AutostartState.Disabled;
                status.Message = Strings.AutostartStateDisabled;
                return status;
            }

            status.TaskExecutePath = info.Execute ?? "";
            status.TaskArguments = info.Arguments ?? "";
            status.TaskRunLevel = info.RunLevel ?? "";
            status.Trigger = info.Trigger ?? "";
            bool sameExe = SamePath(info.Execute, status.CurrentExePath);
            bool hasChain = HasChainArgument(info.Arguments);
            string rawArgs = (info.Arguments ?? "").Trim();
            // 0.6.0: задача должна запускать exe либо с --chain (автоподключение включено), либо без аргументов.
            bool modeOk = autoConnectOnStart ? hasChain : rawArgs.Length == 0;
            if (sameExe && modeOk)
            {
                status.State = AutostartState.Enabled;
                status.Message = autoConnectOnStart
                    ? Strings.AutostartStateEnabled
                    : Strings.AutostartStateEnabledPassive;
            }
            else
            {
                status.State = AutostartState.OtherPath;
                if (sameExe)
                {
                    if (autoConnectOnStart)
                    {
                        status.Message = rawArgs.Length == 0
                            ? Strings.AutostartStateMissingChainMessage
                            : string.Format(Strings.AutostartStateOtherArgsFormat, rawArgs);
                    }
                    else
                    {
                        status.Message = hasChain
                            ? Strings.AutostartStateUnexpectedChainMessage
                            : string.Format(Strings.AutostartStateOtherArgsFormat, rawArgs);
                    }
                }
                else
                {
                    status.Message = string.Format(Strings.AutostartStateOtherPathFormat,
                        string.IsNullOrEmpty(info.Execute) ? Strings.ValueNone : info.Execute);
                }
            }
            return status;
        }

        public string Enable()
        {
            return Enable(true);
        }

        public string Enable(bool autoConnectOnStart)
        {
            string exe = CurrentExePath;
            if (string.IsNullOrEmpty(exe) || !File.Exists(exe))
                return Strings.AutostartErrorExeMissing;
            string arguments = autoConnectOnStart ? ChainArgument : "";
            try
            {
                _tasks.CreateLogonTask(TaskName, exe, arguments, true);
            }
            catch (Exception ex)
            {
                return string.Format(Strings.AutostartErrorFormat, ex.Message ?? "");
            }
            AutostartStatus status = GetStatus(autoConnectOnStart);
            if (status.State == AutostartState.Enabled) return null;
            if (status.State == AutostartState.Unknown) return status.Message;
            return string.Format(Strings.AutostartErrorVerifyEnableFormat,
                string.IsNullOrEmpty(status.TaskExecutePath) ? Strings.ValueNone : status.TaskExecutePath);
        }

        public string Disable()
        {
            AutostartStatus before = GetStatus();
            if (before.State == AutostartState.Disabled) return null;
            try
            {
                _tasks.Delete(TaskName);
            }
            catch (Exception ex)
            {
                return string.Format(Strings.AutostartErrorFormat, ex.Message ?? "");
            }
            AutostartStatus after = GetStatus();
            if (after.State == AutostartState.Disabled) return null;
            if (after.State == AutostartState.Unknown) return after.Message;
            return Strings.AutostartErrorVerifyDisable;
        }
    }
}
