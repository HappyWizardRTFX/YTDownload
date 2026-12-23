using System;
using System.Collections;
using System.Collections.Generic;
using System.Drawing;
using System.Drawing.Drawing2D;
using System.Globalization;
using System.IO;
using System.Linq;
using System.Net;
using System.Text;
using System.Text.RegularExpressions;
using System.Threading;
using System.Threading.Tasks;
using System.Web.Script.Serialization;
using System.Windows.Forms;

namespace YTDownload
{
    internal struct VideoStreamRes
    {
        public int Width;
        public int Height;
        public int Fps;
        public string Label;
    }

    internal sealed class LinkPreviewItem
    {
        public string Url;
        public string Title;
        public string Subtitle;
        public Bitmap Thumbnail;
        public int DurationSeconds;
        public int PlaylistCount;
        public readonly List<VideoStreamRes> Streams = new List<VideoStreamRes>();
        public bool IsPlaylist;
        public bool Loaded;

        public static string FormatDuration(int seconds)
        {
            if (seconds <= 0) return "";
            int h = seconds / 3600;
            int m = (seconds % 3600) / 60;
            int s = seconds % 60;
            if (h > 0)
                return h.ToString(CultureInfo.InvariantCulture) + ":" +
                    m.ToString("00", CultureInfo.InvariantCulture) + ":" +
                    s.ToString("00", CultureInfo.InvariantCulture);
            return m.ToString(CultureInfo.InvariantCulture) + ":" +
                s.ToString("00", CultureInfo.InvariantCulture);
        }

        static int EffectiveRes(VideoStreamRes s)
        {
            return (s.Width > 0 && s.Height > 0) ? Math.Min(s.Width, s.Height) : Math.Max(s.Width, s.Height);
        }

        // Computes the effective pixel resolution (e.g. 1920×1080) that corresponds to the selected Quality cap.
        public string EffectiveQualityLabel(int heightCap, bool audioMode)
        {
            if (IsPlaylist) {
                return PlaylistCount > 0 ? Loc.F("preview.videos_count", PlaylistCount) : "";
            }
            lock (Streams) {
                if (Streams.Count == 0) {
                    return audioMode ? Loc.T("preview.audio_tag") : "";
                }
                VideoStreamRes chosen;
                if (heightCap <= 0) {
                    chosen = Streams
                        .OrderByDescending(s => EffectiveRes(s))
                        .ThenByDescending(s => Math.Max(s.Width, s.Height))
                        .ThenByDescending(s => s.Fps)
                        .First();
                } else {
                    var matching = Streams.Where(s => EffectiveRes(s) <= heightCap)
                        .OrderByDescending(s => EffectiveRes(s))
                        .ThenByDescending(s => Math.Max(s.Width, s.Height))
                        .ThenByDescending(s => s.Fps)
                        .ToList();
                    chosen = matching.Count > 0
                        ? matching[0]
                        : Streams.OrderBy(s => EffectiveRes(s)).ThenBy(s => Math.Max(s.Width, s.Height)).First();
                }
                return FormatStreamResolution(chosen);
            }
        }

        static string FormatStreamResolution(VideoStreamRes s)
        {
            if (s.Width > 0 && s.Height > 0) {
                return s.Width.ToString(CultureInfo.InvariantCulture) + "×" + s.Height.ToString(CultureInfo.InvariantCulture);
            }
            string raw = (s.Label ?? "").Trim();
            if (raw.EndsWith(" HDR", StringComparison.OrdinalIgnoreCase))
                raw = raw.Substring(0, raw.Length - 4).Trim();
            if (raw.Length > 0) return raw;
            int side = Math.Max(s.Width, s.Height);
            return side > 0 ? (side.ToString(CultureInfo.InvariantCulture) + "p") : "";
        }
    }

    // Ultra-lightweight async preview fetcher: CDN thumbnail + oEmbed JSON + direct streamingData resolution/duration parse.
    // Zero yt-dlp process overhead for YouTube links; optional single-worker fallback for non-YouTube sites.
    internal sealed class LinkPreviewService
    {
        const int MaxCacheEntries = 80;
        const int MaxAutoFetchPerBatch = 16;

        static readonly object CacheLock = new object();
        static readonly Dictionary<string, LinkPreviewItem> Cache = new Dictionary<string, LinkPreviewItem>(StringComparer.OrdinalIgnoreCase);
        static readonly LinkedList<string> Lru = new LinkedList<string>();
        static readonly SemaphoreSlim Gate = new SemaphoreSlim(3, 3);
        static readonly Regex LengthSecondsRegex = new Regex(@"""lengthSeconds""\s*:\s*""(\d+)""", RegexOptions.Compiled);
        static readonly Regex PlaylistCountRegex = new Regex(@"""numVideosText""\s*:\s*\{\s*""runs""\s*:\s*\[\s*\{\s*""text""\s*:\s*""([\d,\.]+)""", RegexOptions.Compiled);

        public static string ToolsFolder;

        public static LinkPreviewItem GetOrCreatePlaceholder(string url)
        {
            lock (CacheLock) {
                LinkPreviewItem cached;
                if (Cache.TryGetValue(url, out cached)) return cached;
                var uri = new Uri(url);
                bool playlist = Engine.IsPlaylistUrl(uri);
                string vid = ExtractYouTubeVideoId(uri);
                string fallbackTitle = vid.Length > 0 ? vid : CleanPathTitle(uri);
                string host = uri.DnsSafeHost.ToLowerInvariant();
                if (host.StartsWith("www.", StringComparison.Ordinal)) host = host.Substring(4);
                var item = new LinkPreviewItem {
                    Url = url,
                    Title = fallbackTitle,
                    Subtitle = host,
                    IsPlaylist = playlist,
                    Loaded = false
                };
                if (Cache.Count >= MaxCacheEntries && Lru.First != null) {
                    string oldest = Lru.First.Value;
                    Lru.RemoveFirst();
                    LinkPreviewItem evicted;
                    if (Cache.TryGetValue(oldest, out evicted)) {
                        Cache.Remove(oldest);
                        if (evicted.Thumbnail != null) { try { evicted.Thumbnail.Dispose(); } catch { } }
                    }
                }
                Cache[url] = item;
                Lru.AddLast(url);
                return item;
            }
        }

        public static void FetchBatchAsync(IList<string> urls, CancellationToken token, Action onUpdated)
        {
            if (urls == null || urls.Count == 0) return;
            int count = Math.Min(urls.Count, MaxAutoFetchPerBatch);
            for (int i = 0; i < count; i++) {
                string targetUrl = urls[i];
                var item = GetOrCreatePlaceholder(targetUrl);
                if (item.Loaded) continue;
                Task.Run(async delegate {
                    if (token.IsCancellationRequested) return;
                    bool entered = false;
                    try {
                        await Gate.WaitAsync(token);
                        entered = true;
                        if (token.IsCancellationRequested || item.Loaded) return;
                        PopulateItemNetwork(item, onUpdated, token);
                        if (!token.IsCancellationRequested && onUpdated != null) onUpdated();
                    } catch { }
                    finally { if (entered) Gate.Release(); }
                });
            }
        }

        static void PopulateItemNetwork(LinkPreviewItem item, Action onPartialUpdate, CancellationToken token)
        {
            Uri uri;
            if (!Uri.TryCreate(item.Url, UriKind.Absolute, out uri)) { item.Loaded = true; return; }

            string thumbUrl = null;
            string oembedEndpoint = null;
            string ytVid = "";
            string ytList = "";

            if (Engine.IsYouTubeHost(uri)) {
                ytVid = ExtractYouTubeVideoId(uri);
                ytList = Uri.UnescapeDataString(Regex.Match(uri.Query, @"(?:[?&])list=([^&]+)").Groups[1].Value);
                if (item.IsPlaylist && ytList.Length > 0 && !ytList.StartsWith("RD", StringComparison.Ordinal)) {
                    oembedEndpoint = "https://www.youtube.com/oembed?url=" +
                        Uri.EscapeDataString("https://www.youtube.com/playlist?list=" + ytList) + "&format=json";
                } else if (ytVid.Length > 0) {
                    thumbUrl = "https://i.ytimg.com/vi/" + ytVid + "/mqdefault.jpg";
                    oembedEndpoint = "https://www.youtube.com/oembed?url=" +
                        Uri.EscapeDataString("https://www.youtube.com/watch?v=" + ytVid) + "&format=json";
                }
            } else {
                string host = uri.DnsSafeHost.ToLowerInvariant();
                if (host.EndsWith("vimeo.com", StringComparison.Ordinal))
                    oembedEndpoint = "https://vimeo.com/api/oembed.json?url=" + Uri.EscapeDataString(item.Url);
                else if (host.EndsWith("tiktok.com", StringComparison.Ordinal))
                    oembedEndpoint = "https://www.tiktok.com/oembed?url=" + Uri.EscapeDataString(item.Url);
                else if (host.EndsWith("soundcloud.com", StringComparison.Ordinal))
                    oembedEndpoint = "https://soundcloud.com/oembed?format=json&url=" + Uri.EscapeDataString(item.Url);
            }

            if (oembedEndpoint != null) {
                string jsonText = DownloadText(oembedEndpoint, 3500, 65536);
                if (!String.IsNullOrEmpty(jsonText)) {
                    try {
                        var serializer = new JavaScriptSerializer();
                        var data = serializer.Deserialize<Dictionary<string, object>>(jsonText);
                        if (data != null) {
                            string t = DictText(data, "title");
                            string a = DictText(data, "author_name");
                            string th = DictText(data, "thumbnail_url");
                            int dur = DictInt(data, "duration");
                            int w = DictInt(data, "width"), h = DictInt(data, "height");
                            if (!String.IsNullOrWhiteSpace(t)) item.Title = t.Trim();
                            if (!String.IsNullOrWhiteSpace(a)) item.Subtitle = a.Trim();
                            if (dur > 0) item.DurationSeconds = dur;
                            if (h >= 144 && !Engine.IsYouTubeHost(uri)) {
                                lock (item.Streams) {
                                    if (item.Streams.Count == 0)
                                        item.Streams.Add(new VideoStreamRes { Width = w, Height = h, Label = h.ToString(CultureInfo.InvariantCulture) + "p" });
                                }
                            }
                            if (thumbUrl == null && !String.IsNullOrWhiteSpace(th)) thumbUrl = th.Trim();
                        }
                    } catch { }
                }
            }

            if (!String.IsNullOrEmpty(thumbUrl) && !token.IsCancellationRequested) {
                Bitmap bmp = DownloadScaledThumbnail(thumbUrl, 176, 100, 4000);
                if (bmp != null) {
                    lock (CacheLock) {
                        if (item.Thumbnail != null) { try { item.Thumbnail.Dispose(); } catch { } }
                        item.Thumbnail = bmp;
                    }
                    if (onPartialUpdate != null) onPartialUpdate();
                }
            }

            if (token.IsCancellationRequested) return;

            // Fetch exact duration & available stream resolutions for YouTube videos via lightweight HTTPS GET (zero process spawn), with yt-dlp fallback if needed.
            if (ytVid.Length > 0 && !item.IsPlaylist) {
                PopulateYouTubeStreamsAndDuration(item, ytVid);
                if ((item.Streams.Count == 0 || item.DurationSeconds == 0) && !String.IsNullOrEmpty(ToolsFolder))
                    PopulateFallbackViaYtDlp(item, token);
            } else if (item.IsPlaylist && ytList.Length > 0 && !ytList.StartsWith("RD", StringComparison.Ordinal)) {
                PopulateYouTubePlaylistCount(item, ytList);
            } else if (!item.IsPlaylist && item.DurationSeconds == 0 && !String.IsNullOrEmpty(ToolsFolder)) {
                PopulateFallbackViaYtDlp(item, token);
            }

            item.Loaded = true;
        }

        static void PopulateYouTubeStreamsAndDuration(LinkPreviewItem item, string videoId)
        {
            string html = DownloadText("https://www.youtube.com/watch?v=" + videoId + "&hl=en", 6000, 1800 * 1024);
            ParseYouTubeWatchHtml(item, html);
        }

        internal static void ParseYouTubeWatchHtml(LinkPreviewItem item, string html)
        {
            if (item == null || String.IsNullOrEmpty(html)) return;

            var lenMatch = LengthSecondsRegex.Match(html);
            int secs;
            if (lenMatch.Success && Int32.TryParse(lenMatch.Groups[1].Value, NumberStyles.Integer, CultureInfo.InvariantCulture, out secs) && secs > 0)
                item.DurationSeconds = secs;

            string sdJson = ExtractNamedJsonObject(html, "\"streamingData\"");
            if (String.IsNullOrEmpty(sdJson)) return;

            Dictionary<string, object> sd;
            try {
                var serializer = new JavaScriptSerializer { MaxJsonLength = 4 * 1024 * 1024 };
                sd = serializer.Deserialize<Dictionary<string, object>>(sdJson);
            } catch { return; }
            if (sd == null) return;

            var parsed = new List<VideoStreamRes>();
            var seen = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
            long bestApproxMs = 0;

            foreach (string listKey in new[] { "adaptiveFormats", "formats" }) {
                object rawList;
                if (!sd.TryGetValue(listKey, out rawList) || !(rawList is IList)) continue;
                foreach (object elem in (IList)rawList) {
                    var fmt = elem as Dictionary<string, object>;
                    if (fmt == null) continue;
                    long approxMs;
                    if (Int64.TryParse(DictText(fmt, "approxDurationMs"), NumberStyles.Integer, CultureInfo.InvariantCulture, out approxMs) && approxMs > bestApproxMs)
                        bestApproxMs = approxMs;

                    int w = DictInt(fmt, "width");
                    int h = DictInt(fmt, "height");
                    if (w < 120 || h < 120) continue;
                    int fps = DictInt(fmt, "fps");
                    string lbl = DictText(fmt, "qualityLabel").Trim();
                    string key = w.ToString(CultureInfo.InvariantCulture) + "x" + h.ToString(CultureInfo.InvariantCulture) + ":" + fps.ToString(CultureInfo.InvariantCulture) + ":" + lbl;
                    if (seen.Add(key)) {
                        parsed.Add(new VideoStreamRes { Width = w, Height = h, Fps = fps, Label = lbl });
                    }
                }
            }

            if (item.DurationSeconds <= 0 && bestApproxMs >= 500)
                item.DurationSeconds = Math.Max(1, (int)Math.Round(bestApproxMs / 1000.0));

            if (parsed.Count > 0) {
                lock (item.Streams) {
                    item.Streams.Clear();
                    item.Streams.AddRange(parsed);
                }
            }
        }

        static string ExtractNamedJsonObject(string text, string quotedKey)
        {
            int keyIdx = text.IndexOf(quotedKey, StringComparison.Ordinal);
            if (keyIdx < 0) return null;
            int pos = keyIdx + quotedKey.Length;
            while (pos < text.Length && Char.IsWhiteSpace(text[pos])) pos++;
            if (pos >= text.Length || text[pos] != ':') return null;
            pos++;
            while (pos < text.Length && Char.IsWhiteSpace(text[pos])) pos++;
            if (pos >= text.Length || text[pos] != '{') return null;

            int start = pos;
            int depth = 0;
            bool inStr = false;
            bool escape = false;
            int limit = Math.Min(text.Length, start + 350000);
            for (int i = start; i < limit; i++) {
                char c = text[i];
                if (inStr) {
                    if (escape) escape = false;
                    else if (c == '\\') escape = true;
                    else if (c == '"') inStr = false;
                    continue;
                }
                if (c == '"') inStr = true;
                else if (c == '{') depth++;
                else if (c == '}') {
                    depth--;
                    if (depth == 0) return text.Substring(start, i - start + 1);
                }
            }
            return null;
        }

        static void PopulateYouTubePlaylistCount(LinkPreviewItem item, string listId)
        {
            string html = DownloadText("https://www.youtube.com/playlist?list=" + Uri.EscapeDataString(listId) + "&hl=en", 4000, 512 * 1024);
            if (String.IsNullOrEmpty(html)) return;
            var m = PlaylistCountRegex.Match(html);
            if (m.Success) {
                string digits = Regex.Replace(m.Groups[1].Value, @"[^\d]", "");
                int count;
                if (Int32.TryParse(digits, NumberStyles.Integer, CultureInfo.InvariantCulture, out count) && count > 0)
                    item.PlaylistCount = count;
            }
        }

        static void PopulateFallbackViaYtDlp(LinkPreviewItem item, CancellationToken token)
        {
            try {
                string exe = Path.Combine(ToolsFolder, "yt-dlp.exe");
                if (!File.Exists(exe)) return;
                using (var linked = CancellationTokenSource.CreateLinkedTokenSource(token)) {
                    linked.CancelAfter(6500);
                    string outText = Runner.Run(exe, new[] {
                        "--ignore-config", "--no-playlist", "--skip-download", "--no-warnings",
                        "--print", "%(duration)s|%(width)s|%(height)s|%(title)j", "--", item.Url
                    }, null, null, linked.Token).Trim();
                    int nl = outText.IndexOfAny(new[] { '\r', '\n' });
                    if (nl >= 0) outText = outText.Substring(0, nl);
                    string[] parts = outText.Split(new[] { '|' }, 4);
                    if (parts.Length >= 3) {
                        double dur;
                        if (Double.TryParse(parts[0], NumberStyles.Float, CultureInfo.InvariantCulture, out dur) && dur > 0)
                            item.DurationSeconds = (int)Math.Round(dur);
                        int w, h;
                        Int32.TryParse(parts[1], NumberStyles.Integer, CultureInfo.InvariantCulture, out w);
                        if (Int32.TryParse(parts[2], NumberStyles.Integer, CultureInfo.InvariantCulture, out h) && h >= 120) {
                            lock (item.Streams) {
                                item.Streams.Clear();
                                item.Streams.Add(new VideoStreamRes { Width = w, Height = h, Label = h.ToString(CultureInfo.InvariantCulture) + "p" });
                            }
                        }
                    }
                }
            } catch { }
        }

        static string DownloadText(string url, int timeoutMs, int maxBytes)
        {
            try {
                var req = (HttpWebRequest)WebRequest.Create(url);
                req.Method = "GET";
                req.Timeout = timeoutMs;
                req.ReadWriteTimeout = timeoutMs;
                req.AutomaticDecompression = DecompressionMethods.GZip | DecompressionMethods.Deflate;
                req.UserAgent = "Mozilla/5.0 (Windows NT 10.0; Win64; x64) YTDownload/2.3";
                using (var resp = (HttpWebResponse)req.GetResponse())
                using (var stream = resp.GetResponseStream()) {
                    if (stream == null) return null;
                    var ms = new MemoryStream();
                    byte[] buf = new byte[8192];
                    int read, total = 0;
                    while ((read = stream.Read(buf, 0, buf.Length)) > 0) {
                        total += read;
                        ms.Write(buf, 0, read);
                        if (total >= maxBytes) break;
                    }
                    return Encoding.UTF8.GetString(ms.ToArray());
                }
            } catch { return null; }
        }

        static Bitmap DownloadScaledThumbnail(string url, int targetW, int targetH, int timeoutMs)
        {
            try {
                var req = (HttpWebRequest)WebRequest.Create(url);
                req.Method = "GET";
                req.Timeout = timeoutMs;
                req.ReadWriteTimeout = timeoutMs;
                req.UserAgent = "Mozilla/5.0 YTDownload/2.3";
                using (var resp = (HttpWebResponse)req.GetResponse())
                using (var stream = resp.GetResponseStream()) {
                    if (stream == null) return null;
                    var ms = new MemoryStream();
                    byte[] buf = new byte[8192];
                    int read, total = 0;
                    while ((read = stream.Read(buf, 0, buf.Length)) > 0) {
                        total += read;
                        if (total > 512 * 1024) return null;
                        ms.Write(buf, 0, read);
                    }
                    ms.Position = 0;
                    using (var original = Image.FromStream(ms)) {
                        var scaled = new Bitmap(targetW, targetH);
                        using (var g = Graphics.FromImage(scaled)) {
                            g.InterpolationMode = InterpolationMode.HighQualityBicubic;
                            g.SmoothingMode = SmoothingMode.HighQuality;
                            double srcAspect = (double)original.Width / Math.Max(1, original.Height);
                            double dstAspect = (double)targetW / targetH;
                            Rectangle srcRect;
                            if (srcAspect > dstAspect) {
                                int cropW = (int)Math.Round(original.Height * dstAspect);
                                srcRect = new Rectangle((original.Width - cropW) / 2, 0, cropW, original.Height);
                            } else {
                                int cropH = (int)Math.Round(original.Width / dstAspect);
                                srcRect = new Rectangle(0, (original.Height - cropH) / 2, original.Width, cropH);
                            }
                            g.DrawImage(original, new Rectangle(0, 0, targetW, targetH), srcRect, GraphicsUnit.Pixel);
                        }
                        return scaled;
                    }
                }
            } catch { return null; }
        }

        static string ExtractYouTubeVideoId(Uri uri)
        {
            if (!Engine.IsYouTubeHost(uri)) return "";
            string host = uri.DnsSafeHost.ToLowerInvariant();
            string path = uri.AbsolutePath.TrimEnd('/');
            if (host == "youtu.be") {
                string seg = path.TrimStart('/');
                int slash = seg.IndexOf('/');
                if (slash >= 0) seg = seg.Substring(0, slash);
                return Regex.IsMatch(seg, @"\A[A-Za-z0-9_-]{11}\z") ? seg : "";
            }
            string v = Uri.UnescapeDataString(Regex.Match(uri.Query, @"(?:[?&])v=([^&]+)").Groups[1].Value);
            if (Regex.IsMatch(v, @"\A[A-Za-z0-9_-]{11}\z")) return v;
            var m = Regex.Match(path, @"\A/(?:shorts|live|embed|v)/([A-Za-z0-9_-]{11})(?:/|\z)", RegexOptions.IgnoreCase);
            return m.Success ? m.Groups[1].Value : "";
        }

        static string CleanPathTitle(Uri uri)
        {
            string p = uri.AbsolutePath.Trim('/');
            if (p.Length == 0) return uri.DnsSafeHost;
            int slash = p.LastIndexOf('/');
            string tail = slash >= 0 ? p.Substring(slash + 1) : p;
            return tail.Length > 0 ? Uri.UnescapeDataString(tail) : p;
        }

        static string DictText(Dictionary<string, object> d, string key)
        {
            object v;
            return d.TryGetValue(key, out v) && v != null ? Convert.ToString(v, CultureInfo.InvariantCulture) : "";
        }

        static int DictInt(Dictionary<string, object> d, string key)
        {
            int val;
            return Int32.TryParse(DictText(d, key), NumberStyles.Integer, CultureInfo.InvariantCulture, out val) ? val : 0;
        }
    }

    // Single lightweight double-buffered horizontal strip rendering video/playlist preview cards with dynamic quality & duration.
    internal sealed class LinkPreviewStrip : Control
    {
        readonly int cardW = UiScale.S(282);
        readonly int cardH = UiScale.S(60);
        readonly int cardGap = UiScale.S(10);
        readonly int thumbW = UiScale.S(88);
        readonly int thumbH = UiScale.S(50);

        readonly List<LinkPreviewItem> items = new List<LinkPreviewItem>();
        readonly Font titleFont = UiScale.Font(8.7F, FontStyle.Bold);
        readonly Font metaQualityFont = UiScale.Font(7.8F, FontStyle.Bold);
        readonly Font subFont = UiScale.Font(7.8F);
        readonly Font tagFont = UiScale.Font(6.8F, FontStyle.Bold);
        readonly ToolTip tip = new ToolTip { InitialDelay = 250, AutoPopDelay = 10000 };

        int scrollX;
        int hoverCard = -1;
        bool hoverRemove;
        int heightCap = 1080;
        bool audioMode;
        string lastTipText = "";
        public event Action<string> RemoveUrlRequested;

        public LinkPreviewStrip()
        {
            DoubleBuffered = true;
            SetStyle(ControlStyles.AllPaintingInWmPaint | ControlStyles.OptimizedDoubleBuffer | ControlStyles.UserPaint | ControlStyles.ResizeRedraw, true);
            Height = UiScale.S(64);
            BackColor = Theme.Card;
        }

        protected override void Dispose(bool disposing)
        {
            if (disposing) { titleFont.Dispose(); metaQualityFont.Dispose(); subFont.Dispose(); tagFont.Dispose(); tip.Dispose(); }
            base.Dispose(disposing);
        }

        public void SetQualityContext(int selectedHeightCap, bool isAudioMode)
        {
            if (heightCap == selectedHeightCap && audioMode == isAudioMode) return;
            heightCap = selectedHeightCap;
            audioMode = isAudioMode;
            Invalidate();
        }

        public void SetItems(IList<LinkPreviewItem> list)
        {
            items.Clear();
            if (list != null) items.AddRange(list);
            ClampScroll();
            hoverCard = -1;
            hoverRemove = false;
            Invalidate();
        }

        int MaxScroll
        {
            get {
                int contentW = items.Count * cardW + Math.Max(0, items.Count - 1) * cardGap;
                return Math.Max(0, contentW - Width);
            }
        }

        void ClampScroll()
        {
            if (scrollX > MaxScroll) scrollX = MaxScroll;
            if (scrollX < 0) scrollX = 0;
        }

        protected override void OnResize(EventArgs e)
        {
            base.OnResize(e);
            ClampScroll();
        }

        protected override void OnMouseWheel(MouseEventArgs e)
        {
            base.OnMouseWheel(e);
            if (MaxScroll <= 0) return;
            scrollX -= Math.Sign(e.Delta) * UiScale.S(96);
            ClampScroll();
            Invalidate();
        }

        Rectangle CardBounds(int index)
        {
            int x = index * (cardW + cardGap) - scrollX;
            return new Rectangle(x, UiScale.S(2), cardW, cardH);
        }

        static Rectangle RemoveButtonBounds(Rectangle card)
        {
            int s = UiScale.S(18);
            return new Rectangle(card.Right - UiScale.S(22), card.Y + UiScale.S(4), s, s);
        }

        protected override void OnMouseMove(MouseEventArgs e)
        {
            base.OnMouseMove(e);
            int found = -1;
            bool onRemove = false;
            for (int i = 0; i < items.Count; i++) {
                var cb = CardBounds(i);
                if (cb.Contains(e.Location)) {
                    found = i;
                    onRemove = Enabled && RemoveButtonBounds(cb).Contains(e.Location);
                    break;
                }
            }
            if (found != hoverCard || onRemove != hoverRemove) {
                hoverCard = found;
                hoverRemove = onRemove;
                Cursor = found >= 0 && onRemove ? Cursors.Hand : Cursors.Default;
                string newTip = "";
                if (found >= 0) {
                    if (onRemove) newTip = Loc.T("preview.remove_tip");
                    else {
                        var it = items[found];
                        string q = it.EffectiveQualityLabel(heightCap, audioMode);
                        string d = LinkPreviewItem.FormatDuration(it.DurationSeconds);
                        string meta = q.Length > 0 && d.Length > 0 ? (q + " · " + d) : (q + d);
                        newTip = it.Title + (meta.Length > 0 ? "  [" + meta + "]" : "") + "\r\n" + it.Url;
                    }
                }
                if (newTip != lastTipText) {
                    lastTipText = newTip;
                    tip.SetToolTip(this, newTip);
                }
                Invalidate();
            }
        }

        protected override void OnMouseLeave(EventArgs e)
        {
            base.OnMouseLeave(e);
            if (hoverCard >= 0) {
                hoverCard = -1;
                hoverRemove = false;
                Cursor = Cursors.Default;
                Invalidate();
            }
        }

        protected override void OnMouseDown(MouseEventArgs e)
        {
            base.OnMouseDown(e);
            if (!Enabled || e.Button != MouseButtons.Left) return;
            if (hoverCard >= 0 && hoverCard < items.Count && hoverRemove) {
                string url = items[hoverCard].Url;
                if (RemoveUrlRequested != null) RemoveUrlRequested(url);
            }
        }

        protected override void OnPaintBackground(PaintEventArgs pevent)
        {
            Color parentBg = Parent != null ? Parent.BackColor : Theme.Card;
            using (var bg = new SolidBrush(parentBg)) pevent.Graphics.FillRectangle(bg, ClientRectangle);
        }

        protected override void OnPaint(PaintEventArgs e)
        {
            OnPaintBackground(e);
            e.Graphics.SmoothingMode = SmoothingMode.AntiAlias;

            for (int i = 0; i < items.Count; i++) {
                var card = CardBounds(i);
                if (card.Right < 0 || card.Left > Width) continue;
                var item = items[i];
                bool hovered = i == hoverCard;

                using (var path = Theme.RoundedRect(card, UiScale.S(9))) {
                    using (var fill = new SolidBrush(hovered ? Color.FromArgb(20, 28, 44) : Theme.InputBg))
                        e.Graphics.FillPath(fill, path);
                    using (var pen = new Pen(hovered ? Theme.InputBorderHover : Theme.InputBorder, 1F))
                        e.Graphics.DrawPath(pen, path);
                }

                // 16:9 Thumbnail
                var thumbRect = new Rectangle(card.X + UiScale.S(6), card.Y + (card.Height - thumbH) / 2, thumbW, thumbH);
                using (var thumbPath = Theme.RoundedRect(thumbRect, UiScale.S(6))) {
                    if (item.Thumbnail != null) {
                        var state = e.Graphics.Save();
                        e.Graphics.SetClip(thumbPath);
                        e.Graphics.InterpolationMode = InterpolationMode.HighQualityBicubic;
                        e.Graphics.DrawImage(item.Thumbnail, thumbRect);
                        e.Graphics.Restore(state);
                    } else {
                        using (var ph = new LinearGradientBrush(thumbRect, Color.FromArgb(24, 34, 54), Color.FromArgb(17, 24, 39), 45F))
                            e.Graphics.FillPath(ph, thumbPath);
                        DrawPlayPlaceholder(e.Graphics, thumbRect, item.IsPlaylist);
                    }
                    using (var border = new Pen(Color.FromArgb(50, 255, 255, 255), 1F))
                        e.Graphics.DrawPath(border, thumbPath);
                }

                // Top-left subtle #index pill on thumbnail
                string idxText = "#" + (i + 1).ToString(CultureInfo.InvariantCulture);
                Size idxSz = TextRenderer.MeasureText(idxText, tagFont, Size.Empty, TextFormatFlags.NoPadding | TextFormatFlags.SingleLine);
                var idxRect = new Rectangle(thumbRect.X + UiScale.S(3), thumbRect.Y + UiScale.S(3), idxSz.Width + UiScale.S(6), UiScale.S(14));
                using (var ip = Theme.RoundedRect(idxRect, UiScale.S(3)))
                using (var ib = new SolidBrush(Color.FromArgb(180, 11, 15, 23)))
                    e.Graphics.FillPath(ib, ip);
                TextRenderer.DrawText(e.Graphics, idxText, tagFont, idxRect, Color.FromArgb(215, 226, 242),
                    TextFormatFlags.HorizontalCenter | TextFormatFlags.VerticalCenter | TextFormatFlags.SingleLine | TextFormatFlags.NoPrefix);

                // Bottom-right duration timing (or PLAYLIST) pill on thumbnail
                string durText = item.IsPlaylist
                    ? Loc.T("preview.playlist_tag")
                    : LinkPreviewItem.FormatDuration(item.DurationSeconds);
                if (durText.Length > 0) {
                    Size badgeSz = TextRenderer.MeasureText(durText, tagFont, Size.Empty, TextFormatFlags.NoPadding | TextFormatFlags.SingleLine);
                    int bw = badgeSz.Width + UiScale.S(8), bh = UiScale.S(15);
                    var badgeRect = new Rectangle(thumbRect.Right - bw - UiScale.S(3), thumbRect.Bottom - bh - UiScale.S(3), bw, bh);
                    using (var bp = Theme.RoundedRect(badgeRect, UiScale.S(4)))
                    using (var bf = new SolidBrush(item.IsPlaylist ? Color.FromArgb(220, 37, 99, 235) : Color.FromArgb(210, 9, 13, 20)))
                        e.Graphics.FillPath(bf, bp);
                    TextRenderer.DrawText(e.Graphics, durText, tagFont, badgeRect, Color.White,
                        TextFormatFlags.HorizontalCenter | TextFormatFlags.VerticalCenter | TextFormatFlags.SingleLine | TextFormatFlags.NoPrefix);
                }

                // Right side: Line 1 = Title, Line 2 = Small dynamic Quality + Timing + Channel
                int textX = thumbRect.Right + UiScale.S(9);
                int rightMargin = hovered && Enabled ? UiScale.S(23) : UiScale.S(7);
                int textW = Math.Max(UiScale.S(20), card.Right - textX - rightMargin);
                var titleRect = new Rectangle(textX, card.Y + UiScale.S(8), textW, UiScale.S(20));

                string displayTitle = String.IsNullOrWhiteSpace(item.Title) ? Loc.T("preview.loading") : item.Title;
                TextRenderer.DrawText(e.Graphics, displayTitle, titleFont, titleRect, Theme.TextPrimary,
                    TextFormatFlags.Left | TextFormatFlags.VerticalCenter | TextFormatFlags.EndEllipsis | TextFormatFlags.SingleLine | TextFormatFlags.NoPrefix);

                string qualLabel = item.EffectiveQualityLabel(heightCap, audioMode);
                string timeLabel = item.IsPlaylist ? "" : LinkPreviewItem.FormatDuration(item.DurationSeconds);
                string metaLead = qualLabel.Length > 0 && timeLabel.Length > 0
                    ? (qualLabel + " · " + timeLabel)
                    : (qualLabel.Length > 0 ? qualLabel : timeLabel);

                int metaY = card.Y + UiScale.S(31);
                int metaH = UiScale.S(19);
                int curX = textX;
                if (metaLead.Length > 0) {
                    Size leadSz = TextRenderer.MeasureText(e.Graphics, metaLead, metaQualityFont, Size.Empty, TextFormatFlags.NoPadding | TextFormatFlags.SingleLine);
                    int leadW = Math.Min(textW, leadSz.Width + UiScale.S(4));
                    var leadRect = new Rectangle(curX, metaY, leadW, metaH);
                    TextRenderer.DrawText(e.Graphics, metaLead, metaQualityFont, leadRect, Theme.Accent,
                        TextFormatFlags.Left | TextFormatFlags.VerticalCenter | TextFormatFlags.EndEllipsis | TextFormatFlags.SingleLine | TextFormatFlags.NoPrefix | TextFormatFlags.NoPadding);
                    curX += leadSz.Width + UiScale.S(2);
                }

                string channelPart = (item.Subtitle ?? "").Trim();
                if (channelPart.Length > 0 && curX < textX + textW - UiScale.S(16)) {
                    string sepChannel = (metaLead.Length > 0 ? " · " : "") + channelPart;
                    var chanRect = new Rectangle(curX, metaY, textX + textW - curX, metaH);
                    TextRenderer.DrawText(e.Graphics, sepChannel, subFont, chanRect, Theme.TextMuted,
                        TextFormatFlags.Left | TextFormatFlags.VerticalCenter | TextFormatFlags.EndEllipsis | TextFormatFlags.SingleLine | TextFormatFlags.NoPrefix | TextFormatFlags.NoPadding);
                }

                // Subtle × remove button on card hover
                if (hovered && Enabled) {
                    var rb = RemoveButtonBounds(card);
                    if (hoverRemove) {
                        using (var rp = Theme.RoundedRect(rb, UiScale.S(5)))
                        using (var rf = new SolidBrush(Theme.DangerHoverBg))
                            e.Graphics.FillPath(rf, rp);
                    }
                    using (var pen = new Pen(hoverRemove ? Theme.DangerText : Theme.TextMuted, Math.Max(1.5F, 1.5F * UiScale.Factor))) {
                        pen.StartCap = pen.EndCap = LineCap.Round;
                        int cx = rb.X + rb.Width / 2, cy = rb.Y + rb.Height / 2, d = UiScale.S(3);
                        e.Graphics.DrawLine(pen, cx - d, cy - d, cx + d, cy + d);
                        e.Graphics.DrawLine(pen, cx + d, cy - d, cx - d, cy + d);
                    }
                }
            }
        }

        static void DrawPlayPlaceholder(Graphics g, Rectangle rect, bool playlist)
        {
            int cx = rect.X + rect.Width / 2, cy = rect.Y + rect.Height / 2;
            if (playlist) {
                using (var pen = new Pen(Theme.Accent, 1.7F)) {
                    pen.StartCap = pen.EndCap = LineCap.Round;
                    g.DrawLine(pen, cx - 9, cy - 5, cx + 5, cy - 5);
                    g.DrawLine(pen, cx - 9, cy, cx + 5, cy);
                    g.DrawLine(pen, cx - 9, cy + 5, cx + 1, cy + 5);
                }
            } else {
                using (var brush = new SolidBrush(Color.FromArgb(140, 96, 165, 250))) {
                    g.FillPolygon(brush, new[] { new Point(cx - 4, cy - 6), new Point(cx - 4, cy + 6), new Point(cx + 6, cy) });
                }
            }
        }
    }
}
