using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.IO;
using System.Linq;
using System.Reflection;
using System.Security.Cryptography;
using System.Text;
using System.Threading;

namespace ZapretTray.Core
{
    public static class EngineInfo
    {
        public const string Version = "1.12.0";
        public const string Tag = "v1.12.0";
        public const string Commit = "1c1c14c62b7858fe8189bac96db241290fe5d6a4";
        public const string CommitShort = "1c1c14c";
        // SHA-256 именно вшитого файла: содержимое = v1.12.0 (коммит 1c1c14c), файл с CRLF.
        // У блоба из тега (LF) другой хеш: 794997caf1ca7de9a2220515029dc3b9b3f72de98849b93b92cfe6e7bfd7eeeb.
        public const string ScriptSha256 = "9B1547A556EA0C3E01A75DD246C28C31A19C17A9E637D9F35F43B47CE275F0F1";

        public const string ScriptResourceName = "ZapretTray.fix-discord-media.ps1";
        public const string WrapperResourceName = "ZapretTray.run.ps1";
        public const string NoticesResourceName = "ZapretTray.THIRD-PARTY-NOTICES.txt";
        public const string LicenseResourceName = "ZapretTray.LICENSE.txt";
        public const string AppIconResourceName = "ZapretTray.app.ico";
    }

    public interface IAssetProvider
    {
        byte[] Read(string resourceName);
    }

    public sealed class EmbeddedAssets : IAssetProvider
    {
        private readonly Assembly _assembly;

        public EmbeddedAssets() : this(Assembly.GetExecutingAssembly()) { }

        public EmbeddedAssets(Assembly assembly)
        {
            if (assembly == null) throw new ArgumentNullException("assembly");
            _assembly = assembly;
        }

        public byte[] Read(string resourceName)
        {
            using (Stream stream = _assembly.GetManifestResourceStream(resourceName))
            {
                if (stream == null) throw new InvalidOperationException(string.Format(Strings.EngineResourceMissingFormat, resourceName));
                using (MemoryStream memory = new MemoryStream())
                {
                    stream.CopyTo(memory);
                    return memory.ToArray();
                }
            }
        }

        public string ReadText(string resourceName)
        {
            byte[] bytes = Read(resourceName);
            string text = Encoding.UTF8.GetString(bytes);
            return text.TrimStart('\uFEFF');
        }
    }

    public static class EngineCommands
    {
        // v1.12.0, §2.4: -IgnoreVpn и -NoRestartDiscord сюда не попадают никогда.
        public static List<string> LaunchAlt(string zapretDir, string configName)
        {
            return new List<string>
            {
                "-ZapretDir", zapretDir,
                "-Config", configName,
                "-RestartZapret",
                "-NoPrompt"
            };
        }

        /// <summary>Автоподбор (шаг 2, §2.4): без -Config, с -RestartZapret -NoPrompt.</summary>
        public static List<string> AutoSelect(string zapretDir)
        {
            return new List<string>
            {
                "-ZapretDir", zapretDir,
                "-RestartZapret",
                "-NoPrompt"
            };
        }

        public static List<string> RemovePins()
        {
            return new List<string>
            {
                "-Remove",
                "-RestartDiscord",
                "-NoPrompt"
            };
        }

        /// <summary>
        /// 1.1.0: штатное обновление hosts движком Flowseal (блок пинов Discord-медиа):
        /// только hosts, без запуска/остановки zapret и без перезапуска Discord.
        /// </summary>
        public static List<string> UpdateHosts()
        {
            return new List<string>
            {
                "-NoLaunch",
                "-NoRestartDiscord",
                "-NoPrompt"
            };
        }

        public static string BuildPowerShellCommandLine(string wrapperPath, IList<string> engineArgs)
        {
            StringBuilder sb = new StringBuilder();
            sb.Append("-NoProfile -NonInteractive -ExecutionPolicy Bypass -File ");
            sb.Append(ArgumentQuoter.Quote(wrapperPath));
            if (engineArgs != null)
            {
                foreach (string arg in engineArgs)
                {
                    sb.Append(' ');
                    sb.Append(ArgumentQuoter.Quote(arg));
                }
            }
            return sb.ToString();
        }
    }

    /// <summary>Квотирование аргументов по правилам CommandLineToArgvW (Windows).</summary>
    public static class ArgumentQuoter
    {
        public static string Quote(string arg)
        {
            if (arg == null) return "\"\"";
            if (arg.Length == 0) return "\"\"";

            bool needsQuotes = false;
            for (int i = 0; i < arg.Length; i++)
            {
                char c = arg[i];
                if (c == ' ' || c == '\t' || c == '\n' || c == '\v' || c == '"')
                {
                    needsQuotes = true;
                    break;
                }
            }
            if (!needsQuotes) return arg;

            StringBuilder sb = new StringBuilder();
            sb.Append('"');
            int backslashes = 0;
            for (int i = 0; i < arg.Length; i++)
            {
                char c = arg[i];
                if (c == '\\')
                {
                    backslashes++;
                }
                else if (c == '"')
                {
                    sb.Append('\\', backslashes * 2 + 1);
                    sb.Append('"');
                    backslashes = 0;
                }
                else
                {
                    if (backslashes > 0)
                    {
                        sb.Append('\\', backslashes);
                        backslashes = 0;
                    }
                    sb.Append(c);
                }
            }
            if (backslashes > 0) sb.Append('\\', backslashes * 2);
            sb.Append('"');
            return sb.ToString();
        }

        public static string Join(IEnumerable<string> args)
        {
            if (args == null) return "";
            return string.Join(" ", args.Select(Quote).ToArray());
        }
    }

    public sealed class EngineRunResult
    {
        public bool Started { get; set; }
        public int ExitCode { get; set; }
        public string Output { get; set; }
        public string ErrorOutput { get; set; }
        public string LogPath { get; set; }
        public string LaunchError { get; set; }
        public string CommandLine { get; set; }
        public string ScriptSha256 { get; set; }
        public List<string> Arguments { get; set; }
        public DateTime StartedAtUtc { get; set; }
        public DateTime FinishedAtUtc { get; set; }
        public long DurationMilliseconds { get; set; }

        public EngineRunResult()
        {
            ExitCode = -1;
            Output = "";
            ErrorOutput = "";
            LogPath = "";
            LaunchError = "";
            CommandLine = "";
            ScriptSha256 = "";
            Arguments = new List<string>();
        }
    }

    public interface IEngineHost
    {
        string LogDirectory { get; }
        string GetLatestEngineLogPath();
        EngineRunResult Run(IList<string> engineArgs, Action<string> onLine, EngineAttempt attempt = null);
    }

    public static class LogFiles
    {
        private static readonly object AppLogGate = new object();

        public static string CreateEngineLogPath(string logDir, DateTime localNow)
        {
            Directory.CreateDirectory(logDir);
            string stamp = localNow.ToString("yyyyMMdd-HHmmss");
            string path = Path.Combine(logDir, "engine-" + stamp + ".log");
            int suffix = 2;
            while (File.Exists(path))
            {
                path = Path.Combine(logDir, "engine-" + stamp + "-" + suffix.ToString() + ".log");
                suffix++;
            }
            return path;
        }

        public static void RotateEngineLogs(string logDir, int keep)
        {
            try
            {
                if (string.IsNullOrEmpty(logDir) || !Directory.Exists(logDir)) return;
                List<string> files = Directory.GetFiles(logDir, "engine-*.log")
                    .OrderByDescending(f => File.GetLastWriteTimeUtc(f))
                    .ThenByDescending(f => Path.GetFileName(f), StringComparer.OrdinalIgnoreCase)
                    .ToList();
                for (int i = Math.Max(0, keep); i < files.Count; i++)
                {
                    try { File.Delete(files[i]); }
                    catch (Exception) { }
                }
            }
            catch (Exception)
            {
                // Ротация не должна ломать запуск движка.
            }
        }

        public static string GetLatestEngineLog(string logDir)
        {
            try
            {
                if (string.IsNullOrEmpty(logDir) || !Directory.Exists(logDir)) return "";
                return Directory.GetFiles(logDir, "engine-*.log")
                    .OrderByDescending(f => File.GetLastWriteTimeUtc(f))
                    .ThenByDescending(f => Path.GetFileName(f), StringComparer.OrdinalIgnoreCase)
                    .FirstOrDefault() ?? "";
            }
            catch (Exception)
            {
                return "";
            }
        }

        public static void AppendAppLog(string logDir, string message, long maxBytes = 512 * 1024)
        {
            try
            {
                if (string.IsNullOrEmpty(logDir)) return;
                lock (AppLogGate)
                {
                    Directory.CreateDirectory(logDir);
                    string path = Path.Combine(logDir, "app.log");
                    if (File.Exists(path) && new FileInfo(path).Length >= maxBytes)
                    {
                        string backup = path + ".1";
                        try { if (File.Exists(backup)) File.Delete(backup); }
                        catch (Exception) { }
                        try { File.Move(path, backup); }
                        catch (Exception) { }
                    }
                    string line = "[" + DateTime.Now.ToString("yyyy-MM-dd HH:mm:ss") + "] " + (message ?? "") + "\r\n";
                    File.AppendAllText(path, line, new UTF8Encoding(false));
                }
            }
            catch (Exception)
            {
                // Лог приложения не должен мешать работе трея.
            }
        }
    }

    public sealed class EngineHost : IEngineHost
    {
        private sealed class EnginePaths
        {
            public string EngineDirectory;
            public string ScriptPath;
            public string WrapperPath;
            public string ScriptSha256;
        }

        private readonly string _localAppData;
        private readonly IAssetProvider _assets;
        private readonly string _powershellPath;
        private readonly Func<DateTime> _utcNow;

        public string LogDirectory { get; private set; }

        public EngineHost(string localAppData, IAssetProvider assets = null, string powershellPath = null, Func<DateTime> utcNow = null)
        {
            if (string.IsNullOrEmpty(localAppData)) throw new ArgumentException("localAppData");
            _localAppData = localAppData;
            _assets = assets ?? new EmbeddedAssets();
            string systemRoot = Environment.GetEnvironmentVariable("SystemRoot");
            if (string.IsNullOrEmpty(systemRoot)) systemRoot = @"C:\Windows";
            _powershellPath = powershellPath ?? Path.Combine(systemRoot, @"System32\WindowsPowerShell\v1.0\powershell.exe");
            _utcNow = utcNow ?? (() => DateTime.UtcNow);
            LogDirectory = Path.Combine(localAppData, "ZapretTray", "logs");
        }

        public string GetLatestEngineLogPath()
        {
            return LogFiles.GetLatestEngineLog(LogDirectory);
        }

        public static string Sha256Hex(byte[] bytes)
        {
            using (SHA256 sha = SHA256.Create())
            {
                byte[] hash = sha.ComputeHash(bytes ?? new byte[0]);
                return BitConverter.ToString(hash).Replace("-", "").ToUpperInvariant();
            }
        }

        public string GetEngineDirectory()
        {
            byte[] scriptBytes = _assets.Read(EngineInfo.ScriptResourceName);
            string hash = Sha256Hex(scriptBytes);
            string folder = EngineInfo.Version + "-" + hash.Substring(0, 8).ToLowerInvariant();
            return Path.Combine(Path.Combine(Path.Combine(_localAppData, "ZapretTray"), "engine"), folder);
        }

        private EnginePaths Prepare()
        {
            byte[] scriptBytes = _assets.Read(EngineInfo.ScriptResourceName);
            byte[] wrapperBytes = _assets.Read(EngineInfo.WrapperResourceName);
            string scriptHash = Sha256Hex(scriptBytes);
            string wrapperHash = Sha256Hex(wrapperBytes);

            string engineDir = Path.Combine(Path.Combine(Path.Combine(_localAppData, "ZapretTray"), "engine"),
                EngineInfo.Version + "-" + scriptHash.Substring(0, 8).ToLowerInvariant());
            Directory.CreateDirectory(engineDir);

            EnginePaths paths = new EnginePaths();
            paths.EngineDirectory = engineDir;
            paths.ScriptPath = Path.Combine(engineDir, "fix-discord-media.ps1");
            paths.WrapperPath = Path.Combine(engineDir, "run.ps1");
            paths.ScriptSha256 = scriptHash;

            EnsureFile(paths.ScriptPath, scriptBytes, scriptHash);
            EnsureFile(paths.WrapperPath, wrapperBytes, wrapperHash);
            return paths;
        }

        private static void EnsureFile(string path, byte[] expectedBytes, string expectedHash)
        {
            if (File.Exists(path))
            {
                try
                {
                    byte[] current = File.ReadAllBytes(path);
                    if (string.Equals(Sha256Hex(current), expectedHash, StringComparison.OrdinalIgnoreCase)) return;
                }
                catch (Exception)
                {
                    // Перезапишем ниже.
                }
            }

            string temp = path + ".tmp-" + Guid.NewGuid().ToString("N");
            try
            {
                File.WriteAllBytes(temp, expectedBytes);
                if (File.Exists(path))
                {
                    try { File.Replace(temp, path, null, true); }
                    catch (Exception)
                    {
                        File.Delete(path);
                        File.Move(temp, path);
                    }
                }
                else
                {
                    File.Move(temp, path);
                }
            }
            finally
            {
                try { if (File.Exists(temp)) File.Delete(temp); }
                catch (Exception) { }
            }

            byte[] written = File.ReadAllBytes(path);
            if (!string.Equals(Sha256Hex(written), expectedHash, StringComparison.OrdinalIgnoreCase))
                throw new IOException("SHA-256 извлечённого файла не совпал: " + path);
        }

        public EngineRunResult Run(IList<string> engineArgs, Action<string> onLine, EngineAttempt attempt = null)
        {
            DateTime startedAt = _utcNow();
            Stopwatch watch = Stopwatch.StartNew();
            EngineRunResult result = new EngineRunResult();
            result.Arguments = engineArgs == null ? new List<string>() : new List<string>(engineArgs);
            result.StartedAtUtc = startedAt;

            try
            {
                Directory.CreateDirectory(LogDirectory);
            }
            catch (Exception ex)
            {
                result.Started = false;
                result.ExitCode = -1;
                result.LaunchError = string.Format(Strings.EngineLogDirFailedFormat, ex.Message);
                result.FinishedAtUtc = _utcNow();
                result.DurationMilliseconds = watch.ElapsedMilliseconds;
                return result;
            }

            string logPath;
            try
            {
                logPath = LogFiles.CreateEngineLogPath(LogDirectory, DateTime.Now);
            }
            catch (Exception ex)
            {
                result.Started = false;
                result.ExitCode = -1;
                result.LaunchError = string.Format(Strings.EngineLogDirFailedFormat, ex.Message);
                result.FinishedAtUtc = _utcNow();
                result.DurationMilliseconds = watch.ElapsedMilliseconds;
                return result;
            }
            result.LogPath = logPath;

            StreamWriter writer = null;
            StringBuilder stdout = new StringBuilder();
            StringBuilder stderr = new StringBuilder();
            object gate = new object();
            try
            {
                // BOM помогает Блокноту и другим просмотрщикам открыть лог как UTF-8.
                writer = new StreamWriter(new FileStream(logPath, FileMode.CreateNew, FileAccess.Write, FileShare.Read), new UTF8Encoding(true));
                writer.AutoFlush = true;
                writer.WriteLine(Strings.EngineLogHeader);
                writer.WriteLine(string.Format(Strings.EngineLogStarted, startedAt));

                EnginePaths paths;
                try
                {
                    paths = Prepare();
                }
                catch (Exception ex)
                {
                    return FailBeforeStart(result, writer, watch, string.Format(Strings.EngineExtractFailedFormat, ex.Message));
                }

                string commandLine = EngineCommands.BuildPowerShellCommandLine(paths.WrapperPath, result.Arguments);
                result.CommandLine = commandLine;
                result.ScriptSha256 = paths.ScriptSha256;
                writer.WriteLine(string.Format(Strings.EngineLogCommand, commandLine));
                writer.WriteLine(Strings.EngineLogOutput);

                if (!File.Exists(_powershellPath))
                {
                    return FailBeforeStart(result, writer, watch, string.Format(Strings.EnginePowerShellMissingFormat, _powershellPath));
                }

                ProcessStartInfo info = new ProcessStartInfo();
                info.FileName = _powershellPath;
                info.Arguments = commandLine;
                info.WorkingDirectory = paths.EngineDirectory;
                info.UseShellExecute = false;
                info.CreateNoWindow = true;
                info.RedirectStandardInput = true;
                info.RedirectStandardOutput = true;
                info.RedirectStandardError = true;
                info.StandardOutputEncoding = new UTF8Encoding(false);
                info.StandardErrorEncoding = new UTF8Encoding(false);
                try { info.EnvironmentVariables.Remove("DISCORD_MEDIA_FIX_MENU"); }
                catch (Exception) { }

                Process process = new Process();
                process.StartInfo = info;
                ManualResetEventSlim outDone = new ManualResetEventSlim(false);
                ManualResetEventSlim errDone = new ManualResetEventSlim(false);
                bool started;
                try
                {
                    started = process.Start();
                }
                catch (Exception ex)
                {
                    process.Dispose();
                    return FailBeforeStart(result, writer, watch, string.Format(Strings.EngineLaunchFailedFormat, ex.Message));
                }
                if (!started)
                {
                    process.Dispose();
                    return FailBeforeStart(result, writer, watch, string.Format(Strings.EngineLaunchFailedFormat, "Process.Start вернул false"));
                }

                result.Started = true;
                CloseStandardInput(process);

                DataReceivedEventHandler outputHandler = delegate (object sender, DataReceivedEventArgs e)
                {
                    HandleLine(e.Data, Strings.EngineLogPrefixOut, stdout, outDone, writer, gate, onLine);
                };
                DataReceivedEventHandler errorHandler = delegate (object sender, DataReceivedEventArgs e)
                {
                    HandleLine(e.Data, Strings.EngineLogPrefixErr, stderr, errDone, writer, gate, onLine);
                };
                process.OutputDataReceived += outputHandler;
                process.ErrorDataReceived += errorHandler;

                try
                {
                    process.BeginOutputReadLine();
                    process.BeginErrorReadLine();
                    if (attempt != null) attempt.Attach(process);
                    // Parameterless WaitForExit also waits for inherited output pipes indefinitely.
                    while (!process.WaitForExit(50))
                    {
                        if (attempt == null || !attempt.StopRequested()) continue;
                        attempt.StopTree(process);
                        process.WaitForExit(1000);
                        break;
                    }
                    Stopwatch drain = Stopwatch.StartNew();
                    while ((!outDone.IsSet || !errDone.IsSet) && drain.ElapsedMilliseconds < 500)
                    {
                        if (attempt != null && attempt.StopRequested()) break;
                        if (!outDone.IsSet) outDone.Wait(25);
                        if (!errDone.IsSet) errDone.Wait(25);
                    }
                    if (attempt != null && attempt.StopRequested())
                    {
                        result.ExitCode = -1;
                        result.LaunchError = attempt.Cancelled ? Strings.AutoSelectCancelledTitle : Strings.AttemptTimeout;
                        lock (gate) writer.WriteLine(result.LaunchError + " (PID " + process.Id + ")");
                    }
                    else result.ExitCode = process.ExitCode;
                }
                finally
                {
                    process.OutputDataReceived -= outputHandler;
                    process.ErrorDataReceived -= errorHandler;
                    process.Dispose();
                }

                lock (gate)
                {
                    result.Output = stdout.ToString();
                    result.ErrorOutput = stderr.ToString();
                }
                result.FinishedAtUtc = _utcNow();
                result.DurationMilliseconds = watch.ElapsedMilliseconds;

                writer.WriteLine(Strings.EngineLogResult);
                writer.WriteLine(string.Format(Strings.EngineLogExitCode, result.ExitCode));
                writer.WriteLine(string.Format(Strings.EngineLogFinished, result.FinishedAtUtc));
                writer.WriteLine(string.Format(Strings.EngineLogDuration, result.DurationMilliseconds));
                return result;
            }
            catch (Exception ex)
            {
                result.Started = false;
                result.ExitCode = -1;
                result.LaunchError = ex.Message;
                result.FinishedAtUtc = _utcNow();
                result.DurationMilliseconds = watch.ElapsedMilliseconds;
                if (writer != null)
                {
                    try
                    {
                        writer.WriteLine(Strings.EngineLogResult);
                        writer.WriteLine(Strings.EngineLogNotStarted);
                        writer.WriteLine(string.Format(Strings.EngineLogError, ex.Message));
                        writer.WriteLine(string.Format(Strings.EngineLogDuration, result.DurationMilliseconds));
                    }
                    catch (Exception) { }
                }
                return result;
            }
            finally
            {
                if (writer != null)
                {
                    try { writer.Dispose(); }
                    catch (Exception) { }
                }
                LogFiles.RotateEngineLogs(LogDirectory, 20);
            }
        }

        /// <summary>
        /// Закрывает stdin дочернего процесса так, чтобы он сразу получил пустой поток без BOM.
        /// StreamWriter.Close() во Flush пишет преамбулу Console.InputEncoding (при кодовой
        /// странице 65001 это UTF-8 BOM), поэтому сначала закрываем сам pipe, а StreamWriter
        /// затем только освобождаем (исключение при Flush в уже закрытый pipe игнорируем).
        /// </summary>
        private static void CloseStandardInput(Process process)
        {
            StreamWriter stdin;
            try { stdin = process.StandardInput; }
            catch (Exception) { return; }
            if (stdin == null) return;
            try { stdin.BaseStream.Close(); }
            catch (Exception) { }
            try { stdin.Dispose(); }
            catch (Exception) { }
        }

        private EngineRunResult FailBeforeStart(EngineRunResult result, StreamWriter writer, Stopwatch watch, string message)
        {
            result.Started = false;
            result.ExitCode = -1;
            result.LaunchError = message;
            result.FinishedAtUtc = _utcNow();
            result.DurationMilliseconds = watch.ElapsedMilliseconds;
            if (writer != null)
            {
                writer.WriteLine(Strings.EngineLogResult);
                writer.WriteLine(Strings.EngineLogNotStarted);
                writer.WriteLine(string.Format(Strings.EngineLogError, message));
                writer.WriteLine(string.Format(Strings.EngineLogFinished, result.FinishedAtUtc));
                writer.WriteLine(string.Format(Strings.EngineLogDuration, result.DurationMilliseconds));
            }
            return result;
        }

        private static void HandleLine(string line, string prefix, StringBuilder buffer,
            ManualResetEventSlim done, StreamWriter writer, object gate, Action<string> onLine)
        {
            if (line == null)
            {
                done.Set();
                return;
            }
            lock (gate)
            {
                buffer.AppendLine(line);
                if (writer != null)
                {
                    try
                    {
                        writer.WriteLine(prefix + line);
                    }
                    catch (Exception) { }
                }
            }
            if (onLine != null)
            {
                try { onLine(line); }
                catch (Exception) { }
            }
        }
    }
}
