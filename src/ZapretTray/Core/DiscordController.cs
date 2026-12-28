using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.IO;
using System.Linq;

namespace ZapretTray.Core
{
    public sealed class DiscordRestartResult
    {
        public List<string> RunningChannels { get; set; }
        public List<string> RestartedChannels { get; set; }
        public List<string> MissingUpdaterChannels { get; set; }
        public Dictionary<string, string> StartErrors { get; set; }

        public DiscordRestartResult()
        {
            RunningChannels = new List<string>();
            RestartedChannels = new List<string>();
            MissingUpdaterChannels = new List<string>();
            StartErrors = new Dictionary<string, string>(StringComparer.OrdinalIgnoreCase);
        }
    }

    public interface IDiscordController
    {
        IList<string> GetRunningChannels();
        DiscordRestartResult RestartRunning();
    }

    public interface IDiscordEnvironment
    {
        string GetLocalAppData();
        IList<int> GetProcessIds(string processName);
        void Kill(int pid);
        bool FileExists(string path);
        void StartProcess(string fileName, string arguments);
        void Delay(int milliseconds);
    }

    public sealed class DiscordEnvironment : IDiscordEnvironment
    {
        public string GetLocalAppData()
        {
            string value = Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData);
            if (string.IsNullOrEmpty(value)) value = Environment.GetEnvironmentVariable("LOCALAPPDATA") ?? "";
            return value;
        }

        public IList<int> GetProcessIds(string processName)
        {
            List<int> ids = new List<int>();
            Process[] processes;
            try { processes = Process.GetProcessesByName(processName); }
            catch (Exception) { return ids; }
            foreach (Process process in processes)
            {
                using (process)
                {
                    try { ids.Add(process.Id); }
                    catch (Exception) { }
                }
            }
            return ids;
        }

        public void Kill(int pid)
        {
            try
            {
                using (Process process = Process.GetProcessById(pid))
                {
                    process.Kill();
                }
            }
            catch (Exception)
            {
                // Процесс уже завершился.
            }
        }

        public bool FileExists(string path)
        {
            return File.Exists(path);
        }

        public void StartProcess(string fileName, string arguments)
        {
            ProcessStartInfo info = new ProcessStartInfo();
            info.FileName = fileName;
            info.Arguments = arguments;
            info.UseShellExecute = false;
            info.CreateNoWindow = true;
            info.WorkingDirectory = Path.GetDirectoryName(fileName) ?? "";
            Process.Start(info);
        }

        public void Delay(int milliseconds)
        {
            System.Threading.Thread.Sleep(milliseconds);
        }
    }

    public sealed class DiscordController : IDiscordController
    {
        // Порядок как в движке: Stable, PTB, Canary, Development.
        public static readonly string[] ChannelOrder = new[] { "Discord", "DiscordPTB", "DiscordCanary", "DiscordDevelopment" };
        public const int RestartDelayMilliseconds = 1200;

        private readonly IDiscordEnvironment _environment;
        private readonly string _baseFolder;

        public DiscordController(IDiscordEnvironment environment) : this(environment, null) { }

        public DiscordController(IDiscordEnvironment environment, string baseFolderOverride)
        {
            if (environment == null) throw new ArgumentNullException("environment");
            _environment = environment;
            _baseFolder = baseFolderOverride;
        }

        public IList<string> GetRunningChannels()
        {
            List<string> running = new List<string>();
            foreach (string channel in ChannelOrder)
            {
                IList<int> ids = _environment.GetProcessIds(channel);
                if (ids != null && ids.Count > 0) running.Add(channel);
            }
            return running;
        }

        public DiscordRestartResult RestartRunning()
        {
            DiscordRestartResult result = new DiscordRestartResult();
            IList<string> running = GetRunningChannels();
            result.RunningChannels.AddRange(running);
            if (running.Count == 0) return result;

            // Сначала завершаем все запущенные клиенты, затем одна пауза 1,2 с, как в движке.
            foreach (string channel in running)
            {
                IList<int> ids = _environment.GetProcessIds(channel);
                if (ids == null) continue;
                foreach (int pid in ids.ToList()) _environment.Kill(pid);
            }
            _environment.Delay(RestartDelayMilliseconds);

            string baseFolder = _baseFolder ?? _environment.GetLocalAppData();
            foreach (string channel in running)
            {
                string updater = Path.Combine(Path.Combine(baseFolder, channel), "Update.exe");
                if (!_environment.FileExists(updater))
                {
                    result.MissingUpdaterChannels.Add(channel);
                    continue;
                }
                try
                {
                    _environment.StartProcess(updater, "--processStart " + channel + ".exe");
                    result.RestartedChannels.Add(channel);
                }
                catch (Exception ex)
                {
                    result.StartErrors[channel] = ex.Message;
                }
            }
            return result;
        }
    }
}
