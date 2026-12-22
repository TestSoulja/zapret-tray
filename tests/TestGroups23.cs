using System;
using System.IO;
using System.Text;
using ZapretTray.Core;
using ZapretTray.UI;

namespace ZapretTray.Tests
{
    internal static partial class TestMain
    {
        private static void TestAtomicRelease121(string tmp)
        {
            string dir = Directory.CreateDirectory(Path.Combine(tmp, "atomic")).FullName;
            string path = Path.Combine(dir, "original");
            File.WriteAllText(path, "before");
            File.WriteAllText(path + ".tmp", "unrelated");
            byte[] data = Encoding.UTF8.GetBytes("after");
            bool refused = false;
            using (File.Open(path, FileMode.Open, FileAccess.Read, FileShare.Read))
            {
                try { AtomicFile.Write(path, data); }
                catch (IOException) { refused = true; }
                catch (UnauthorizedAccessException) { refused = true; }
            }
            Check("121 Replace failure keeps original", refused && File.ReadAllText(path) == "before");
            Check("121 Replace leaves unrelated temp alone", File.ReadAllText(path + ".tmp") == "unrelated"
                && Directory.GetFiles(dir).Length == 2);

            string occupied = Directory.CreateDirectory(Path.Combine(dir, "occupied")).FullName;
            refused = false;
            try { AtomicFile.Write(occupied, data); }
            catch (IOException) { refused = true; }
            catch (UnauthorizedAccessException) { refused = true; }
            Check("121 Move failure preserves destination and cleans up", refused && Directory.Exists(occupied)
                && Directory.GetFiles(dir).Length == 2);

            string nested = Path.Combine(dir, "nested");
            File.WriteAllText(nested, "old");
            AtomicFile.Write(nested, data, delegate
            {
                Check("121 unique temporary sibling", Directory.GetFiles(dir).Length == 4);
                AtomicFile.Write(nested, data, delegate
                {
                    Check("121 concurrent writers have separate siblings", Directory.GetFiles(dir).Length == 5);
                });
            });
            Check("121 successful replacement cleans up", File.ReadAllText(nested) == "after"
                && Directory.GetFiles(dir).Length == 3);

            using (AboutForm about = new AboutForm(AppInfo.Version, new EmbeddedAssets(), 1f))
            using (StatusForm status = new StatusForm(null, 1f, 1f))
            {
                Check("121 About caption and header", about.Text.Contains("1.2.1")
                    && AnyControlTextContains(about, "Zapret Tray 1.2.1"));
                Check("121 status caption and footer", status.Text.Contains("1.2.1")
                    && AnyControlTextContains(status, "Zapret Tray 1.2.1 · движок"));
            }
            string changes = File.ReadAllText(RepoPath("CHANGELOG.md"));
            int start = changes.IndexOf("## [1.2.1] - 2026-12-22", StringComparison.Ordinal);
            int end = changes.IndexOf("## [1.2.0]", StringComparison.Ordinal);
            string section = start >= 0 && end > start ? changes.Substring(start, end - start) : "";
            Check("121 release notes", section.Contains("### Fixed") && section.Contains("### Changed"));
            Check("121 release history", File.ReadAllText(RepoPath("docs/history/README.md")).Contains("[1.2.1](1.2.1.md)")
                && File.ReadAllText(RepoPath("docs/history/1.2.1.md")).Contains("1.2.1"));
            Check("121 checklist", File.ReadAllText(RepoPath("docs/checklists.md")).Contains("Ручной чек-лист 1.2.1"));
        }
    }
}
