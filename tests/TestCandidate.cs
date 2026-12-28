using System;
using System.Diagnostics;
using System.Drawing;
using System.IO;
using System.Reflection;
using System.Threading;
using System.Threading.Tasks;
using System.Windows.Forms;
using ZapretTray.Core;
using ZapretTray.UI;

namespace ZapretTray.Tests
{
    internal static partial class TestMain
    {
        private static void TestCandidate(string tmp)
        {
            string archive = WriteBytes(tmp, "long.zip", FlowsealZip("2.4.0",
                extraName: "zapret-discord-youtube-2.4.0/" + new string('x', 270), extraText: "test"));
            string before = Sha256(File.ReadAllBytes(archive));
            string folder, error;
            Check("overlong zip component refused without changing original",
                !FlowsealUpdateService.TryExtractAndValidate(archive, Path.Combine(tmp, "staging"),
                    "2.4.0", out folder, out error) && !string.IsNullOrEmpty(error)
                    && before == Sha256(File.ReadAllBytes(archive)), error);
            TestSettingsConflict(tmp);
            TestCompetingStores(tmp);
            TestActiveRecovery(tmp);
            TestFirstLaunch(tmp);
            TestDialogBounds();
            foreach (bool self in new[] { false, true })
            foreach (bool owner in new[] { false, true })
            foreach (Keys key in new[] { Keys.Enter, Keys.Escape, Keys.Tab, Keys.Shift | Keys.Tab, Keys.None })
                TestConsent(self, owner, key);

            string exe = Application.ExecutablePath;
            SchTasksResult pipes = new SchTasksRunner(exe, 5000).Run("--pipes");
            Check("scheduler drains both pipes", pipes.ExitCode == 7 && pipes.StdOut == new string('o', 131072)
                && pipes.StdErr == new string('e', 131072), pipes.LaunchError);
            foreach (string args in new[] { "--sleep 1500", "--inherit" })
            {
                string pidFile = Path.Combine(tmp, "pipe-child.pid");
                string command = args == "--inherit" ? args + " \"" + pidFile + "\"" : args;
                Stopwatch timer = Stopwatch.StartNew();
                SchTasksResult timeout = new SchTasksRunner(exe, 250).Run(command);
                timer.Stop();
                Console.WriteLine("scheduler {0}: {1} ms", args, timer.ElapsedMilliseconds);
                Check("scheduler bounded " + args, timer.ElapsedMilliseconds < 1250 &&
                    timeout.ExitCode == -1 && timeout.LaunchError == Strings.AutostartTimeout);
                if (args == "--inherit")
                {
                    // The descendant holds the test executable as well as the pipe.
                    // Reap it outside the measured call before another build starts.
                    int pid = int.Parse(File.ReadAllText(pidFile));
                    Process child;
                    try { child = Process.GetProcessById(pid); }
                    catch (ArgumentException) { child = null; }
                    using (child)
                        Check("pipe child released test executable", child == null || child.WaitForExit(5000));
                }
            }
        }

        private static void TestCompetingStores(string tmp)
        {
            for (int i = 0; i < 20; i++)
            {
                string directory = Path.Combine(tmp, "writers" + i);
                SettingsStore first = new SettingsStore(directory);
                SettingsStore second = new SettingsStore(directory);
                first.Save(new AppSettings());
                bool bad;
                AppSettings a = first.Load(out bad);
                AppSettings b = second.Load(out bad);
                a.SelectedConfig = "first.bat";
                b.PinnedConfig = "second.bat";
                using (Barrier gate = new Barrier(2))
                {
                    Func<SettingsStore, AppSettings, bool> save = (store, value) =>
                    {
                        if (!gate.SignalAndWait(5000)) throw new TimeoutException("writer barrier");
                        try { store.Save(value); return true; }
                        catch (IOException) { return false; }
                    };
                    Task<bool> left = Task.Run(() => save(first, a));
                    Task<bool> right = Task.Run(() => save(second, b));
                    Task.WaitAll(left, right);
                    AppSettings actual = first.Load(out bad);
                    Check("concurrent settings: one winner " + i, left.Result != right.Result && !bad &&
                        actual.SelectedConfig == (left.Result ? "first.bat" : "") &&
                        actual.PinnedConfig == (right.Result ? "second.bat" : ""));
                }
            }
        }

        private static void TestSettingsConflict(string tmp)
        {
            foreach (string action in new[] { "modify", "delete", "lock" })
            {
                Harness h = new Harness(tmp, action);
                h.SaveSettings("general.bat");
                AppController c = h.MakeController();
                string path = h.Settings.FilePath;
                if (action == "modify") File.AppendAllText(path, " ");
                if (action == "delete") File.Delete(path);
                string expected = File.Exists(path) ? Sha256(File.ReadAllBytes(path)) : null;
                using (action == "lock" ? File.Open(path, FileMode.Open, FileAccess.Read, FileShare.Read) : null)
                {
                    Check(action + " pin rejected", !c.SetPinnedConfig("general (ALT 2).bat")
                        && !c.State.IsPinned && !string.IsNullOrEmpty(c.SettingsWriteError)
                        && c.State.LaunchNotice.Contains(c.SettingsWriteError));
                    Check(action + " selection retained", !c.SelectConfig("general (ALT 2).bat")
                        && c.State.SelectedConfig == "general.bat");
                    Check(action + " connect retained", !c.TrySetAutoConnectOnStart(false) && c.State.AutoConnectOnStart);
                    Check(action + " watchdog retained", !c.TrySetDiscordWatchdog(true) && !c.State.DiscordWatchdogEnabled);
                }
                Eq(action + " external data preserved", expected, File.Exists(path) ? Sha256(File.ReadAllBytes(path)) : null);
                Check(action + " no false success", !File.ReadAllText(Path.Combine(h.LogDir, "app.log"))
                    .Contains(string.Format(Strings.PinnedLogSetFormat, "general (ALT 2).bat")));
            }
            Harness pinned = new Harness(tmp, "unpin");
            pinned.SaveSettings("general.bat");
            AppController ctrl = pinned.MakeController();
            Check("initial pin", ctrl.SetPinnedConfig("general.bat"));
            File.AppendAllText(pinned.Settings.FilePath, " ");
            ctrl.PinnedChangeConfirmation = delegate { return true; };
            Check("conflicting pin and selection atomic", !ctrl.SelectConfig("general (ALT 2).bat")
                && ctrl.State.PinnedConfig == "general.bat" && ctrl.State.SelectedConfig == "general.bat");
            Check("conflicting unpin refused", !ctrl.ClearPinnedConfig() && ctrl.State.IsPinned);
        }

        private static void TestActiveRecovery(string tmp)
        {
            ActiveRunStore store = new ActiveRunStore(Path.Combine(tmp, "recovery"));
            ActiveRun run = new ActiveRun { Config = "general.bat", StartedAtUtc = DateTime.UtcNow };
            run.Processes.Add(new ActiveProcessInfo { Name = "winws2", Pid = 42, StartTimeUtc = run.StartedAtUtc });
            store.Save(run);
            string path = store.FilePath;
            string hash = Sha256(File.ReadAllBytes(path));
            File.WriteAllText(path + ".tmp", "other");
            run.Config = "general (ALT 2).bat";
            bool refused = false;
            using (File.Open(path, FileMode.Open, FileAccess.Read, FileShare.Read))
            {
                try { store.Save(run); }
                catch (IOException) { refused = true; }
                catch (UnauthorizedAccessException) { refused = true; }
            }
            Check("active failed replace retains bytes and unrelated temp", refused &&
                Sha256(File.ReadAllBytes(path)) == hash && File.ReadAllText(path + ".tmp") == "other" &&
                Directory.GetFiles(Path.GetDirectoryName(path), "*.tmp").Length == 1);
            using (Process child = Process.Start(new ProcessStartInfo(Application.ExecutablePath,
                "--interrupt-active \"" + path + "\"") { UseShellExecute = false, CreateNoWindow = true }))
            {
                Check("interrupted before replace", child.WaitForExit(5000) && child.ExitCode == 31);
            }
            Check("active restart reads intact original", store.Load().Config == "general.bat" &&
                Sha256(File.ReadAllBytes(path)) == hash);
            store.Save(run);
            Eq("active after retry", run.Config, store.Load().Config);
        }

        private static void TestFirstLaunch(string tmp)
        {
            for (int mode = 0; mode < 5; ++mode)
            {
                Harness h = new Harness(tmp, "first" + mode);
                FakeAutostartManager scheduler = new FakeAutostartManager();
                h.Autostart = scheduler;
                AppController c = h.MakeController();
                bool start = (mode & 1) != 0, connect = (mode & 2) != 0;
                using (FirstRunDialog d = new FirstRunDialog(h.ZapretDir, true, "", c.ConfigureFirstRun, null, 1f))
                {
                    d.StartPosition = FormStartPosition.Manual;
                    d.Location = new Point(-28000, -28000);
                    d.Shown += delegate
                    {
                        d.BeginInvoke(new Action(delegate
                        {
                            Check("first visible defaults " + mode, d.StartWithWindows.Visible && d.ConnectOnStart.Visible
                                && d.StartWithWindows.Checked && d.ConnectOnStart.Checked);
                            d.StartWithWindows.Checked = start;
                            d.ConnectOnStart.Checked = connect;
                            Check("first no early writes " + mode, !File.Exists(h.Settings.FilePath) && scheduler.EnableCalls == 0);
                            if (mode == 4) d.CancelButton.PerformClick();
                            else d.AcceptButton.PerformClick();
                        }));
                    };
                    Eq("first result " + mode, mode == 4 ? DialogResult.Cancel : DialogResult.OK, d.ShowDialog());
                }
                if (mode == 4)
                {
                    Check("cancel untouched", !File.Exists(h.Settings.FilePath) && scheduler.EnableCalls == 0 && scheduler.DisableCalls == 0);
                    continue;
                }
                bool bad;
                AppSettings saved = new SettingsStore(h.LocalAppData).Load(out bad);
                Check("first saved " + mode, !bad && saved.AutostartWithWindows == start && saved.AutoConnectOnStart == connect);
                Check("first scheduler " + mode, scheduler.EnableCalls == (start ? 1 : 0)
                    && (!start || scheduler.LastEnableAutoConnect == connect) && scheduler.DisableCalls == 0);
                AppState next = h.MakeController().State;
                Check("first restart " + mode, next.AutostartWithWindows == start && next.AutoConnectOnStart == connect);
            }
            Harness conflict = new Harness(tmp, "first-conflict");
            FakeAutostartManager tasks = new FakeAutostartManager();
            conflict.Autostart = tasks;
            AppController controller = conflict.MakeController();
            Check("first invalid", controller.ConfigureFirstRun(tmp, true, false) != null && tasks.EnableCalls == 0);
            Directory.CreateDirectory(Path.GetDirectoryName(conflict.Settings.FilePath));
            File.WriteAllText(conflict.Settings.FilePath, "{}");
            Check("concurrent first settings preserved", controller.ConfigureFirstRun(conflict.ZapretDir, true, true) != null &&
                tasks.EnableCalls == 0 && File.ReadAllText(conflict.Settings.FilePath) == "{}");
            Harness failure = new Harness(tmp, "first-scheduler");
            failure.Autostart = new FakeAutostartManager { Error = "scheduler refused" };
            AppController failed = failure.MakeController();
            Check("first scheduler error visible", failed.ConfigureFirstRun(failure.ZapretDir, true, true) == null &&
                !failed.State.AutostartEnabled && failed.State.AutostartErrorText.Contains("scheduler refused"));
        }

        private static void TestDialogBounds()
        {
            foreach (float scale in new[] { 1f, 1.25f, 1.5f, 1.75f, 2f })
            foreach (Size size in new[] { new Size(1024, 728), new Size(1280, 680),
                new Size(1366, 728), new Size(1920, 1040), Screen.PrimaryScreen.WorkingArea.Size })
            {
                Rectangle area = new Rectangle(-size.Width, 0, size.Width, size.Height);
                using (FirstRunDialog first = new FirstRunDialog("", true, false, path => null, null, scale))
                using (UpdateDialog tray = UpdateDialog.ForSelfUpdate(FakeSelfUpdateService.Available("1.2.4"), null, scale))
                using (UpdateDialog flow = UpdateDialog.ForFlowseal(new FlowsealUpdatePlan {
                    SourceUrl = "https://github.com/" + new string('x', 150), Digest = "sha256:" + new string('a', 64)
                }, null, scale))
                {
                    VerifyFrame(first, first.Body, first.FitTo, area, "first " + scale);
                    VerifyFrame(tray, tray.Body, tray.FitTo, area, "tray " + scale);
                    VerifyFrame(flow, flow.Body, flow.FitTo, area, "flow " + scale);
                }
            }
        }

        private static void VerifyFrame(Form form, Panel body, Action<Rectangle> fit, Rectangle area, string label)
        {
            form.StartPosition = FormStartPosition.Manual;
            form.Location = new Point(-28000, -28000);
            form.ShowInTaskbar = false;
            form.Show();
            Application.DoEvents();
            form.StartPosition = FormStartPosition.CenterScreen;
            fit(area);
            Rectangle fitted = form.Bounds;
            form.Location = new Point(-28000, -28000);
            form.PerformLayout();
            Check(label + " area " + area.Size, area.Contains(fitted), fitted.ToString());
            UpdateDialog update = form as UpdateDialog;
            FirstRunDialog first = form as FirstRunDialog;
            if (first != null)
            {
                Check(label + " path usable", first.PathBox.Width >= 100, first.PathBox.Width.ToString());
                foreach (FlatCheckBox box in new[] { first.StartWithWindows, first.ConnectOnStart })
                {
                    body.ScrollControlIntoView(box);
                    Check(label + " option reachable " + box.TabIndex,
                        body.ClientRectangle.Contains(body.RectangleToClient(box.Parent.RectangleToScreen(box.Bounds))));
                }
            }
            foreach (Control button in new[] { update == null ? (Control)form.AcceptButton : update.YesButton, (Control)form.CancelButton })
            {
                Rectangle bounds = form.RectangleToClient(button.Parent.RectangleToScreen(button.Bounds));
                Check(label + " footer " + button.Text, form.ClientRectangle.Contains(bounds) &&
                    bounds.Top >= form.RectangleToClient(body.RectangleToScreen(body.ClientRectangle)).Bottom,
                    bounds.ToString());
            }
            if (update != null && body.DisplayRectangle.Height > body.ClientSize.Height)
            {
                MethodInfo scroll = typeof(UpdateDialog).GetMethod("ProcessCmdKey", BindingFlags.Instance | BindingFlags.NonPublic);
                for (int i = 0; i < 5; i++) scroll.Invoke(update, new object[] { new Message(), Keys.PageDown });
            }
            else body.AutoScrollPosition = new Point(0, body.DisplayRectangle.Height);
            Check(label + " scroll end", body.ClientSize.Height > 0 && body.Controls[0].Bottom <= body.ClientSize.Height + 1,
                body.Controls[0].Bounds + "/" + body.ClientSize);
        }

        private static void TestConsent(bool self, bool owned, Keys key)
        {
            using (Form owner = new Form())
            using (UpdateDialog d = self
                ? UpdateDialog.ForSelfUpdate(FakeSelfUpdateService.Available("1.2.4"), null, 1f)
                : UpdateDialog.ForFlowseal(new FlowsealUpdatePlan { LatestVersion = "2.4.0" }, null, 1f))
            {
                string label = "modal " + self + "/" + owned + "/" + key;
                owner.StartPosition = d.StartPosition = FormStartPosition.Manual;
                owner.Location = d.Location = new Point(-28000, -28000);
                owner.ShowInTaskbar = false;
                if (owned) owner.Show();
                bool tab = (key & Keys.KeyCode) == Keys.Tab;
                Exception failure = null;
                d.Shown += delegate
                {
                    d.BeginInvoke(new Action(delegate
                    {
                        try
                        {
                            Check(label + " initial refusal", d.ActiveControl == d.NoButton);
                            if (key == Keys.None) { d.Close(); return; }
                            MethodInfo dispatch = typeof(Form).GetMethod("ProcessDialogKey",
                                BindingFlags.Instance | BindingFlags.NonPublic);
                            dispatch.Invoke(d, new object[] { key });
                            if (tab)
                            {
                                Check(label + " explicit focus", d.ActiveControl == d.YesButton);
                                dispatch.Invoke(d, new object[] { Keys.Enter });
                            }
                            Check(label + " handled", d.DialogResult != DialogResult.None);
                        }
                        catch (Exception ex) { failure = ex; }
                        finally { if (d.DialogResult == DialogResult.None) d.DialogResult = DialogResult.Cancel; }
                    }));
                };
                DialogResult actual = DialogOnTop.ShowModal(d, owned ? owner : null);
                Check(label + " result", failure == null && actual == (tab ? DialogResult.Yes : DialogResult.No),
                    actual + " " + failure);
            }
        }
    }
}
