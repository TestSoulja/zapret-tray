using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Net;
using System.Text;
using System.Text.RegularExpressions;
using System.Web.Script.Serialization;

namespace ZapretTray.Core
{
    public enum UpdateState
    {
        UpToDate,
        UpdateAvailable,
        NoReleases,
        InstalledUnknown,
        Error
    }

    public sealed class HttpResponse
    {
        public int StatusCode { get; set; }
        public string Body { get; set; }
        public string Error { get; set; }
        public string Location { get; set; }

        public HttpResponse()
        {
            StatusCode = 0;
            Body = "";
            Error = "";
            Location = "";
        }
    }

    public interface IHttpClient
    {
        HttpResponse Get(string url, int timeoutMs);
    }

    /// <summary>Продакшн-клиент: только HTTPS GET, без повторов и без скачивания файлов.</summary>
    public sealed class WebRequestHttpClient : IHttpClient
    {
        static WebRequestHttpClient()
        {
            // В exe без app.config .NET Framework оставляет Ssl3|Tls; GitHub требует TLS 1.2+.
            ServicePointManager.SecurityProtocol |= SecurityProtocolType.Tls12;
        }

        public HttpResponse Get(string url, int timeoutMs)
        {
            HttpResponse result = new HttpResponse();
            if (timeoutMs < 1) timeoutMs = 1;
            try
            {
                HttpWebRequest request = (HttpWebRequest)WebRequest.Create(url);
                request.Method = "GET";
                request.Timeout = timeoutMs;
                request.ReadWriteTimeout = timeoutMs;
                request.AllowAutoRedirect = false;
                request.UserAgent = "ZapretTray/" + AppInfo.Version;
                request.Accept = "application/vnd.github+json";
                using (HttpWebResponse response = (HttpWebResponse)request.GetResponse())
                using (Stream stream = response.GetResponseStream())
                using (StreamReader reader = new StreamReader(stream, Encoding.UTF8))
                {
                    result.StatusCode = (int)response.StatusCode;
                    result.Location = response.Headers["Location"] ?? "";
                    result.Body = reader.ReadToEnd();
                }
            }
            catch (WebException ex)
            {
                HttpWebResponse response = ex.Response as HttpWebResponse;
                if (response != null)
                {
                    try
                    {
                        result.StatusCode = (int)response.StatusCode;
                        using (Stream stream = response.GetResponseStream())
                        using (StreamReader reader = new StreamReader(stream, Encoding.UTF8))
                        {
                            result.Body = reader.ReadToEnd();
                        }
                    }
                    catch (Exception)
                    {
                        // Тело ответа не нужно для сообщения об ошибке.
                    }
                    finally
                    {
                        try { response.Close(); }
                        catch (Exception) { }
                    }
                }
                else
                {
                    result.StatusCode = 0;
                    if (ex.Status == WebExceptionStatus.Timeout)
                        result.Error = "таймаут";
                    else
                        result.Error = string.IsNullOrEmpty(ex.Message) ? "сеть недоступна" : ex.Message;
                }
            }
            catch (Exception ex)
            {
                result.StatusCode = 0;
                result.Error = (ex.Message ?? "").Trim().Length == 0 ? "ошибка сети" : ex.Message;
            }
            return result;
        }
    }

    public sealed class UpdateCheckItem
    {
        public string Name { get; set; }
        public string Installed { get; set; }
        public string Latest { get; set; }
        public UpdateState State { get; set; }
        public string Message { get; set; }
        public string Error { get; set; }
        public bool InstallInNextStep { get; set; }

        public UpdateCheckItem()
        {
            Name = "";
            Installed = "";
            Latest = "";
            Message = "";
            Error = "";
        }
    }

    public sealed class UpdateCheckResult
    {
        public DateTime CheckedAtUtc { get; set; }
        public UpdateCheckItem Flowseal { get; set; }
        public UpdateCheckItem ZapretTray { get; set; }
        public string Summary { get; set; }
        public bool HadError { get; set; }
        public bool AllFailed { get; set; }
        public bool AnyUpdate { get; set; }

        public UpdateCheckResult()
        {
            Flowseal = new UpdateCheckItem();
            ZapretTray = new UpdateCheckItem();
            Summary = "";
        }
    }

    public interface IUpdateCheckService
    {
        /// <summary>Проверяет последние релизы Flowseal и Zapret Tray. Ничего не скачивает и не меняет.</summary>
        UpdateCheckResult Check(string zapretDir);
    }

    /// <summary>
    /// Только проверка обновлений по GitHub Releases API (HTTPS, один запрос на репозиторий).
    /// Без скачивания, установки и фоновых опросов.
    /// </summary>
    public sealed class UpdateCheckService : IUpdateCheckService
    {
        public const string FlowsealRepo = "Flowseal/zapret-discord-youtube";
        public const string TrayRepo = "TestSoulja/zapret-tray";
        public const int DefaultTimeoutMs = 10000;
        public const string ApiBase = "https://api.github.com/repos/";

        private static readonly Regex VersionRegex = new Regex(@"^[vV]?([0-9]+(?:\.[0-9]+)*)", RegexOptions.Compiled);
        private static readonly Regex LocalVersionRegex = new Regex(
            @"(?im)^\s*@?set\s+[""']?LOCAL_VERSION[""']?\s*=\s*[""']?([0-9]+(?:\.[0-9]+)*)",
            RegexOptions.Compiled);

        private readonly string _logDirectory;
        private readonly string _currentTrayVersion;
        private readonly IHttpClient _http;
        private readonly int _timeoutMs;
        private readonly Func<DateTime> _utcNow;
        private readonly string _flowsealRepo;
        private readonly string _trayRepo;

        public UpdateCheckService(string logDirectory, string currentTrayVersion, IHttpClient http = null,
            int timeoutMs = DefaultTimeoutMs, Func<DateTime> utcNow = null,
            string flowsealRepo = FlowsealRepo, string trayRepo = TrayRepo)
        {
            _logDirectory = logDirectory ?? "";
            _currentTrayVersion = currentTrayVersion ?? AppInfo.Version;
            _http = http ?? new WebRequestHttpClient();
            _timeoutMs = timeoutMs > 0 ? timeoutMs : DefaultTimeoutMs;
            _utcNow = utcNow ?? (() => DateTime.UtcNow);
            _flowsealRepo = string.IsNullOrEmpty(flowsealRepo) ? FlowsealRepo : flowsealRepo;
            _trayRepo = string.IsNullOrEmpty(trayRepo) ? TrayRepo : trayRepo;
        }

        /// <summary>Установленная версия Flowseal из service.bat (LOCAL_VERSION=...); пусто, если не найдена.</summary>
        public static string ReadFlowsealVersion(string zapretDir)
        {
            if (string.IsNullOrEmpty(zapretDir)) return "";
            try
            {
                string path = Path.Combine(zapretDir, "service.bat");
                if (!File.Exists(path)) return "";
                string text = File.ReadAllText(path, Encoding.Default);
                Match m = LocalVersionRegex.Match(text);
                if (!m.Success) return "";
                string value = m.Groups[1].Value.Trim();
                Version parsed = ParseVersion(value);
                return parsed == null ? "" : value;
            }
            catch (Exception)
            {
                return "";
            }
        }

        /// <summary>Числовая версия из строки вида "v2.1.0", "2.1.0", "2.1"; null, если не разбирается.</summary>
        public static Version ParseVersion(string text)
        {
            if (string.IsNullOrEmpty(text)) return null;
            Match m = VersionRegex.Match(text.Trim());
            if (!m.Success) return null;
            string[] parts = m.Groups[1].Value.Split('.');
            int[] numbers = new int[3];
            for (int i = 0; i < parts.Length && i < 3; i++)
            {
                int value;
                if (!int.TryParse(parts[i], NumberStyles.None, CultureInfo.InvariantCulture, out value)) return null;
                numbers[i] = value;
            }
            return new Version(numbers[0], numbers[1], numbers[2]);
        }

        /// <summary>Сравнение по числовым компонентам: -1 (a&lt;b), 0 (равно), 1 (a&gt;b).</summary>
        public static int CompareVersions(Version a, Version b)
        {
            if (ReferenceEquals(a, b)) return 0;
            if (a == null) return -1;
            if (b == null) return 1;
            return Normalize(a).CompareTo(Normalize(b));
        }

        private static Version Normalize(Version v)
        {
            return new Version(Math.Max(0, v.Major), Math.Max(0, v.Minor), Math.Max(0, v.Build));
        }

        public static string FormatVersion(Version v)
        {
            if (v == null) return "";
            Version n = Normalize(v);
            return n.Major.ToString(CultureInfo.InvariantCulture) + "." +
                n.Minor.ToString(CultureInfo.InvariantCulture) + "." +
                n.Build.ToString(CultureInfo.InvariantCulture);
        }

        public static string ReleaseLatestUrl(string repo)
        {
            return ApiBase + repo + "/releases/latest";
        }

        public static string TagsUrl(string repo)
        {
            return ApiBase + repo + "/tags";
        }

        /// <summary>Разбор JSON ответа /releases/latest: tag_name (или name). Пусто, если не найден.</summary>
        public static string ParseLatestReleaseJson(string json)
        {
            try
            {
                JavaScriptSerializer serializer = new JavaScriptSerializer();
                Dictionary<string, object> map = serializer.DeserializeObject(json ?? "") as Dictionary<string, object>;
                if (map == null) return "";
                string tag = GetString(map, "tag_name");
                if (tag.Length > 0) return tag;
                return GetString(map, "name");
            }
            catch (Exception)
            {
                return "";
            }
        }

        /// <summary>Разбор JSON ответа /tags: имя тега, из которого разбирается версия.</summary>
        public static string ParseFirstTagJson(string json)
        {
            try
            {
                JavaScriptSerializer serializer = new JavaScriptSerializer();
                object[] items = serializer.DeserializeObject(json ?? "") as object[];
                if (items == null) return "";
                foreach (object item in items)
                {
                    Dictionary<string, object> map = item as Dictionary<string, object>;
                    if (map == null) continue;
                    string name = GetString(map, "name");
                    if (name.Length > 0 && ParseVersion(name) != null) return name;
                }
                return "";
            }
            catch (Exception)
            {
                return "";
            }
        }

        private static string GetString(Dictionary<string, object> map, string key)
        {
            foreach (KeyValuePair<string, object> pair in map)
            {
                if (string.Equals(pair.Key, key, StringComparison.OrdinalIgnoreCase))
                {
                    return pair.Value == null ? "" : Convert.ToString(pair.Value, CultureInfo.InvariantCulture).Trim();
                }
            }
            return "";
        }

        public UpdateCheckResult Check(string zapretDir)
        {
            UpdateCheckResult result = new UpdateCheckResult();
            result.CheckedAtUtc = _utcNow();
            result.Flowseal = CheckRepo(Strings.UpdatesFlowsealName, ReadFlowsealVersion(zapretDir), _flowsealRepo);
            result.ZapretTray = CheckRepo(Strings.UpdatesTrayName, _currentTrayVersion, _trayRepo);
            result.HadError = result.Flowseal.State == UpdateState.Error || result.ZapretTray.State == UpdateState.Error;
            result.AllFailed = result.Flowseal.State == UpdateState.Error && result.ZapretTray.State == UpdateState.Error;
            result.AnyUpdate = result.Flowseal.InstallInNextStep || result.ZapretTray.InstallInNextStep;

            StringBuilder sb = new StringBuilder();
            sb.Append(result.Flowseal.Message);
            sb.Append('\n');
            sb.Append(result.ZapretTray.Message);
            if (result.AnyUpdate)
            {
                sb.Append('\n');
                sb.Append(Strings.HintUpdateInstallNextStep);
            }
            result.Summary = sb.ToString();
            LogFiles.AppendAppLog(_logDirectory, string.Format(Strings.UpdateLogFormat,
                result.Flowseal.State + ":" + result.Flowseal.Message, result.ZapretTray.State + ":" + result.ZapretTray.Message));
            return result;
        }

        private UpdateCheckItem CheckRepo(string name, string installedRaw, string repo)
        {
            UpdateCheckItem item = new UpdateCheckItem();
            item.Name = name;
            item.Installed = installDisplay(installedRaw);

            string latestTag;
            string error;
            int status;
            bool noReleases;
            FetchLatest(repo, out latestTag, out noReleases, out error, out status);

            if (noReleases)
            {
                item.State = UpdateState.NoReleases;
                item.Message = string.Format(Strings.UpdateNoReleasesFormat, name);
                return item;
            }
            if (!string.IsNullOrEmpty(error))
            {
                item.State = UpdateState.Error;
                item.Error = error;
                item.Message = string.Format(Strings.UpdateCheckErrorFormat, name, error);
                return item;
            }

            Version latest = ParseVersion(latestTag);
            if (latest == null)
            {
                item.State = UpdateState.Error;
                item.Error = Strings.UpdateVersionUnparseable;
                item.Message = string.Format(Strings.UpdateCheckErrorFormat, name, Strings.UpdateVersionUnparseable);
                return item;
            }
            item.Latest = FormatVersion(latest);

            Version installed = ParseVersion(installedRaw);
            if (installed == null)
            {
                item.State = UpdateState.InstalledUnknown;
                item.Message = string.Format(Strings.UpdateInstalledUnknownFormat, name, item.Latest);
                return item;
            }
            item.Installed = FormatVersion(installed);

            int cmp = CompareVersions(latest, installed);
            if (cmp > 0)
            {
                item.State = UpdateState.UpdateAvailable;
                item.InstallInNextStep = true;
                item.Message = string.Format(Strings.UpdateAvailableFormat, name, item.Installed, item.Latest);
            }
            else
            {
                item.State = UpdateState.UpToDate;
                item.Message = string.Format(Strings.UpdateUpToDateFormat, name, item.Installed, item.Latest);
            }
            return item;
        }

        private static string installDisplay(string raw)
        {
            Version v = ParseVersion(raw);
            return v == null ? "" : FormatVersion(v);
        }

        private void FetchLatest(string repo, out string tag, out bool noReleases, out string error, out int status)
        {
            tag = "";
            noReleases = false;
            error = "";
            status = 0;

            HttpResponse release = _http.Get(ReleaseLatestUrl(repo), _timeoutMs);
            if (release == null)
            {
                error = string.Format(Strings.UpdateNetworkErrorFormat, "нет ответа");
                return;
            }
            status = release.StatusCode;
            if (status == 200)
            {
                string parsedTag = ParseLatestReleaseJson(release.Body);
                if (parsedTag.Length == 0)
                {
                    error = Strings.UpdateBadJson;
                    return;
                }
                if (ParseVersion(parsedTag) == null)
                {
                    error = Strings.UpdateVersionUnparseable;
                    return;
                }
                tag = parsedTag;
                return;
            }
            if (status == 404)
            {
                HttpResponse tags = _http.Get(TagsUrl(repo), _timeoutMs);
                if (tags == null)
                {
                    error = string.Format(Strings.UpdateNetworkErrorFormat, "нет ответа");
                    return;
                }
                if (tags.StatusCode == 404)
                {
                    noReleases = true;
                    return;
                }
                if (tags.StatusCode == 200)
                {
                    string tagName = ParseFirstTagJson(tags.Body);
                    if (tagName.Length == 0)
                    {
                        noReleases = true;
                        return;
                    }
                    tag = tagName;
                    return;
                }
                if (tags.StatusCode == 0)
                {
                    string detail = string.IsNullOrEmpty(tags.Error) ? "сеть недоступна" : tags.Error;
                    error = string.Format(Strings.UpdateNetworkErrorFormat, detail);
                    return;
                }
                error = string.Format(Strings.UpdateHttpErrorFormat, tags.StatusCode);
                return;
            }
            if (status == 0)
            {
                string detail = string.IsNullOrEmpty(release.Error) ? "сеть недоступна" : release.Error;
                error = string.Format(Strings.UpdateNetworkErrorFormat, detail);
                return;
            }
            error = string.Format(Strings.UpdateHttpErrorFormat, status);
        }

        public static UpdateCheckResult ErrorResult(string message, DateTime utcNow)
        {
            string error = string.IsNullOrEmpty(message) ? "неизвестная ошибка" : message;
            UpdateCheckResult result = new UpdateCheckResult();
            result.CheckedAtUtc = utcNow;
            result.Flowseal = new UpdateCheckItem();
            result.Flowseal.Name = Strings.UpdatesFlowsealName;
            result.Flowseal.State = UpdateState.Error;
            result.Flowseal.Error = error;
            result.Flowseal.Message = string.Format(Strings.UpdateCheckErrorFormat, Strings.UpdatesFlowsealName, error);
            result.ZapretTray = new UpdateCheckItem();
            result.ZapretTray.Name = Strings.UpdatesTrayName;
            result.ZapretTray.State = UpdateState.Error;
            result.ZapretTray.Error = error;
            result.ZapretTray.Message = string.Format(Strings.UpdateCheckErrorFormat, Strings.UpdatesTrayName, error);
            result.Summary = result.Flowseal.Message + "\n" + result.ZapretTray.Message;
            result.HadError = true;
            result.AllFailed = true;
            return result;
        }
    }
}
