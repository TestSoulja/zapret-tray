using System;
using System.Collections.Generic;
using System.Globalization;
using System.Web.Script.Serialization;

namespace ZapretTray.Core
{
    public sealed class GitHubAsset
    {
        public string Name { get; set; }
        public string DownloadUrl { get; set; }
        public long Size { get; set; }
        public string Digest { get; set; }

        public GitHubAsset()
        {
            Name = "";
            DownloadUrl = "";
            Digest = "";
        }
    }

    public sealed class GitHubRelease
    {
        public string TagName { get; set; }
        public string Name { get; set; }
        public string HtmlUrl { get; set; }
        public bool Draft { get; set; }
        public bool Prerelease { get; set; }
        public List<GitHubAsset> Assets { get; set; }

        public GitHubRelease()
        {
            TagName = "";
            Name = "";
            HtmlUrl = "";
            Assets = new List<GitHubAsset>();
        }

        public bool IsStable { get { return !Draft && !Prerelease; } }
    }

    public enum GitHubLookupStatus
    {
        Ok,
        NoReleases,
        Error
    }

    public sealed class GitHubLookupResult
    {
        public GitHubLookupStatus Status { get; set; }
        public GitHubRelease Release { get; set; }
        public string Error { get; set; }
        public int HttpStatus { get; set; }

        public GitHubLookupResult()
        {
            Status = GitHubLookupStatus.Error;
            Error = "";
        }
    }

    public interface IGitHubReleaseSource
    {
        /// <summary>Последний стабильный релиз (draft/prerelease пропускаются). isCancelled проверяется между запросами.</summary>
        GitHubLookupResult GetLatestStableRelease(string repo, Func<bool> isCancelled);
    }

    /// <summary>Allowlist официальных GitHub-хостов: только HTTPS и только эти хосты (включая редиректы ассетов).</summary>
    public static class GitHubHosts
    {
        public static readonly string[] AllowedHosts = new string[]
        {
            "api.github.com",
            "github.com",
            "objects.githubusercontent.com",
            "release-assets.githubusercontent.com",
            "github-releases.githubusercontent.com"
        };

        public static bool IsAllowedHost(string host)
        {
            if (string.IsNullOrEmpty(host)) return false;
            foreach (string allowed in AllowedHosts)
            {
                if (string.Equals(allowed, host, StringComparison.OrdinalIgnoreCase)) return true;
            }
            return false;
        }

        public static bool IsAllowedUrl(string url, out string error)
        {
            error = "";
            Uri uri;
            if (string.IsNullOrEmpty(url) || !Uri.TryCreate(url, UriKind.Absolute, out uri))
            {
                error = string.Format(Strings.UpdateUrlNotHttpsFormat, url ?? "");
                return false;
            }
            if (!string.Equals(uri.Scheme, Uri.UriSchemeHttps, StringComparison.OrdinalIgnoreCase))
            {
                error = string.Format(Strings.UpdateUrlNotHttpsFormat, url);
                return false;
            }
            if (!string.IsNullOrEmpty(uri.UserInfo))
            {
                error = string.Format(Strings.UpdateUrlNotAllowedFormat, uri.Host);
                return false;
            }
            if (!IsAllowedHost(uri.Host))
            {
                error = string.Format(Strings.UpdateUrlNotAllowedFormat, uri.Host);
                return false;
            }
            if (!uri.IsDefaultPort)
            {
                error = string.Format(Strings.UpdateUrlNotAllowedFormat, uri.Host + ":" + uri.Port.ToString(CultureInfo.InvariantCulture));
                return false;
            }
            return true;
        }
    }

    /// <summary>
    /// Клиент GitHub Releases API: один запрос (без повторов), конечный таймаут, только официальные хосты.
    /// /releases/latest; если GitHub вернул draft/prerelease — список /releases и первый стабильный.
    /// </summary>
    public sealed class GitHubReleaseClient : IGitHubReleaseSource
    {
        public const int DefaultTimeoutMs = 10000;
        public const string ApiBase = "https://api.github.com/repos/";

        private readonly IHttpClient _http;
        private readonly int _timeoutMs;

        public GitHubReleaseClient(IHttpClient http, int timeoutMs = DefaultTimeoutMs)
        {
            _http = http ?? new WebRequestHttpClient();
            _timeoutMs = timeoutMs > 0 ? timeoutMs : DefaultTimeoutMs;
        }

        public static string LatestReleaseUrl(string repo)
        {
            return ApiBase + repo + "/releases/latest";
        }

        public static string ReleasesListUrl(string repo)
        {
            return ApiBase + repo + "/releases?per_page=30";
        }

        public GitHubLookupResult GetLatestStableRelease(string repo, Func<bool> isCancelled)
        {
            GitHubLookupResult result = new GitHubLookupResult();
            if (string.IsNullOrEmpty(repo)) { result.Error = Strings.UpdateBadJson; return result; }
            if (IsCancelled(isCancelled)) { result.Error = Strings.UpdateDownloadCancelled; return result; }

            HttpResponse response = _http.Get(LatestReleaseUrl(repo), _timeoutMs);
            if (response == null)
            {
                result.Error = string.Format(Strings.UpdateNetworkErrorFormat, "нет ответа");
                return result;
            }
            result.HttpStatus = response.StatusCode;
            if (response.StatusCode == 0)
            {
                string detail = string.IsNullOrEmpty(response.Error) ? "сеть недоступна" : response.Error;
                result.Error = string.Format(Strings.UpdateNetworkErrorFormat, detail);
                return result;
            }
            if (IsRedirect(response.StatusCode))
            {
                result.Error = RedirectError(response.Location);
                return result;
            }
            if (response.StatusCode == 404)
            {
                result.Status = GitHubLookupStatus.NoReleases;
                return result;
            }
            if (response.StatusCode != 200)
            {
                result.Error = string.Format(Strings.UpdateHttpErrorFormat, response.StatusCode);
                return result;
            }

            GitHubRelease release;
            if (!TryParseReleaseJson(response.Body, out release))
            {
                result.Error = Strings.UpdateBadJson;
                return result;
            }

            if (release.IsStable)
            {
                result.Status = GitHubLookupStatus.Ok;
                result.Release = release;
                return result;
            }

            // /releases/latest вернул draft/prerelease — пропускаем и ищем первый стабильный в списке релизов.
            if (IsCancelled(isCancelled)) { result.Error = Strings.UpdateDownloadCancelled; return result; }
            HttpResponse list = _http.Get(ReleasesListUrl(repo), _timeoutMs);
            if (list == null)
            {
                result.Error = string.Format(Strings.UpdateNetworkErrorFormat, "нет ответа");
                return result;
            }
            if (list.StatusCode == 0)
            {
                string detail = string.IsNullOrEmpty(list.Error) ? "сеть недоступна" : list.Error;
                result.Error = string.Format(Strings.UpdateNetworkErrorFormat, detail);
                return result;
            }
            if (IsRedirect(list.StatusCode))
            {
                result.Error = RedirectError(list.Location);
                return result;
            }
            if (list.StatusCode == 404)
            {
                result.Status = GitHubLookupStatus.NoReleases;
                return result;
            }
            if (list.StatusCode != 200)
            {
                result.Error = string.Format(Strings.UpdateHttpErrorFormat, list.StatusCode);
                return result;
            }

            List<GitHubRelease> releases;
            if (!TryParseReleasesArrayJson(list.Body, out releases))
            {
                result.Error = Strings.UpdateBadJson;
                return result;
            }
            foreach (GitHubRelease candidate in releases)
            {
                if (!candidate.IsStable) continue;
                if (UpdateCheckService.ParseVersion(candidate.TagName) == null && UpdateCheckService.ParseVersion(candidate.Name) == null) continue;
                result.Status = GitHubLookupStatus.Ok;
                result.Release = candidate;
                return result;
            }
            result.Status = GitHubLookupStatus.NoReleases;
            return result;
        }

        private static bool IsCancelled(Func<bool> isCancelled)
        {
            try { return isCancelled != null && isCancelled(); }
            catch (Exception) { return false; }
        }

        private static bool IsRedirect(int status)
        {
            return status == 301 || status == 302 || status == 303 || status == 307 || status == 308;
        }

        private static string RedirectError(string location)
        {
            Uri uri;
            if (!string.IsNullOrEmpty(location) && Uri.TryCreate(location, UriKind.Absolute, out uri) && !GitHubHosts.IsAllowedHost(uri.Host))
                return string.Format(Strings.UpdateRedirectDisallowedFormat, location);
            return string.Format(Strings.UpdateHttpErrorFormat, "редирект");
        }

        public static bool TryParseReleaseJson(string json, out GitHubRelease release)
        {
            release = null;
            try
            {
                JavaScriptSerializer serializer = new JavaScriptSerializer();
                Dictionary<string, object> map = serializer.DeserializeObject(json ?? "") as Dictionary<string, object>;
                if (map == null) return false;
                release = ParseRelease(map);
                return true;
            }
            catch (Exception)
            {
                release = null;
                return false;
            }
        }

        public static bool TryParseReleasesArrayJson(string json, out List<GitHubRelease> releases)
        {
            releases = new List<GitHubRelease>();
            try
            {
                JavaScriptSerializer serializer = new JavaScriptSerializer();
                object[] items = serializer.DeserializeObject(json ?? "") as object[];
                if (items == null) return false;
                foreach (object item in items)
                {
                    Dictionary<string, object> map = item as Dictionary<string, object>;
                    if (map == null) continue;
                    releases.Add(ParseRelease(map));
                }
                return true;
            }
            catch (Exception)
            {
                releases = new List<GitHubRelease>();
                return false;
            }
        }

        private static GitHubRelease ParseRelease(Dictionary<string, object> map)
        {
            GitHubRelease release = new GitHubRelease();
            release.TagName = GetString(map, "tag_name");
            release.Name = GetString(map, "name");
            release.HtmlUrl = GetString(map, "html_url");
            release.Draft = GetBool(map, "draft");
            release.Prerelease = GetBool(map, "prerelease");
            object assetsValue;
            object[] assets = TryGet(map, "assets", out assetsValue) ? assetsValue as object[] : null;
            if (assets != null)
            {
                foreach (object item in assets)
                {
                    Dictionary<string, object> assetMap = item as Dictionary<string, object>;
                    if (assetMap == null) continue;
                    GitHubAsset asset = new GitHubAsset();
                    asset.Name = GetString(assetMap, "name");
                    asset.DownloadUrl = GetString(assetMap, "browser_download_url");
                    asset.Size = GetLong(assetMap, "size");
                    asset.Digest = GetString(assetMap, "digest");
                    release.Assets.Add(asset);
                }
            }
            return release;
        }

        private static bool TryGet(Dictionary<string, object> map, string key, out object value)
        {
            value = null;
            if (map == null || key == null) return false;
            if (map.TryGetValue(key, out value)) return true;
            foreach (KeyValuePair<string, object> pair in map)
            {
                if (string.Equals(pair.Key, key, StringComparison.OrdinalIgnoreCase))
                {
                    value = pair.Value;
                    return true;
                }
            }
            return false;
        }

        private static string GetString(Dictionary<string, object> map, string key)
        {
            object value;
            if (!TryGet(map, key, out value) || value == null) return "";
            return Convert.ToString(value, CultureInfo.InvariantCulture).Trim();
        }

        private static bool GetBool(Dictionary<string, object> map, string key)
        {
            object value;
            if (!TryGet(map, key, out value) || value == null) return false;
            try { return Convert.ToBoolean(value, CultureInfo.InvariantCulture); }
            catch (Exception) { return false; }
        }

        private static long GetLong(Dictionary<string, object> map, string key)
        {
            object value;
            if (!TryGet(map, key, out value) || value == null) return 0;
            try { return Convert.ToInt64(value, CultureInfo.InvariantCulture); }
            catch (Exception) { return 0; }
        }
    }
}
