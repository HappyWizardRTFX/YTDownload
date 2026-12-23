using System;
using System.Collections;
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

    internal sealed class DownloadRequest
    {
        public string Url, Folder;
        public List<string> Urls;
        public int Height;
        public ExportFormat Format;
        public bool NoAudio;
        public bool ForResolve = true;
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
            @"(?:(?:www|m|music|clips|vm|vt)\.)?(?:youtube(?:-nocookie)?\.com|youtu\.be|tiktok\.com|vimeo\.com|twitch\.tv|rutube\.ru|vk\.com|vkvideo\.ru|instagram\.com|soundcloud\.com|dailymotion\.com|bilibili\.com|reddit\.com|x\.com|twitter\.com)/",
            RegexOptions.IgnoreCase | RegexOptions.Compiled);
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
            string lowerPath = uri.AbsolutePath.ToLowerInvariant();
            return lowerPath.Contains("/playlist") || lowerPath.Contains("/sets/") || lowerPath.Contains("/showcase/");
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
            return uri.AbsoluteUri;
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

        List<string> BaseArguments()
        {
            return new List<string> {
                "--ignore-config", "--no-plugin-dirs", "--no-colors", "--encoding", "utf-8",
                "--js-runtimes", "deno:" + Path.Combine(tools, "deno.exe"),
                "--ffmpeg-location", tools, "--socket-timeout", "20", "--retries", "3", "--fragment-retries", "3"
            };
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
                DownloadCollection(request, url, folder, reportProgress, aggregate, seq, token);
                return;
            }

            reportProgress(Loc.T("eng.checking_link"), -1);
            var probeArgs = BaseArguments();
            probeArgs.AddRange(new[] { "--yes-playlist", "--flat-playlist", "--dump-single-json", "--skip-download", "--no-warnings", "--", url.AbsoluteUri });
            string output = Runner.Run(Path.Combine(tools, "yt-dlp.exe"), probeArgs, null, log, token);
            var data = json.Deserialize<Dictionary<string, object>>(output);
            object items;
            if (data != null && data.TryGetValue("entries", out items) && items is IList) {
                DownloadCollectionData(request, data, url, folder, reportProgress, aggregate, seq, token);
                return;
            }
            if (data != null && (Flag(data, "is_live") || Text(data, "live_status") == "is_upcoming"))
                throw new InvalidDataException(Loc.T("err.live_stream"));
            string knownTitle = data == null ? null : Text(data, "title");
            string knownId = data == null ? null : Text(data, "id");
            aggregate.Files.Add(DownloadVideo(request, url.AbsoluteUri, folder, "", knownTitle, knownId, seq, reportProgress, token));
        }

        void DownloadCollection(DownloadRequest request, Uri url, string folder,
            Action<string, int> reportProgress, DownloadResult aggregate, SequenceCounter seq, CancellationToken token)
        {
            reportProgress(Loc.T("eng.reading_playlist"), -1);
            var args = BaseArguments();
            args.AddRange(new[] { "--yes-playlist", "--flat-playlist", "--dump-single-json", "--skip-download", "--", url.AbsoluteUri });
            string output = Runner.Run(Path.Combine(tools, "yt-dlp.exe"), args, null, log, token);
            var playlist = json.Deserialize<Dictionary<string, object>>(output);
            object items;
            if (playlist == null || !playlist.TryGetValue("entries", out items) || !(items is IList))
                throw new InvalidDataException(Loc.T("err.playlist_fetch"));
            DownloadCollectionData(request, playlist, url, folder, reportProgress, aggregate, seq, token);
        }

        void DownloadCollectionData(DownloadRequest request, Dictionary<string, object> playlist, Uri parentUri, string folder,
            Action<string, int> reportProgress, DownloadResult aggregate, SequenceCounter seq, CancellationToken token)
        {
            var entries = new List<PlaylistEntry>();
            object items;
            if (playlist.TryGetValue("entries", out items)) CollectEntries(items, parentUri, entries);
            if (entries.Count == 0) throw new InvalidDataException(Loc.T("err.playlist_empty"));

            string playlistTitle = Text(playlist, "title");
            log(Loc.F("eng.playlist_header", playlistTitle.Length > 0 ? " — " + playlistTitle : "", entries.Count));
            int savedBefore = aggregate.Files.Count;
            Exception firstFailure = null;
            int digits = Math.Max(2, entries.Count.ToString(CultureInfo.InvariantCulture).Length);
            if (digits > seq.MinDigits) seq.MinDigits = digits;

            for (int i = 0; i < entries.Count; i++) {
                token.ThrowIfCancellationRequested();
                string position = (i + 1).ToString(CultureInfo.InvariantCulture);
                string caption = Loc.F("eng.video_caption", i + 1, entries.Count);
                var entry = entries[i];
                try {
                    if (entry.IsUnavailablePlaceholder)
                        throw new InvalidDataException(Loc.T("err.unavailable_item"));
                    if (String.IsNullOrEmpty(entry.Url))
                        throw new InvalidDataException(Loc.T("err.no_item_url"));
                    string prefix = entries.Count > 1 ? position.PadLeft(digits, '0') + " - " : "";
                    aggregate.Files.Add(DownloadVideo(request, entry.Url, folder, prefix, null, null, seq,
                        (message, percent) => reportProgress(caption + " · " + message, percent), token));
                } catch (Exception ex) {
                    if (!CanSkipVideo(ex)) throw;
                    if (firstFailure == null) firstFailure = ex;
                    aggregate.Skipped++;
                    string titleTag = entry.Title.Length == 0 ? "" : " «" + entry.Title + "»";
                    log(Loc.F("eng.skipped_video", position, titleTag, FirstLine(ex.Message)));
                }
            }

            if (aggregate.Files.Count == savedBefore)
                throw new IOException(Loc.F("err.playlist_all_failed", firstFailure != null ? firstFailure.Message : ""), firstFailure);
        }

        sealed class PlaylistEntry
        {
            public string Url = "", Title = "", Id = "";
            public bool IsUnavailablePlaceholder;
        }

        static void CollectEntries(object entriesObj, Uri parentUri, List<PlaylistEntry> output)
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
                string title = Text(entry, "title");
                string id = Text(entry, "id");
                bool unavailable = (title == "[Deleted video]" || title == "[Private video]") &&
                    String.IsNullOrEmpty(Text(entry, "channel")) && String.IsNullOrEmpty(Text(entry, "uploader"));
                output.Add(new PlaylistEntry {
                    Url = ResolveEntryUrl(entry, parentUri, id),
                    Title = title,
                    Id = id,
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

        string DownloadVideo(DownloadRequest request, string url, string folder, string prefix,
            string knownTitle, string knownId, SequenceCounter seq, Action<string, int> reportProgress, CancellationToken token)
        {
            string scratch = Path.Combine(folder, ".ytdownload-" + Guid.NewGuid().ToString("N"));
            Directory.CreateDirectory(scratch);
            string source = null;
            string title = knownTitle ?? "";
            string id = knownId ?? "";
            bool loggedTitle = false;
            bool filteredLive = false;
            bool preserveSource = false;
            try
            {
                reportProgress(Loc.T("eng.fetching"), -1);
                string downloader = Path.Combine(tools, "yt-dlp.exe");
                var downloadArgs = BaseArguments();
                downloadArgs.AddRange(new[] {
                    "--no-playlist", "--no-simulate",
                    "--match-filter", "!is_live & live_status!=is_upcoming",
                    "--format", Selector(request.Height, request.Format, request.NoAudio)
                });
                if (request.Height > 0 && !IsAudio(request.Format)) {
                    downloadArgs.Add("--format-sort");
                    downloadArgs.Add("res:" + request.Height.ToString(CultureInfo.InvariantCulture));
                }
                downloadArgs.AddRange(new[] {
                    "--concurrent-fragments", "4",
                    "--merge-output-format", "mkv", "--windows-filenames", "--newline", "--progress",
                    "--progress-template", "download:YT_PROGRESS:%(progress._percent_str)s|%(progress._speed_str)s|%(progress._eta_str)s",
                    "--print", "before_dl:YTID:%(id)j",
                    "--print", "before_dl:YTTITLE:%(title)j",
                    "--print", "after_move:YTFILE:%(filepath)s",
                    "--output", Path.Combine(scratch, "source.%(ext)s"),
                    "--", url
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

                try { Runner.Run(downloader, downloadArgs, onDownloadOutput, log, token); }
                catch (ToolExitException ex) {
                    if (IsAudio(request.Format) || !Regex.IsMatch(ex.Message,
                        @"downloaded file is empty|did not get any data blocks|HTTP Error (403|404)\b", RegexOptions.IgnoreCase)) throw;
                    log(Loc.T("eng.retry_log"));
                    reportProgress(Loc.T("eng.retry_status"), -1);
                    source = null;
                    downloadArgs[downloadArgs.IndexOf("--output") + 1] = Path.Combine(scratch, "retry.%(ext)s");
                    downloadArgs.Insert(0, "--check-formats");
                    Runner.Run(downloader, downloadArgs, onDownloadOutput, log, token);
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
                var media = Probe(source, token);
                string ext = ExtensionFor(request.Format);
                string converted = Path.Combine(scratch, "ready" + ext);
                try {
                    Convert(source, converted, request.Format, request.NoAudio, request.ForResolve, media, token, reportProgress);
                    Verify(converted, request.Format, request.NoAudio, media, token);
                } catch (OperationCanceledException) { throw; }
                catch (Exception ex) {
                    preserveSource = true;
                    try { if (File.Exists(converted)) File.Delete(converted); } catch { }
                    string message = Loc.F("err.convert_failed", source, ex.Message);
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
                    string cleanTitle = SafeName(String.IsNullOrWhiteSpace(title) ? "video" : title);
                    string tagSuffix = customTag.Length > 0 ? " - " + customTag : "";
                    int maxTitleLen = Math.Max(16, maxName - prefix.Length - tagSuffix.Length);
                    if (cleanTitle.Length > maxTitleLen) cleanTitle = cleanTitle.Substring(0, maxTitleLen).TrimEnd(' ', '.');
                    string basename = prefix + cleanTitle + tagSuffix;
                    if (basename.Length > maxName) basename = basename.Substring(0, maxName).TrimEnd(' ', '.');
                    final = MoveToUniquePath(converted, folder, basename, ext, token);
                }
                log(Loc.F("eng.saved", final));
                return final;
            }
            finally
            {
                if (!preserveSource) {
                    try { Directory.Delete(scratch, true); }
                    catch (Exception ex) { log(Loc.F("eng.temp_cleanup_err", scratch, ex.Message)); }
                }
            }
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
            var args = new List<string> { "-hide_banner", "-nostdin", "-y", "-i", source, "-map_metadata", "-1", "-map_chapters", "-1" };
            if (IsAudio(format)) {
                if (!media.Audio) throw new InvalidDataException(Loc.T("err.no_audio_track"));
                args.AddRange(new[] { "-map", "0:a:0", "-vn", "-ar", "48000", "-ac", "2" });
                switch (format) {
                    case ExportFormat.Mp3:
                        args.AddRange(new[] { "-c:a", "libmp3lame", "-b:a", "320k", "-id3v2_version", "3" });
                        break;
                    case ExportFormat.M4a:
                        args.AddRange(new[] { "-c:a", "aac", "-b:a", "320k", "-movflags", "+faststart" });
                        break;
                    case ExportFormat.Flac:
                        args.AddRange(new[] { "-c:a", "flac" });
                        break;
                    default:
                        args.AddRange(new[] { "-c:a", "pcm_s24le", "-rf64", "auto" });
                        break;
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
                        else args.AddRange(new[] { "-map", "0:a:0", "-c:a", "aac", "-b:a", "320k", "-ar", "48000", "-ac", "2" });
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
                        args.AddRange(new[] { "-map", "0:a:0", "-c:a", mov ? "pcm_s24le" : "aac", "-ar", "48000", "-ac", "2" });
                        if (!mov) args.AddRange(new[] { "-b:a", "320k" });
                    } else args.Add("-an");
                }
            }
            args.AddRange(new[] { "-progress", "pipe:1", "-nostats", destination });
            return args;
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
            reportProgress = reportProgress ?? progress;
            if (media.Hdr && !IsAudio(format) && format != ExportFormat.MkvCopy) log(Loc.T("eng.hdr_sdr"));
            if (!IsAudio(format) && !noAudio && !media.Audio) log(Loc.T("eng.no_source_audio"));
            reportProgress(IsAudio(format) ? Loc.T("eng.converting_audio") : Loc.T("eng.converting_video"), -1);
            Runner.Run(Path.Combine(tools, "ffmpeg.exe"), ConversionArguments(source, destination, format, noAudio, forResolve, media),
                delegate(string line) {
                    if (!line.StartsWith("out_time_us=", StringComparison.Ordinal)) return;
                    double micros;
                    if (media.Duration > 0 && Double.TryParse(line.Substring(12), NumberStyles.Float, CultureInfo.InvariantCulture, out micros)) {
                        int percent = Math.Min(99, Math.Max(0, (int)(micros / 1000000 / media.Duration * 100)));
                        reportProgress(Loc.F(IsAudio(format) ? "eng.converting_audio_pct" : "eng.converting_video_pct", percent), percent);
                    }
                }, log, token);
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
            Runner.Run(Path.Combine(tools, "yt-dlp.exe"), new[] { "--ignore-config", "--update" }, log, log, token);
            progress(Loc.T("eng.updated"), 100);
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

            try {
                var req = (HttpWebRequest)WebRequest.Create("https://github.com/yt-dlp/yt-dlp/releases/latest");
                req.Method = "HEAD";
                req.AllowAutoRedirect = false;
                req.Timeout = 4500;
                req.ReadWriteTimeout = 4500;
                req.UserAgent = "YTDownload/2.2";
                HttpWebResponse resp = null;
                try { resp = (HttpWebResponse)req.GetResponse(); }
                catch (WebException wex) { resp = wex.Response as HttpWebResponse; }
                if (resp != null) {
                    using (resp) {
                        string loc = resp.Headers["Location"] ?? "";
                        int tagIdx = loc.LastIndexOf("/tag/", StringComparison.OrdinalIgnoreCase);
                        if (tagIdx >= 0) info.RemoteVersion = loc.Substring(tagIdx + 5).Trim().Trim('/');
                    }
                }
            } catch { }

            if (!String.IsNullOrEmpty(info.RemoteVersion)) {
                bool upToDate = String.Equals(info.LocalVersion, info.RemoteVersion, StringComparison.OrdinalIgnoreCase) ||
                    String.CompareOrdinal(info.LocalVersion, info.RemoteVersion) >= 0;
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

        public static string Run(string executable, IEnumerable<string> args, Action<string> stdout, Action<string> stderr, CancellationToken token)
        {
            token.ThrowIfCancellationRequested();
            var result = new StringBuilder(); var errors = new Queue<string>();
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
                using (token.Register(delegate {
                    try {
                        if (assigned) job.Kill();
                        else if (!process.HasExited) {
                            using (var killer = Process.Start(new ProcessStartInfo("taskkill.exe", "/PID " + process.Id + " /T /F") {
                                UseShellExecute = false, CreateNoWindow = true, RedirectStandardOutput = true, RedirectStandardError = true
                            })) { killer.WaitForExit(5000); }
                        }
                    } catch { }
                })) {
                    var outputTask = Task.Run(delegate {
                        string line;
                        while ((line = process.StandardOutput.ReadLine()) != null) {
                            if (stdout != null) stdout(line);
                            else { if (result.Length > 32 * 1024 * 1024) throw new IOException(Loc.T("err.output_large")); result.AppendLine(line); }
                        }
                    });
                    var errorTask = Task.Run(delegate {
                        string line;
                        while ((line = process.StandardError.ReadLine()) != null) {
                            errors.Enqueue(line); if (errors.Count > 12) errors.Dequeue();
                            if (stderr != null) stderr(line);
                        }
                    });
                    try { Task.WaitAll(outputTask, errorTask); process.WaitForExit(); }
                    catch { job.Kill(); throw; }
                    token.ThrowIfCancellationRequested();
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
