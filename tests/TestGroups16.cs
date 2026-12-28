using System;
using System.Diagnostics;
using System.IO;
using System.Text;
using ZapretTray.Core;

namespace ZapretTray.Tests
{
    internal static partial class TestMain
    {
        // ================================================================ 1.1.0: расширенный YouTube, голос Discord, watchdog

        private static void TestRelease100(string tmp)
        {
            string appDir = Path.Combine(Path.Combine(_root, "src"), "ZapretTray");
            string distDir = Path.Combine(_root, "dist");
            string exePath = Path.Combine(distDir, "ZapretTray.exe");
            string sumsPath = Path.Combine(distDir, "SHA256SUMS.txt");
            string readme = NormalizeNewlines(File.ReadAllText(Path.Combine(_root, "README.md"), Encoding.UTF8));
            string changelog = File.ReadAllText(Path.Combine(_root, "CHANGELOG.md"), Encoding.UTF8);
            string histReadme = File.ReadAllText(Path.Combine(Path.Combine(Path.Combine(_root, "docs"), "history"), "README.md"), Encoding.UTF8);
            string hist110Path = Path.Combine(Path.Combine(Path.Combine(_root, "docs"), "history"), "1.1.0.md");
            string hist110Text = File.Exists(hist110Path) ? File.ReadAllText(hist110Path, Encoding.UTF8) : "";
            string histPath = Path.Combine(Path.Combine(Path.Combine(_root, "docs"), "history"), "1.0.0.md");
            string histText = File.Exists(histPath) ? File.ReadAllText(histPath, Encoding.UTF8) : "";
            string templatePath = Path.Combine(Path.Combine(_root, "docs"), "release-notes-template.md");
            string releaseTemplate = File.Exists(templatePath) ? File.ReadAllText(templatePath, Encoding.UTF8) : "";

            // ---------- Версия 1.0.0 в исходниках.
            Eq("100 app version", "1.2.3", AppInfo.Version);
            string manifest = File.ReadAllText(Path.Combine(appDir, "app.manifest"), Encoding.UTF8);
            string program = File.ReadAllText(Path.Combine(appDir, "Program.cs"), Encoding.UTF8);
            Check("100 manifest version", manifest.Contains("version=\"1.2.3.0\""));
            Check("100 program version", program.Contains("AssemblyVersion(\"1.2.3.0\")") &&
                program.Contains("AssemblyFileVersion(\"1.2.3.0\")") &&
                program.Contains("AssemblyInformationalVersion(\"1.2.3\")"), program);

            // ---------- Релизная сборка: FileVersion 1.2.3.0 и SHA256SUMS.txt.
            bool exePresent = File.Exists(exePath);
            bool sumsPresent = File.Exists(sumsPath);
            Check("100 dist exe and sums exist", exePresent && sumsPresent, exePath);
            FileVersionInfo vi = exePresent ? FileVersionInfo.GetVersionInfo(exePath) : null;
            Check("100 dist exe FileVersion 1.2.3.0", vi != null && vi.FileVersion == "1.2.3.0" &&
                vi.FileMajorPart == 1 && vi.FileMinorPart == 2 && vi.FileBuildPart == 3 && vi.FilePrivatePart == 0,
                vi != null ? vi.FileVersion : "missing");
            string exeHash = exePresent ? Sha256Hex(File.ReadAllBytes(exePath)) : "";
            string sumsText = "";
            bool sumsFormatOk = false;
            if (exePresent && sumsPresent)
            {
                byte[] sumsBytes = File.ReadAllBytes(sumsPath);
                bool noBom = !(sumsBytes.Length >= 3 && sumsBytes[0] == 0xEF && sumsBytes[1] == 0xBB && sumsBytes[2] == 0xBF);
                bool ascii = true, lfOnly = true;
                for (int i = 0; i < sumsBytes.Length; i++)
                {
                    if (sumsBytes[i] > 127) ascii = false;
                    if (sumsBytes[i] == 0x0D) lfOnly = false;
                }
                sumsText = Encoding.ASCII.GetString(sumsBytes);
                sumsFormatOk = noBom && ascii && lfOnly && sumsText == exeHash + "  ZapretTray.exe\n";
            }
            Check("100 SHA256SUMS.txt format and hash match exe", sumsFormatOk,
                sumsPresent ? sumsText : "missing");
            Eq("100 self-update parses release sums", exeHash, SelfUpdateService.ParseExpectedSha256(sumsText, "ZapretTray.exe"));

            // ---------- README (компактный 1.2.0) и docs/: статус, чек-листы, шаблон Release, без истории старых версий.
            string featuresDoc = File.ReadAllText(Path.Combine(Path.Combine(_root, "docs"), "features.md"), Encoding.UTF8);
            string checklistsDoc = File.ReadAllText(Path.Combine(Path.Combine(_root, "docs"), "checklists.md"), Encoding.UTF8);
            string screenshotsDoc = File.ReadAllText(Path.Combine(Path.Combine(_root, "docs"), "screenshots.md"), Encoding.UTF8);
            Check("100 readme status checklist and release template", readme.StartsWith("# Zapret Tray\n", StringComparison.Ordinal) &&
                readme.Contains("## Статус") && readme.Contains("**1.2.3** — [релиз `v1.2.3`](https://github.com/TestSoulja/zapret-tray/releases/tag/v1.2.3). История Git начинается с этой версии. Старые выпуски доступны только в документации: **1.2.2** — [`v1.2.2`]") &&
                readme.Contains("**1.2.1** — архив (релиз [`v1.2.1`]") &&
                readme.Contains("**1.1.0** — релиз [`v1.1.0`]") && readme.Contains("8938d28") &&
                readme.Contains("**1.0.0** — первый публичный релиз") &&
                !readme.Contains("рабочем дереве") && !readme.Contains("ещё не создавались") &&
                readme.Contains("docs/features.md") && readme.Contains("docs/checklists.md") &&
                readme.Contains("docs/how-it-works.md") && readme.Contains("docs/screenshots.md") &&
                checklistsDoc.Contains("Ручной чек-лист 1.2.1") && checklistsDoc.Contains("Ручной чек-лист 1.2.0") &&
                checklistsDoc.Contains("Ручной чек-лист 1.1.0") &&
                featuresDoc.Contains("О программе» (версия 1.2.3") &&
                readme.Contains("docs/release-notes-template.md") && readme.Contains("нужен только `ZapretTray.exe`") &&
                readme.Contains("`SHA256SUMS.txt` вручную"));
            Check("100 readme release and self-update", readme.Contains("v1.0.0") && readme.Contains("SHA256SUMS.txt") &&
                readme.Contains("self-update") && !readme.Contains("Публичный релиз и тег ещё не создавались"));
            Check("100 readme no placeholders", !readme.Contains("PLACEHOLDER") && !readme.Contains("__TESTS__") &&
                !readme.Contains("2879") && !readme.Contains("встроенный движок") && !readme.Contains("(0.6."));
            int readmeLines = readme.Replace("\r", "").Split('\n').Length;
            Check("100 readme compact", readmeLines >= 50 && readmeLines <= 120, "lines=" + readmeLines);
            Check("100 readme screenshots honestly from 0.6.8", screenshotsDoc.Contains("сняты на сборке **0.6.8**") &&
                screenshotsDoc.Contains("status-green-110.png") && readme.Contains("1.2.3/status.png") &&
                !readme.Contains("**Статус:** 0.6.8") && !readme.Contains("Ручной чек-лист 0.6.8"));

            // ---------- CHANGELOG 1.1.0, 1.0.0 и история.
            int idx120 = changelog.IndexOf("## [1.2.0] - 2026-12-21", StringComparison.Ordinal);
            int idx110 = changelog.IndexOf("## [1.1.0] - 2026-12-21", StringComparison.Ordinal);
            int idx100 = changelog.IndexOf("## [1.0.0] - 2026-12-21", StringComparison.Ordinal);
            int idx068 = changelog.IndexOf("## [0.6.8] - 2026-12-21", StringComparison.Ordinal);
            string cl120 = idx120 >= 0 && idx110 > idx120 ? changelog.Substring(idx120, idx110 - idx120) : "";
            Check("120 changelog section 1.2.0 top", idx120 >= 0 && idx110 > idx120 &&
                cl120.Contains("### Added") && cl120.Contains("### Changed") && cl120.Contains("### Fixed") &&
                cl120.Contains("S10") && cl120.Contains("S03") && cl120.Contains("S14") &&
                cl120.Contains("status-green-110.png") && !cl120.Contains("PLACEHOLDER"),
                "idx120=" + idx120 + " idx110=" + idx110);
            string hist120Path = Path.Combine(Path.Combine(Path.Combine(_root, "docs"), "history"), "1.2.0.md");
            string hist120Text = File.Exists(hist120Path) ? File.ReadAllText(hist120Path, Encoding.UTF8) : "";
            Check("120 history 1.2.0", File.Exists(hist120Path) && hist120Text.Contains("1.2.0") &&
                hist120Text.Contains("S10") && hist120Text.Contains("S03") && hist120Text.Contains("S14") &&
                hist120Text.Contains("8938d28"));
            Check("120 history readme links 1.2.1 above 1.2.0 above 1.1.0", histReadme.Contains("[1.2.1](1.2.1.md)") &&
                histReadme.Contains("[1.2.0](1.2.0.md)") &&
                histReadme.IndexOf("[1.2.1]", StringComparison.Ordinal) < histReadme.IndexOf("[1.2.0]", StringComparison.Ordinal) &&
                histReadme.IndexOf("[1.2.0]", StringComparison.Ordinal) < histReadme.IndexOf("[1.1.0]", StringComparison.Ordinal));
            string cl110 = idx110 >= 0 && idx100 > idx110 ? changelog.Substring(idx110, idx100 - idx110) : "";
            string cl100 = idx100 >= 0 && idx068 > idx100 ? changelog.Substring(idx100, idx068 - idx100) : "";
            Check("100 changelog section 1.1.0 top", idx110 >= 0 && idx100 > idx110 &&
                cl110.Contains("### Added") && cl110.Contains("### Changed") &&
                cl110.Contains("YouTube") && cl110.Contains("голос") && cl110.Contains("watchdog") && !cl110.Contains("PLACEHOLDER"),
                "idx110=" + idx110 + " idx100=" + idx100);
            Check("100 changelog section 1.0.0 top", idx100 >= 0 && idx068 > idx100 &&
                cl100.Contains("### Added") && cl100.Contains("### Changed") && cl100.Contains("### Fixed") &&
                cl100.Contains("SHA256SUMS.txt") && cl100.Contains("v1.0.0") && !cl100.Contains("PLACEHOLDER"));
            string tplTrim = releaseTemplate.TrimStart('\uFEFF');
            Check("100 history 1.1.0", File.Exists(hist110Path) && hist110Text.Contains("1.1.0") &&
                hist110Text.Contains("v1.1.0") && hist110Text.Contains("YouTube") && hist110Text.Contains("watchdog"));
            Check("100 history 1.0.0 and release notes template", File.Exists(histPath) && histText.Contains("1.0.0") &&
                histText.Contains("v1.0.0") && histText.Contains("SHA256SUMS.txt") &&
                File.Exists(templatePath) &&
                tplTrim.StartsWith("> **Как поставить (нужен только один файл)**", StringComparison.Ordinal) &&
                tplTrim.Contains("**`ZapretTray.exe`**") && tplTrim.Contains("положите его в папку с zapret") &&
                tplTrim.Contains("general.bat") && tplTrim.Contains("service.bat") &&
                tplTrim.Contains("`SHA256SUMS.txt`") && tplTrim.Contains("вручную") &&
                tplTrim.Contains("## Что это") && tplTrim.Contains("## В релизе") && tplTrim.Contains("## Контрольные суммы") &&
                !tplTrim.Contains("dist\\") && !tplTrim.Contains("src\\") && !tplTrim.Contains("docs/") &&
                tplTrim.IndexOf("агент", StringComparison.OrdinalIgnoreCase) < 0 &&
                tplTrim.IndexOf("agent", StringComparison.OrdinalIgnoreCase) < 0);
            Check("100 history readme links 1.1.0 above 1.0.0 above 0.6.8", histReadme.Contains("[1.1.0](1.1.0.md)") &&
                histReadme.Contains("[1.0.0](1.0.0.md)") &&
                histReadme.IndexOf("[1.1.0]", StringComparison.Ordinal) < histReadme.IndexOf("[1.0.0]", StringComparison.Ordinal) &&
                histReadme.IndexOf("[1.0.0]", StringComparison.Ordinal) < histReadme.IndexOf("[0.6.8]", StringComparison.Ordinal));
        }
    }
}
