using System;
using System.IO;
using System.Net;

namespace ZapretTray.Core
{
    public sealed class DownloadResult
    {
        public bool Success { get; set; }
        public bool Cancelled { get; set; }
        public string Error { get; set; }
        public long Bytes { get; set; }
        public int HttpStatus { get; set; }
        public string FinalUrl { get; set; }

        public DownloadResult()
        {
            Error = "";
            FinalUrl = "";
        }
    }

    public interface IHttpDownloader
    {
        /// <summary>
        /// Скачивает URL в targetPath: только HTTPS и allowlist GitHub-хостов (включая каждый редирект),
        /// без автоматических повторов, конечный таймаут, отмена по isCancelled. При ошибке/отмене файл не остаётся.
        /// </summary>
        DownloadResult Download(string url, string targetPath, long maxBytes, int timeoutMs, Func<bool> isCancelled, Action<long, long> onProgress);
    }

    public sealed class HttpDownloader : IHttpDownloader
    {
        static HttpDownloader()
        {
            // В exe без app.config .NET Framework оставляет Ssl3|Tls; GitHub требует TLS 1.2+.
            ServicePointManager.SecurityProtocol |= SecurityProtocolType.Tls12;
        }

        public const int MaxRedirects = 5;
        public const int BufferSize = 65536;
        public const long DefaultMaxBytes = 256L * 1024 * 1024;

        /// <summary>Проверка одного шага редиректа: абсолютный/относительный Location, только HTTPS+allowlist, лимит хопов.</summary>
        public static bool TryResolveRedirect(string currentUrl, string location, int hop, out string nextUrl, out string error)
        {
            nextUrl = "";
            error = "";
            if (hop >= MaxRedirects)
            {
                error = Strings.UpdateRedirectTooMany;
                return false;
            }
            if (string.IsNullOrEmpty(location))
            {
                error = string.Format(Strings.UpdateRedirectDisallowedFormat, "(пустой Location)");
                return false;
            }
            string resolved;
            try
            {
                Uri baseUri = new Uri(currentUrl, UriKind.Absolute);
                Uri target;
                if (!Uri.TryCreate(baseUri, location.Trim(), out target))
                {
                    error = string.Format(Strings.UpdateRedirectDisallowedFormat, location);
                    return false;
                }
                resolved = target.AbsoluteUri;
            }
            catch (Exception)
            {
                error = string.Format(Strings.UpdateRedirectDisallowedFormat, location);
                return false;
            }
            string urlError;
            if (!GitHubHosts.IsAllowedUrl(resolved, out urlError))
            {
                error = string.Format(Strings.UpdateRedirectDisallowedFormat, resolved);
                return false;
            }
            nextUrl = resolved;
            return true;
        }

        private static bool IsRedirect(int status)
        {
            return status == 301 || status == 302 || status == 303 || status == 307 || status == 308;
        }

        public DownloadResult Download(string url, string targetPath, long maxBytes, int timeoutMs, Func<bool> isCancelled, Action<long, long> onProgress)
        {
            DownloadResult result = new DownloadResult();
            if (maxBytes <= 0) maxBytes = DefaultMaxBytes;
            if (timeoutMs < 1) timeoutMs = 1;
            string part = targetPath + ".part";
            try
            {
                string urlError;
                if (!GitHubHosts.IsAllowedUrl(url, out urlError))
                {
                    result.Error = urlError;
                    result.HttpStatus = 0;
                    return result;
                }
                if (Cancelled(isCancelled))
                {
                    result.Cancelled = true;
                    result.Error = Strings.UpdateDownloadCancelled;
                    return result;
                }

                string currentUrl = url;
                for (int hop = 0; ; hop++)
                {
                    HttpWebRequest request = (HttpWebRequest)WebRequest.Create(currentUrl);
                    request.Method = "GET";
                    request.Timeout = timeoutMs;
                    request.ReadWriteTimeout = timeoutMs;
                    request.AllowAutoRedirect = false;
                    request.UserAgent = "ZapretTray/" + AppInfo.Version;
                    request.Accept = "*/*";

                    HttpWebResponse response = null;
                    try
                    {
                        response = (HttpWebResponse)request.GetResponse();
                    }
                    catch (WebException ex)
                    {
                        HttpWebResponse errorResponse = ex.Response as HttpWebResponse;
                        if (errorResponse == null)
                        {
                            result.Error = ex.Status == WebExceptionStatus.Timeout
                                ? "таймаут"
                                : (string.IsNullOrEmpty(ex.Message) ? "ошибка сети" : ex.Message);
                            return result;
                        }
                        using (errorResponse)
                        {
                            int code = (int)errorResponse.StatusCode;
                            result.HttpStatus = code;
                            if (IsRedirect(code))
                            {
                                string nextUrl;
                                string redirectError;
                                if (!TryResolveRedirect(currentUrl, errorResponse.Headers["Location"], hop, out nextUrl, out redirectError))
                                {
                                    result.Error = redirectError;
                                    return result;
                                }
                                currentUrl = nextUrl;
                                continue;
                            }
                            result.Error = string.Format(Strings.UpdateDownloadHttpErrorFormat, code);
                            return result;
                        }
                    }

                    using (response)
                    {
                        int code = (int)response.StatusCode;
                        result.HttpStatus = code;
                        if (IsRedirect(code))
                        {
                            string nextUrl;
                            string redirectError;
                            if (!TryResolveRedirect(currentUrl, response.Headers["Location"], hop, out nextUrl, out redirectError))
                            {
                                result.Error = redirectError;
                                return result;
                            }
                            currentUrl = nextUrl;
                            continue;
                        }
                        if (code != 200)
                        {
                            result.Error = string.Format(Strings.UpdateDownloadHttpErrorFormat, code);
                            return result;
                        }

                        long declared = response.ContentLength;
                        if (declared > maxBytes)
                        {
                            result.Error = "файл слишком большой";
                            return result;
                        }

                        string parent = Path.GetDirectoryName(targetPath);
                        if (!string.IsNullOrEmpty(parent)) Directory.CreateDirectory(parent);
                        long total = 0;
                        try
                        {
                            using (Stream input = response.GetResponseStream())
                            using (FileStream output = new FileStream(part, FileMode.Create, FileAccess.Write, FileShare.None))
                            {
                                byte[] buffer = new byte[BufferSize];
                                while (true)
                                {
                                    if (Cancelled(isCancelled))
                                    {
                                        result.Cancelled = true;
                                        result.Error = Strings.UpdateDownloadCancelled;
                                        return result;
                                    }
                                    int read = input.Read(buffer, 0, buffer.Length);
                                    if (read <= 0) break;
                                    total += read;
                                    if (total > maxBytes)
                                    {
                                        result.Error = "файл слишком большой";
                                        return result;
                                    }
                                    output.Write(buffer, 0, read);
                                    if (onProgress != null)
                                    {
                                        try { onProgress(total, declared > 0 ? declared : -1); }
                                        catch (Exception) { }
                                    }
                                }
                            }
                            if (File.Exists(targetPath))
                            {
                                FileAttributes attrs = File.GetAttributes(targetPath);
                                if ((attrs & FileAttributes.ReadOnly) != 0) File.SetAttributes(targetPath, attrs & ~FileAttributes.ReadOnly);
                                File.Delete(targetPath);
                            }
                            File.Move(part, targetPath);
                            result.Success = true;
                            result.Bytes = total;
                            result.FinalUrl = currentUrl;
                            return result;
                        }
                        finally
                        {
                            if (!result.Success)
                            {
                                try { if (File.Exists(part)) File.Delete(part); }
                                catch (Exception) { }
                            }
                        }
                    }
                }
            }
            catch (Exception ex)
            {
                result.Error = string.IsNullOrEmpty(ex.Message) ? "ошибка загрузки" : ex.Message;
                return result;
            }
            finally
            {
                if (!result.Success)
                {
                    try { if (File.Exists(part)) File.Delete(part); }
                    catch (Exception) { }
                }
            }
        }

        private static bool Cancelled(Func<bool> isCancelled)
        {
            try { return isCancelled != null && isCancelled(); }
            catch (Exception) { return false; }
        }
    }
}
