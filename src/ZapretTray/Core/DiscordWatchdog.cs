using System;
using System.Collections.Generic;
using System.Text;

namespace ZapretTray.Core
{
    public enum DiscordWatchdogDue
    {
        None,
        Timer,
        NetworkChanged
    }

    /// <summary>
    /// Результат лёгкой проверки watchdog: только Discord-медиа (два хоста) и голос (DNS + TCP).
    /// YouTube в фоновую проверку не входит, GitHub не опрашивается.
    /// </summary>
    public sealed class DiscordWatchdogResult
    {
        public DiscordProbeStatus Discord { get; set; }
        public DiscordVoiceStatus Voice { get; set; }
        public bool IsHealthy { get; set; }
        public string ReasonSummary { get; set; }

        public DiscordWatchdogResult()
        {
            Discord = new DiscordProbeStatus();
            Voice = new DiscordVoiceStatus();
            ReasonSummary = "";
        }

        public static DiscordWatchdogResult Create(DiscordProbeStatus discord, DiscordVoiceStatus voice)
        {
            DiscordWatchdogResult r = new DiscordWatchdogResult();
            r.Discord = discord ?? new DiscordProbeStatus();
            r.Voice = voice ?? new DiscordVoiceStatus();
            bool mediaOk = r.Discord.State == ProbeConstants.StateOk;
            bool voiceOk = r.Voice.State == ProbeConstants.StateOk;
            r.IsHealthy = mediaOk && voiceOk;
            if (r.IsHealthy)
            {
                r.ReasonSummary = "ok";
                return r;
            }
            List<string> parts = new List<string>();
            if (!mediaOk)
            {
                string state = r.Discord.State ?? "";
                string why = ProbeText.DescribeReason(r.Discord.Reason);
                if (state == ProbeConstants.StatePartial)
                    parts.Add("Discord-медиа частично (" + r.Discord.HttpSummary + "; " + why + ")");
                else
                    parts.Add("Discord-медиа " + (state.Length == 0 ? "не проверялось" : state + " (" + why + ")"));
            }
            if (!voiceOk)
            {
                parts.Add("Discord-голос " + (r.Voice.ProblemText ?? "не отвечает"));
            }
            r.ReasonSummary = string.Join("; ", parts.ToArray());
            return r;
        }
    }

    public interface IDiscordWatchdogProbe
    {
        /// <summary>Лёгкая проверка Discord-медиа и голоса без YouTube и без GitHub.</summary>
        DiscordWatchdogResult Check();
    }

    /// <summary>Продакшн-проверка watchdog: Discord-медиа (curl) + голос (DNS/TCP) в бюджете 5 с на голос.</summary>
    public sealed class SystemDiscordWatchdogProbe : IDiscordWatchdogProbe
    {
        private readonly string _logDirectory;
        private readonly IProbeProcessRunner _runner;
        private readonly string _curlPath;
        private readonly IDiscordVoiceProbe _voice;
        private readonly Func<DateTime> _utcNow;

        public SystemDiscordWatchdogProbe(string logDirectory, IProbeProcessRunner runner = null,
            string curlPath = null, IDiscordVoiceProbe voiceProbe = null, Func<DateTime> utcNow = null)
        {
            _logDirectory = logDirectory ?? "";
            _runner = runner ?? new CurlProcessRunner();
            _curlPath = string.IsNullOrEmpty(curlPath) ? ProbeService.DefaultCurlPath() : curlPath;
            _voice = voiceProbe ?? new SystemDiscordVoiceProbe();
            _utcNow = utcNow ?? (() => DateTime.UtcNow);
        }

        public DiscordWatchdogResult Check()
        {
            // Отдельный ProbeService с собственным бюджетом: не пересекается с пользовательской проверкой
            // и не меняет её результаты/лог «Проверки: ...».
            ProbeService service = new ProbeService(_logDirectory, _runner, _curlPath,
                ProbeConstants.WatchdogProbeLimitMs, _utcNow, _voice);
            return service.RunDiscordOnly();
        }
    }

    /// <summary>
    /// 1.1.0: opt-in watchdog обрывов Discord. Чистая машина состояний на инжектируемых часах:
    /// первый запуск/включение только запоминает точку отсчёта, затем проверка по таймеру
    /// (раз в 7 минут) или при смене сети (не чаще раза в 30 с), уведомления — не чаще раза в 30 минут.
    /// Никаких автоматических перезапусков: только уведомление и предложение действия пользователю.
    /// </summary>
    public sealed class DiscordWatchdog
    {
        public static readonly TimeSpan DefaultInterval = TimeSpan.FromMinutes(7);
        public static readonly TimeSpan NetworkChangeMinGap = TimeSpan.FromSeconds(30);
        public static readonly TimeSpan AlertCooldown = TimeSpan.FromMinutes(30);

        public TimeSpan Interval { get; private set; }
        public bool Enabled { get; private set; }
        public DateTime? LastCheckUtc { get; private set; }
        public DateTime? LastAlertUtc { get; private set; }
        public string LastNetworkSignature { get; private set; }

        private bool _primed;

        public DiscordWatchdog(TimeSpan? interval = null)
        {
            Interval = interval.HasValue && interval.Value > TimeSpan.Zero ? interval.Value : DefaultInterval;
            Enabled = false;
            LastNetworkSignature = "";
        }

        /// <summary>
        /// Синхронизирует состояние с настройкой. При включении из выключенного состояния
        /// запоминает момент включения и сеть — первая плановая проверка через Interval.
        /// </summary>
        public void Configure(bool enabled, DateTime utcNow, string networkSignature)
        {
            string sig = networkSignature ?? "";
            if (!enabled)
            {
                Enabled = false;
                _primed = false;
                LastNetworkSignature = "";
                return;
            }
            if (!Enabled)
            {
                Enabled = true;
                _primed = true;
                LastCheckUtc = utcNow;
                LastAlertUtc = null;
                LastNetworkSignature = sig;
                return;
            }
            Enabled = true;
            if (!_primed)
            {
                _primed = true;
                LastCheckUtc = utcNow;
                LastNetworkSignature = sig;
            }
        }

        /// <summary>
        /// Пора ли выполнять фоновую проверку. bypassLive=false (обход не запущен/служба/конфликт)
        /// не запускает проверку и не расходует таймер.
        /// </summary>
        public DiscordWatchdogDue Decide(DateTime utcNow, string networkSignature, bool bypassLive)
        {
            if (!Enabled || !bypassLive) return DiscordWatchdogDue.None;
            string sig = networkSignature ?? "";
            if (!_primed)
            {
                _primed = true;
                LastCheckUtc = utcNow;
                LastNetworkSignature = sig;
                return DiscordWatchdogDue.None;
            }
            bool networkChanged = !string.IsNullOrEmpty(LastNetworkSignature) && !string.IsNullOrEmpty(sig) &&
                !string.Equals(LastNetworkSignature, sig, StringComparison.Ordinal);
            if (networkChanged &&
                (!LastCheckUtc.HasValue || (utcNow - LastCheckUtc.Value) >= NetworkChangeMinGap))
                return DiscordWatchdogDue.NetworkChanged;
            if (!LastCheckUtc.HasValue || (utcNow - LastCheckUtc.Value) >= Interval)
                return DiscordWatchdogDue.Timer;
            return DiscordWatchdogDue.None;
        }

        public void RecordCheck(DateTime utcNow, string networkSignature)
        {
            LastCheckUtc = utcNow;
            LastNetworkSignature = networkSignature ?? "";
            _primed = true;
        }

        public bool ShouldNotify(DateTime utcNow)
        {
            return !LastAlertUtc.HasValue || (utcNow - LastAlertUtc.Value) >= AlertCooldown;
        }

        public void RecordAlert(DateTime utcNow)
        {
            LastAlertUtc = utcNow;
        }
    }

    public sealed class DiscordWatchdogAlertEventArgs : EventArgs
    {
        public string Reason { get; private set; }
        public DateTime AtLocal { get; private set; }
        public string ActionText { get; private set; }
        public string DueReason { get; private set; }

        public DiscordWatchdogAlertEventArgs(string reason, DateTime atLocal, string actionText, string dueReason)
        {
            Reason = reason ?? "";
            AtLocal = atLocal;
            ActionText = actionText ?? "";
            DueReason = dueReason ?? "";
        }
    }
}
