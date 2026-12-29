using System;
using System.Collections;
using System.Collections.Concurrent;
using System.Collections.Generic;
using System.Diagnostics;
using System.Globalization;
using System.IO;
using System.Linq;
using System.Net;
using System.Runtime.InteropServices;
using System.Text;
using System.Text.RegularExpressions;
using System.Threading;
using System.Threading.Tasks;
using System.Web.Script.Serialization;

namespace YTDownload
{
    internal enum ExportFormat
    {
        Mp4H264 = 0,
        Mp4Hevc = 1,
        MkvCopy = 2,
        MovProRes = 3,
        MovDnxhr = 4,
        WebmVp9 = 5,
        Mp3 = 10,
        M4a = 11,
        Flac = 12,
        Wav = 13
    }

    internal enum CompressionMode
    {
        None = 0,
        Light = 1,
        Balanced = 2,
        Strong = 3,
        Maximum = 4,
        Target50Mb = 5,
        Target25Mb = 6,
        Target10Mb = 7,
        AiVision720p = 8,
        AiVision480p = 9
    }

    internal enum ChannelTabScope
    {
        VideosOnly = 0,
        ShortsOnly = 1,
        StreamsOnly = 2,
        All = 3
    }

    internal enum GpuEncoderKind
    {
        None = 0,
        NvidiaNvenc = 1,
        AmdAmf = 2,
        IntelQsv = 3
    }

    internal sealed class CachedPlaylistEntry
    {
        public string Url = "";
        public string Title = "";
        public string Id = "";
        public int DurationSeconds;
        public bool IsUnavailablePlaceholder;
    }

    internal sealed class CachedCollectionInfo
    {
        public string ScopedUrl = "";
        public string Title = "";
        public readonly List<CachedPlaylistEntry> Entries = new List<CachedPlaylistEntry>();
        public bool Complete;
    }

    internal static class SizeEstimator
    {
        public static bool IsAiVision(CompressionMode mode)
        {
            return mode == CompressionMode.AiVision720p || mode == CompressionMode.AiVision480p;
        }

        public static int TargetMbFor(CompressionMode mode)
        {
            switch (mode) {
                case CompressionMode.Target50Mb: return 50;
                case CompressionMode.Target25Mb: return 25;
                case CompressionMode.Target10Mb: return 10;
                default: return 0;
            }
        }

        public static long EstimateSingleVideoBytes(int durationSeconds, int streamWidth, int streamHeight, int heightCap,
            ExportFormat format, bool noAudio, CompressionMode compression)
        {
            if (durationSeconds <= 0) return 0;
            double dur = durationSeconds;

            if (Engine.IsAudio(format)) {
                double audioKbps = format == ExportFormat.Wav ? 2304.0
                    : format == ExportFormat.Flac ? 920.0
                    : 320.0;
                return Math.Max(16384L, (long)Math.Round(dur * audioKbps * 125.0));
            }

            if (compression == CompressionMode.AiVision480p) {
                double ai480Kbps = 95.0 + (noAudio ? 0.0 : 48.0);
                return Math.Max(24576L, (long)Math.Round(dur * ai480Kbps * 125.0));
            }
            if (compression == CompressionMode.AiVision720p) {
                double ai720Kbps = 215.0 + (noAudio ? 0.0 : 48.0);
                return Math.Max(32768L, (long)Math.Round(dur * ai720Kbps * 125.0));
            }

            int shortSide;
            if (streamWidth > 0 && streamHeight > 0) {
                shortSide = Math.Min(streamWidth, streamHeight);
                if (heightCap > 0 && shortSide > heightCap) shortSide = heightCap;
            } else {
                shortSide = heightCap > 0 ? heightCap : 1080;
            }

            double baseVideoKbps;
            if (Engine.IsMov(format) && compression == CompressionMode.None) {
                baseVideoKbps = shortSide >= 2160 ? 380000.0 : shortSide >= 1080 ? 115000.0 : 52000.0;
            } else {
                if (shortSide >= 2160) baseVideoKbps = 17500.0;
                else if (shortSide >= 1440) baseVideoKbps = 9200.0;
                else if (shortSide >= 1080) baseVideoKbps = 4500.0;
                else if (shortSide >= 720) baseVideoKbps = 2350.0;
                else if (shortSide >= 480) baseVideoKbps = 1150.0;
                else baseVideoKbps = 580.0;

                if (format == ExportFormat.Mp4Hevc) baseVideoKbps *= 0.72;
                else if (format == ExportFormat.MkvCopy || format == ExportFormat.WebmVp9) baseVideoKbps *= 0.78;
            }

            double mult = 1.0;
            switch (compression) {
                case CompressionMode.Light: mult = 0.65; break;
                case CompressionMode.Balanced: mult = 0.42; break;
                case CompressionMode.Strong: mult = 0.27; break;
                case CompressionMode.Maximum: mult = 0.17; break;
                case CompressionMode.Target50Mb:
                case CompressionMode.Target25Mb:
                case CompressionMode.Target10Mb:
                    mult = 0.45;
                    break;
            }

            double audKbps = 0.0;
            if (!noAudio) {
                if (compression == CompressionMode.None)
                    audKbps = Engine.IsMov(format) ? 1536.0 : 320.0;
                else if (compression == CompressionMode.Light || compression == CompressionMode.Balanced)
                    audKbps = 128.0;
                else
                    audKbps = 80.0;
            }

            long estimated = Math.Max(32768L, (long)Math.Round(dur * (baseVideoKbps * mult + audKbps) * 125.0));
            int capMb = TargetMbFor(compression);
            if (capMb > 0) {
                long capBytes = capMb * 1024L * 1024L;
                if (estimated > capBytes) estimated = capBytes;
            }
            return estimated;
        }

        public static string FormatBytes(long bytes)
        {
            if (bytes <= 0) return "";
            double mb = bytes / (1024.0 * 1024.0);
            if (mb < 1.0) {
                int kb = Math.Max(1, (int)Math.Round(bytes / 1024.0));
                return "~" + kb.ToString(CultureInfo.InvariantCulture) + " KB";
            }
            if (mb < 1024.0) {
                string fmt = mb >= 100.0 ? "0" : (mb >= 10.0 ? "0.0" : "0.00");
                return "~" + mb.ToString(fmt, CultureInfo.InvariantCulture) + " MB";
            }
            double gb = mb / 1024.0;
            string gFmt = gb >= 100.0 ? "0" : "0.0";
            return "~" + gb.ToString(gFmt, CultureInfo.InvariantCulture) + " GB";
        }
    }

    internal sealed class DownloadRequest
    {
        public string Url, Folder;
        public List<string> Urls;
        public int Height;
        public ExportFormat Format;
        public bool NoAudio;
        public bool ForResolve = true;
        public CompressionMode Compression = CompressionMode.None;
        public ChannelTabScope ChannelScope = ChannelTabScope.VideosOnly;
        public string CustomName = "";
        public bool ReplaceTitle;
    }

    internal sealed class DownloadResult
    {
        public readonly List<string> Files = new List<string>();
        public int Skipped;
        public int DuplicatesSkipped;
        public string LastFile { get { return Files.LastOrDefault(); } }
    }

    internal sealed class UrlExtractionResult
    {
        public readonly List<string> Urls = new List<string>();
        public int DuplicatesSkipped;
        public int PlaylistCount;
        public int RejectedCount;
    }

    internal enum EngineUpdateState
    {
        Unknown = 0,
        UpToDate = 1,
        UpdateAvailable = 2
    }

    internal sealed class EngineUpdateInfo
    {
        public EngineUpdateState State;
        public string LocalVersion = "";
        public string RemoteVersion = "";
    }

    internal sealed class MediaInfo
    {
        public double Duration;
        public string Fps = "30", Transfer = "", Primaries = "", PixelFormat = "", VideoCodec = "", AudioCodec = "";
        public int Width, Height, VideoStreams;
        public bool Video { get { return VideoStreams > 0; } }
        public bool Audio;
        public bool Hdr { get { return Transfer == "smpte2084" || Transfer == "arib-std-b67"; } }
    }

    internal sealed class Engine
    {
        static readonly Regex SchemeStartRegex = new Regex(@"https?://", RegexOptions.IgnoreCase | RegexOptions.Compiled);
        static readonly Regex GluedYouTubeStartRegex = new Regex(
            @"(?:(?:www|m|music)\.)?(?:youtube(?:-nocookie)?\.com|youtu\.be)/",
            RegexOptions.IgnoreCase | RegexOptions.Compiled);
        static readonly Regex BareDomainStartRegex = new Regex(
            @"(?:(?:www|m|music|clips|vm|vt|player|space)\.)?(?:youtube(?:-nocookie)?\.com|youtu\.be|tiktok\.com|vimeo\.com|twitch\.tv|rutube\.ru|vk\.com|vkvideo\.ru|instagram\.com|soundcloud\.com|dailymotion\.com|bilibili\.com|b23\.tv|reddit\.com|x\.com|twitter\.com)/",
            RegexOptions.IgnoreCase | RegexOptions.Compiled);
        static readonly Regex BilibiliLocalePathRegex = new Regex(
            @"\A/([a-z]{2}(?:-[a-z]{2})?)/(video|bangumi|medialist|list|festival)(/.*)?\z",
            RegexOptions.IgnoreCase | RegexOptions.Compiled);
        static readonly Regex VimeoIframeSrcRegex = new Regex(
            @"https://player\.vimeo\.com/video/\d+[^""'\\\s<>]*",
            RegexOptions.IgnoreCase | RegexOptions.Compiled);
        static readonly HashSet<string> BilibiliTrackingParams = new HashSet<string>(StringComparer.OrdinalIgnoreCase) {
            "spm_id_from", "vd_source", "from_spmid", "from", "seid", "share_source", "share_medium",
            "share_plat", "share_session_id", "share_tag", "share_times", "timestamp", "unique_k",
            "bbid", "ts", "is_story_h5", "mid", "plat_id", "buvid", "up_id"
        };
        static readonly ConcurrentDictionary<string, string> VimeoPlayerUrlCache =
            new ConcurrentDictionary<string, string>(StringComparer.OrdinalIgnoreCase);
        static readonly Regex InvisibleCharsRegex = new Regex(@"[\u200B-\u200D\uFEFF]", RegexOptions.Compiled);

        readonly string tools;
        readonly Action<string> log;
        readonly Action<string, int> progress;
        readonly JavaScriptSerializer json = new JavaScriptSerializer { MaxJsonLength = 32 * 1024 * 1024 };

        public Engine(string toolFolder, Action<string> logger, Action<string, int> status)
        {
            tools = toolFolder; log = logger; progress = status;
        }

        public static bool IsAudio(ExportFormat format)
        {
            return format == ExportFormat.Mp3 || format == ExportFormat.M4a ||
                format == ExportFormat.Flac || format == ExportFormat.Wav;
        }

        public static bool IsMov(ExportFormat format)
        {
            return format == ExportFormat.MovProRes || format == ExportFormat.MovDnxhr;
        }

        public static bool KeepsVideoAudio(ExportFormat format, bool noAudio)
        {
            return !IsAudio(format) && !noAudio;
        }

        public static string ExtensionFor(ExportFormat format)
        {
            switch (format) {
                case ExportFormat.Mp4H264:
                case ExportFormat.Mp4Hevc: return ".mp4";
                case ExportFormat.MkvCopy: return ".mkv";
                case ExportFormat.MovProRes:
                case ExportFormat.MovDnxhr: return ".mov";
                case ExportFormat.WebmVp9: return ".webm";
                case ExportFormat.Mp3: return ".mp3";
                case ExportFormat.M4a: return ".m4a";
                case ExportFormat.Flac: return ".flac";
                case ExportFormat.Wav: return ".wav";
                default: return ".mp4";
            }
        }

        public static bool IsYouTubeHost(string host)
        {
            host = (host ?? "").ToLowerInvariant();
            return host == "youtu.be" || host == "youtube.com" || host.EndsWith(".youtube.com") ||
                host == "youtube-nocookie.com" || host.EndsWith(".youtube-nocookie.com");
        }

        public static bool IsYouTubeHost(Uri uri)
        {
            return uri != null && IsYouTubeHost(uri.DnsSafeHost);
        }

        public static bool IsBilibiliHost(string host)
        {
            host = (host ?? "").ToLowerInvariant();
            return host == "bilibili.com" || host.EndsWith(".bilibili.com") || host == "b23.tv";
        }

        public static bool IsBilibiliHost(Uri uri)
        {
            return uri != null && IsBilibiliHost(uri.DnsSafeHost);
        }

        public static bool IsVimeoHost(string host)
        {
            host = (host ?? "").ToLowerInvariant();
            return host == "vimeo.com" || host.EndsWith(".vimeo.com");
        }

        public static bool IsVimeoHost(Uri uri)
        {
            return uri != null && IsVimeoHost(uri.DnsSafeHost);
        }

        static bool IsAsciiDigits(string s)
        {
            if (String.IsNullOrEmpty(s)) return false;
            for (int i = 0; i < s.Length; i++)
                if (s[i] < '0' || s[i] > '9') return false;
            return true;
        }

        static bool IsAsciiAlphaNum(string s)
        {
            if (String.IsNullOrEmpty(s)) return false;
            for (int i = 0; i < s.Length; i++) {
                char c = s[i];
                bool ok = (c >= '0' && c <= '9') || (c >= 'a' && c <= 'z') || (c >= 'A' && c <= 'Z');
                if (!ok) return false;
            }
            return true;
        }

        public static string NormalizeBilibiliUrlString(string rawUrl)
        {
            if (String.IsNullOrWhiteSpace(rawUrl)) return rawUrl ?? "";
            Uri uri;
            if (!Uri.TryCreate(rawUrl.Trim(), UriKind.Absolute, out uri)) return rawUrl.Trim();
            string host = uri.DnsSafeHost.ToLowerInvariant();
            if (host != "bilibili.com" && !host.EndsWith(".bilibili.com")) return uri.AbsoluteUri;

            string normHost = (host == "bilibili.com" || host == "m.bilibili.com") ? "www.bilibili.com" : host;
            string path = uri.AbsolutePath;
            var lm = BilibiliLocalePathRegex.Match(path);
            if (lm.Success) {
                path = "/" + lm.Groups[2].Value + (lm.Groups[3].Success ? lm.Groups[3].Value : "");
            }
            if (path.StartsWith("/video/", StringComparison.OrdinalIgnoreCase) && path.Length > 8)
                path = path.TrimEnd('/');

            var keptQuery = new List<string>();
            if (!String.IsNullOrEmpty(uri.Query) && uri.Query.Length > 1) {
                string[] pairs = uri.Query.Substring(1).Split('&');
                for (int i = 0; i < pairs.Length; i++) {
                    string pair = pairs[i];
                    if (String.IsNullOrEmpty(pair)) continue;
                    int eq = pair.IndexOf('=');
                    string key = eq >= 0 ? pair.Substring(0, eq) : pair;
                    if (!BilibiliTrackingParams.Contains(Uri.UnescapeDataString(key)))
                        keptQuery.Add(pair);
                }
            }

            string qStr = keptQuery.Count > 0 ? ("?" + String.Join("&", keptQuery)) : "";
            return "https://" + normHost + path + qStr;
        }

        public static bool TryExtractVimeoVideoId(Uri uri, out string videoId, out string unlistedHash)
        {
            videoId = "";
            unlistedHash = "";
            if (uri == null || !IsVimeoHost(uri)) return false;

            string host = uri.DnsSafeHost.ToLowerInvariant();
            string qHash = Uri.UnescapeDataString(Regex.Match(uri.Query, @"(?:[?&])h=([A-Za-z0-9]+)").Groups[1].Value);
            string trimmed = uri.AbsolutePath.Trim('/');
            if (trimmed.Length == 0) return false;
            string[] segs = trimmed.Split('/');

            if (host == "player.vimeo.com") {
                if (segs.Length >= 2 && segs[0].Equals("video", StringComparison.OrdinalIgnoreCase) && IsAsciiDigits(segs[1])) {
                    videoId = segs[1];
                    unlistedHash = qHash;
                    return true;
                }
                return false;
            }

            if (segs.Length == 1 && IsAsciiDigits(segs[0])) {
                videoId = segs[0];
                unlistedHash = qHash;
                return true;
            }
            if (segs.Length == 2 && IsAsciiDigits(segs[0]) && IsAsciiAlphaNum(segs[1]) &&
                !segs[1].Equals("videos", StringComparison.OrdinalIgnoreCase)) {
                videoId = segs[0];
                unlistedHash = segs[1];
                return true;
            }
            if (segs.Length >= 3 && segs[0].Equals("channels", StringComparison.OrdinalIgnoreCase) && IsAsciiDigits(segs[2])) {
                videoId = segs[2];
                unlistedHash = (segs.Length >= 4 && IsAsciiAlphaNum(segs[3])) ? segs[3] : qHash;
                return true;
            }
            if (segs.Length >= 4 && segs[0].Equals("groups", StringComparison.OrdinalIgnoreCase) &&
                segs[2].Equals("videos", StringComparison.OrdinalIgnoreCase) && IsAsciiDigits(segs[3])) {
                videoId = segs[3];
                unlistedHash = (segs.Length >= 5 && IsAsciiAlphaNum(segs[4])) ? segs[4] : qHash;
                return true;
            }
            if (segs.Length >= 4 &&
                (segs[0].Equals("album", StringComparison.OrdinalIgnoreCase) || segs[0].Equals("showcase", StringComparison.OrdinalIgnoreCase)) &&
                segs[2].Equals("video", StringComparison.OrdinalIgnoreCase) && IsAsciiDigits(segs[3])) {
                videoId = segs[3];
                unlistedHash = (segs.Length >= 5 && IsAsciiAlphaNum(segs[4])) ? segs[4] : qHash;
                return true;
            }
            if (segs.Length >= 3 && segs[0].Equals("manage", StringComparison.OrdinalIgnoreCase) &&
                segs[1].Equals("videos", StringComparison.OrdinalIgnoreCase) && IsAsciiDigits(segs[2])) {
                videoId = segs[2];
                unlistedHash = (segs.Length >= 4 && IsAsciiAlphaNum(segs[3])) ? segs[3] : qHash;
                return true;
            }
            return false;
        }

        internal static void CacheVimeoPlayerFromOembedHtml(string rawVimeoUrl, string oembedHtml)
        {
            if (String.IsNullOrWhiteSpace(rawVimeoUrl) || String.IsNullOrWhiteSpace(oembedHtml)) return;
            Uri uri;
            string vid, hash;
            if (!Uri.TryCreate(rawVimeoUrl, UriKind.Absolute, out uri) || !TryExtractVimeoVideoId(uri, out vid, out hash))
                return;
            string decoded = WebUtility.HtmlDecode(oembedHtml);
            var m = VimeoIframeSrcRegex.Match(decoded);
            if (m.Success) {
                VimeoPlayerUrlCache[vid + ":" + hash] = m.Value;
            }
        }

        public static string BuildFallbackVimeoPlayerUrl(string videoId, string unlistedHash)
        {
            string qs = !String.IsNullOrEmpty(unlistedHash)
                ? ("?h=" + Uri.EscapeDataString(unlistedHash) + "&app_id=122963")
                : "?app_id=122963";
            return "https://player.vimeo.com/video/" + videoId + qs;
        }

        public static string ResolveMediaExtractorUrl(string rawUrl, out string referer)
        {
            referer = "";
            string normalized = NormalizeBilibiliUrlString(rawUrl);
            Uri uri;
            if (!Uri.TryCreate(normalized, UriKind.Absolute, out uri)) return normalized;

            string vid, hash;
            if (!TryExtractVimeoVideoId(uri, out vid, out hash)) return normalized;

            referer = "https://vimeo.com/";
            if (uri.DnsSafeHost.Equals("player.vimeo.com", StringComparison.OrdinalIgnoreCase)) {
                if (uri.Query.IndexOf("app_id=", StringComparison.OrdinalIgnoreCase) >= 0)
                    return uri.AbsoluteUri;
                return uri.AbsoluteUri + (uri.Query.Length > 1 ? "&" : "?") + "app_id=122963";
            }

            string cacheKey = vid + ":" + hash;
            string cachedPlayer;
            if (VimeoPlayerUrlCache.TryGetValue(cacheKey, out cachedPlayer) && !String.IsNullOrEmpty(cachedPlayer))
                return cachedPlayer;

            string webVimeoUrl = "https://vimeo.com/" + vid + (!String.IsNullOrEmpty(hash) ? "/" + hash : "");
            try {
                var req = (HttpWebRequest)WebRequest.Create("https://vimeo.com/api/oembed.json?url=" + Uri.EscapeDataString(webVimeoUrl));
                req.Method = "GET";
                req.Timeout = 3500;
                req.ReadWriteTimeout = 3500;
                req.AutomaticDecompression = DecompressionMethods.GZip | DecompressionMethods.Deflate;
                req.UserAgent = "Mozilla/5.0 (Windows NT 10.0; Win64; x64) AppleWebKit/537.36 (KHTML, like Gecko) Chrome/131.0.0.0 Safari/537.36";
                using (var resp = (HttpWebResponse)req.GetResponse())
                using (var sr = new StreamReader(resp.GetResponseStream(), Encoding.UTF8)) {
                    string body = sr.ReadToEnd();
                    var ser = new JavaScriptSerializer();
                    var dict = ser.Deserialize<Dictionary<string, object>>(body);
                    if (dict != null) {
                        string html = Text(dict, "html");
                        CacheVimeoPlayerFromOembedHtml(webVimeoUrl, html);
                        if (VimeoPlayerUrlCache.TryGetValue(cacheKey, out cachedPlayer) && !String.IsNullOrEmpty(cachedPlayer))
                            return cachedPlayer;
                    }
                }
            } catch { }

            string fallback = BuildFallbackVimeoPlayerUrl(vid, hash);
            VimeoPlayerUrlCache[cacheKey] = fallback;
            return fallback;
        }

        public static bool IsYouTubeChannelUrl(Uri uri)
        {
            if (uri == null || !IsYouTubeHost(uri)) return false;
            if (PlaylistId(uri).Length > 0) return false;
            string path = uri.AbsolutePath.TrimEnd('/');
            return path.StartsWith("/@", StringComparison.Ordinal) ||
                path.StartsWith("/channel/", StringComparison.OrdinalIgnoreCase) ||
                path.StartsWith("/c/", StringComparison.OrdinalIgnoreCase) ||
                path.StartsWith("/user/", StringComparison.OrdinalIgnoreCase);
        }

        public static string ExtractYouTubeChannelBaseUrl(Uri uri)
        {
            if (!IsYouTubeChannelUrl(uri)) return uri != null ? uri.AbsoluteUri : "";
            string[] segs = uri.AbsolutePath.Trim('/').Split('/');
            if (segs.Length == 0) return uri.AbsoluteUri;
            string basePath;
            if (segs[0].StartsWith("@", StringComparison.Ordinal)) {
                basePath = "/" + segs[0];
            } else if (segs.Length >= 2 &&
                       (segs[0].Equals("channel", StringComparison.OrdinalIgnoreCase) ||
                        segs[0].Equals("c", StringComparison.OrdinalIgnoreCase) ||
                        segs[0].Equals("user", StringComparison.OrdinalIgnoreCase))) {
                basePath = "/" + segs[0] + "/" + segs[1];
            } else {
                basePath = "/" + String.Join("/", segs);
            }
            return "https://www.youtube.com" + basePath;
        }

        public static string ApplyChannelTabScope(Uri uri, ChannelTabScope scope)
        {
            if (uri == null || !IsYouTubeChannelUrl(uri)) return uri != null ? uri.AbsoluteUri : "";
            string baseUrl = ExtractYouTubeChannelBaseUrl(uri);
            switch (scope) {
                case ChannelTabScope.VideosOnly: return baseUrl + "/videos";
                case ChannelTabScope.ShortsOnly: return baseUrl + "/shorts";
                case ChannelTabScope.StreamsOnly: return baseUrl + "/streams";
                default: return baseUrl;
            }
        }

        public static int EffectiveDownloadHeight(int requestedHeight, CompressionMode compression)
        {
            if (compression == CompressionMode.AiVision480p)
                return requestedHeight > 0 ? Math.Min(requestedHeight, 480) : 480;
            if (compression == CompressionMode.AiVision720p)
                return requestedHeight > 0 ? Math.Min(requestedHeight, 720) : 720;
            return requestedHeight;
        }

        static readonly object GpuProbeLock = new object();
        static GpuEncoderKind? cachedGpuKind;

        public static GpuEncoderKind ProbeBestGpuEncoder(string toolsDir)
        {
            lock (GpuProbeLock) {
                if (cachedGpuKind.HasValue) return cachedGpuKind.Value;
                string ffmpeg = Path.Combine(toolsDir ?? "", "ffmpeg.exe");
                if (!File.Exists(ffmpeg)) {
                    cachedGpuKind = GpuEncoderKind.None;
                    return GpuEncoderKind.None;
                }
                var candidates = new[] {
                    new { Kind = GpuEncoderKind.NvidiaNvenc, Codec = "hevc_nvenc" },
                    new { Kind = GpuEncoderKind.AmdAmf, Codec = "hevc_amf" },
                    new { Kind = GpuEncoderKind.IntelQsv, Codec = "hevc_qsv" }
                };
                foreach (var c in candidates) {
                    if (TryProbeEncoder(ffmpeg, c.Codec)) {
                        cachedGpuKind = c.Kind;
                        return c.Kind;
                    }
                }
                cachedGpuKind = GpuEncoderKind.None;
                return GpuEncoderKind.None;
            }
        }

        static bool TryProbeEncoder(string ffmpegPath, string codecName)
        {
            try {
                var psi = new ProcessStartInfo(ffmpegPath,
                    "-hide_banner -loglevel error -f lavfi -i color=c=black:s=256x144:d=0.05:r=10 -c:v " + codecName + " -f null -") {
                    UseShellExecute = false, CreateNoWindow = true,
                    RedirectStandardOutput = true, RedirectStandardError = true
                };
                using (var p = Process.Start(psi)) {
                    if (!p.WaitForExit(2500)) { try { p.Kill(); } catch { } return false; }
                    return p.ExitCode == 0;
                }
            } catch { return false; }
        }

        public static string GpuDisplayLabel(GpuEncoderKind kind)
        {
            switch (kind) {
                case GpuEncoderKind.NvidiaNvenc: return "GPU: NVIDIA NVENC";
                case GpuEncoderKind.AmdAmf: return "GPU: AMD AMF";
                case GpuEncoderKind.IntelQsv: return "GPU: Intel QSV";
                default: return "CPU: x264 / x265";
            }
        }

        public static bool IsPlaylistUrl(Uri uri)
        {
            if (uri == null) return false;
            if (IsYouTubeHost(uri)) {
                if (PlaylistId(uri).Length > 0) return true;
                string path = uri.AbsolutePath.TrimEnd('/');
                if (path.Equals("/playlist", StringComparison.OrdinalIgnoreCase)) return true;
                if (path.StartsWith("/@", StringComparison.Ordinal) ||
                    path.StartsWith("/channel/", StringComparison.OrdinalIgnoreCase) ||
                    path.StartsWith("/c/", StringComparison.OrdinalIgnoreCase) ||
                    path.StartsWith("/user/", StringComparison.OrdinalIgnoreCase) ||
                    path.StartsWith("/podcast/", StringComparison.OrdinalIgnoreCase))
                    return true;
                return false;
            }
            string host = uri.DnsSafeHost.ToLowerInvariant();
            string lowerPath = uri.AbsolutePath.ToLowerInvariant();
            if (host == "space.bilibili.com" || lowerPath.StartsWith("/medialist/") || lowerPath.StartsWith("/list/"))
                return true;
            if (IsVimeoHost(uri)) {
                string vid, vhash;
                if (TryExtractVimeoVideoId(uri, out vid, out vhash)) return false;
            }
            return lowerPath.Contains("/playlist") || lowerPath.Contains("/sets/") || lowerPath.Contains("/showcase/") || lowerPath.Contains("/album/");
        }

        public static bool IsDirectYouTubeVideo(Uri uri)
        {
            if (!IsYouTubeHost(uri)) return false;
            if (PlaylistId(uri).Length > 0) return false;
            string host = uri.DnsSafeHost.ToLowerInvariant();
            string path = uri.AbsolutePath.TrimEnd('/');
            if (host == "youtu.be") return path.Length > 1;
            if (path.Equals("/watch", StringComparison.OrdinalIgnoreCase))
                return VideoId(uri).Length > 0;
            return path.StartsWith("/shorts/", StringComparison.OrdinalIgnoreCase) ||
                path.StartsWith("/live/", StringComparison.OrdinalIgnoreCase) ||
                path.StartsWith("/embed/", StringComparison.OrdinalIgnoreCase) ||
                path.StartsWith("/v/", StringComparison.OrdinalIgnoreCase) ||
                path.StartsWith("/clip/", StringComparison.OrdinalIgnoreCase);
        }

        public static string ValidateUrl(string value)
        {
            string normalized = NormalizeCandidateUrl(value);
            Uri uri;
            if (!Uri.TryCreate(normalized, UriKind.Absolute, out uri) ||
                (uri.Scheme != "https" && uri.Scheme != "http") || !String.IsNullOrEmpty(uri.UserInfo))
                throw new ArgumentException(Loc.T("err.full_url"));
            string host = uri.DnsSafeHost.ToLowerInvariant();
            if (String.IsNullOrEmpty(host) || host.IndexOf('.') < 0 || host == "localhost")
                throw new ArgumentException(Loc.T("err.valid_url"));
            string path = uri.AbsolutePath.TrimEnd('/');
            if (IsYouTubeHost(host)) {
                string list = PlaylistId(uri);
                if ((list.Length > 0 && !Regex.IsMatch(list, @"\A[A-Za-z0-9_-]+\z")) ||
                    (list.Length == 0 && path.Equals("/playlist", StringComparison.OrdinalIgnoreCase)))
                    throw new ArgumentException(Loc.T("err.playlist_param"));
                if (path.Length == 0 ||
                    path.Equals("/results", StringComparison.OrdinalIgnoreCase) ||
                    (path.Equals("/watch", StringComparison.OrdinalIgnoreCase) && list.Length == 0 && VideoId(uri).Length == 0))
                    throw new ArgumentException(Loc.T("err.youtube_target"));
            } else {
                if (path.Length == 0 && uri.Query.Length <= 1)
                    throw new ArgumentException(Loc.T("err.homepage_url"));
            }
            return NormalizeBilibiliUrlString(uri.AbsoluteUri);
        }

        public static UrlExtractionResult ExtractUrls(string text)
        {
            return ExtractUrls(new[] { text });
        }

        public static UrlExtractionResult ExtractUrls(IEnumerable<string> inputs)
        {
            var result = new UrlExtractionResult();
            if (inputs == null) return result;
            var seen = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
            foreach (string input in inputs) {
                if (String.IsNullOrWhiteSpace(input)) continue;
                string sanitized = InvisibleCharsRegex.Replace(input, "");
                foreach (string token in SplitRawUrlTokens(sanitized)) {
                    string cleaned = TrimTrailingPunctuation(token);
                    if (cleaned.Length == 0) continue;
                    string validated;
                    try { validated = ValidateUrl(cleaned); }
                    catch { result.RejectedCount++; continue; }
                    var uri = new Uri(validated);
                    string key = CanonicalDedupKey(uri);
                    if (!seen.Add(key)) {
                        result.DuplicatesSkipped++;
                        continue;
                    }
                    result.Urls.Add(validated);
                    if (IsPlaylistUrl(uri)) result.PlaylistCount++;
                }
            }
            return result;
        }

        static string NormalizeCandidateUrl(string value)
        {
            value = InvisibleCharsRegex.Replace(value ?? "", "").Trim();
            if (value.Length == 0) return "";
            if (value.StartsWith("http://", StringComparison.OrdinalIgnoreCase) ||
                value.StartsWith("https://", StringComparison.OrdinalIgnoreCase))
                return value;
            var bare = BareDomainStartRegex.Match(value);
            if (bare.Success && bare.Index == 0)
                return "https://" + value;
            return value;
        }

        static List<string> SplitRawUrlTokens(string text)
        {
            var tokens = new List<string>();
            int n = text.Length;
            int i = 0;
            while (i < n) {
                int start = FindNextUrlStart(text, i);
                if (start < 0) break;

                bool hasScheme = StartsWithSchemeAt(text, start);
                int schemeEnd = hasScheme ? text.IndexOf("://", start, StringComparison.Ordinal) + 3 : start;
                int firstSlashAfterHost = -1;
                int pos = schemeEnd;
                while (pos < n) {
                    char c = text[pos];
                    if (!IsUrlChar(c)) break;
                    if (firstSlashAfterHost < 0 && c == '/') firstSlashAfterHost = pos;
                    if (pos > schemeEnd) {
                        if ((c == 'h' || c == 'H') && StartsWithSchemeAt(text, pos)) break;
                        if (firstSlashAfterHost >= 0 && pos > firstSlashAfterHost &&
                            text[pos - 1] != '.' && StartsWithGluedYouTubeAt(text, pos))
                            break;
                    }
                    pos++;
                }
                if (pos > start) tokens.Add(text.Substring(start, pos - start));
                i = Math.Max(pos, start + 1);
            }
            return tokens;
        }

        static int FindNextUrlStart(string text, int from)
        {
            int best = -1;
            var schemeMatch = SchemeStartRegex.Match(text, from);
            if (schemeMatch.Success) best = schemeMatch.Index;

            var bareMatch = BareDomainStartRegex.Match(text, from);
            while (bareMatch.Success) {
                if (best >= 0 && bareMatch.Index >= best) break;
                int idx = bareMatch.Index;
                bool isYouTubeBare = StartsWithGluedYouTubeAt(text, idx);
                bool validBoundary = idx == 0 || !IsWordOrDotChar(text[idx - 1]);
                if (validBoundary || (isYouTubeBare && (idx == 0 || text[idx - 1] != '.'))) {
                    if (idx < 3 || text.Substring(idx - 3, 3) != "://") {
                        best = idx;
                        break;
                    }
                }
                bareMatch = bareMatch.NextMatch();
            }
            return best;
        }

        static bool StartsWithSchemeAt(string text, int index)
        {
            return MatchesPrefixIgnoreCase(text, index, "https://") || MatchesPrefixIgnoreCase(text, index, "http://");
        }

        static bool StartsWithGluedYouTubeAt(string text, int index)
        {
            var m = GluedYouTubeStartRegex.Match(text, index);
            return m.Success && m.Index == index;
        }

        static bool MatchesPrefixIgnoreCase(string text, int index, string prefix)
        {
            if (index + prefix.Length > text.Length) return false;
            return String.Compare(text, index, prefix, 0, prefix.Length, StringComparison.OrdinalIgnoreCase) == 0;
        }

        static bool IsWordOrDotChar(char c)
        {
            return (c >= 'a' && c <= 'z') || (c >= 'A' && c <= 'Z') || (c >= '0' && c <= '9') || c == '.' || c == '-' || c == '_';
        }

        static bool IsUrlChar(char c)
        {
            if (c <= 0x20 || c >= 0x7F) return false;
            switch (c) {
                case '<': case '>': case '"': case '\'': case '`': case '{': case '}': case '|': case '\\': case '^':
                    return false;
                default:
                    return true;
            }
        }

        static string TrimTrailingPunctuation(string token)
        {
            int end = token.Length;
            while (end > 0) {
                char last = token[end - 1];
                if (last == '.' || last == ',' || last == ';' || last == ':' || last == '!' || last == '?' || last == ']') {
                    if (last == ']' && CountChar(token, '[', end) >= CountChar(token, ']', end)) break;
                    end--;
                    continue;
                }
                if (last == ')') {
                    if (CountChar(token, '(', end) < CountChar(token, ')', end)) { end--; continue; }
                }
                break;
            }
            return token.Substring(0, end);
        }

        static int CountChar(string text, char target, int length)
        {
            int count = 0;
            for (int i = 0; i < length; i++) if (text[i] == target) count++;
            return count;
        }

        static string CanonicalDedupKey(Uri uri)
        {
            if (IsYouTubeHost(uri)) {
                string list = PlaylistId(uri);
                string vid = VideoId(uri);
                if (list.Length > 0) {
                    if (list.StartsWith("RD", StringComparison.Ordinal)) return "ytmix:" + list + ":" + vid;
                    return "ytlist:" + list;
                }
                if (vid.Length > 0) return "ytvid:" + vid;
            }
            if (IsVimeoHost(uri)) {
                string vId, vHash;
                if (TryExtractVimeoVideoId(uri, out vId, out vHash))
                    return "vimeo:" + vId + (vHash.Length > 0 ? ":" + vHash : "");
            }
            if (IsBilibiliHost(uri)) {
                var bm = Regex.Match(uri.AbsolutePath, @"\A/video/(BV[A-Za-z0-9]+|av\d+)", RegexOptions.IgnoreCase);
                if (bm.Success) {
                    string p = Regex.Match(uri.Query, @"(?:[?&])p=(\d+)").Groups[1].Value;
                    return "bili:" + bm.Groups[1].Value + (p.Length > 0 ? ":p" + p : "");
                }
            }
            string host = uri.DnsSafeHost.ToLowerInvariant();
            if (host.StartsWith("www.", StringComparison.Ordinal)) host = host.Substring(4);
            string path = uri.AbsolutePath.TrimEnd('/');
            return host + path + uri.Query;
        }

        static string PlaylistId(Uri uri)
        {
            return Uri.UnescapeDataString(Regex.Match(uri.Query, @"(?:[?&])list=([^&]+)").Groups[1].Value);
        }

        static string VideoId(Uri uri)
        {
            if (!IsYouTubeHost(uri)) return "";
            string host = uri.DnsSafeHost.ToLowerInvariant();
            string path = uri.AbsolutePath.TrimEnd('/');
            if (host == "youtu.be") {
                string seg = path.TrimStart('/');
                int slash = seg.IndexOf('/');
                if (slash >= 0) seg = seg.Substring(0, slash);
                return Regex.IsMatch(seg, @"\A[A-Za-z0-9_-]{11}\z") ? seg : "";
            }
            string v = Uri.UnescapeDataString(Regex.Match(uri.Query, @"(?:[?&])v=([^&]+)").Groups[1].Value);
            if (v.Length > 0) return v;
            var m = Regex.Match(path, @"\A/(?:shorts|live|embed|v)/([A-Za-z0-9_-]{11})(?:/|\z)", RegexOptions.IgnoreCase);
            return m.Success ? m.Groups[1].Value : "";
        }

        public void CheckTools()
        {
            foreach (string name in new[] { "yt-dlp.exe", "ffmpeg.exe", "ffprobe.exe", "deno.exe" })
                if (!File.Exists(Path.Combine(tools, name)))
                    throw new FileNotFoundException(Loc.F("err.tool_missing", name));
        }

        string TryFindCookiesFile()
        {
            try {
                string parentDir = Path.GetDirectoryName(tools);
                string[] candidates = String.IsNullOrEmpty(parentDir)
                    ? new[] { Path.Combine(tools, "cookies.txt") }
                    : new[] { Path.Combine(parentDir, "cookies.txt"), Path.Combine(tools, "cookies.txt") };
                for (int i = 0; i < candidates.Length; i++) {
                    string p = candidates[i];
                    if (File.Exists(p) && new FileInfo(p).Length > 0) return p;
                }
            } catch { }
            return null;
        }

        List<string> BaseArguments()
        {
            var args = new List<string> {
                "--ignore-config", "--no-plugin-dirs", "--no-colors", "--encoding", "utf-8",
                "--js-runtimes", "deno:" + Path.Combine(tools, "deno.exe"),
                "--ffmpeg-location", tools, "--socket-timeout", "20", "--retries", "3", "--fragment-retries", "3",
                "--sleep-requests", "1"
            };
            string cookies = TryFindCookiesFile();
            if (!String.IsNullOrEmpty(cookies)) {
                args.Add("--cookies");
                args.Add(cookies);
            }
            return args;
        }

        public static string Selector(int height, ExportFormat format, bool noAudio)
        {
            if (IsAudio(format)) return "bestaudio/best";
            if (!KeepsVideoAudio(format, noAudio)) return "bestvideo*/best";
            return "bestvideo+bestaudio/bestvideo/best";
        }

        public DownloadResult Download(DownloadRequest request, CancellationToken token)
        {
            CheckTools();
            var rawInputs = new List<string>();
            if (request.Urls != null && request.Urls.Count > 0) rawInputs.AddRange(request.Urls);
            else if (!String.IsNullOrWhiteSpace(request.Url)) rawInputs.Add(request.Url);

            var extracted = ExtractUrls(rawInputs);
            if (extracted.Urls.Count == 0) {
                string single = rawInputs.Count == 1 ? (rawInputs[0] ?? "").Trim() : "";
                if (single.Length > 0 && single.IndexOfAny(new[] { ' ', '\t', '\r', '\n' }) < 0)
                    ValidateUrl(single);
                throw new ArgumentException(Loc.T("err.no_valid_urls"));
            }

            string folder = Path.GetFullPath(request.Folder);
            Directory.CreateDirectory(folder);

            var result = new DownloadResult { DuplicatesSkipped = extracted.DuplicatesSkipped };
            if (extracted.DuplicatesSkipped > 0)
                log(Loc.F("eng.dups_skipped", extracted.DuplicatesSkipped));

            int totalLinks = extracted.Urls.Count;
            var seq = new SequenceCounter {
                Next = 1,
                MinDigits = Math.Max(2, totalLinks.ToString(CultureInfo.InvariantCulture).Length)
            };
            if (totalLinks == 1) {
                var singleUri = new Uri(extracted.Urls[0]);
                DownloadSingleLink(request, singleUri, folder, progress, result, seq, token);
                if (result.Files.Count == 1 && result.Skipped == 0 && !IsPlaylistUrl(singleUri)) {
                    progress(IsAudio(request.Format) ? Loc.T("eng.done_audio") : Loc.T("eng.done_video"), 100);
                } else {
                    string done = FormatSummary(result.Files.Count, result.Skipped);
                    log(done);
                    progress(done, 100);
                }
                return result;
            }

            log(Loc.F("eng.queue_count", totalLinks));
            Exception firstFailure = null;
            for (int i = 0; i < totalLinks; i++) {
                token.ThrowIfCancellationRequested();
                string linkUrl = extracted.Urls[i];
                string linkCaption = Loc.F("eng.link_caption", i + 1, totalLinks);
                log("— " + linkCaption + ": " + linkUrl);
                try {
                    DownloadSingleLink(request, new Uri(linkUrl), folder,
                        (message, percent) => progress(linkCaption + " · " + message, percent), result, seq, token);
                } catch (Exception ex) {
                    if (!CanSkipVideo(ex)) throw;
                    if (firstFailure == null) firstFailure = ex;
                    result.Skipped++;
                    log(Loc.F("eng.skipped_link", i + 1, FirstLine(ex.Message)));
                }
            }

            if (result.Files.Count == 0)
                throw new IOException(Loc.F("err.no_files", firstFailure != null ? firstFailure.Message : ""), firstFailure);

            string summary = FormatSummary(result.Files.Count, result.Skipped);
            log(summary);
            progress(summary, 100);
            return result;
        }

        static string FormatSummary(int saved, int skipped)
        {
            string text = Loc.F("eng.done_summary", Loc.FileCountLabel(saved));
            if (skipped > 0) text += Loc.F("eng.skipped_suffix", skipped);
            return text;
        }

        static string FirstLine(string text)
        {
            if (String.IsNullOrWhiteSpace(text)) return "";
            int idx = text.IndexOfAny(new[] { '\r', '\n' });
            return idx >= 0 ? text.Substring(0, idx).Trim() : text.Trim();
        }

        sealed class SequenceCounter
        {
            public int Next = 1;
            public int MinDigits = 2;
        }

        void DownloadSingleLink(DownloadRequest request, Uri url, string folder,
            Action<string, int> reportProgress, DownloadResult aggregate, SequenceCounter seq, CancellationToken token)
        {
            if (IsYouTubeHost(url)) {
                string list = PlaylistId(url);
                if (list.Length > 0) {
                    string playlistUrl = list.StartsWith("RD", StringComparison.Ordinal) ? url.AbsoluteUri : "https://www.youtube.com/playlist?list=" + list;
                    try {
                        DownloadCollection(request, new Uri(playlistUrl), folder, reportProgress, aggregate, seq, token);
                        return;
                    } catch (Exception ex) {
                        string fallbackVideoId = VideoId(url);
                        if (fallbackVideoId.Length > 0 && CanSkipVideo(ex)) {
                            log(Loc.F("eng.playlist_fallback", FirstLine(ex.Message)));
                            string videoUrl = "https://www.youtube.com/watch?v=" + fallbackVideoId;
                            aggregate.Files.Add(DownloadVideo(request, videoUrl, folder, "", null, null, seq, reportProgress, token));
                            return;
                        }
                        throw;
                    }
                }
                if (IsDirectYouTubeVideo(url)) {
                    aggregate.Files.Add(DownloadVideo(request, url.AbsoluteUri, folder, "", null, null, seq, reportProgress, token));
                    return;
                }
                Uri scopedChannel = IsYouTubeChannelUrl(url) ? new Uri(ApplyChannelTabScope(url, request.ChannelScope)) : url;
                DownloadCollection(request, scopedChannel, folder, reportProgress, aggregate, seq, token);
                return;
            }

            string vimeoId, vimeoHash;
            if (TryExtractVimeoVideoId(url, out vimeoId, out vimeoHash)) {
                aggregate.Files.Add(DownloadVideo(request, url.AbsoluteUri, folder, "", null, vimeoId, seq, reportProgress, token));
                return;
            }

            if (IsBilibiliHost(url) && Regex.IsMatch(url.Query, @"(?:[?&])p=\d+(?:&|\z)", RegexOptions.IgnoreCase)) {
                aggregate.Files.Add(DownloadVideo(request, url.AbsoluteUri, folder, "", null, null, seq, reportProgress, token));
                return;
            }

            string probeReferer;
            string probeTargetUrl = ResolveMediaExtractorUrl(url.AbsoluteUri, out probeReferer);
            reportProgress(Loc.T("eng.checking_link"), -1);
            var probeArgs = BaseArguments();
            if (!String.IsNullOrEmpty(probeReferer)) { probeArgs.Add("--referer"); probeArgs.Add(probeReferer); }
            probeArgs.AddRange(new[] { "--yes-playlist", "--flat-playlist", "--dump-single-json", "--skip-download", "--no-warnings", "--", probeTargetUrl });
            string output = Runner.Run(Path.Combine(tools, "yt-dlp.exe"), probeArgs, null, log, token);
            var data = json.Deserialize<Dictionary<string, object>>(output);
            object items;
            if (data != null && data.TryGetValue("entries", out items) && items is IList) {
                DownloadCollectionData(request, data, new Uri(probeTargetUrl), false, folder, reportProgress, aggregate, seq, token);
                return;
            }
            if (data != null && (Flag(data, "is_live") || Text(data, "live_status") == "is_upcoming"))
                throw new InvalidDataException(Loc.T("err.live_stream"));
            string knownTitle = data == null ? null : Text(data, "title");
            string knownId = data == null ? null : Text(data, "id");
            aggregate.Files.Add(DownloadVideo(request, probeTargetUrl, folder, "", knownTitle, knownId, seq, reportProgress, token));
        }

        void DownloadCollection(DownloadRequest request, Uri url, string folder,
            Action<string, int> reportProgress, DownloadResult aggregate, SequenceCounter seq, CancellationToken token)
        {
            bool isChannel = IsYouTubeChannelUrl(url);
            CachedCollectionInfo cached = LinkPreviewService.TryGetCompletedCollection(url.AbsoluteUri);
            if (cached != null && cached.Entries.Count > 0) {
                DownloadCollectionEntries(request, cached.Title, cached.Entries, isChannel, folder, reportProgress, aggregate, seq, token);
                return;
            }

            reportProgress(Loc.T("eng.reading_playlist"), -1);
            var args = BaseArguments();
            args.AddRange(new[] { "--yes-playlist", "--flat-playlist", "--dump-single-json", "--skip-download", "--", url.AbsoluteUri });
            string output;
            try {
                output = Runner.Run(Path.Combine(tools, "yt-dlp.exe"), args, null, log, token);
            } catch (ToolExitException ex) {
                if (ex.Message.IndexOf("does not have a", StringComparison.OrdinalIgnoreCase) >= 0 ||
                    ex.Message.IndexOf("tab", StringComparison.OrdinalIgnoreCase) >= 0 && isChannel) {
                    throw new InvalidDataException(Loc.F("err.channel_tab_empty", request.ChannelScope));
                }
                throw;
            }
            var playlist = json.Deserialize<Dictionary<string, object>>(output);
            object items;
            if (playlist == null || !playlist.TryGetValue("entries", out items) || !(items is IList))
                throw new InvalidDataException(Loc.T("err.playlist_fetch"));
            DownloadCollectionData(request, playlist, url, isChannel, folder, reportProgress, aggregate, seq, token);
        }

        void DownloadCollectionData(DownloadRequest request, Dictionary<string, object> playlist, Uri parentUri, bool isChannel, string folder,
            Action<string, int> reportProgress, DownloadResult aggregate, SequenceCounter seq, CancellationToken token)
        {
            var entries = new List<CachedPlaylistEntry>();
            object items;
            if (playlist.TryGetValue("entries", out items)) CollectEntries(items, parentUri, entries);
            if (entries.Count == 0) throw new InvalidDataException(Loc.T("err.playlist_empty"));
            string playlistTitle = Text(playlist, "title");
            if (String.IsNullOrWhiteSpace(playlistTitle)) playlistTitle = Text(playlist, "channel");
            DownloadCollectionEntries(request, playlistTitle, entries, isChannel, folder, reportProgress, aggregate, seq, token);
        }

        sealed class RawVideoJob
        {
            public string ScratchDir;
            public string SourcePath;
            public string Title;
            public string EntryId;
            public string Prefix;
            public string Position;
            public string Caption;
        }

        void DownloadCollectionEntries(DownloadRequest request, string playlistTitle, List<CachedPlaylistEntry> entries, bool isChannel, string folder,
            Action<string, int> reportProgress, DownloadResult aggregate, SequenceCounter seq, CancellationToken token)
        {
            if (entries == null || entries.Count == 0) throw new InvalidDataException(Loc.T("err.playlist_empty"));

            string targetFolder = folder;
            bool useSubfolder = (entries.Count > 1 || isChannel) && !String.IsNullOrWhiteSpace(playlistTitle);
            if (useSubfolder) {
                targetFolder = Path.Combine(folder, SafeName(playlistTitle));
                Directory.CreateDirectory(targetFolder);
                log(Loc.F("eng.channel_subfolder", targetFolder));
            }

            log(Loc.F("eng.playlist_header", !String.IsNullOrEmpty(playlistTitle) ? " — " + playlistTitle : "", entries.Count));
            int savedBefore = aggregate.Files.Count;
            Exception firstFailure = null;
            object failLock = new object();
            int digits = Math.Max(2, entries.Count.ToString(CultureInfo.InvariantCulture).Length);
            if (digits > seq.MinDigits) seq.MinDigits = digits;

            // Load auto-resume archive (.ytdownload-done.txt) so interrupted 2,000-video runs skip finished videos immediately
            string archivePath = Path.Combine(targetFolder, ".ytdownload-done.txt");
            var doneMap = LoadResumeArchive(archivePath);
            string modeSig = ((int)request.Format).ToString(CultureInfo.InvariantCulture) + "|" +
                             ((int)request.Compression).ToString(CultureInfo.InvariantCulture) + "|" +
                             EffectiveDownloadHeight(request.Height, request.Compression).ToString(CultureInfo.InvariantCulture) + "|" +
                             (request.NoAudio ? "1" : "0");

            var pendingIndices = new List<int>();
            int resumedSkipped = 0;
            for (int i = 0; i < entries.Count; i++) {
                var e = entries[i];
                string savedPath;
                if (!String.IsNullOrEmpty(e.Id) && doneMap.TryGetValue(e.Id + "|" + modeSig, out savedPath) && File.Exists(savedPath)) {
                    aggregate.Files.Add(savedPath);
                    if (request.ReplaceTitle) seq.Next++;
                    resumedSkipped++;
                    continue;
                }
                pendingIndices.Add(i);
            }
            if (resumedSkipped > 0)
                log(Loc.F("eng.resumed_skip", resumedSkipped));
            if (pendingIndices.Count == 0)
                return;

            if (pendingIndices.Count == 1) {
                int idx = pendingIndices[0];
                var entry = entries[idx];
                string position = (idx + 1).ToString(CultureInfo.InvariantCulture);
                string caption = Loc.F("eng.video_caption", idx + 1, entries.Count);
                if (entry.IsUnavailablePlaceholder) throw new InvalidDataException(Loc.T("err.unavailable_item"));
                if (String.IsNullOrEmpty(entry.Url)) throw new InvalidDataException(Loc.T("err.no_item_url"));
                string prefix = entries.Count > 1 ? position.PadLeft(digits, '0') + " - " : "";
                string saved = DownloadVideo(request, entry.Url, targetFolder, prefix, entry.Title, entry.Id, seq,
                    (message, percent) => reportProgress(caption + " · " + message, percent), token);
                aggregate.Files.Add(saved);
                if (!String.IsNullOrEmpty(entry.Id)) AppendResumeArchive(archivePath, entry.Id + "|" + modeSig, saved);
                return;
            }

            // 2-Stage Pipelined Producer/Consumer: Download Video N+1 while GPU/CPU compresses Video N!
            using (var queue = new BlockingCollection<RawVideoJob>(2))
            using (var pipelineCts = CancellationTokenSource.CreateLinkedTokenSource(token)) {
                CancellationToken pToken = pipelineCts.Token;
                Exception fatalProducerError = null;

                var producer = Task.Run(delegate {
                    try {
                        foreach (int idx in pendingIndices) {
                            pToken.ThrowIfCancellationRequested();
                            string position = (idx + 1).ToString(CultureInfo.InvariantCulture);
                            string caption = Loc.F("eng.video_caption", idx + 1, entries.Count);
                            var entry = entries[idx];
                            try {
                                if (entry.IsUnavailablePlaceholder)
                                    throw new InvalidDataException(Loc.T("err.unavailable_item"));
                                if (String.IsNullOrEmpty(entry.Url))
                                    throw new InvalidDataException(Loc.T("err.no_item_url"));
                                string prefix = entries.Count > 1 ? position.PadLeft(digits, '0') + " - " : "";
                                RawVideoJob raw = FetchRawVideoToScratch(request, entry.Url, targetFolder, prefix,
                                    entry.Title, entry.Id, position, caption,
                                    (msg, pct) => reportProgress(caption + " · " + msg, pct), pToken);
                                queue.Add(raw, pToken);
                            } catch (OperationCanceledException) {
                                throw;
                            } catch (Exception ex) {
                                if (!CanSkipVideo(ex)) {
                                    fatalProducerError = ex;
                                    pipelineCts.Cancel();
                                    break;
                                }
                                lock (failLock) {
                                    if (firstFailure == null) firstFailure = ex;
                                    aggregate.Skipped++;
                                }
                                string titleTag = entry.Title.Length == 0 ? "" : " «" + entry.Title + "»";
                                log(Loc.F("eng.skipped_video", position, titleTag, FirstLine(ex.Message)));
                            }
                        }
                    } catch (OperationCanceledException) {
                    } finally {
                        queue.CompleteAdding();
                    }
                });

                try {
                    foreach (RawVideoJob job in queue.GetConsumingEnumerable(pToken)) {
                        try {
                            string saved = FinalizeRawVideo(request, job, targetFolder, seq,
                                (msg, pct) => reportProgress(job.Caption + " · " + msg, pct), pToken);
                            aggregate.Files.Add(saved);
                            if (!String.IsNullOrEmpty(job.EntryId))
                                AppendResumeArchive(archivePath, job.EntryId + "|" + modeSig, saved);
                        } catch (OperationCanceledException) {
                            CleanupScratchSafe(job.ScratchDir);
                            throw;
                        } catch (Exception ex) {
                            if (!CanSkipVideo(ex)) {
                                pipelineCts.Cancel();
                                throw;
                            }
                            lock (failLock) {
                                if (firstFailure == null) firstFailure = ex;
                                aggregate.Skipped++;
                            }
                            string titleTag = String.IsNullOrEmpty(job.Title) ? "" : " «" + job.Title + "»";
                            log(Loc.F("eng.skipped_video", job.Position, titleTag, FirstLine(ex.Message)));
                        }
                    }
                    producer.Wait();
                } finally {
                    pipelineCts.Cancel();
                    try { producer.Wait(2000); } catch { }
                    RawVideoJob leftover;
                    while (queue.TryTake(out leftover)) CleanupScratchSafe(leftover.ScratchDir);
                }

                if (fatalProducerError != null) throw fatalProducerError;
                token.ThrowIfCancellationRequested();
            }

            if (aggregate.Files.Count == savedBefore)
                throw new IOException(Loc.F("err.playlist_all_failed", firstFailure != null ? firstFailure.Message : ""), firstFailure);
        }

        static Dictionary<string, string> LoadResumeArchive(string archivePath)
        {
            var map = new Dictionary<string, string>(StringComparer.Ordinal);
            try {
                if (!File.Exists(archivePath)) return map;
                foreach (string line in File.ReadAllLines(archivePath, Encoding.UTF8)) {
                    int tab = line.IndexOf('\t');
                    if (tab <= 0) continue;
                    map[line.Substring(0, tab)] = line.Substring(tab + 1).Trim();
                }
            } catch { }
            return map;
        }

        static void AppendResumeArchive(string archivePath, string key, string savedPath)
        {
            try {
                File.AppendAllText(archivePath, key + "\t" + savedPath + Environment.NewLine, Encoding.UTF8);
            } catch { }
        }

        void CleanupScratchSafe(string scratch)
        {
            if (String.IsNullOrEmpty(scratch)) return;
            try { if (Directory.Exists(scratch)) Directory.Delete(scratch, true); } catch { }
        }

        internal static void CollectEntries(object entriesObj, Uri parentUri, List<CachedPlaylistEntry> output)
        {
            var list = entriesObj as IList;
            if (list == null) return;
            foreach (var item in list) {
                var entry = item as Dictionary<string, object>;
                if (entry == null) continue;
                object nested;
                if (entry.TryGetValue("entries", out nested) && nested is IList) {
                    CollectEntries(nested, parentUri, output);
                    continue;
                }
                string liveStatus = Text(entry, "live_status");
                if (Flag(entry, "is_live") || liveStatus == "is_live" || liveStatus == "is_upcoming")
                    continue;
                string title = Text(entry, "title");
                string id = Text(entry, "id");
                bool unavailable = (title == "[Deleted video]" || title == "[Private video]") &&
                    String.IsNullOrEmpty(Text(entry, "channel")) && String.IsNullOrEmpty(Text(entry, "uploader"));
                string resolvedUrl = ResolveEntryUrl(entry, parentUri, id);
                if (String.IsNullOrEmpty(id) && !String.IsNullOrEmpty(resolvedUrl)) {
                    var bm = Regex.Match(resolvedUrl, @"bilibili\.com/video/(BV[A-Za-z0-9]+|av\d+).*?[?&]p=(\d+)", RegexOptions.IgnoreCase);
                    if (bm.Success) id = bm.Groups[1].Value + "_p" + bm.Groups[2].Value;
                    else id = resolvedUrl;
                }
                double durVal;
                int durSec = Double.TryParse(Text(entry, "duration"), NumberStyles.Float, CultureInfo.InvariantCulture, out durVal) && durVal > 0
                    ? (int)Math.Round(durVal)
                    : (resolvedUrl.IndexOf("/shorts/", StringComparison.OrdinalIgnoreCase) >= 0 ? 35 : 0);
                output.Add(new CachedPlaylistEntry {
                    Url = resolvedUrl,
                    Title = title,
                    Id = id,
                    DurationSeconds = durSec,
                    IsUnavailablePlaceholder = unavailable
                });
            }
        }

        static string ResolveEntryUrl(Dictionary<string, object> entry, Uri parentUri, string id)
        {
            foreach (string key in new[] { "webpage_url", "url" }) {
                string raw = Text(entry, key);
                if (String.IsNullOrWhiteSpace(raw)) continue;
                Uri candidate;
                if (Uri.TryCreate(raw, UriKind.Absolute, out candidate) &&
                    (candidate.Scheme == "https" || candidate.Scheme == "http"))
                    return candidate.AbsoluteUri;
                if (IsYouTubeHost(parentUri) && Regex.IsMatch(raw, @"\A[A-Za-z0-9_-]{11}\z"))
                    return "https://www.youtube.com/watch?v=" + raw;
                if (raw.StartsWith("/", StringComparison.Ordinal) && parentUri != null &&
                    Uri.TryCreate(parentUri, raw, out candidate))
                    return candidate.AbsoluteUri;
            }
            string ieKey = Text(entry, "ie_key");
            if ((IsYouTubeHost(parentUri) || ieKey.StartsWith("Youtube", StringComparison.OrdinalIgnoreCase)) &&
                Regex.IsMatch(id, @"\A[A-Za-z0-9_-]{11}\z"))
                return "https://www.youtube.com/watch?v=" + id;
            return "";
        }

        static bool CanSkipVideo(Exception error)
        {
            return error is InvalidDataException || error is ArgumentException ||
                (error is ToolExitException && !Regex.IsMatch(error.Message,
                    @"no space left|not enough space|disk full|permission denied|access is denied", RegexOptions.IgnoreCase));
        }

        RawVideoJob FetchRawVideoToScratch(DownloadRequest request, string url, string folder, string prefix,
            string knownTitle, string knownId, string position, string caption, Action<string, int> reportProgress, CancellationToken token)
        {
            string scratch = Path.Combine(folder, ".ytdownload-" + Guid.NewGuid().ToString("N"));
            Directory.CreateDirectory(scratch);
            string source = null;
            string title = knownTitle ?? "";
            string id = knownId ?? "";
            bool loggedTitle = false;
            bool filteredLive = false;
            try
            {
                reportProgress(Loc.T("eng.fetching"), -1);
                string downloader = Path.Combine(tools, "yt-dlp.exe");
                string targetReferer;
                string resolvedTargetUrl = ResolveMediaExtractorUrl(url, out targetReferer);
                int effectiveHeight = EffectiveDownloadHeight(request.Height, request.Compression);
                var downloadArgs = BaseArguments();
                if (!String.IsNullOrEmpty(targetReferer)) {
                    downloadArgs.Add("--referer");
                    downloadArgs.Add(targetReferer);
                }
                downloadArgs.AddRange(new[] {
                    "--no-playlist", "--no-simulate",
                    "--match-filter", "!is_live & live_status!=?is_upcoming",
                    "--format", Selector(effectiveHeight, request.Format, request.NoAudio)
                });
                if (effectiveHeight > 0 && !IsAudio(request.Format)) {
                    downloadArgs.Add("--format-sort");
                    downloadArgs.Add("res:" + effectiveHeight.ToString(CultureInfo.InvariantCulture));
                }
                string fragConcurrency = !String.IsNullOrEmpty(targetReferer) ? "8" : "4";
                downloadArgs.AddRange(new[] {
                    "--concurrent-fragments", fragConcurrency,
                    "--merge-output-format", "mkv", "--windows-filenames", "--newline", "--progress",
                    "--progress-template", "download:YT_PROGRESS:%(progress._percent_str)s|%(progress._speed_str)s|%(progress._eta_str)s",
                    "--print", "before_dl:YTID:%(id)j",
                    "--print", "before_dl:YTTITLE:%(title)j",
                    "--print", "after_move:YTFILE:%(filepath)s",
                    "--output", Path.Combine(scratch, "source.%(ext)s"),
                    "--", resolvedTargetUrl
                });

                Action<string> onDownloadOutput = delegate(string line) {
                    if (line.StartsWith("YTID:", StringComparison.Ordinal)) {
                        string parsed = TryParseJsonString(line.Substring(5).Trim());
                        if (!String.IsNullOrEmpty(parsed) && parsed != "NA") id = parsed;
                    } else if (line.StartsWith("YTTITLE:", StringComparison.Ordinal)) {
                        string parsed = TryParseJsonString(line.Substring(8).Trim());
                        if (!String.IsNullOrEmpty(parsed) && parsed != "NA") {
                            title = parsed;
                            if (!loggedTitle) { loggedTitle = true; log(Loc.F("eng.video_title", title)); }
                        }
                    } else if (line.StartsWith("YTFILE:", StringComparison.Ordinal)) {
                        source = line.Substring(7).Trim();
                    } else if (line.StartsWith("YT_PROGRESS:", StringComparison.Ordinal)) {
                        string[] parts = line.Substring(12).Split('|');
                        double value;
                        int percent = parts.Length > 0 && Double.TryParse(parts[0].Trim().TrimEnd('%'), NumberStyles.Float,
                            CultureInfo.InvariantCulture, out value) ? Math.Min(100, (int)value) : -1;
                        string detail = Loc.F("eng.downloading", parts.Length > 0 ? parts[0].Trim() : "");
                        if (parts.Length > 1 && parts[1].Trim() != "N/A") detail += "  ·  " + parts[1].Trim();
                        if (parts.Length > 2 && parts[2].Trim() != "N/A") detail += "  ·  " + Loc.F("eng.eta", parts[2].Trim());
                        reportProgress(detail, percent);
                    } else {
                        if (line.IndexOf("does not pass filter", StringComparison.OrdinalIgnoreCase) >= 0)
                            filteredLive = true;
                        log(line);
                    }
                };

                try { Runner.Run(downloader, downloadArgs, onDownloadOutput, log, token, 300000); }
                catch (ToolExitException ex) {
                    if (IsAudio(request.Format) || !Regex.IsMatch(ex.Message,
                        @"downloaded file is empty|did not get any data blocks|HTTP Error (403|404)\b", RegexOptions.IgnoreCase)) throw;
                    log(Loc.T("eng.retry_log"));
                    reportProgress(Loc.T("eng.retry_status"), -1);
                    source = null;
                    downloadArgs[downloadArgs.IndexOf("--output") + 1] = Path.Combine(scratch, "retry.%(ext)s");
                    downloadArgs.Insert(0, "--check-formats");
                    Runner.Run(downloader, downloadArgs, onDownloadOutput, log, token, 300000);
                }

                token.ThrowIfCancellationRequested();
                if (filteredLive)
                    throw new InvalidDataException(Loc.T("err.live_stream"));
                if (source == null || !File.Exists(source))
                    throw new InvalidDataException(Loc.T("err.downloaded_missing"));
                string scratchRoot = Path.GetFullPath(scratch) + Path.DirectorySeparatorChar;
                if (!Path.GetFullPath(source).StartsWith(scratchRoot, StringComparison.OrdinalIgnoreCase))
                    throw new IOException(Loc.T("err.unexpected_path"));

                if (!loggedTitle && !String.IsNullOrWhiteSpace(title)) log(Loc.F("eng.video_title", title));
                return new RawVideoJob {
                    ScratchDir = scratch,
                    SourcePath = source,
                    Title = title,
                    EntryId = id,
                    Prefix = prefix,
                    Position = position,
                    Caption = caption
                };
            }
            catch
            {
                CleanupScratchSafe(scratch);
                throw;
            }
        }

        string FinalizeRawVideo(DownloadRequest request, RawVideoJob job, string folder,
            SequenceCounter seq, Action<string, int> reportProgress, CancellationToken token)
        {
            try
            {
                var media = Probe(job.SourcePath, token);
                string ext = ExtensionFor(request.Format);
                string converted = Path.Combine(job.ScratchDir, "ready" + ext);
                try {
                    Convert(job.SourcePath, converted, request.Format, request.NoAudio, request.ForResolve, request.Compression, media, token, reportProgress);
                    Verify(converted, request.Format, request.NoAudio, media, token);
                } catch (OperationCanceledException) { throw; }
                catch (Exception ex) {
                    try { if (File.Exists(converted)) File.Delete(converted); } catch { }
                    string message = ex.Message;
                    if (CanSkipVideo(ex)) throw new InvalidDataException(message, ex);
                    throw new IOException(message, ex);
                }

                token.ThrowIfCancellationRequested();
                string final;
                int maxName = Math.Max(30, 235 - folder.Length - ext.Length);
                string customTag = SafeCustomTag(request.CustomName);
                if (request.ReplaceTitle) {
                    string baseName = customTag.Length > 0 ? customTag : "video";
                    if (baseName.Length > maxName - 6) baseName = baseName.Substring(0, maxName - 6).TrimEnd(' ', '.');
                    final = MoveToNumberedPath(converted, folder, baseName, ext, seq, token);
                } else {
                    string cleanTitle = SafeName(String.IsNullOrWhiteSpace(job.Title) ? "video" : job.Title);
                    string tagSuffix = customTag.Length > 0 ? " - " + customTag : "";
                    int maxTitleLen = Math.Max(16, maxName - job.Prefix.Length - tagSuffix.Length);
                    if (cleanTitle.Length > maxTitleLen) cleanTitle = cleanTitle.Substring(0, maxTitleLen).TrimEnd(' ', '.');
                    string basename = job.Prefix + cleanTitle + tagSuffix;
                    if (basename.Length > maxName) basename = basename.Substring(0, maxName).TrimEnd(' ', '.');
                    final = MoveToUniquePath(converted, folder, basename, ext, token);
                }
                log(Loc.F("eng.saved", final));
                return final;
            }
            finally
            {
                try { if (Directory.Exists(job.ScratchDir)) Directory.Delete(job.ScratchDir, true); }
                catch (Exception ex) { log(Loc.F("eng.temp_cleanup_err", job.ScratchDir, ex.Message)); }
            }
        }

        string DownloadVideo(DownloadRequest request, string url, string folder, string prefix,
            string knownTitle, string knownId, SequenceCounter seq, Action<string, int> reportProgress, CancellationToken token)
        {
            RawVideoJob raw = FetchRawVideoToScratch(request, url, folder, prefix, knownTitle, knownId, "1", "", reportProgress, token);
            return FinalizeRawVideo(request, raw, folder, seq, reportProgress, token);
        }

        string TryParseJsonString(string raw)
        {
            if (String.IsNullOrEmpty(raw)) return "";
            if (raw.Length >= 2 && raw[0] == '"' && raw[raw.Length - 1] == '"') {
                try { return json.Deserialize<string>(raw) ?? ""; } catch { }
            }
            return raw;
        }

        public MediaInfo Probe(string path, CancellationToken token)
        {
            string output = Runner.Run(Path.Combine(tools, "ffprobe.exe"),
                new[] { "-v", "error", "-show_streams", "-show_format", "-of", "json", path }, null, null, token);
            var data = json.Deserialize<Dictionary<string, object>>(output);
            var result = new MediaInfo();
            object streams;
            if (data.TryGetValue("streams", out streams)) {
                foreach (var item in (IEnumerable)streams) {
                    var stream = (Dictionary<string, object>)item;
                    string type = Text(stream, "codec_type");
                    if (type == "audio") {
                        if (!result.Audio) result.AudioCodec = Text(stream, "codec_name").ToLowerInvariant();
                        result.Audio = true;
                        continue;
                    }
                    if (type != "video") continue;
                    object dispObj;
                    if (stream.TryGetValue("disposition", out dispObj) && dispObj is Dictionary<string, object> &&
                        Int((Dictionary<string, object>)dispObj, "attached_pic") == 1)
                        continue;
                    result.VideoStreams++;
                    if (result.VideoStreams > 1) continue;
                    result.VideoCodec = Text(stream, "codec_name").ToLowerInvariant();
                    result.Width = Int(stream, "width"); result.Height = Int(stream, "height");
                    result.Transfer = Text(stream, "color_transfer"); result.Primaries = Text(stream, "color_primaries");
                    result.PixelFormat = Text(stream, "pix_fmt");
                    string rate = Text(stream, "avg_frame_rate");
                    double fps = Rate(rate);
                    if (fps <= 0) { rate = Text(stream, "r_frame_rate"); fps = Rate(rate); }
                    if (fps >= 1 && fps <= 240) result.Fps = rate;
                }
            }
            object format;
            if (data.TryGetValue("format", out format))
                Double.TryParse(Text((Dictionary<string, object>)format, "duration"), NumberStyles.Float,
                    CultureInfo.InvariantCulture, out result.Duration);
            return result;
        }

        public static List<string> ConversionArguments(string source, string destination, ExportFormat format, bool noAudio, bool forResolve, MediaInfo media)
        {
            return ConversionArguments(source, destination, format, noAudio, forResolve, CompressionMode.None, GpuEncoderKind.None, media);
        }

        public static List<string> ConversionArguments(string source, string destination, ExportFormat format, bool noAudio, bool forResolve,
            CompressionMode compression, GpuEncoderKind gpu, MediaInfo media)
        {
            var args = new List<string> { "-hide_banner", "-nostdin", "-y", "-i", source, "-map_metadata", "-1", "-map_chapters", "-1" };
            if (IsAudio(format)) {
                if (!media.Audio) throw new InvalidDataException(Loc.T("err.no_audio_track"));
                args.AddRange(new[] { "-map", "0:a:0", "-vn", "-ar", "48000", "-ac", "2" });
                switch (format) {
                    case ExportFormat.Mp3:
                        args.AddRange(new[] { "-c:a", "libmp3lame", "-b:a", "320k", "-id3v2_version", "3" });
                        break;
                    case ExportFormat.M4a:
                        args.AddRange(new[] { "-c:a", "aac", "-aac_coder", "fast", "-b:a", "320k", "-movflags", "+faststart" });
                        break;
                    case ExportFormat.Flac:
                        args.AddRange(new[] { "-c:a", "flac" });
                        break;
                    default:
                        args.AddRange(new[] { "-c:a", "pcm_s24le", "-rf64", "auto" });
                        break;
                }
            } else if (compression != CompressionMode.None) {
                if (!media.Video) throw new InvalidDataException(Loc.T("err.no_video_track"));
                args.AddRange(new[] { "-map", "0:v:0" });
                bool keepAudio = KeepsVideoAudio(format, noAudio) && media.Audio;

                if (format == ExportFormat.WebmVp9) {
                    string vfWebm = BuildCompressedVideoFilter(media, "yuv420p", compression);
                    if (media.Hdr) args.AddRange(new[] { "-color_primaries", "bt709", "-color_trc", "bt709", "-colorspace", "bt709" });
                    string outFps = compression == CompressionMode.AiVision720p ? "5"
                        : (compression == CompressionMode.AiVision480p ? "4" : media.Fps);
                    int vp9Crf = compression == CompressionMode.Light ? 30
                        : compression == CompressionMode.Balanced ? 35
                        : compression == CompressionMode.Strong ? 39 : 43;
                    args.AddRange(new[] { "-vf", vfWebm, "-r", outFps, "-fps_mode", "cfr", "-pix_fmt", "yuv420p",
                        "-c:v", "libvpx-vp9", "-crf", vp9Crf.ToString(CultureInfo.InvariantCulture), "-b:v", "0",
                        "-row-mt", "1", "-deadline", "good", "-cpu-used", "4" });
                    if (keepAudio)
                        args.AddRange(new[] { "-map", "0:a:0", "-c:a", "libopus", "-b:a", SizeEstimator.IsAiVision(compression) ? "48k" : "96k", "-ar", "48000", "-ac", SizeEstimator.IsAiVision(compression) ? "1" : "2" });
                    else args.Add("-an");
                } else {
                    string vf = BuildCompressedVideoFilter(media, "yuv420p", compression);
                    if (media.Hdr) args.AddRange(new[] { "-color_primaries", "bt709", "-color_trc", "bt709", "-colorspace", "bt709" });
                    args.AddRange(new[] { "-vf", vf });

                    if (compression == CompressionMode.AiVision720p) {
                        args.AddRange(new[] { "-r", "5", "-fps_mode", "cfr" });
                    } else if (compression == CompressionMode.AiVision480p) {
                        args.AddRange(new[] { "-r", "4", "-fps_mode", "cfr" });
                    } else if (forResolve) {
                        args.AddRange(new[] { "-r", media.Fps, "-fps_mode", "cfr" });
                    }
                    args.AddRange(new[] { "-pix_fmt", "yuv420p" });

                    bool useHevc = format == ExportFormat.Mp4Hevc || format == ExportFormat.MkvCopy;
                    AppendCompressedVideoCodec(args, useHevc, format != ExportFormat.MkvCopy, compression, gpu, media, keepAudio);

                    if (keepAudio) {
                        if (SizeEstimator.IsAiVision(compression)) {
                            args.AddRange(new[] { "-map", "0:a:0", "-c:a", "aac", "-aac_coder", "fast", "-b:a", "64k", "-ar", "48000", "-ac", "1" });
                        } else {
                            string audBr = (compression == CompressionMode.Light || compression == CompressionMode.Balanced) ? "128k" : "96k";
                            args.AddRange(new[] { "-map", "0:a:0", "-c:a", "aac", "-aac_coder", "fast", "-b:a", audBr, "-ar", "48000", "-ac", "2" });
                        }
                    } else args.Add("-an");
                }
            } else {
                if (!media.Video) throw new InvalidDataException(Loc.T("err.no_video_track"));
                args.AddRange(new[] { "-map", "0:v:0" });
                bool keepAudio = KeepsVideoAudio(format, noAudio) && media.Audio;

                // When DaVinci Resolve mode is OFF and the downloaded source is already H.264/HEVC SDR with even dimensions, copy directly for instant remux!
                bool canFastCopyMp4 = !forResolve && !media.Hdr && (media.Width % 2 == 0) && (media.Height % 2 == 0) &&
                    ((format == ExportFormat.Mp4H264 && media.VideoCodec == "h264") ||
                     (format == ExportFormat.Mp4Hevc && media.VideoCodec == "hevc"));

                if (format == ExportFormat.MkvCopy) {
                    args.AddRange(new[] { "-c:v", "copy" });
                    if (keepAudio) args.AddRange(new[] { "-map", "0:a:0", "-c:a", "copy" });
                    else args.Add("-an");
                } else if (canFastCopyMp4) {
                    args.AddRange(new[] { "-c:v", "copy", "-tag:v", format == ExportFormat.Mp4Hevc ? "hvc1" : "avc1", "-movflags", "+faststart" });
                    if (keepAudio) {
                        if (media.AudioCodec == "aac") args.AddRange(new[] { "-map", "0:a:0", "-c:a", "copy" });
                        else args.AddRange(new[] { "-map", "0:a:0", "-c:a", "aac", "-aac_coder", "fast", "-b:a", "320k", "-ar", "48000", "-ac", "2" });
                    } else args.Add("-an");
                } else if (format == ExportFormat.WebmVp9) {
                    bool canCopyVp9 = media.VideoCodec == "vp9" && !media.Hdr;
                    if (canCopyVp9) {
                        args.AddRange(new[] { "-c:v", "copy" });
                    } else {
                        string vf = BuildVideoFilter(media, "yuv420p", false);
                        if (media.Hdr) args.AddRange(new[] { "-color_primaries", "bt709", "-color_trc", "bt709", "-colorspace", "bt709" });
                        args.AddRange(new[] { "-vf", vf, "-r", media.Fps, "-fps_mode", "cfr", "-pix_fmt", "yuv420p",
                            "-c:v", "libvpx-vp9", "-crf", "28", "-b:v", "0", "-row-mt", "1", "-deadline", "good", "-cpu-used", "3" });
                    }
                    if (keepAudio) {
                        if (canCopyVp9 && (media.AudioCodec == "opus" || media.AudioCodec == "vorbis"))
                            args.AddRange(new[] { "-map", "0:a:0", "-c:a", "copy" });
                        else
                            args.AddRange(new[] { "-map", "0:a:0", "-c:a", "libopus", "-b:a", "192k", "-ar", "48000", "-ac", "2" });
                    } else args.Add("-an");
                } else {
                    bool mov = IsMov(format);
                    string pixel = mov ? "yuv422p10le" : "yuv420p";
                    string filter = BuildVideoFilter(media, pixel, format == ExportFormat.MovDnxhr);
                    if (media.Hdr) args.AddRange(new[] { "-color_primaries", "bt709", "-color_trc", "bt709", "-colorspace", "bt709" });
                    args.AddRange(new[] { "-vf", filter, "-r", media.Fps, "-fps_mode", "cfr", "-pix_fmt", pixel });

                    switch (format) {
                        case ExportFormat.MovProRes:
                            args.AddRange(new[] { "-c:v", "prores_ks", "-profile:v", "3", "-vendor", "apl0" });
                            break;
                        case ExportFormat.MovDnxhr:
                            args.AddRange(new[] { "-c:v", "dnxhd", "-profile:v", "dnxhr_hqx" });
                            break;
                        case ExportFormat.Mp4Hevc:
                            args.AddRange(new[] { "-c:v", "libx265", "-preset", "fast", "-crf", "20",
                                "-x265-params", "log-level=error", "-tag:v", "hvc1", "-movflags", "+faststart" });
                            break;
                        default:
                            args.AddRange(new[] { "-c:v", "libx264", "-preset", "fast", "-crf", "18", "-profile:v", "high",
                                "-tag:v", "avc1", "-movflags", "+faststart" });
                            break;
                    }

                    if (keepAudio) {
                        if (mov) args.AddRange(new[] { "-map", "0:a:0", "-c:a", "pcm_s24le", "-ar", "48000", "-ac", "2" });
                        else args.AddRange(new[] { "-map", "0:a:0", "-c:a", "aac", "-aac_coder", "fast", "-b:a", "320k", "-ar", "48000", "-ac", "2" });
                    } else args.Add("-an");
                }
            }
            args.AddRange(new[] { "-progress", "pipe:1", "-nostats", destination });
            return args;
        }

        static void AppendCompressedVideoCodec(List<string> args, bool useHevc, bool mp4MovContainer,
            CompressionMode compression, GpuEncoderKind gpu, MediaInfo media, bool keepAudio)
        {
            int targetMb = SizeEstimator.TargetMbFor(compression);
            int cq;
            if (useHevc) {
                switch (compression) {
                    case CompressionMode.Light: cq = 26; break;
                    case CompressionMode.Balanced: cq = 30; break;
                    case CompressionMode.Strong: cq = 34; break;
                    case CompressionMode.Maximum: cq = 38; break;
                    case CompressionMode.AiVision720p: cq = 35; break;
                    case CompressionMode.AiVision480p: cq = 36; break;
                    default: cq = 25; break;
                }
            } else {
                switch (compression) {
                    case CompressionMode.Light: cq = 23; break;
                    case CompressionMode.Balanced: cq = 27; break;
                    case CompressionMode.Strong: cq = 31; break;
                    case CompressionMode.Maximum: cq = 35; break;
                    case CompressionMode.AiVision720p: cq = 33; break;
                    case CompressionMode.AiVision480p: cq = 34; break;
                    default: cq = 23; break;
                }
            }

            string cqStr = cq.ToString(CultureInfo.InvariantCulture);
            int targetKbps = 0;
            if (targetMb > 0) {
                double dur = Math.Max(1.0, media.Duration > 0 ? media.Duration : 60.0);
                int audKbps = keepAudio ? 96 : 0;
                targetKbps = Math.Max(65, (int)Math.Floor((targetMb * 8192.0 * 0.94) / dur) - audKbps);
            }

            if (gpu == GpuEncoderKind.NvidiaNvenc) {
                args.AddRange(new[] { "-c:v", useHevc ? "hevc_nvenc" : "h264_nvenc", "-preset", "p5", "-rc", "vbr", "-cq", cqStr });
                if (targetKbps > 0) {
                    string tStr = targetKbps.ToString(CultureInfo.InvariantCulture) + "k";
                    string maxStr = ((int)Math.Round(targetKbps * 1.12)).ToString(CultureInfo.InvariantCulture) + "k";
                    string bufStr = (targetKbps * 2).ToString(CultureInfo.InvariantCulture) + "k";
                    args.AddRange(new[] { "-b:v", tStr, "-maxrate", maxStr, "-bufsize", bufStr });
                } else {
                    args.AddRange(new[] { "-b:v", "0" });
                }
            } else if (gpu == GpuEncoderKind.AmdAmf) {
                args.AddRange(new[] { "-c:v", useHevc ? "hevc_amf" : "h264_amf" });
                if (targetKbps > 0) {
                    string tStr = targetKbps.ToString(CultureInfo.InvariantCulture) + "k";
                    args.AddRange(new[] { "-rc", "vbr_peak", "-b:v", tStr, "-maxrate", tStr });
                } else {
                    args.AddRange(new[] { "-rc", "cqp", "-qp_i", cqStr, "-qp_p", cqStr });
                }
            } else if (gpu == GpuEncoderKind.IntelQsv) {
                args.AddRange(new[] { "-c:v", useHevc ? "hevc_qsv" : "h264_qsv" });
                if (targetKbps > 0) {
                    string tStr = targetKbps.ToString(CultureInfo.InvariantCulture) + "k";
                    args.AddRange(new[] { "-b:v", tStr, "-maxrate", tStr });
                } else {
                    args.AddRange(new[] { "-global_quality", cqStr });
                }
            } else {
                if (useHevc) {
                    args.AddRange(new[] { "-c:v", "libx265", "-preset", "fast", "-crf", cqStr, "-x265-params", "log-level=error" });
                } else {
                    args.AddRange(new[] { "-c:v", "libx264", "-preset", "fast", "-crf", cqStr, "-profile:v", "high" });
                }
                if (targetKbps > 0) {
                    string maxStr = targetKbps.ToString(CultureInfo.InvariantCulture) + "k";
                    string bufStr = (targetKbps * 2).ToString(CultureInfo.InvariantCulture) + "k";
                    args.AddRange(new[] { "-maxrate", maxStr, "-bufsize", bufStr });
                }
            }

            if (SizeEstimator.IsAiVision(compression)) {
                args.AddRange(new[] { "-g", "100" });
            }
            if (mp4MovContainer) {
                args.AddRange(new[] { "-tag:v", useHevc ? "hvc1" : "avc1", "-movflags", "+faststart" });
            }
        }

        static string BuildCompressedVideoFilter(MediaInfo media, string pixel, CompressionMode compression)
        {
            string scalePart;
            if (compression == CompressionMode.AiVision720p) {
                scalePart = "fps=5,scale='if(gt(iw,ih),-2,min(720,trunc(iw/2)*2))':'if(gt(iw,ih),min(720,trunc(ih/2)*2),-2)',setsar=1";
            } else if (compression == CompressionMode.AiVision480p) {
                scalePart = "fps=4,scale='if(gt(iw,ih),-2,min(480,trunc(iw/2)*2))':'if(gt(iw,ih),min(480,trunc(ih/2)*2),-2)',setsar=1";
            } else {
                scalePart = "scale=trunc(iw/2)*2:trunc(ih/2)*2,setsar=1";
            }
            if (media.Hdr) {
                scalePart = "zscale=t=linear:npl=100,format=gbrpf32le,zscale=p=bt709," +
                    "tonemap=tonemap=mobius:desat=0,zscale=t=bt709:m=bt709:r=limited," + scalePart;
            }
            return scalePart + ",format=" + pixel;
        }

        static string BuildVideoFilter(MediaInfo media, string pixel, bool padDnxhr)
        {
            string filter = "scale=trunc(iw/2)*2:trunc(ih/2)*2,setsar=1";
            if (media.Hdr) {
                filter = "zscale=t=linear:npl=100,format=gbrpf32le,zscale=p=bt709," +
                    "tonemap=tonemap=mobius:desat=0,zscale=t=bt709:m=bt709:r=limited," + filter;
            }
            filter += ",format=" + pixel;
            if (padDnxhr) filter += ",pad=max(iw\\,256):max(ih\\,120):(ow-iw)/2:(oh-ih)/2";
            return filter;
        }

        public void Convert(string source, string destination, ExportFormat format, bool noAudio, bool forResolve, MediaInfo media, CancellationToken token,
            Action<string, int> reportProgress = null)
        {
            Convert(source, destination, format, noAudio, forResolve, CompressionMode.None, media, token, reportProgress);
        }

        public void Convert(string source, string destination, ExportFormat format, bool noAudio, bool forResolve, CompressionMode compression,
            MediaInfo media, CancellationToken token, Action<string, int> reportProgress = null)
        {
            reportProgress = reportProgress ?? progress;
            if (media.Hdr && !IsAudio(format) && (compression != CompressionMode.None || format != ExportFormat.MkvCopy)) log(Loc.T("eng.hdr_sdr"));
            if (!IsAudio(format) && !noAudio && !media.Audio) log(Loc.T("eng.no_source_audio"));
            reportProgress(IsAudio(format) ? Loc.T("eng.converting_audio") : Loc.T("eng.converting_video"), -1);

            GpuEncoderKind gpu = (compression != CompressionMode.None && !IsAudio(format)) ? ProbeBestGpuEncoder(tools) : GpuEncoderKind.None;
            Action<string> onProgressLine = delegate(string line) {
                if (!line.StartsWith("out_time_us=", StringComparison.Ordinal)) return;
                double micros;
                if (media.Duration > 0 && Double.TryParse(line.Substring(12), NumberStyles.Float, CultureInfo.InvariantCulture, out micros)) {
                    int percent = Math.Min(99, Math.Max(0, (int)(micros / 1000000 / media.Duration * 100)));
                    reportProgress(Loc.F(IsAudio(format) ? "eng.converting_audio_pct" : "eng.converting_video_pct", percent), percent);
                }
            };

            string ffmpegExe = Path.Combine(tools, "ffmpeg.exe");
            const int ConvertStallTimeoutMs = 300000;
            try {
                Runner.Run(ffmpegExe, ConversionArguments(source, destination, format, noAudio, forResolve, compression, gpu, media),
                    onProgressLine, log, token, ConvertStallTimeoutMs);
            } catch (ToolExitException) {
                if (gpu == GpuEncoderKind.None) throw;
                log(Loc.T("eng.gpu_fallback"));
                try { if (File.Exists(destination)) File.Delete(destination); } catch { }
                Runner.Run(ffmpegExe, ConversionArguments(source, destination, format, noAudio, forResolve, compression, GpuEncoderKind.None, media),
                    onProgressLine, log, token, ConvertStallTimeoutMs);
            }
        }

        public void Verify(string path, ExportFormat format, bool noAudio, MediaInfo source, CancellationToken token)
        {
            if (!File.Exists(path) || new FileInfo(path).Length < 44) throw new InvalidDataException(Loc.T("err.empty_output"));
            var media = Probe(path, token);
            if (IsAudio(format)) {
                if (!media.Audio) throw new InvalidDataException(Loc.T("err.verify_no_audio"));
                return;
            }
            if (media.VideoStreams != 1) throw new InvalidDataException(Loc.T("err.verify_video_count"));
            bool expectAudio = KeepsVideoAudio(format, noAudio) && source.Audio;
            if (media.Audio != expectAudio) throw new InvalidDataException(expectAudio ?
                Loc.T("err.verify_no_audio") : Loc.T("err.verify_audio_unexpected"));
        }

        public void Update(CancellationToken token)
        {
            CheckTools(); progress(Loc.T("eng.updating"), -1);
            string ytDlp = Path.Combine(tools, "yt-dlp.exe");
            try {
                Runner.Run(ytDlp, new[] { "--ignore-config", "--update-to", "nightly" }, log, log, token);
            } catch (ToolExitException) {
                Runner.Run(ytDlp, new[] { "--ignore-config", "--update" }, log, log, token);
            }
            progress(Loc.T("eng.updated"), 100);
        }

        internal static int CompareYtDlpVersions(string a, string b)
        {
            string[] pa = (a ?? "").Trim().Split(new[] { '.' }, StringSplitOptions.RemoveEmptyEntries);
            string[] pb = (b ?? "").Trim().Split(new[] { '.' }, StringSplitOptions.RemoveEmptyEntries);
            int max = Math.Max(pa.Length, pb.Length);
            for (int i = 0; i < max; i++) {
                long va = 0, vb = 0;
                bool oka = i < pa.Length && Int64.TryParse(pa[i], NumberStyles.Integer, CultureInfo.InvariantCulture, out va);
                bool okb = i < pb.Length && Int64.TryParse(pb[i], NumberStyles.Integer, CultureInfo.InvariantCulture, out vb);
                if (oka && okb) {
                    if (va != vb) return va < vb ? -1 : 1;
                } else {
                    string sa = i < pa.Length ? pa[i] : "";
                    string sb = i < pb.Length ? pb[i] : "";
                    int cmp = String.CompareOrdinal(sa, sb);
                    if (cmp != 0) return cmp;
                }
            }
            return 0;
        }

        static string FetchLatestGithubTag(string repoSlug)
        {
            try {
                var req = (HttpWebRequest)WebRequest.Create("https://github.com/" + repoSlug + "/releases/latest");
                req.Method = "HEAD";
                req.AllowAutoRedirect = false;
                req.Timeout = 4500;
                req.ReadWriteTimeout = 4500;
                req.UserAgent = "YTDownload/3.4";
                HttpWebResponse resp = null;
                try { resp = (HttpWebResponse)req.GetResponse(); }
                catch (WebException wex) { resp = wex.Response as HttpWebResponse; }
                if (resp != null) {
                    using (resp) {
                        string loc = resp.Headers["Location"] ?? "";
                        int tagIdx = loc.LastIndexOf("/tag/", StringComparison.OrdinalIgnoreCase);
                        if (tagIdx >= 0) return loc.Substring(tagIdx + 5).Trim().Trim('/');
                    }
                }
            } catch { }
            return "";
        }

        public EngineUpdateInfo CheckUpdateStatus(CancellationToken token)
        {
            var info = new EngineUpdateInfo { State = EngineUpdateState.Unknown };
            string ytDlp = Path.Combine(tools, "yt-dlp.exe");
            if (!File.Exists(ytDlp)) return info;
            try {
                info.LocalVersion = Runner.Run(ytDlp, new[] { "--ignore-config", "--version" }, null, null, token).Trim();
            } catch {
                return info;
            }
            if (String.IsNullOrEmpty(info.LocalVersion)) return info;

            string stableTag = FetchLatestGithubTag("yt-dlp/yt-dlp");
            string nightlyTag = FetchLatestGithubTag("yt-dlp/yt-dlp-nightly-builds");
            string bestRemote = stableTag;
            if (!String.IsNullOrEmpty(nightlyTag) &&
                (String.IsNullOrEmpty(bestRemote) || CompareYtDlpVersions(nightlyTag, bestRemote) > 0)) {
                bestRemote = nightlyTag;
            }
            info.RemoteVersion = bestRemote;

            if (!String.IsNullOrEmpty(info.RemoteVersion)) {
                bool upToDate = CompareYtDlpVersions(info.LocalVersion, info.RemoteVersion) >= 0;
                info.State = upToDate ? EngineUpdateState.UpToDate : EngineUpdateState.UpdateAvailable;
            }
            return info;
        }

        public static string SafeName(string value)
        {
            var bad = new HashSet<char>(Path.GetInvalidFileNameChars());
            string name = new string((value ?? "video").Where(c => !bad.Contains(c) && !Char.IsControl(c)).ToArray()).Trim().TrimEnd('.');
            if (name.Length == 0) name = "video";
            if (name.Length > 110) name = name.Substring(0, 110).TrimEnd(' ', '.');
            if (Regex.IsMatch(name, @"^(CON|PRN|AUX|NUL|COM[1-9]|LPT[1-9])(?:\.|$)", RegexOptions.IgnoreCase)) name = "_" + name;
            return name;
        }

        public static string SafeCustomTag(string value)
        {
            if (String.IsNullOrWhiteSpace(value)) return "";
            var bad = new HashSet<char>(Path.GetInvalidFileNameChars());
            string name = new string(value.Where(c => !bad.Contains(c) && !Char.IsControl(c)).ToArray()).Trim().TrimEnd('.');
            if (name.Length > 70) name = name.Substring(0, 70).TrimEnd(' ', '.');
            if (name.Length > 0 && Regex.IsMatch(name, @"^(CON|PRN|AUX|NUL|COM[1-9]|LPT[1-9])(?:\.|$)", RegexOptions.IgnoreCase))
                name = "_" + name;
            return name;
        }

        static string MoveToNumberedPath(string source, string folder, string baseName, string extension, SequenceCounter seq, CancellationToken token)
        {
            const int FileExists = unchecked((int)0x80070050), AlreadyExists = unchecked((int)0x800700B7);
            for (int n = Math.Max(1, seq.Next); ; n++) {
                token.ThrowIfCancellationRequested();
                int digits = Math.Max(seq.MinDigits, n.ToString(CultureInfo.InvariantCulture).Length);
                string numStr = n.ToString(CultureInfo.InvariantCulture).PadLeft(digits, '0');
                string destination = Path.Combine(folder, baseName + " " + numStr + extension);
                if (File.Exists(destination) || Directory.Exists(destination)) continue;
                try {
                    File.Move(source, destination);
                    seq.Next = n + 1;
                    return destination;
                } catch (IOException ex) {
                    if (ex.HResult != FileExists && ex.HResult != AlreadyExists) throw;
                }
            }
        }

        static string MoveToUniquePath(string source, string folder, string name, string extension, CancellationToken token)
        {
            const int FileExists = unchecked((int)0x80070050), AlreadyExists = unchecked((int)0x800700B7);
            for (int i = 1; ; i++) {
                token.ThrowIfCancellationRequested();
                string suffix = i == 1 ? "" : " (" + i.ToString(CultureInfo.InvariantCulture) + ")";
                string destination = Path.Combine(folder, name + suffix + extension);
                if (Directory.Exists(destination)) continue;
                try { File.Move(source, destination); return destination; }
                catch (IOException ex) {
                    if (ex.HResult != FileExists && ex.HResult != AlreadyExists) throw;
                }
            }
        }
        static double Rate(string value)
        {
            string[] pair = value.Split('/'); double a, b;
            if (pair.Length == 2 && Double.TryParse(pair[0], NumberStyles.Float, CultureInfo.InvariantCulture, out a) &&
                Double.TryParse(pair[1], NumberStyles.Float, CultureInfo.InvariantCulture, out b) && b != 0) return a / b;
            return Double.TryParse(value, NumberStyles.Float, CultureInfo.InvariantCulture, out a) ? a : 0;
        }
        static string Text(Dictionary<string, object> data, string key) { object value; return data.TryGetValue(key, out value) && value != null ? System.Convert.ToString(value, CultureInfo.InvariantCulture) : ""; }
        static bool Flag(Dictionary<string, object> data, string key) { object value; return data.TryGetValue(key, out value) && value is bool && (bool)value; }
        static int Int(Dictionary<string, object> data, string key) { int value; return Int32.TryParse(Text(data, key), out value) ? value : 0; }
    }

    internal sealed class ToolExitException : IOException
    {
        public ToolExitException(string message) : base(message) { }
    }

    internal static class Runner
    {
        public static string Quote(string value)
        {
            var b = new StringBuilder("\""); int slashes = 0;
            foreach (char c in value) {
                if (c == '\\') { slashes++; continue; }
                if (c == '"') b.Append('\\', slashes * 2 + 1).Append(c);
                else b.Append('\\', slashes).Append(c);
                slashes = 0;
            }
            return b.Append('\\', slashes * 2).Append('"').ToString();
        }

        static void KillProcessTree(Process process, ProcessJob job, bool assigned)
        {
            try {
                if (assigned) job.Kill();
                else if (!process.HasExited) {
                    using (var killer = Process.Start(new ProcessStartInfo("taskkill.exe", "/PID " + process.Id + " /T /F") {
                        UseShellExecute = false, CreateNoWindow = true, RedirectStandardOutput = true, RedirectStandardError = true
                    })) { killer.WaitForExit(5000); }
                }
            } catch { }
        }

        public static string Run(string executable, IEnumerable<string> args, Action<string> stdout, Action<string> stderr, CancellationToken token, int stallTimeoutMs = 0)
        {
            token.ThrowIfCancellationRequested();
            var result = new StringBuilder(); var errors = new Queue<string>();
            long lastActivityTicks = DateTime.UtcNow.Ticks;
            bool stalled = false;
            var psi = new ProcessStartInfo(executable, String.Join(" ", args.Select(Quote))) {
                UseShellExecute = false, CreateNoWindow = true, RedirectStandardOutput = true, RedirectStandardError = true,
                StandardOutputEncoding = Encoding.UTF8, StandardErrorEncoding = Encoding.UTF8,
                WorkingDirectory = Path.GetDirectoryName(executable)
            };
            psi.EnvironmentVariables["PYTHONIOENCODING"] = "utf-8";
            using (var process = new Process { StartInfo = psi })
            using (var job = new ProcessJob()) {
                process.Start();
                bool assigned = job.Assign(process);
                using (token.Register(delegate { KillProcessTree(process, job, assigned); })) {
                    var outputTask = Task.Run(delegate {
                        string line;
                        while ((line = process.StandardOutput.ReadLine()) != null) {
                            Interlocked.Exchange(ref lastActivityTicks, DateTime.UtcNow.Ticks);
                            if (stdout != null) stdout(line);
                            else { if (result.Length > 32 * 1024 * 1024) throw new IOException(Loc.T("err.output_large")); result.AppendLine(line); }
                        }
                    });
                    var errorTask = Task.Run(delegate {
                        string line;
                        while ((line = process.StandardError.ReadLine()) != null) {
                            Interlocked.Exchange(ref lastActivityTicks, DateTime.UtcNow.Ticks);
                            errors.Enqueue(line); if (errors.Count > 12) errors.Dequeue();
                            if (stderr != null) stderr(line);
                        }
                    });
                    try {
                        var ioTasks = new[] { outputTask, errorTask };
                        while (!Task.WaitAll(ioTasks, 2000)) {
                            if (token.IsCancellationRequested) break;
                            if (stallTimeoutMs > 0) {
                                long idleMs = (DateTime.UtcNow.Ticks - Interlocked.Read(ref lastActivityTicks)) / TimeSpan.TicksPerMillisecond;
                                if (idleMs > stallTimeoutMs) {
                                    stalled = true;
                                    KillProcessTree(process, job, assigned);
                                    break;
                                }
                            }
                        }
                        Task.WaitAll(ioTasks, 5000);
                        process.WaitForExit(5000);
                    }
                    catch { job.Kill(); throw; }
                    token.ThrowIfCancellationRequested();
                    if (stalled)
                        throw new ToolExitException(Path.GetFileName(executable) + " stalled without progress for " + (stallTimeoutMs / 1000).ToString(CultureInfo.InvariantCulture) + "s.");
                    if (process.ExitCode != 0) throw new ToolExitException(Loc.F("err.tool_exit", Path.GetFileName(executable), String.Join("\r\n", errors)));
                }
            }
            return result.ToString();
        }
    }

    internal sealed class ProcessJob : IDisposable
    {
        IntPtr handle;
        public ProcessJob()
        {
            handle = CreateJobObject(IntPtr.Zero, null);
            if (handle == IntPtr.Zero) return;
            var limits = new ExtendedLimits(); limits.Basic.LimitFlags = 0x2000;
            int size = Marshal.SizeOf(typeof(ExtendedLimits)); IntPtr memory = Marshal.AllocHGlobal(size);
            try { Marshal.StructureToPtr(limits, memory, false); SetInformationJobObject(handle, 9, memory, (uint)size); }
            finally { Marshal.FreeHGlobal(memory); }
        }
        public bool Assign(Process process) { return handle != IntPtr.Zero && AssignProcessToJobObject(handle, process.Handle); }
        public void Kill() { if (handle != IntPtr.Zero) TerminateJobObject(handle, 1); }
        public void Dispose() { if (handle != IntPtr.Zero) { CloseHandle(handle); handle = IntPtr.Zero; } }
        [StructLayout(LayoutKind.Sequential)] struct BasicLimits {
            public long PerProcessUserTimeLimit, PerJobUserTimeLimit;
            public uint LimitFlags;
            public UIntPtr MinimumWorkingSetSize, MaximumWorkingSetSize;
            public uint ActiveProcessLimit;
            public UIntPtr Affinity;
            public uint PriorityClass, SchedulingClass;
        }
        [StructLayout(LayoutKind.Sequential)] struct IoCounters { public ulong ReadOperationCount, WriteOperationCount, OtherOperationCount, ReadTransferCount, WriteTransferCount, OtherTransferCount; }
        [StructLayout(LayoutKind.Sequential)] struct ExtendedLimits {
            public BasicLimits Basic; public IoCounters Io;
            public UIntPtr ProcessMemoryLimit, JobMemoryLimit, PeakProcessMemoryUsed, PeakJobMemoryUsed;
        }
        [DllImport("kernel32.dll", CharSet = CharSet.Unicode)] static extern IntPtr CreateJobObject(IntPtr attributes, string name);
        [DllImport("kernel32.dll")] static extern bool SetInformationJobObject(IntPtr job, int info, IntPtr data, uint length);
        [DllImport("kernel32.dll")] static extern bool AssignProcessToJobObject(IntPtr job, IntPtr process);
        [DllImport("kernel32.dll")] static extern bool TerminateJobObject(IntPtr job, uint code);
        [DllImport("kernel32.dll")] static extern bool CloseHandle(IntPtr handle);
    }
}
