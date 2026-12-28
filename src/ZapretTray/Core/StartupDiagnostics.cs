using System;
using System.IO;
using System.Linq;
using System.Security.Principal;

namespace ZapretTray.Core
{
    /// <summary>
    /// 1.2.0: read-only снимок окружения запуска (без сети, без изменения системы и антивируса):
    /// права администратора, наличие bin\winws2.exe и метки Zone.Identifier, конфликт драйверов.
    /// </summary>
    public sealed class StartupEnvironmentInfo
    {
        public bool IsAdministrator { get; set; }
        public bool Winws2Exists { get; set; }
        public bool Winws2BlockedZone { get; set; }
        // Имя найденного VPN-драйвера, конфликтующего с WinDivert (например mullvad-split-tunnel.sys).
        public string DriverConflict { get; set; }
        public string DriversDirectory { get; set; }

        public StartupEnvironmentInfo()
        {
            IsAdministrator = true;
            Winws2Exists = true;
            Winws2BlockedZone = false;
            DriverConflict = "";
            DriversDirectory = "";
        }
    }

    public interface IStartupEnvironmentProbe
    {
        StartupEnvironmentInfo Probe(string zapretDir);
    }

    // Только чтение: настройки антивируса/Defender и систему не меняет.
    public sealed class StartupEnvironmentProbe : IStartupEnvironmentProbe
    {
        public const string ZoneIdentifierStream = ":Zone.Identifier";
        public static readonly string[] VpnDriverMarkers = new[] { "mullvad-split-tunnel", "split-tunnel" };

        private readonly string _driversDirectory;
        private readonly Func<bool> _isAdministrator;

        public StartupEnvironmentProbe() : this(null, null) { }

        public StartupEnvironmentProbe(string driversDirectory, Func<bool> isAdministrator)
        {
            string root = Environment.GetEnvironmentVariable("SystemRoot");
            if (string.IsNullOrEmpty(root)) root = @"C:\Windows";
            _driversDirectory = string.IsNullOrEmpty(driversDirectory)
                ? Path.Combine(root, @"System32\drivers") : driversDirectory;
            _isAdministrator = isAdministrator ?? DetectAdministrator;
        }

        public static bool DetectAdministrator()
        {
            try
            {
                using (WindowsIdentity identity = WindowsIdentity.GetCurrent())
                {
                    if (identity == null) return false;
                    WindowsPrincipal principal = new WindowsPrincipal(identity);
                    return principal.IsInRole(WindowsBuiltInRole.Administrator);
                }
            }
            catch (Exception)
            {
                return false;
            }
        }

        public static bool HasZoneIdentifier(string filePath)
        {
            if (string.IsNullOrEmpty(filePath)) return false;
            try
            {
                if (!File.Exists(filePath)) return false;
                return File.Exists(filePath + ZoneIdentifierStream);
            }
            catch (Exception)
            {
                return false;
            }
        }

        public static string FindVpnDriverConflict(string driversDirectory)
        {
            if (string.IsNullOrEmpty(driversDirectory)) return "";
            try
            {
                if (!Directory.Exists(driversDirectory)) return "";
                string[] files = Directory.GetFiles(driversDirectory, "*.sys");
                Array.Sort(files, StringComparer.OrdinalIgnoreCase);
                foreach (string file in files)
                {
                    string name = Path.GetFileNameWithoutExtension(file).ToLowerInvariant();
                    for (int i = 0; i < VpnDriverMarkers.Length; i++)
                    {
                        if (name.IndexOf(VpnDriverMarkers[i], StringComparison.Ordinal) >= 0)
                            return Path.GetFileName(file);
                    }
                }
            }
            catch (Exception)
            {
                // Каталог драйверов недоступен — молча считаем, что конфликт не обнаружен.
            }
            return "";
        }

        private static bool HasWinDivert(string zapretDir)
        {
            if (string.IsNullOrWhiteSpace(zapretDir)) return false;
            try
            {
                string full = Path.GetFullPath(zapretDir.Trim().Trim('"'));
                string bin = Path.Combine(full, "bin");
                return File.Exists(Path.Combine(bin, "WinDivert.dll")) ||
                    File.Exists(Path.Combine(bin, "WinDivert64.sys")) ||
                    File.Exists(Path.Combine(bin, "WinDivert32.sys")) ||
                    File.Exists(Path.Combine(full, "WinDivert64.sys"));
            }
            catch (Exception)
            {
                return false;
            }
        }

        public StartupEnvironmentInfo Probe(string zapretDir)
        {
            StartupEnvironmentInfo info = new StartupEnvironmentInfo();
            info.DriversDirectory = _driversDirectory;
            try { info.IsAdministrator = _isAdministrator(); }
            catch (Exception) { info.IsAdministrator = false; }

            string exe = "";
            if (!string.IsNullOrWhiteSpace(zapretDir))
            {
                try { exe = Path.Combine(Path.GetFullPath(zapretDir.Trim().Trim('"')), "bin", "winws2.exe"); }
                catch (Exception) { exe = ""; }
            }
            if (exe.Length > 0)
            {
                try { info.Winws2Exists = File.Exists(exe); }
                catch (Exception) { info.Winws2Exists = false; }
                info.Winws2BlockedZone = info.Winws2Exists && HasZoneIdentifier(exe);
            }
            else
            {
                info.Winws2Exists = false;
            }

            info.DriverConflict = HasWinDivert(zapretDir) ? FindVpnDriverConflict(_driversDirectory) : "";
            return info;
        }
    }

    public sealed class StartupDiagnosticText
    {
        public string Reason { get; set; }
        public string Hint { get; set; }
        public string DriverWarning { get; set; }
        // true — условие, из-за которого процесс winws2 может не стартовать (нет exe/прав/метки/завис).
        public bool Blocking { get; set; }

        public StartupDiagnosticText()
        {
            Reason = "";
            Hint = "";
            DriverWarning = "";
            Blocking = false;
        }
    }

    /// <summary>1.2.0: текстовые причины и подсказки S10 (без действий и без сети).</summary>
    public static class StartupDiagnostics
    {
        public static StartupDiagnosticText Describe(bool configured, bool serviceInstalled, bool serviceRunning,
            int processCount, bool anyUnresponsive, StartupEnvironmentInfo env)
        {
            StartupDiagnosticText text = new StartupDiagnosticText();
            StartupEnvironmentInfo e = env ?? new StartupEnvironmentInfo();
            if (!string.IsNullOrEmpty(e.DriverConflict))
                text.DriverWarning = string.Format(Strings.DriverConflictWarningFormat, e.DriverConflict);
            if (!configured) return text;

            if (!e.Winws2Exists)
            {
                text.Reason = Strings.StartupReasonNoWinws2;
                text.Hint = Strings.StartupHintNoWinws2;
                text.Blocking = true;
                return text;
            }
            if (!e.IsAdministrator)
            {
                text.Reason = Strings.StartupReasonNotAdmin;
                text.Hint = Strings.StartupHintNotAdmin;
                text.Blocking = true;
                return text;
            }
            if (e.Winws2BlockedZone)
            {
                text.Reason = Strings.StartupReasonZoneBlocked;
                text.Hint = Strings.StartupHintZoneBlocked;
                text.Blocking = true;
                return text;
            }
            if (processCount > 0 && anyUnresponsive)
            {
                text.Reason = Strings.StartupReasonUnresponsive;
                text.Hint = Strings.StartupHintUnresponsive;
                text.Blocking = true;
                return text;
            }
            if (processCount == 0 && serviceInstalled)
            {
                text.Reason = Strings.StartupReasonServiceInstalledNoProcess;
                text.Hint = serviceRunning ? Strings.StartupHintServiceInstalledNoProcess : Strings.StartupHintServiceInstalledStoppedNoProcess;
                return text;
            }
            if (processCount == 0 && !serviceInstalled)
            {
                text.Reason = Strings.StartupReasonServiceNotInstalled;
                text.Hint = Strings.StartupHintServiceNotInstalled;
                return text;
            }
            return text;
        }
    }
}
