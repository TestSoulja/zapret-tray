using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.Drawing;
using System.IO;
using System.Linq;
using System.Text;
using System.Text.RegularExpressions;
using System.Threading;
using System.Windows.Forms;
using ZapretTray;
using ZapretTray.Core;
using ZapretTray.UI;

namespace ZapretTray.Tests
{
    internal static partial class TestMain
    {
        // ---------------------------------------------------------------- quoting
        private static void TestQuoting(string tmp)
        {
            Eq("quote bare", "general.bat", ArgumentQuoter.Quote("general.bat"));
            Eq("quote spaces", "\"general (ALT 2).bat\"", ArgumentQuoter.Quote("general (ALT 2).bat"));
            Eq("quote path spaces", "\"C:\\Program Files\\zapret\"", ArgumentQuoter.Quote("C:\\Program Files\\zapret"));
            Eq("quote trailing backslash unquoted", "C:\\dir\\", ArgumentQuoter.Quote("C:\\dir\\"));
            Eq("quote trailing backslash quoted", "\"C:\\dir with space\\\\\"", ArgumentQuoter.Quote("C:\\dir with space\\"));
            Eq("quote embedded quote", "\"a\\\"b\"", ArgumentQuoter.Quote("a\"b"));
            Eq("quote backslash before quote", "\"a\\\\\\\"b\"", ArgumentQuoter.Quote("a\\\"b"));
            Eq("quote empty", "\"\"", ArgumentQuoter.Quote(""));
            Eq("quote null", "\"\"", ArgumentQuoter.Quote(null));
            Eq("quote cyrillic with space", "\"C:\\папка zapret\"", ArgumentQuoter.Quote("C:\\папка zapret"));
            Eq("quote plain cyrillic", "путь", ArgumentQuoter.Quote("путь"));
            Eq("join args", "\"a b\" c", ArgumentQuoter.Join(new string[] { "a b", "c" }));
            Eq("join null", "", ArgumentQuoter.Join(null));

            List<string> alt = EngineCommands.LaunchAlt("C:\\My Dir\\zapret", "general (ALT 2).bat");
            EqInt("launch args count", 6, alt.Count);
            Eq("launch arg0", "-ZapretDir", alt[0]);
            Eq("launch arg1", "C:\\My Dir\\zapret", alt[1]);
            Eq("launch arg2", "-Config", alt[2]);
            Eq("launch arg3", "general (ALT 2).bat", alt[3]);
            Eq("launch arg4", "-RestartZapret", alt[4]);
            Eq("launch arg5", "-NoPrompt", alt[5]);
            Check("launch has no forbidden flags", !alt.Any(a => a == "-IgnoreVpn" || a == "-NoRestartDiscord" ||
                a == "-NoRestart" || a == "-Remove" || a == "-Force" || a == "-DryRun"));

            List<string> rem = EngineCommands.RemovePins();
            EqInt("remove args count", 3, rem.Count);
            Eq("remove arg0", "-Remove", rem[0]);
            Eq("remove arg1", "-RestartDiscord", rem[1]);
            Eq("remove arg2", "-NoPrompt", rem[2]);
            Check("remove has no forbidden flags", !rem.Any(a => a == "-IgnoreVpn" || a == "-NoRestartDiscord" ||
                a == "-NoRestart" || a == "-Config" || a == "-Force"));

            string prefix = "-NoProfile -NonInteractive -ExecutionPolicy Bypass -File ";
            string cmd = EngineCommands.BuildPowerShellCommandLine("C:\\Users\\Test User\\ZapretTray\\engine\\run.ps1", alt);
            Check("ps prefix", cmd.StartsWith(prefix, StringComparison.Ordinal), cmd);
            Check("ps quoted wrapper", cmd.Contains("\"C:\\Users\\Test User\\ZapretTray\\engine\\run.ps1\""));
            Check("ps zapret dir quoted", cmd.Contains("-ZapretDir \"C:\\My Dir\\zapret\""));
            Check("ps config quoted", cmd.Contains("-Config \"general (ALT 2).bat\""));
            Check("ps restart and noprompt", cmd.Contains(" -RestartZapret -NoPrompt"));
            Check("ps no ignorevpn", cmd.IndexOf("-IgnoreVpn", StringComparison.Ordinal) < 0);
            Check("ps no norestredirect", cmd.IndexOf("-NoRestartDiscord", StringComparison.Ordinal) < 0);

            string cmdRemove = EngineCommands.BuildPowerShellCommandLine("C:\\t\\run.ps1", rem);
            Check("ps remove command", cmdRemove == prefix + "C:\\t\\run.ps1 -Remove -RestartDiscord -NoPrompt", cmdRemove);
        }

        // ---------------------------------------------------------------- configs
        private static void TestConfigs(string tmp)
        {
            string[] yes = new string[] { "general.bat", "general (ALT 2).bat", "general (ALT 10).bat", "GENERAL.BAT", "my alt.bat" };
            foreach (string name in yes) Check("config accepted " + name, FlowsealConfigs.IsConfigName(name));
            string[] no = new string[] { "service.bat", "install.bat", "uninstall.bat", "remove.bat", "stop.bat",
                "remove_service.bat", "update.bat", "check.bat", "check_update.bat", "vpn-guard.bat",
                "my-vpn-guard-x.bat", "discord-media-fix.bat", "start-discord.bat", "x.txt", "a.bat.bak", "", "dir\\general.bat" };
            foreach (string name in no) Check("config rejected [" + name + "]", !FlowsealConfigs.IsConfigName(name));

            Check("skip pattern equals engine", FlowsealConfigs.SkipPattern == @"(?i)^(service|install|uninstall|remove|stop|remove_service|update|check)");
            Check("exclude pattern equals engine", FlowsealConfigs.ExcludePattern == @"(?i)vpn-guard|discord-media|start-discord");

            Check("natural ALT2 before ALT10", NaturalStringComparer.Instance.Compare("general (ALT 2).bat", "general (ALT 10).bat") < 0);
            Check("natural ALT10 after ALT2", NaturalStringComparer.Instance.Compare("general (ALT 10).bat", "general (ALT 2).bat") > 0);
            Check("natural case-insensitive", NaturalStringComparer.Instance.Compare("alpha.bat", "BETA.bat") < 0);
            // Equal numeric values: the shorter run (without leading zeros) sorts first.
            Check("natural zero padding sorts after shorter", NaturalStringComparer.Instance.Compare("ALT02.bat", "ALT2.bat") > 0);
            Check("natural equal", NaturalStringComparer.Instance.Compare("ALT2.bat", "ALT2.bat") == 0);
            Check("natural leading zeros equal value prefix", NaturalStringComparer.Instance.Compare("ALT2x.bat", "ALT02y.bat") != 0);

            string folder = Path.Combine(tmp, "flow");
            Directory.CreateDirectory(Path.Combine(folder, "bin"));
            Directory.CreateDirectory(Path.Combine(folder, "sub"));
            foreach (string name in new string[] { "general.bat", "general (ALT 10).bat", "general (ALT 2).bat", "service.bat",
                "update.bat", "vpn-guard.bat", "start-discord.bat", "discord-media.bat", "zeta.bat" })
                File.WriteAllText(Path.Combine(folder, name), "@echo off");
            File.WriteAllText(Path.Combine(folder, "notes.txt"), "x");
            File.WriteAllText(Path.Combine(folder, "sub", "general (ALT 3).bat"), "@echo off");

            Check("invalid folder no winws2", FlowsealConfigs.ValidateFolder(folder) != null);
            File.WriteAllText(Path.Combine(folder, "bin", "winws2.exe"), "x");
            Check("valid folder", FlowsealConfigs.ValidateFolder(folder) == null, FlowsealConfigs.ValidateFolder(folder));
            Check("validate empty path", FlowsealConfigs.ValidateFolder("") != null);
            Check("validate missing dir", FlowsealConfigs.ValidateFolder(Path.Combine(tmp, "nope")) != null);
            Check("validate folder with quotes", FlowsealConfigs.ValidateFolder("\"" + folder + "\"") == null);

            List<string> list = FlowsealConfigs.List(folder);
            EqInt("configs list count", 4, list.Count);
            string joined = string.Join("|", list.ToArray());
            Check("configs natural order list", list.IndexOf("general (ALT 2).bat") < list.IndexOf("general (ALT 10).bat"), joined);
            Check("configs no filtered names", !list.Any(n => n.StartsWith("service") || n.StartsWith("update") ||
                n.IndexOf("vpn-guard", StringComparison.OrdinalIgnoreCase) >= 0 || n.StartsWith("start-discord") || n.StartsWith("discord-media")));
            Check("configs ignore subdir", !list.Any(n => n.IndexOf("ALT 3", StringComparison.Ordinal) >= 0));
            EqInt("configs missing dir", 0, FlowsealConfigs.List(Path.Combine(tmp, "missing")).Count);

            Check("default last choice wins", FlowsealConfigs.ResolveDefault(list, "zeta.bat") == "zeta.bat");
            Check("default falls back to general", FlowsealConfigs.ResolveDefault(list, "nope.bat") == "general.bat");
            Check("default falls back to first", FlowsealConfigs.ResolveDefault(new List<string> { "general (ALT 2).bat", "zeta.bat" }, "nope.bat") == "general (ALT 2).bat");
            Eq("default empty list", "", FlowsealConfigs.ResolveDefault(new List<string>(), "x"));
            Check("selected saved wins over last", FlowsealConfigs.ResolveSelected(list, "general (ALT 10).bat", "zeta.bat") == "general (ALT 10).bat");
            Check("selected invalid falls to last", FlowsealConfigs.ResolveSelected(list, "removed.bat", "zeta.bat") == "zeta.bat");
            Check("selected case-insensitive", FlowsealConfigs.ResolveSelected(list, "GENERAL.BAT", "zeta.bat") == "general.bat");

            // FindContainingBundle: exe inside bundle (also in a subfolder) is detected; outside is not.
            Check("bundle found at root", string.Equals(FlowsealConfigs.FindContainingBundle(Path.Combine(folder, "ZapretTray.exe")), folder, StringComparison.OrdinalIgnoreCase));
            Check("bundle found in subfolder", string.Equals(FlowsealConfigs.FindContainingBundle(Path.Combine(folder, "sub", "ZapretTray.exe")), folder, StringComparison.OrdinalIgnoreCase));
            Check("bundle not found outside", FlowsealConfigs.FindContainingBundle(Path.Combine(tmp, "elsewhere", "ZapretTray.exe")) == null);

            // last-config.txt is read with the default ANSI encoding, like the engine writes it.
            string lad = Path.Combine(tmp, "lad");
            Directory.CreateDirectory(Path.Combine(lad, "discord-media-hosts-fix"));
            Eq("last-config missing", "", FlowsealConfigs.ReadLastChoice(lad));
            File.WriteAllText(FlowsealConfigs.LastChoicePath(lad), "general (ALT 2).bat\r\n", Encoding.Default);
            Eq("last-config read", "general (ALT 2).bat", FlowsealConfigs.ReadLastChoice(lad));
            Eq("last-config path", Path.Combine(lad, "discord-media-hosts-fix", "last-config.txt"), FlowsealConfigs.LastChoicePath(lad));
        }

        // ---------------------------------------------------------------- settings
        private static void TestSettings(string tmp)
        {
            string lad = Path.Combine(tmp, "local");
            SettingsStore store = new SettingsStore(lad);
            Eq("settings path", Path.Combine(lad, "ZapretTray", "settings.json"), store.FilePath);

            bool corrupt;
            Check("settings missing returns null", store.Load(out corrupt) == null && !corrupt);
            Check("settings missing no bad file", !File.Exists(store.BadFilePath));

            AppSettings s = new AppSettings();
            s.ZapretDir = "C:\\Пользователи\\Тест\\zapret (2.0)";
            s.SelectedConfig = "general (ALT 2).bat";
            store.Save(s);
            Check("settings saved exists", File.Exists(store.FilePath));
            Check("settings no temp left", !File.Exists(store.FilePath + ".tmp"));
            string json = File.ReadAllText(store.FilePath, Encoding.UTF8);
            Check("settings json has schema", json.Contains("\"schema\":1"), json);
            AppSettings loaded = store.Load(out corrupt);
            Check("settings loaded not corrupt", loaded != null && !corrupt);
            Eq("settings zapretDir roundtrip", s.ZapretDir, loaded.ZapretDir);
            Eq("settings selected roundtrip", s.SelectedConfig, loaded.SelectedConfig);
            EqInt("settings schema", SettingsStore.CurrentSchema, loaded.Schema);

            File.WriteAllText(store.FilePath, "{ not json", new UTF8Encoding(false));
            loaded = store.Load(out corrupt);
            Check("settings corrupt returns null+flag", loaded == null && corrupt);
            Check("settings corrupt moved to bad", !File.Exists(store.FilePath) && File.Exists(store.BadFilePath));

            string wrongSchemaText = "{\"schema\":99,\"zapretDir\":\"C:\\\\z\",\"selectedConfig\":\"general.bat\"}";
            File.WriteAllText(store.FilePath, wrongSchemaText, new UTF8Encoding(false));
            loaded = store.Load(out corrupt);
            Check("settings wrong schema is unsupported and preserved", loaded == null && !corrupt &&
                store.LastLoadStatus == SettingsLoadStatus.UnsupportedSchema &&
                File.ReadAllText(store.FilePath, Encoding.UTF8) == wrongSchemaText);

            File.WriteAllText(store.FilePath, "{\"schema\":1,\"zapretDir\":5,\"selectedConfig\":\"general.bat\"}", new UTF8Encoding(false));
            loaded = store.Load(out corrupt);
            Check("settings wrong type is corrupt", loaded == null && corrupt);

            // Missing optional fields are tolerated.
            File.WriteAllText(store.FilePath, "{\"schema\":1}", new UTF8Encoding(false));
            loaded = store.Load(out corrupt);
            Check("settings missing fields ok", loaded != null && !corrupt && loaded.ZapretDir == "" && loaded.SelectedConfig == "");

            // 0.6.0: настройки запуска — новые файлы по умолчанию true, старые без полей читаются как true и помечаются к миграции.
            AppSettings fresh = new AppSettings();
            Check("settings launch defaults true", fresh.AutostartWithWindows && fresh.AutoConnectOnStart && !fresh.HadMissingLaunchSettings);
            fresh.AutostartWithWindows = false;
            fresh.AutoConnectOnStart = false;
            store.Save(fresh);
            string launchJson = File.ReadAllText(store.FilePath, Encoding.UTF8);
            Check("settings launch json fields", launchJson.Contains("\"autostartWithWindows\":false") &&
                launchJson.Contains("\"autoConnectOnStart\":false"), launchJson);
            AppSettings launchRound = store.Load(out corrupt);
            Check("settings launch roundtrip", !corrupt && launchRound != null && !launchRound.AutostartWithWindows &&
                !launchRound.AutoConnectOnStart && !launchRound.HadMissingLaunchSettings);
            fresh.AutostartWithWindows = true;
            fresh.AutoConnectOnStart = false;
            store.Save(fresh);
            launchRound = store.Load(out corrupt);
            Check("settings launch roundtrip mixed", !corrupt && launchRound != null && launchRound.AutostartWithWindows &&
                !launchRound.AutoConnectOnStart && !launchRound.HadMissingLaunchSettings);

            File.WriteAllText(store.FilePath, "{\"schema\":1}", new UTF8Encoding(false));
            AppSettings oldSettings = store.Load(out corrupt);
            Check("settings old launch defaults true", !corrupt && oldSettings != null && oldSettings.AutostartWithWindows &&
                oldSettings.AutoConnectOnStart && oldSettings.HadMissingLaunchSettings);
            File.WriteAllText(store.FilePath, "{\"schema\":1,\"autostartWithWindows\":false}", new UTF8Encoding(false));
            AppSettings halfOld = store.Load(out corrupt);
            Check("settings half old launch migrates", !corrupt && halfOld != null && !halfOld.AutostartWithWindows &&
                halfOld.AutoConnectOnStart && halfOld.HadMissingLaunchSettings);
            File.WriteAllText(store.FilePath, "{\"schema\":1,\"autostartWithWindows\":false,\"autoConnectOnStart\":true}", new UTF8Encoding(false));
            AppSettings bothPresent = store.Load(out corrupt);
            Check("settings both launch fields no migration", !corrupt && bothPresent != null && !bothPresent.AutostartWithWindows &&
                bothPresent.AutoConnectOnStart && !bothPresent.HadMissingLaunchSettings);
            File.WriteAllText(store.FilePath, "{\"schema\":1,\"autostartWithWindows\":\"yes\",\"autoConnectOnStart\":true}", new UTF8Encoding(false));
            loaded = store.Load(out corrupt);
            Check("settings launch wrong type corrupt", loaded == null && corrupt);
            File.WriteAllText(store.FilePath, "{\"schema\":1,\"autoConnectOnStart\":5}", new UTF8Encoding(false));
            loaded = store.Load(out corrupt);
            Check("settings autoconnect wrong type corrupt", loaded == null && corrupt);
        }

        // ---------------------------------------------------------------- active
        private static void TestActive(string tmp)
        {
            string lad = Path.Combine(tmp, "local");
            ActiveRunStore store = new ActiveRunStore(lad);
            Eq("active path", Path.Combine(lad, "ZapretTray", "active.json"), store.FilePath);
            Check("active missing null", store.Load() == null);

            ActiveRun run = new ActiveRun();
            run.Config = "general (ALT 2).bat";
            run.Source = "manual";
            DateTime started = new DateTime(2026, 12, 21, 10, 11, 12, 345, DateTimeKind.Utc);
            run.StartedAtUtc = started;
            ActiveProcessInfo p1 = new ActiveProcessInfo();
            p1.Name = "winws2"; p1.Pid = 4242; p1.StartTimeUtc = new DateTime(2026, 12, 21, 10, 11, 13, 0, DateTimeKind.Utc);
            ActiveProcessInfo p2 = new ActiveProcessInfo();
            p2.Name = "winws"; p2.Pid = 4241; p2.StartTimeUtc = new DateTime(2026, 12, 21, 10, 11, 14, 0, DateTimeKind.Utc);
            run.Processes.Add(p1); run.Processes.Add(p2);
            store.Save(run);
            ActiveRun loaded = store.Load();
            Check("active loaded", loaded != null);
            Eq("active config", run.Config, loaded.Config);
            Eq("active source", "manual", loaded.Source);
            Check("active started tick", loaded.StartedAtUtc.Ticks == started.Ticks);
            EqInt("active process count", 2, loaded.Processes.Count);
            Check("active date iso", File.ReadAllText(store.FilePath).Contains("2026-12-21T10:11:12.3450000Z"));
            Check("active no temp left", !File.Exists(store.FilePath + ".tmp"));

            List<BypassProcessInfo> live = new List<BypassProcessInfo>();
            live.Add(FakeProcessApi.Proc("WINWS2", 4242, p1.StartTimeUtc));
            live.Add(FakeProcessApi.Proc("winws", 4241, p2.StartTimeUtc));
            Check("active matches live", ActiveRunStore.Matches(loaded, live));
            live[0].StartTimeUtc = live[0].StartTimeUtc.AddTicks(1);
            Check("active start tick mismatch (pid reuse)", !ActiveRunStore.Matches(loaded, live));
            live[0].StartTimeUtc = p1.StartTimeUtc;
            live[1].Name = "other";
            Check("active name mismatch", !ActiveRunStore.Matches(loaded, live));
            live[1].Name = "winws";
            live.RemoveAt(1);
            Check("active count mismatch", !ActiveRunStore.Matches(loaded, live));
            Check("active empty live", !ActiveRunStore.Matches(loaded, new List<BypassProcessInfo>()));
            Check("active null run", !ActiveRunStore.Matches(null, live));

            ActiveRun auto = new ActiveRun();
            auto.Config = "general.bat";
            auto.Source = "auto";
            auto.Processes.Add(p1);
            store.Save(auto);
            loaded = store.Load();
            Check("active auto source", loaded != null && loaded.Source == "auto" && loaded.Config == "general.bat");

            bool threw = Throws<ArgumentException>(delegate { store.Save(new ActiveRun { Config = "general.bat" }); }) != null;
            Check("active save without processes throws", threw);

            File.WriteAllText(store.FilePath, "garbage", new UTF8Encoding(false));
            Check("active corrupt is ignored", store.Load() == null);
            File.WriteAllText(store.FilePath, "{\"schema\":2,\"config\":\"general.bat\",\"source\":\"manual\",\"startedAtUtc\":\"2026-01-01T00:00:00Z\",\"processes\":[{\"name\":\"winws2\",\"pid\":1,\"startTimeUtc\":\"2026-01-01T00:00:00Z\"}]}", new UTF8Encoding(false));
            Check("active wrong schema ignored", store.Load() == null);
            File.WriteAllText(store.FilePath, "{\"schema\":1,\"config\":\"general.bat\",\"source\":\"weird\",\"startedAtUtc\":\"2026-01-01T00:00:00Z\",\"processes\":[{\"name\":\"winws2\",\"pid\":1,\"startTimeUtc\":\"2026-01-01T00:00:00Z\"}]}", new UTF8Encoding(false));
            Check("active wrong source ignored", store.Load() == null);

            store.Clear();
            Check("active clear deletes", !File.Exists(store.FilePath));
            store.Clear();
            Check("active clear missing ok", !File.Exists(store.FilePath));
        }

        // ---------------------------------------------------------------- hosts
        private static void TestHosts(string tmp)
        {
            HostsBlockStatus none = HostsInspector.InspectText("127.0.0.1 localhost\r\n# comment\r\n");
            Check("hosts no block", none.Available && !none.HasBlock && none.BlockCount == 0);

            string text = "127.0.0.1 localhost\r\n" +
                "# >>> discord-media-pin (auto) >>>\r\n" +
                "162.159.141.232 discord.com media.discordapp.net # inline\r\n" +
                "\r\n" +
                "# comment inside\r\n" +
                "162.159.131.233 cdn.discordapp.com\r\n" +
                "# <<< discord-media-pin (auto) <<<\r\n" +
                "10.0.0.1 discord.com\r\n";
            HostsBlockStatus one = HostsInspector.InspectText(text);
            Check("hosts block found", one.HasBlock && one.BlockCount == 1);
            EqInt("hosts line count", 2, one.HostLineCount);
            EqInt("hosts address count", 2, one.Addresses.Count);
            EqInt("hosts name count", 3, one.HostNames.Count);
            Check("hosts names listed", one.HostNames.Contains("discord.com") && one.HostNames.Contains("media.discordapp.net") && one.HostNames.Contains("cdn.discordapp.com"));
            Check("hosts outside block ignored", !one.Addresses.Contains("10.0.0.1"));

            string two = "  # >>> DISCORD-MEDIA-PIN (AUTO) >>>  \r\n1.1.1.1 a.test a2.test\r\n2.2.2.2 b.test\r\n# <<< discord-media-pin (auto) <<<\r\n" +
                "# >>> discord-media-pin (auto) >>>\r\n1.1.1.1 a.test\r\n# <<< discord-media-pin (auto) <<<\r\n";
            HostsBlockStatus multi = HostsInspector.InspectText(two);
            Check("hosts two blocks case-insensitive", multi.HasBlock && multi.BlockCount == 2);
            EqInt("hosts dedup addresses", 2, multi.Addresses.Count);
            EqInt("hosts dedup names", 3, multi.HostNames.Count);
            EqInt("hosts total host lines", 3, multi.HostLineCount);

            HostsBlockStatus unclosed = HostsInspector.InspectText("# >>> discord-media-pin (auto) >>>\r\n1.2.3.4 x.test\r\n");
            Check("hosts unclosed block not counted", !unclosed.HasBlock && unclosed.BlockCount == 0);

            HostsBlockStatus empty = HostsInspector.InspectText("");
            Check("hosts empty text", !empty.HasBlock);

            string path = Path.Combine(tmp, "hosts-utf8");
            File.WriteAllText(path, text, new UTF8Encoding(true));
            HostsInspector inspector = new HostsInspector(path);
            HostsBlockStatus file = inspector.Inspect();
            Check("hosts file with BOM", file.Available && file.HasBlock && file.HostLineCount == 2);
            Eq("hosts markers constants", "# >>> discord-media-pin (auto) >>>", HostsInspector.PinStart);
            Eq("hosts end marker constant", "# <<< discord-media-pin (auto) <<<", HostsInspector.PinEnd);

            HostsInspector missing = new HostsInspector(Path.Combine(tmp, "nope-hosts"));
            HostsBlockStatus missingStatus = missing.Inspect();
            Check("hosts missing unavailable", !missingStatus.Available && !string.IsNullOrEmpty(missingStatus.Error));
            Check("hosts null path unavailable", !HostsInspector.InspectFile(null).Available);
            Check("hosts system path", HostsInspector.SystemHostsPath().EndsWith("System32\\drivers\\etc\\hosts", StringComparison.OrdinalIgnoreCase));
        }

        // ---------------------------------------------------------------- discord
        private static void TestDiscord(string tmp)
        {
            string baseDir = Path.Combine(tmp, "lad");
            FakeDiscordEnvironment env = new FakeDiscordEnvironment();
            env.BaseFolder = baseDir;
            DiscordController dc = new DiscordController(env);

            EqInt("discord none running", 0, dc.GetRunningChannels().Count);
            DiscordRestartResult empty = dc.RestartRunning();
            Check("discord none: nothing killed", env.Killed.Count == 0 && env.StartedFiles.Count == 0 && env.Delays.Count == 0);
            Check("discord none: empty result", empty.RunningChannels.Count == 0 && empty.RestartedChannels.Count == 0);

            env.Pids["DiscordDevelopment"] = new List<int> { 44 };
            env.Pids["DiscordPTB"] = new List<int> { 22 };
            env.Pids["Discord"] = new List<int> { 11, 12 };
            IList<string> running = dc.GetRunningChannels();
            Eq("discord channel order", "Discord,DiscordPTB,DiscordDevelopment", string.Join(",", running.ToArray()));

            env.ExistingFiles.Add(Path.Combine(baseDir, "Discord", "Update.exe"));
            env.ExistingFiles.Add(Path.Combine(baseDir, "DiscordDevelopment", "Update.exe"));
            DiscordRestartResult partial = dc.RestartRunning();
            Check("discord killed running only", env.Killed.Count == 4 && env.Killed.Contains(11) && env.Killed.Contains(12) && env.Killed.Contains(22) && env.Killed.Contains(44));
            Check("discord single 1200ms delay", env.Delays.Count == 1 && env.Delays[0] == 1200);
            EqInt("discord started count", 2, env.StartedFiles.Count);
            Eq("discord updater path stable", Path.Combine(baseDir, "Discord", "Update.exe"), env.StartedFiles[0]);
            Eq("discord args stable", "--processStart Discord.exe", env.StartedArgs[0]);
            Eq("discord updater path development", Path.Combine(baseDir, "DiscordDevelopment", "Update.exe"), env.StartedFiles[1]);
            Eq("discord args development", "--processStart DiscordDevelopment.exe", env.StartedArgs[1]);
            Check("discord missing updater reported", partial.MissingUpdaterChannels.Count == 1 && partial.MissingUpdaterChannels[0] == "DiscordPTB");
            EqInt("discord restarted count", 2, partial.RestartedChannels.Count);

            // Start errors are reported per channel.
            FakeDiscordEnvironment env2 = new FakeDiscordEnvironment();
            env2.BaseFolder = baseDir;
            env2.Pids["Discord"] = new List<int> { 5 };
            env2.ExistingFiles.Add(Path.Combine(baseDir, "Discord", "Update.exe"));
            env2.ThrowOnStart.Add("Discord");
            DiscordRestartResult failed = new DiscordController(env2).RestartRunning();
            Check("discord start error reported", failed.StartErrors.ContainsKey("Discord") && failed.RestartedChannels.Count == 0);

            // Outcome builder for Discord restarts.
            DiscordRestartResult r = new DiscordRestartResult();
            OperationOutcome o = OutcomeBuilder.BuildDiscord(r);
            Check("discord outcome none running is warning", o.IsWarning && !o.IsError && o.Title == Strings.DiscordNotRunningTitle);

            r = new DiscordRestartResult();
            r.RunningChannels.Add("Discord");
            r.RestartedChannels.Add("Discord");
            o = OutcomeBuilder.BuildDiscord(r);
            Check("discord outcome success", o.IsSuccess && o.Title == Strings.DiscordRestartSuccessTitle && o.Message.Contains("Discord"));

            r = new DiscordRestartResult();
            r.RunningChannels.Add("Discord");
            r.MissingUpdaterChannels.Add("Discord");
            o = OutcomeBuilder.BuildDiscord(r);
            Check("discord outcome missing updater is error", o.IsError && o.Title == Strings.DiscordRestartAllFailedTitle && o.Message.Contains("Update.exe для канала Discord"), o.Message);

            r = new DiscordRestartResult();
            r.RunningChannels.Add("Discord");
            r.RunningChannels.Add("DiscordPTB");
            r.RestartedChannels.Add("Discord");
            r.MissingUpdaterChannels.Add("DiscordPTB");
            o = OutcomeBuilder.BuildDiscord(r);
            Check("discord outcome partial", o.IsError && o.Title == Strings.DiscordRestartPartialTitle && o.Message.Contains("DiscordPTB"), o.Message);

            r = new DiscordRestartResult();
            r.StartErrors["*"] = "boom";
            o = OutcomeBuilder.BuildDiscord(r);
            Check("discord outcome fatal exception is error", o.IsError && o.Title == Strings.DiscordRestartAllFailedTitle && o.Message.Contains("boom"), o.Message);
        }

        // ---------------------------------------------------------------- network
        private static void TestNetwork(string tmp)
        {
            Check("vpn pattern wireguard", NetworkStatusEvaluator.IsVpnAdapter(new AdapterSnapshot { Name = "WireGuard Tunnel" }));
            Check("vpn pattern tap", NetworkStatusEvaluator.IsVpnAdapter(new AdapterSnapshot { Description = "TAP-Windows Adapter V9" }));
            Check("vpn pattern l2tp", NetworkStatusEvaluator.IsVpnAdapter(new AdapterSnapshot { Name = "WAN Miniport (L2TP)" }));
            Check("vpn pattern not ethernet", !NetworkStatusEvaluator.IsVpnAdapter(new AdapterSnapshot { Name = "Ethernet", Description = "Realtek PCIe GbE" }));
            Check("vpn pattern not wifi", !NetworkStatusEvaluator.IsVpnAdapter(new AdapterSnapshot { Name = "Wi-Fi", Description = "Intel Wireless" }));
            Check("vpn pattern null", !NetworkStatusEvaluator.IsVpnAdapter(null));

            NetworkSnapshot snap = new NetworkSnapshot();
            snap.Adapters.Add(new AdapterSnapshot { Name = "Ethernet", InterfaceIndex = 1, IsUp = true });
            snap.Adapters.Add(new AdapterSnapshot { Name = "WireGuard Tunnel", InterfaceIndex = 2, IsUp = true });
            snap.Routes.Add(new RouteSnapshot { Destination = "0.0.0.0", Mask = "0.0.0.0", InterfaceIndex = 1, Metric1 = 25 });
            NetworkStatus st = NetworkStatusEvaluator.Evaluate(snap);
            Check("network vpn idle when default route physical", st.Kind == NetworkStatusKind.VpnIdle && st.AdapterNames == "WireGuard Tunnel", st.Kind + " " + st.AdapterNames);

            snap.Routes.Add(new RouteSnapshot { Destination = "0.0.0.0", Mask = "0.0.0.0", InterfaceIndex = 2, Metric1 = 5 });
            st = NetworkStatusEvaluator.Evaluate(snap);
            Check("network vpn default lowest metric", st.Kind == NetworkStatusKind.VpnDefault && st.AdapterNames == "WireGuard Tunnel", st.Kind + " " + st.AdapterNames);

            snap.Routes.Clear();
            snap.Routes.Add(new RouteSnapshot { Destination = "0.0.0.0", Mask = "0.0.0.0", InterfaceIndex = 1, Metric1 = 1 });
            snap.Routes.Add(new RouteSnapshot { Destination = "0.0.0.0", Mask = "0.0.0.0", InterfaceIndex = 2, Metric1 = 5 });
            st = NetworkStatusEvaluator.Evaluate(snap);
            // Any default route through a VPN adapter is a warning, even if a physical route has a lower metric.
            Check("network vpn default route conservative", st.Kind == NetworkStatusKind.VpnDefault, st.Kind.ToString());

            snap.Routes.Clear();
            snap.Routes.Add(new RouteSnapshot { Destination = "192.168.0.0", Mask = "255.255.0.0", InterfaceIndex = 2, Metric1 = 1 });
            snap.Adapters.RemoveAt(1);
            st = NetworkStatusEvaluator.Evaluate(snap);
            Check("network normal", st.Kind == NetworkStatusKind.Normal);

            snap.Adapters.Add(new AdapterSnapshot { Name = "Ethernet", InterfaceIndex = 3, IsUp = true });
            snap.Routes.Add(new RouteSnapshot { Destination = "0.0.0.0/0", Mask = "", InterfaceIndex = 1, Metric1 = 1 });
            snap.Adapters[0].IsUp = true;
            st = NetworkStatusEvaluator.Evaluate(snap);
            Check("network default route cidr destination", st.Kind == NetworkStatusKind.Normal, st.Kind.ToString());

            st = NetworkStatusEvaluator.Evaluate(new NetworkSnapshot { Available = false, Error = "wmi down" });
            Check("network unavailable unknown", st.Kind == NetworkStatusKind.Unknown && st.Error == "wmi down");
            st = NetworkStatusEvaluator.Evaluate(null);
            Check("network null unknown", st.Kind == NetworkStatusKind.Unknown);
        }

        // ---------------------------------------------------------------- monitor
        private static void TestMonitor(string tmp)
        {
            FakeProcessApi api = new FakeProcessApi();
            FakeServiceProbe svc = new FakeServiceProbe();
            FakeNetworkProvider net = new FakeNetworkProvider();
            DateTime now = new DateTime(2026, 12, 21, 12, 0, 0, DateTimeKind.Utc);
            BypassMonitor monitor = new BypassMonitor(api, svc, net, delegate { return now; },
                TimeSpan.FromSeconds(15), TimeSpan.FromSeconds(30));

            BypassSnapshot snap = monitor.GetBypassSnapshot(false);
            Check("monitor empty not running", snap.Kind == BypassKind.NotRunning && snap.Processes.Count == 0);
            EqInt("monitor first service query", 1, svc.Calls);

            api.Processes.Add(FakeProcessApi.Proc("winws2", 200));
            snap = monitor.GetBypassSnapshot(false);
            Check("monitor one manual", snap.Kind == BypassKind.RunningManual && !snap.AnyServiceOwned && snap.RunningServiceName == "");
            EqInt("monitor pid change requeries service", 2, svc.Calls);

            svc.SetProcessService("zapret", 202, "Running");
            api.Processes[0] = FakeProcessApi.Proc("winws2", 202);
            snap = monitor.GetBypassSnapshot(false);
            Check("monitor service owned", snap.Kind == BypassKind.ServiceManaged && snap.AnyServiceOwned && snap.RunningServiceName == "zapret");
            Check("monitor installed zapret service", snap.InstalledZapretService && snap.ZapretServiceState == "Running" && snap.ZapretServiceProcessId == 202);

            svc.Snapshot = new ServiceSnapshot(); // the service entry disappeared; a PID change triggers a requery
            api.Processes.Add(FakeProcessApi.Proc("winws", 300));
            snap = monitor.GetBypassSnapshot(false);
            Check("monitor two manual conflict", snap.Kind == BypassKind.Conflict && !snap.AnyServiceOwned, snap.Kind + " owned=" + snap.AnyServiceOwned);

            svc.SetProcessService("zapret", 300, "Running");
            api.Processes.Clear();
            api.Processes.Add(FakeProcessApi.Proc("winws", 300));
            api.Processes.Add(FakeProcessApi.Proc("winws2", 301));
            snap = monitor.GetBypassSnapshot(false);
            Check("monitor conflict with service", snap.Kind == BypassKind.Conflict && snap.AnyServiceOwned && snap.RunningServiceName == "zapret");

            // Service cache (<= 15 s): no PID change, clock moves 10 s -> cached; 16 s -> queried again.
            int before = svc.Calls;
            now = now.AddSeconds(10);
            monitor.GetBypassSnapshot(false);
            EqInt("monitor service cache hit", before, svc.Calls);
            now = now.AddSeconds(6);
            monitor.GetBypassSnapshot(false);
            EqInt("monitor service cache expired", before + 1, svc.Calls);

            // Network cache (<= 30 s).
            monitor.GetNetworkStatus(false);
            int netCalls = net.Calls;
            now = now.AddSeconds(20);
            monitor.GetNetworkStatus(false);
            EqInt("monitor network cache hit", netCalls, net.Calls);
            now = now.AddSeconds(11);
            monitor.GetNetworkStatus(false);
            EqInt("monitor network cache expired", netCalls + 1, net.Calls);
            monitor.GetNetworkStatus(true);
            EqInt("monitor network force", netCalls + 2, net.Calls);

            svc.SetProcessService("zapret", 0, "Stopped");
            snap = monitor.GetBypassSnapshot(true);
            Check("monitor installed stopped service", snap.InstalledZapretService && snap.ZapretServiceState == "Stopped" && !snap.AnyServiceOwned);

            // 0.6.0: фоновые кэши — service 60 с (смена PID сразу), сеть 120 с; foreground остаётся 15/30 с.
            FakeProcessApi apiBg = new FakeProcessApi();
            FakeServiceProbe svcBg = new FakeServiceProbe();
            FakeNetworkProvider netBg = new FakeNetworkProvider();
            DateTime nowBg = new DateTime(2026, 12, 21, 13, 0, 0, DateTimeKind.Utc);
            BypassMonitor bg = new BypassMonitor(apiBg, svcBg, netBg, delegate { return nowBg; },
                TimeSpan.FromSeconds(15), TimeSpan.FromSeconds(30));
            bg.GetBypassSnapshot(false, true);
            bg.GetNetworkStatus(false, true);
            int svcBgCalls = svcBg.Calls;
            int netBgCalls = netBg.Calls;
            nowBg = nowBg.AddSeconds(59);
            bg.GetBypassSnapshot(false, true);
            bg.GetNetworkStatus(false, true);
            Check("monitor background caches hit 59s", svcBg.Calls == svcBgCalls && netBg.Calls == netBgCalls,
                svcBg.Calls + "|" + svcBgCalls + "|" + netBg.Calls + "|" + netBgCalls);
            nowBg = nowBg.AddSeconds(2);
            bg.GetBypassSnapshot(false, true);
            bg.GetNetworkStatus(false, true);
            Check("monitor background service expired 61s, network still cached",
                svcBg.Calls == svcBgCalls + 1 && netBg.Calls == netBgCalls,
                svcBg.Calls + "|" + svcBgCalls + "|" + netBg.Calls + "|" + netBgCalls);
            apiBg.Processes.Add(FakeProcessApi.Proc("winws2", 900));
            bg.GetBypassSnapshot(false, true);
            Check("monitor background pid change requery", svcBg.Calls == svcBgCalls + 2, svcBg.Calls + "|" + svcBgCalls);
            nowBg = nowBg.AddSeconds(60);
            bg.GetBypassSnapshot(false, true);
            bg.GetNetworkStatus(false, true);
            Check("monitor background network expired 121s", netBg.Calls == netBgCalls + 1, netBg.Calls + "|" + netBgCalls);
            bg.GetNetworkStatus(true, true);
            Check("monitor background network force", netBg.Calls == netBgCalls + 2, netBg.Calls + "|" + netBgCalls);
            int svcFgCalls = svcBg.Calls;
            bg.GetBypassSnapshot(false, false);
            Check("monitor foreground service after background call", svcBg.Calls == svcFgCalls, svcBg.Calls + "|" + svcFgCalls);
        }

        // ---------------------------------------------------------------- stopper
        private static void TestStopper(string tmp)
        {
            FakeProcessApi api = new FakeProcessApi();
            FakeServiceProbe svc = new FakeServiceProbe();
            BypassStopper stopper = new BypassStopper(api, svc, TimeSpan.FromMilliseconds(200), 5, delegate (int ms) { });

            StopResult r = stopper.StopManual();
            Check("stopper nothing running", r.Kind == StopResultKind.NotRunning && api.Killed.Count == 0);

            api.Processes.Add(FakeProcessApi.Proc("winws2", 100));
            api.Processes.Add(FakeProcessApi.Proc("winws", 101));
            r = stopper.StopManual();
            Check("stopper two manual stopped", r.Kind == StopResultKind.Stopped && r.RemainingPids.Count == 0);
            Check("stopper killed both", api.Killed.Count == 2 && api.Killed.Contains(100) && api.Killed.Contains(101));

            api.Killed.Clear();
            api.Processes.Add(FakeProcessApi.Proc("winws2", 200));
            svc.SetProcessService("zapret", 200, "Running");
            r = stopper.StopManual();
            Check("stopper refuses service process", r.Kind == StopResultKind.RefusedService && r.ServiceName == "zapret");
            Check("stopper did not kill service process", api.Killed.Count == 0 && api.Processes.Count == 1);

            api.Killed.Clear();
            api.Processes.Add(FakeProcessApi.Proc("winws", 201));
            r = stopper.StopManual();
            Check("stopper refuses whole set when any service-owned", r.Kind == StopResultKind.RefusedService && api.Killed.Count == 0 && api.Processes.Count == 2);

            // Process that refuses to die within a short timeout (Sleep hook is immediate, so the loop is fast).
            StubbornProcessApi stubborn = new StubbornProcessApi();
            stubborn.Processes.Add(FakeProcessApi.Proc("winws2", 300));
            int sleeps = 0;
            DateTime deadline = DateTime.UtcNow.AddSeconds(3);
            BypassStopper stubbornStopper = new BypassStopper(stubborn, new FakeServiceProbe(), TimeSpan.FromMilliseconds(50), 5,
                delegate (int ms) { sleeps++; if (sleeps > 1) Thread.Sleep(30); });
            r = stubbornStopper.StopManual();
            Check("stopper still running after timeout", r.Kind == StopResultKind.StillRunning && r.RemainingPids.Count == 1 && r.RemainingPids[0] == 300);
            Check("stopper polled until timeout", stubborn.KillCalls == 1 && sleeps >= 2, "sleeps=" + sleeps);

            // Service refusal has priority even when a manual process is also present, and no kill is attempted.
            StubbornProcessApi mixed = new StubbornProcessApi();
            mixed.Processes.Add(FakeProcessApi.Proc("winws", 400));
            mixed.Processes.Add(FakeProcessApi.Proc("winws2", 401));
            FakeServiceProbe mixedSvc = new FakeServiceProbe();
            mixedSvc.SetProcessService("zapret", 401, "Running");
            r = new BypassStopper(mixed, mixedSvc).StopManual();
            Check("stopper mixed service refusal no kills", r.Kind == StopResultKind.RefusedService && mixed.KillCalls == 0);
        }

        // ---------------------------------------------------------------- stopper with real dummy processes
        private sealed class DummyProcesses : IBypassProcessApi
        {
            private readonly Process[] _owned;
            public DummyProcesses(params Process[] owned) { _owned = owned; }
            public List<BypassProcessInfo> List()
            {
                return new BypassProcessApi().List().Where(p => _owned.Any(child =>
                    !child.HasExited && child.Id == p.Pid)).ToList();
            }
            public bool Kill(int pid)
            {
                Process child = _owned.FirstOrDefault(p => p.Id == pid && !p.HasExited);
                if (child == null) return false;
                child.Kill();
                return true;
            }
        }

        private static void TestStopperReal(string tmp)
        {
            string exe = Process.GetCurrentProcess().MainModule.FileName;
            // Only the test process sees these names. A running tray cannot mistake them for a bypass.
            string[] names = BypassProcessApi.ProcessNames;
            string[] original = (string[])names.Clone();
            string p2 = Path.Combine(tmp, "zt-test-two.exe");
            string p1 = Path.Combine(tmp, "zt-test-one.exe");
            File.Copy(exe, p2, true);
            File.Copy(exe, p1, true);
            Process proc2 = null;
            Process proc1 = null;
            try
            {
                names[0] = Path.GetFileNameWithoutExtension(p2);
                names[1] = Path.GetFileNameWithoutExtension(p1);
                proc2 = Process.Start(NewSleepStartInfo(p2, "--sleep 60000"));
                proc1 = Process.Start(NewSleepStartInfo(p1, "--sleep 60000"));
                Thread.Sleep(500);
                DummyProcesses realApi = new DummyProcesses(proc2, proc1);
                List<BypassProcessInfo> found = realApi.List();
                bool saw2 = found.Any(p => p.Pid == proc2.Id && string.Equals(p.Name, names[0], StringComparison.OrdinalIgnoreCase));
                bool saw1 = found.Any(p => p.Pid == proc1.Id && string.Equals(p.Name, names[1], StringComparison.OrdinalIgnoreCase));
                Check("real processes detected", saw2 && saw1, "found=" + found.Count);
                if (!saw2 || !saw1) return;

                // Service-owned: must refuse and keep both alive.
                FakeServiceProbe svc = new FakeServiceProbe();
                svc.SetProcessService("zapret", proc2.Id, "Running");
                StopResult refused = new BypassStopper(realApi, svc).StopManual();
                Check("real stopper refuses service-owned set", refused.Kind == StopResultKind.RefusedService && refused.ServiceName == "zapret");
                Thread.Sleep(150);
                Check("real stopper left processes alive on refusal", !proc2.HasExited && !proc1.HasExited);

                // Manual: stops both dummy processes.
                StopResult stopped = new BypassStopper(realApi, new FakeServiceProbe(),
                    TimeSpan.FromSeconds(5), 50, null).StopManual();
                Check("real stopper stops manual processes", stopped.Kind == StopResultKind.Stopped, stopped.Kind + " " + stopped.Error);
                Check("real stopper processes exited", proc2.WaitForExit(3000) && proc1.WaitForExit(3000));
                Check("real stopper list empty", realApi.List().Count == 0);
            }
            finally
            {
                original.CopyTo(names, 0);
                KillQuiet(proc2);
                KillQuiet(proc1);
            }
        }

        private static ProcessStartInfo NewSleepStartInfo(string exe, string args)
        {
            ProcessStartInfo info = new ProcessStartInfo(exe, args);
            info.UseShellExecute = false;
            info.CreateNoWindow = true;
            return info;
        }

        private static void KillQuiet(Process p)
        {
            if (p == null) return;
            try { if (!p.HasExited) p.Kill(); } catch (Exception) { }
            try { p.Dispose(); } catch (Exception) { }
        }

        // ---------------------------------------------------------------- engine host (stub)
        private static void TestEngine(string tmp)
        {
            byte[] vendorBytes = ReadRepo("vendor\\fix-discord-media\\fix-discord-media.ps1");
            byte[] embeddedScript = new EmbeddedAssets().Read(EngineInfo.ScriptResourceName);
            string vendorHash = Sha256(vendorBytes);
            Eq("engine sha constant equals vendor", EngineInfo.ScriptSha256.ToLowerInvariant(), vendorHash.ToLowerInvariant());
            Eq("engine embedded hash equals vendor", vendorHash.ToLowerInvariant(), Sha256(embeddedScript).ToLowerInvariant());
            EqInt("engine vendor byte size", 125588, vendorBytes.Length);
            string embeddedText = Encoding.UTF8.GetString(embeddedScript);
            Check("engine vendor copy has CRLF", embeddedText.IndexOf("\r\n", StringComparison.Ordinal) >= 0);
            Check("engine constants", EngineInfo.Version == "1.12.0" && EngineInfo.Tag == "v1.12.0" &&
                EngineInfo.Commit == "1c1c14c62b7858fe8189bac96db241290fe5d6a4" && EngineInfo.CommitShort == "1c1c14c");

            byte[] wrapperBytes = ReadRepo("src\\ZapretTray\\Resources\\run.ps1");
            string wrapperText = Encoding.UTF8.GetString(wrapperBytes);
            Check("wrapper uses UTF-8 output", wrapperText.Contains("[Console]::OutputEncoding = New-Object System.Text.UTF8Encoding($false)"));
            Check("wrapper calls engine via args", wrapperText.Contains("& (Join-Path $PSScriptRoot 'fix-discord-media.ps1') @args"));
            Check("wrapper handles normal return as 0", wrapperText.Contains("if ($?) { exit 0 }"));
            Check("wrapper sets UTF-8 input without BOM", wrapperText.Contains("[Console]::InputEncoding = New-Object System.Text.UTF8Encoding($false)"));
            Check("wrapper drops a leading stdin BOM", wrapperText.Contains("0xFEFF") && wrapperText.Contains("[Console]::IsInputRedirected"));
            Check("wrapper has no Russian bytes", wrapperBytes.All(b => b < 0x80));

            EngineHost realHost = new EngineHost(Path.Combine(tmp, "lad-real"));
            string dir = realHost.GetEngineDirectory();
            Check("engine dir version-sha8", dir.EndsWith("ZapretTray\\engine\\1.12.0-9b1547a5", StringComparison.OrdinalIgnoreCase), dir);

            // Stub engine through the real wrapper and real EngineHost process plumbing.
            string stubText = File.ReadAllText(RepoPath("tests\\fakes\\stub-engine.ps1"), Encoding.UTF8);
            byte[] stubBytes = Encoding.UTF8.GetBytes(stubText);
            FakeAssets assets = new FakeAssets();
            assets.Map[EngineInfo.ScriptResourceName] = stubBytes;
            assets.Map[EngineInfo.WrapperResourceName] = wrapperBytes;
            string lad = Path.Combine(tmp, "lad");
            EngineHost host = new EngineHost(lad, assets);
            Eq("engine log dir", Path.Combine(lad, "ZapretTray", "logs"), host.LogDirectory);

            List<string> lines = new List<string>();
            EngineRunResult r = host.Run(new string[] { "-ZapretDir", "C:\\My Dir\\zapret (тест)", "-Config", "general (ALT 2).bat", "-RestartZapret", "-NoPrompt" },
                delegate (string line) { lock (lines) lines.Add(line); });
            Check("stub started and exit 0", r.Started && r.ExitCode == 0, "started=" + r.Started + " code=" + r.ExitCode + " err=" + r.LaunchError);
            Check("stub saw 6 args", r.Output.Contains("argc=6"), r.Output);
            Check("stub received quoted path with cyrillic", r.Output.Contains("arg[1]=C:\\My Dir\\zapret (тест)"), r.Output);
            Check("stub received config name", r.Output.Contains("arg[3]=general (ALT 2).bat"), r.Output);
            Check("stub stdout streamed to onLine", lines.Any(l => l == "arg[3]=general (ALT 2).bat"));
            Check("stub command line has prefix", r.CommandLine.StartsWith("-NoProfile -NonInteractive -ExecutionPolicy Bypass -File ", StringComparison.Ordinal) && r.CommandLine.Contains("-File ") && r.CommandLine.Contains("run.ps1"), r.CommandLine);
            EngineHost spacedHost = new EngineHost(Path.Combine(tmp, "lad with space"), assets);
            EngineRunResult spaced = spacedHost.Run(new string[] { "-Version" }, null);
            Check("engine wrapper path quoted when it has spaces", spaced.Started && spaced.ExitCode == 0 && spaced.CommandLine.Contains("-File \"") && spaced.CommandLine.Contains("run.ps1\""), spaced.CommandLine + " err=" + spaced.LaunchError);
            Check("stub log file exists", File.Exists(r.LogPath) && r.LogPath.StartsWith(host.LogDirectory, StringComparison.OrdinalIgnoreCase) && Path.GetFileName(r.LogPath).StartsWith("engine-"));
            Check("stub log recorded command and exit code", File.ReadAllText(r.LogPath, Encoding.UTF8).Contains("-NoProfile -NonInteractive -ExecutionPolicy Bypass -File ") &&
                File.ReadAllText(r.LogPath, Encoding.UTF8).Contains("Код выхода: 0"));
            Check("stub extracted script equals input", File.ReadAllBytes(Path.Combine(lad, "ZapretTray", "engine", "1.12.0-" + Sha256(stubBytes).Substring(0, 8).ToLowerInvariant(), "fix-discord-media.ps1")).SequenceEqual(stubBytes));
            Check("engine log latest points to last log", string.Equals(host.GetLatestEngineLogPath(), r.LogPath, StringComparison.OrdinalIgnoreCase));
            Check("stub script sha reported", string.Equals(r.ScriptSha256, Sha256(stubBytes), StringComparison.OrdinalIgnoreCase));

            // Exit codes pass through the wrapper.
            EqInt("stub exit 2", 2, host.Run(new string[] { "-StubExit", "2" }, null).ExitCode);
            EqInt("stub exit 3", 3, host.Run(new string[] { "-StubExit", "3" }, null).ExitCode);
            EqInt("stub native(5) then exit 7", 7, host.Run(new string[] { "-StubNativeExit", "5", "-StubExit", "7" }, null).ExitCode);
            EqInt("stub native(5) then return is 0", 0, host.Run(new string[] { "-StubNativeThenReturn" }, null).ExitCode);
            EqInt("stub native(5) then exit 0", 0, host.Run(new string[] { "-StubNativeExit", "5", "-StubExitNow" }, null).ExitCode);
            EngineRunResult broken = host.Run(new string[] { "-StubThrow" }, null);
            Check("stub terminating error is non-zero", broken.Started && broken.ExitCode != 0, "code=" + broken.ExitCode);
            Check("stub error text captured", (broken.Output + broken.ErrorOutput).Contains("stub-boom"), broken.Output + "|" + broken.ErrorOutput);

            // Environment variable DISCORD_MEDIA_FIX_MENU is removed for the child.
            string oldMenu = Environment.GetEnvironmentVariable("DISCORD_MEDIA_FIX_MENU");
            try
            {
                Environment.SetEnvironmentVariable("DISCORD_MEDIA_FIX_MENU", "1");
                EngineRunResult menu = host.Run(new string[] { "-StubMenu" }, null);
                Check("engine child env menu removed", menu.Output.Contains("menu=[]"), menu.Output);
            }
            finally
            {
                Environment.SetEnvironmentVariable("DISCORD_MEDIA_FIX_MENU", oldMenu);
            }

            // stdin is closed: a blocking read returns immediately with null.
            EngineRunResult stdin = host.Run(new string[] { "-StubStdin" }, null);
            Check("engine stdin closed", stdin.Started && stdin.ExitCode == 0 && stdin.Output.Contains("stdin=[]"), stdin.Output);

            // UTF-8 stdout/stderr and log without mojibake.
            EngineRunResult utf = host.Run(new string[] { "-StubCyrillic", "-StubErr", "-StubExit", "2" }, null);
            Check("engine stdout utf-8 cyrillic", utf.Output.Contains("cyr=[Привет, мир]"), utf.Output);
            Check("engine stderr captured", utf.ErrorOutput.Contains("stub-stderr-line"), utf.ErrorOutput);
            string logText = File.ReadAllText(utf.LogPath, Encoding.UTF8);
            Check("engine log utf-8 cyrillic", logText.Contains("cyr=[Привет, мир]"));
            Check("engine log marks stdout stderr", logText.Contains("[stdout] ") && logText.Contains("[stderr] stub-stderr-line"));
            Check("engine log exit code 2", logText.Contains("Код выхода: 2"));
            Check("engine log has BOM", File.ReadAllBytes(utf.LogPath).Take(3).SequenceEqual(new byte[] { 0xEF, 0xBB, 0xBF }));

            // Mutating commands have no common timeout: a 700 ms script runs to completion.
            EngineRunResult slow = host.Run(new string[] { "-StubSleepMs", "700" }, null);
            Check("engine no short timeout", slow.Started && slow.ExitCode == 0 && slow.DurationMilliseconds >= 600, "duration=" + slow.DurationMilliseconds);

            // Tampered extracted script is overwritten before the next run (SHA-256 checked each run).
            string engineDir = Path.Combine(lad, "ZapretTray", "engine", "1.12.0-" + Sha256(stubBytes).Substring(0, 8).ToLowerInvariant());
            string extracted = Path.Combine(engineDir, "fix-discord-media.ps1");
            File.AppendAllText(extracted, "\r\n# tampered");
            EngineRunResult afterTamper = host.Run(new string[] { "-Version" }, null);
            Check("tampered engine rerun works", afterTamper.Started && afterTamper.ExitCode == 0, "code=" + afterTamper.ExitCode + " err=" + afterTamper.LaunchError);
            Check("tampered engine re-extracted", File.ReadAllBytes(extracted).SequenceEqual(stubBytes));

            // Missing powershell.exe -> Started=false with a clear error and a log.
            EngineHost noPs = new EngineHost(Path.Combine(tmp, "lad-nops"), assets, Path.Combine(tmp, "missing-powershell.exe"));
            EngineRunResult np = noPs.Run(new string[] { "-StubExit", "0" }, null);
            Check("engine missing powershell not started", !np.Started && np.ExitCode == -1 && np.LaunchError.Contains("missing-powershell.exe"));
            Check("engine missing powershell log written", File.Exists(np.LogPath) && File.ReadAllText(np.LogPath, Encoding.UTF8).Contains("процесс не стартовал"));

            // Missing resource -> Prepare fails, Started=false.
            FakeAssets emptyAssets = new FakeAssets();
            EngineHost noRes = new EngineHost(Path.Combine(tmp, "lad-nores"), emptyAssets);
            EngineRunResult nr = noRes.Run(new string[] { "-Version" }, null);
            Check("engine missing resource not started", !nr.Started && !string.IsNullOrEmpty(nr.LaunchError));

            // Log path collisions get a suffix.
            string logDir = Path.Combine(tmp, "collide");
            DateTime fixedNow = new DateTime(2026, 12, 21, 9, 8, 7);
            string l1 = LogFiles.CreateEngineLogPath(logDir, fixedNow);
            File.WriteAllText(l1, "x");
            string l2 = LogFiles.CreateEngineLogPath(logDir, fixedNow);
            File.WriteAllText(l2, "x");
            string l3 = LogFiles.CreateEngineLogPath(logDir, fixedNow);
            Check("log collision suffix -2", Path.GetFileName(l2) == "engine-20261221-090807-2.log", Path.GetFileName(l2));
            Check("log collision suffix -3", Path.GetFileName(l3) == "engine-20261221-090807-3.log", Path.GetFileName(l3));
        }

        // ---------------------------------------------------------------- engine host (real v1.12.0)
        private static void TestEngineReal(string tmp)
        {
            string lad = Path.Combine(tmp, "lad");
            EngineHost host = new EngineHost(lad, new EmbeddedAssets());

            // -Version
            EngineRunResult ver = host.Run(new string[] { "-Version" }, null);
            Check("real engine -Version exit 0", ver.Started && ver.ExitCode == 0, "started=" + ver.Started + " code=" + ver.ExitCode + " err=" + ver.LaunchError);
            Check("real engine -Version output", ver.Output.Contains("fix-discord-media 1.12.0") || ver.Output.Contains("fix-discord-media"), ver.Output);
            string engineDir = Path.Combine(lad, "ZapretTray", "engine", "1.12.0-9b1547a5");
            string extracted = Path.Combine(engineDir, "fix-discord-media.ps1");
            Check("real engine extracted hash", File.Exists(extracted) && string.Equals(Sha256(File.ReadAllBytes(extracted)), EngineInfo.ScriptSha256, StringComparison.OrdinalIgnoreCase));
            Check("real engine version log written", File.Exists(ver.LogPath) && File.ReadAllText(ver.LogPath, Encoding.UTF8).Contains("Код выхода: 0"));

            // -ShowConfigs contract on the same set of .bat files, without touching the system hosts or needing admin.
            string zapretDir = Path.Combine(tmp, "flowseal-contract");
            Directory.CreateDirectory(Path.Combine(zapretDir, "bin"));
            File.WriteAllText(Path.Combine(zapretDir, "bin", "winws2.exe"), "stub");
            string[] bats = new string[] { "general.bat", "general (ALT 2).bat", "general (ALT 10).bat", "beta ALT 3.bat",
                "service.bat", "install.bat", "uninstall.bat", "remove.bat", "stop.bat", "remove_service.bat", "update.bat",
                "check.bat", "vpn-guard.bat", "my-vpn-guard-x.bat", "discord-media-fix.bat", "start-discord.bat" };
            foreach (string b in bats) File.WriteAllText(Path.Combine(zapretDir, b), "@echo off");
            string hostsFile = Path.Combine(tmp, "hosts-contract.txt");
            File.WriteAllText(hostsFile, "127.0.0.1 localhost\r\n");

            EngineRunResult sc = host.Run(new string[] { "-ShowConfigs", "-DryRun", "-ZapretDir", zapretDir, "-HostsFile", hostsFile, "-NoPrompt" }, null);
            {
                Check("real engine -ShowConfigs exit 0", sc.Started && sc.ExitCode == 0, "started=" + sc.Started + " code=" + sc.ExitCode + " err=" + sc.LaunchError + " out=" + sc.Output);
                List<string> engineNames = new List<string>();
                Regex rx = new Regex(@"^\s*\[\d+\]\s+(.+?\.bat)(?:\s+<- default)?\s*$", RegexOptions.IgnoreCase);
                foreach (string raw in sc.Output.Replace("\r\n", "\n").Split('\n'))
                {
                    Match m = rx.Match(raw.TrimEnd());
                    if (m.Success) engineNames.Add(m.Groups[1].Value);
                }
                List<string> csNames = FlowsealConfigs.List(zapretDir);
                List<string> a = engineNames.OrderBy(x => x, StringComparer.OrdinalIgnoreCase).ToList();
                List<string> b = csNames.OrderBy(x => x, StringComparer.OrdinalIgnoreCase).ToList();
                Eq("contract ALT set equals engine", string.Join("|", a.ToArray()), string.Join("|", b.ToArray()));
                Check("engine order is lexicographic", engineNames.IndexOf("general (ALT 10).bat") < engineNames.IndexOf("general (ALT 2).bat"));
                Check("C# order is natural (documented deviation)", csNames.IndexOf("general (ALT 2).bat") < csNames.IndexOf("general (ALT 10).bat"));
                Check("contract hosts file untouched", File.ReadAllText(hostsFile) == "127.0.0.1 localhost\r\n");
                Check("contract no last-config written next to flowseal", !File.Exists(Path.Combine(zapretDir, "last-config.txt")));
            }
        }
    }
}
