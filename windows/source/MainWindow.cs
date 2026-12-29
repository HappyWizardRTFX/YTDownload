using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.Drawing;
using System.Globalization;
using System.IO;
using System.Linq;
using System.Net;
using System.Reflection;
using System.Text;
using System.Threading;
using System.Threading.Tasks;
using System.Web.Script.Serialization;
using System.Windows.Forms;

namespace YTDownload
{
    internal static class Program
    {
        [STAThread]
        public static void Main(string[] args)
        {
            EnableModernTls();
            Application.EnableVisualStyles();
            Application.SetCompatibleTextRenderingDefault(false);
            if (args.Length == 3 && args[0] == "--task") { RunTask(args[1], args[2]); return; }
            if (args.Length == 2 && args[0] == "--ui-test") { RunUiTest(args[1]); return; }
            if (args.Length >= 2 && (args[0] == "--preview" || args[0] == "--preview-multi" || args[0] == "--preview-compress")) {
                string folderOverride = args.Length >= 3 ? args[2] : null;
                RenderPreview(args[1], args[0] != "--preview", Loc.DefaultCode, 0, folderOverride, args[0] == "--preview-compress");
                return;
            }
            if (args.Length >= 3 && args[0] == "--preview-lang") {
                string folderOverride = args.Length >= 4 ? args[3] : null;
                RenderPreview(args[2], true, args[1], 0, folderOverride, true);
                return;
            }
            if (args.Length >= 3 && args[0] == "--preview-dpi") {
                int dpiPct;
                Int32.TryParse(args[1], out dpiPct);
                string folderOverride = args.Length >= 4 ? args[3] : null;
                RenderPreview(args[2], true, Loc.DefaultCode, dpiPct, folderOverride, true);
                return;
            }
            bool autoStartQueue = args != null && args.Any(a => String.Equals(a, "--autostart-queue", StringComparison.OrdinalIgnoreCase));
            Application.Run(new MainWindow(true, 0, autoStartQueue));
        }

        static void EnableModernTls()
        {
            try { ServicePointManager.SecurityProtocol |= (SecurityProtocolType)3072; } catch { }
            try { ServicePointManager.SecurityProtocol |= (SecurityProtocolType)12288; } catch { }
        }

        static void RenderPreview(string destination, bool multiSample, string langCode, int simulatedDpiPercent, string folderOverride, bool enableCompressDemo)
        {
            using (var window = new MainWindow(false, simulatedDpiPercent)) {
                window.SetLanguageByCode(langCode, false);
                if (!String.IsNullOrWhiteSpace(folderOverride)) window.SetFolderDisplayText(folderOverride);
                if (multiSample) window.LoadPreviewMultiSample(enableCompressDemo);
                window.StartPosition = FormStartPosition.Manual;
                window.Location = new Point(-20000, -20000);
                window.Show(); Application.DoEvents();
                window.ActiveControl = null;
                Application.DoEvents();
                if (multiSample) {
                    DateTime deadline = DateTime.UtcNow.AddMilliseconds(8500);
                    while (DateTime.UtcNow < deadline) {
                        Application.DoEvents();
                        if (window.AllPreviewsLoaded()) break;
                        Thread.Sleep(45);
                    }
                    window.UpdateEstimatedSizeSummary();
                    Application.DoEvents();
                }
                using (var bitmap = new Bitmap(window.Width, window.Height)) {
                    window.DrawToBitmap(bitmap, new Rectangle(Point.Empty, window.Size));
                    bitmap.Save(Path.GetFullPath(destination), System.Drawing.Imaging.ImageFormat.Png);
                }
                window.Close();
            }
        }

        static void RunUiTest(string reportPath)
        {
            var errors = new List<string>();
            object result = null;
            Application.SetUnhandledExceptionMode(UnhandledExceptionMode.CatchException);
            ThreadExceptionEventHandler handler = delegate(object sender, ThreadExceptionEventArgs e) { errors.Add(e.Exception.ToString()); };
            Application.ThreadException += handler;
            try {
                using (var window = new MainWindow(false)) {
                    window.StartPosition = FormStartPosition.Manual;
                    window.Location = new Point(-20000, -20000);
                    window.Shown += delegate {
                        window.BeginInvoke((Action)delegate {
                            try { result = window.RunUiRegression(); }
                            catch (Exception ex) { errors.Add(ex.ToString()); }
                            finally { window.Close(); }
                        });
                    };
                    Application.Run(window);
                    Application.DoEvents();
                }
            } catch (Exception ex) {
                errors.Add(ex.ToString());
            }
            Application.ThreadException -= handler;
            File.WriteAllText(Path.GetFullPath(reportPath), new JavaScriptSerializer().Serialize(new {
                Success = errors.Count == 0, Checks = result, Errors = errors
            }));
            if (errors.Count > 0) Environment.ExitCode = 1;
        }

        static void RunTask(string requestPath, string resultPath)
        {
            var json = new JavaScriptSerializer();
            string home = AppDomain.CurrentDomain.BaseDirectory;
            string report = Path.GetFullPath(resultPath);
            try {
                var task = json.Deserialize<TaskRequest>(File.ReadAllText(requestPath));
                if (!String.IsNullOrWhiteSpace(task.Language)) Loc.SetLanguage(task.Language);
                using (var token = new CancellationTokenSource()) {
                    if (task.CancelAfterMs > 0) token.CancelAfter(task.CancelAfterMs);
                    var engine = new Engine(Path.Combine(home, "tools"), s => File.AppendAllText(report + ".log", s + Environment.NewLine), (s, p) => { });
                    bool noAudio;
                    var fmt = ParseFormat(task.Format, task.NoAudio, out noAudio);
                    bool forResolve = task.ForResolve ?? true;
                    CompressionMode cmpMode = ParseCompression(task.Compression);
                    ChannelTabScope chScope = ParseChannelScope(task.ChannelScope);
                    if (task.Action == "download") {
                        var result = engine.Download(new DownloadRequest {
                            Url = task.Url,
                            Urls = task.Urls,
                            Folder = task.Folder,
                            Height = task.Height,
                            Format = fmt,
                            NoAudio = noAudio,
                            ForResolve = forResolve,
                            Compression = cmpMode,
                            ChannelScope = chScope,
                            CustomName = task.CustomName ?? "",
                            ReplaceTitle = task.ReplaceTitle ?? false
                        }, token.Token);
                        File.WriteAllText(report, json.Serialize(new {
                            Success = true,
                            File = result.LastFile,
                            result.Files,
                            result.Skipped,
                            result.DuplicatesSkipped
                        }));
                    } else if (task.Action == "convert") {
                        var media = engine.Probe(task.Source, token.Token);
                        engine.Convert(task.Source, task.Destination, fmt, noAudio, forResolve, cmpMode, media, token.Token);
                        engine.Verify(task.Destination, fmt, noAudio, media, token.Token);
                        File.WriteAllText(report, json.Serialize(new { Success = true, File = task.Destination }));
                    } else if (task.Action == "extract") {
                        var extracted = task.Urls != null && task.Urls.Count > 0
                            ? Engine.ExtractUrls(task.Urls)
                            : Engine.ExtractUrls(task.Url);
                        File.WriteAllText(report, json.Serialize(new {
                            Success = true,
                            extracted.Urls,
                            extracted.DuplicatesSkipped,
                            extracted.PlaylistCount,
                            extracted.RejectedCount
                        }));
                    } else throw new ArgumentException("Unknown action");
                }
            } catch (OperationCanceledException) {
                File.WriteAllText(report, json.Serialize(new { Success = false, Cancelled = true }));
                Environment.ExitCode = 2;
            } catch (Exception ex) {
                File.WriteAllText(report, json.Serialize(new { Success = false, Error = ex.ToString() }));
                Environment.ExitCode = 1;
            }
        }

        static ExportFormat ParseFormat(string value, bool? explicitNoAudio, out bool noAudio)
        {
            noAudio = explicitNoAudio ?? false;
            switch ((value ?? "mp4").ToLowerInvariant()) {
                case "mp4": noAudio = explicitNoAudio ?? true; return ExportFormat.Mp4H264;
                case "mp4-audio": noAudio = false; return ExportFormat.Mp4H264;
                case "hevc": case "h265": return ExportFormat.Mp4Hevc;
                case "mkv": return ExportFormat.MkvCopy;
                case "prores": return ExportFormat.MovProRes;
                case "mov": noAudio = false; return ExportFormat.MovDnxhr;
                case "mov-silent": case "dnxhr": noAudio = explicitNoAudio ?? true; return ExportFormat.MovDnxhr;
                case "webm": return ExportFormat.WebmVp9;
                case "mp3": return ExportFormat.Mp3;
                case "m4a": case "aac": return ExportFormat.M4a;
                case "flac": return ExportFormat.Flac;
                case "wav": return ExportFormat.Wav;
                default: throw new ArgumentException("Unknown format: " + value);
            }
        }

        static CompressionMode ParseCompression(string value)
        {
            switch ((value ?? "none").Trim().ToLowerInvariant()) {
                case "": case "none": case "off": return CompressionMode.None;
                case "light": return CompressionMode.Light;
                case "balanced": return CompressionMode.Balanced;
                case "strong": return CompressionMode.Strong;
                case "max": case "maximum": return CompressionMode.Maximum;
                case "mb50": case "50mb": return CompressionMode.Target50Mb;
                case "mb25": case "25mb": return CompressionMode.Target25Mb;
                case "mb10": case "10mb": return CompressionMode.Target10Mb;
                case "ai720": case "ai720p": return CompressionMode.AiVision720p;
                case "ai480": case "ai480p": case "ai": return CompressionMode.AiVision480p;
                default: throw new ArgumentException("Unknown compression mode: " + value);
            }
        }

        static ChannelTabScope ParseChannelScope(string value)
        {
            switch ((value ?? "videos").Trim().ToLowerInvariant()) {
                case "": case "videos": return ChannelTabScope.VideosOnly;
                case "shorts": return ChannelTabScope.ShortsOnly;
                case "streams": case "live": return ChannelTabScope.StreamsOnly;
                case "all": return ChannelTabScope.All;
                default: return ChannelTabScope.VideosOnly;
            }
        }

        public sealed class TaskRequest
        {
            public string Action { get; set; }
            public string Source { get; set; }
            public string Destination { get; set; }
            public string Url { get; set; }
            public List<string> Urls { get; set; }
            public string Folder { get; set; }
            public string Format { get; set; }
            public bool? NoAudio { get; set; }
            public bool? ForResolve { get; set; }
            public string Compression { get; set; }
            public string ChannelScope { get; set; }
            public string CustomName { get; set; }
            public bool? ReplaceTitle { get; set; }
            public string Language { get; set; }
            public int Height { get; set; }
            public int CancelAfterMs { get; set; }
        }
    }

    internal sealed partial class MainWindow : Form
    {
        const int PresetSettingsVersion = 8;

        static readonly ExportFormat[] AudioFormatOrder = {
            ExportFormat.Mp3,
            ExportFormat.M4a,
            ExportFormat.Flac,
            ExportFormat.Wav
        };

        static readonly CompressionMode[] CompressionPresetOrder = {
            CompressionMode.Light,
            CompressionMode.Balanced,
            CompressionMode.Strong,
            CompressionMode.Maximum,
            CompressionMode.Target50Mb,
            CompressionMode.Target25Mb,
            CompressionMode.Target10Mb,
            CompressionMode.AiVision720p,
            CompressionMode.AiVision480p
        };

        readonly int linkRowHeight;
        readonly int previewRowHeight;

        readonly TableLayoutPanel layout;
        readonly RoundedCard linksCard;
        readonly TableLayoutPanel linksCardLayout;
        readonly Panel linksHost;
        readonly LinkPreviewStrip previewStrip;
        readonly List<LinkRow> linkRows = new List<LinkRow>();
        readonly System.Windows.Forms.Timer previewDebounceTimer;

        readonly Label subtitleLabel, linksTitle, channelScopeLabel, qualityTitle, formatTitle, compressTitle, compressMetaLabel, namingTitle, namingPreviewLabel, folderTitle, logTitle;
        readonly Label hint, status, percentLabel, footerLeft, footerRight;
        readonly PillBadge versionPill, linksBadge;
        readonly ModernSelect languageBox, channelScopeBox, quality, format, compressPreset;
        readonly ModernCheckBox noAudioBox, resolveBox, compressBox, replaceTitleBox;
        readonly RoundedInputFrame customNameFrame, folderFrame;
        readonly SmartUrlBox customNameInput;
        readonly TextBox folder;
        readonly ModernProgressBar bar;
        readonly TextBox messages;
        readonly ModernButton addLink, splitLinks, clearLinks, browse, reset, start, addQueueBtn, cancel, open, update, copyLog;
        readonly TableLayoutPanel actionGrid;
        readonly Panel queueDivider;
        readonly TableLayoutPanel queueHeader;
        readonly Label queueTitle;
        readonly ModernButton clearQueueBtn;
        readonly DownloadQueueView queueView;

        readonly ToolTip tips = new ToolTip { InitialDelay = 220, AutoPopDelay = 12000, ShowAlways = true };
        readonly string home = AppDomain.CurrentDomain.BaseDirectory.TrimEnd(Path.DirectorySeparatorChar);
        readonly string settingsPath;
        readonly string queuePath;
        readonly bool persistSettings;
        readonly bool autoStartQueueOnShown;
        readonly object logLock = new object(), progressLock = new object(), queueSaveLock = new object();
        readonly TaskbarProgress taskbar = new TaskbarProgress();

        readonly List<QueuedDownloadItem> downloadQueue = new List<QueuedDownloadItem>();
        QueuedDownloadItem activeQueueItem;
        CancellationTokenSource currentItemCts;
        bool isUpdatingEngine;
        CancellationTokenSource cancellation;
        CancellationTokenSource previewCts;
        List<LinkPreviewItem> activePreviews = new List<LinkPreviewItem>();
        EngineUpdateInfo engineUpdate = new EngineUpdateInfo { State = EngineUpdateState.Unknown };
        GpuEncoderKind detectedGpu = GpuEncoderKind.None;
        bool gpuDetected;
        bool checkingEngineUpdate;
        string lastFile;
        bool closeWhenDone;
        bool switchingFormats, showingAudio, updatingLanguage, updatingToggles, hasLogActivity;
        ExportFormat savedVideoModeFormat = ExportFormat.Mp4H264;
        ExportFormat savedAudioOnlyFormat = ExportFormat.Mp3;
        bool savedNoAudio = true;
        bool savedForResolve = true;
        bool savedCompressEnabled = false;
        CompressionMode savedCompressPreset = CompressionMode.Balanced;
        ChannelTabScope savedChannelScope = ChannelTabScope.VideosOnly;
        string baseLinksBadgeText = "";
        DateTime lastProgress;

        internal SmartUrlBox url { get { return linkRows[0].Input; } }
        static int S(int px) { return UiScale.S(px); }

        public MainWindow() : this(true, 0, false) { }
        internal MainWindow(bool loadSavedSettings) : this(loadSavedSettings, 0, false) { }
        internal MainWindow(bool loadSavedSettings, int simulatedDpiPercent) : this(loadSavedSettings, simulatedDpiPercent, false) { }
        internal MainWindow(bool loadSavedSettings, int simulatedDpiPercent, bool autoStartQueue)
        {
            persistSettings = loadSavedSettings;
            autoStartQueueOnShown = autoStartQueue;
            settingsPath = Path.Combine(home, "settings.json");
            queuePath = Path.Combine(home, "queue.json");
            LinkPreviewService.ToolsFolder = Path.Combine(home, "tools");
            Loc.SetLanguage(Loc.DefaultCode);

            AutoScaleMode = AutoScaleMode.None;
            UiScale.Initialize(this, simulatedDpiPercent);

            linkRowHeight = S(44);
            previewRowHeight = S(70);

            Font = UiScale.Font(9.5F);
            BackColor = Theme.Bg;
            ForeColor = Theme.TextPrimary;
            DoubleBuffered = true;
            AllowDrop = true;

            Rectangle workArea = Screen.PrimaryScreen != null && simulatedDpiPercent == 0
                ? Screen.PrimaryScreen.WorkingArea
                : new Rectangle(0, 0, S(1920), S(1280));
            int desiredW = Math.Min(S(968), Math.Max(S(860), workArea.Width - S(48)));
            int desiredH = Math.Min(S(1038), Math.Max(S(740), workArea.Height - S(32)));
            int minW = Math.Min(S(880), workArea.Width - S(60));
            int minH = Math.Min(S(800), workArea.Height - S(60));
            ClientSize = new Size(desiredW, desiredH);
            MinimumSize = new Size(minW, minH);
            StartPosition = FormStartPosition.CenterScreen;
            try { Icon = Icon.ExtractAssociatedIcon(Assembly.GetExecutingAssembly().Location); } catch { }

            linksHost = new Panel();
            previewStrip = new LinkPreviewStrip();
            customNameInput = new SmartUrlBox { Text = "", AccessibleName = "Custom file name or tag" };
            folder = new TextBox();
            bar = new ModernProgressBar();
            messages = new TextBox();

            previewDebounceTimer = new System.Windows.Forms.Timer { Interval = 200 };
            previewDebounceTimer.Tick += delegate {
                previewDebounceTimer.Stop();
                TriggerPreviewFetch();
            };

            // Root layout: Header, Links Card, Settings Card, Progress & Actions Card, Log Card, Footer
            layout = new TableLayoutPanel {
                Dock = DockStyle.Fill, Padding = new Padding(S(24), S(14), S(24), S(10)),
                ColumnCount = 1, RowCount = 10, BackColor = Theme.Bg
            };
            layout.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 100));
            int[] rowHeights = { S(62), S(8), S(148), S(8), S(312), S(8), S(110), S(8), 0, S(24) };
            for (int i = 0; i < rowHeights.Length; i++)
                layout.RowStyles.Add(new RowStyle(i == 8 ? SizeType.Percent : SizeType.Absolute, i == 8 ? 100 : rowHeights[i]));
            Controls.Add(layout);

            // ── Row 0: Header ──────────────────────────────────────────────────────────
            var header = new TableLayoutPanel {
                Dock = DockStyle.Fill, ColumnCount = 2, RowCount = 1, Margin = Padding.Empty, BackColor = Theme.Bg
            };
            header.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 100));
            header.ColumnStyles.Add(new ColumnStyle(SizeType.AutoSize));
            header.RowStyles.Add(new RowStyle(SizeType.Percent, 100));

            var brandPanel = new Panel { Dock = DockStyle.Fill, Margin = Padding.Empty, BackColor = Theme.Bg };
            var logo = new AppLogoBadge { Location = new Point(0, S(8)) };
            var titleLabel = new Label {
                Text = "YTDownload", Font = UiScale.Font(19.5F, FontStyle.Bold), UseMnemonic = false,
                ForeColor = Theme.TextPrimary, Location = new Point(S(58), S(2)), AutoSize = true, BackColor = Theme.Bg
            };
            versionPill = new PillBadge {
                Location = new Point(S(222), S(11)), Font = UiScale.Font(8F, FontStyle.Bold), Height = S(21)
            };
            versionPill.SetStyle("v3.4", Theme.SoftAccentBg, Theme.SoftAccentBorder, Theme.Accent);
            subtitleLabel = new Label {
                Font = UiScale.Font(9.5F), ForeColor = Theme.TextSecondary, UseMnemonic = false,
                Location = new Point(S(60), S(37)), AutoSize = true, BackColor = Theme.Bg
            };
            brandPanel.Controls.AddRange(new Control[] { logo, titleLabel, versionPill, subtitleLabel });
            brandPanel.Layout += delegate { versionPill.Left = titleLabel.Right + S(8); };

            languageBox = new ModernSelect {
                ShowGlobeIcon = true, Width = S(178), Height = S(38), Font = UiScale.Font(9.5F),
                Margin = new Padding(S(14), S(12), S(2), 0),
                AccessibleName = "Interface language"
            };
            languageBox.Items.AddRange(Loc.Languages);
            languageBox.SelectedIndex = 0;
            languageBox.SelectedIndexChanged += delegate {
                if (updatingLanguage || languageBox.SelectedIndex < 0) return;
                var picked = (LanguageOption)languageBox.SelectedItem;
                SetLanguageByCode(picked.Code, persistSettings);
            };
            header.Controls.Add(brandPanel, 0, 0);
            header.Controls.Add(languageBox, 1, 0);
            layout.Controls.Add(header, 0, 0);

            // ── Row 2: Links & Previews Card ───────────────────────────────────────────
            linksCard = new RoundedCard { Dock = DockStyle.Fill, Margin = Padding.Empty, Padding = new Padding(S(18), S(12), S(18), S(12)) };
            linksCardLayout = new TableLayoutPanel {
                Dock = DockStyle.Fill, ColumnCount = 1, RowCount = 4, Margin = Padding.Empty, BackColor = Theme.Card
            };
            linksCardLayout.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 100));
            linksCardLayout.RowStyles.Add(new RowStyle(SizeType.Absolute, S(26)));
            linksCardLayout.RowStyles.Add(new RowStyle(SizeType.Percent, 100));
            linksCardLayout.RowStyles.Add(new RowStyle(SizeType.Absolute, 0));
            linksCardLayout.RowStyles.Add(new RowStyle(SizeType.Absolute, S(34)));

            var linksHeader = new TableLayoutPanel {
                Dock = DockStyle.Fill, ColumnCount = 2, Margin = new Padding(0, 0, 0, S(2)), BackColor = Theme.Card
            };
            linksHeader.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 100));
            linksHeader.ColumnStyles.Add(new ColumnStyle(SizeType.AutoSize));
            linksTitle = SectionTitle();
            linksBadge = new PillBadge { Anchor = AnchorStyles.Right, Margin = Padding.Empty };
            linksHeader.Controls.Add(linksTitle, 0, 0);
            linksHeader.Controls.Add(linksBadge, 1, 0);
            linksCardLayout.Controls.Add(linksHeader, 0, 0);

            linksHost.Dock = DockStyle.Fill;
            linksHost.Margin = new Padding(0, S(4), 0, 0);
            linksHost.BackColor = Theme.Card;
            linksHost.AutoScroll = false;
            linksHost.HandleCreated += delegate { DwmHelper.ApplyDarkScrollbar(linksHost.Handle); };
            linksCardLayout.Controls.Add(linksHost, 0, 1);

            previewStrip.Dock = DockStyle.Fill;
            previewStrip.Margin = new Padding(0, S(4), 0, S(2));
            previewStrip.Visible = false;
            previewStrip.RemoveUrlRequested += RemoveSingleUrlFromInputs;
            linksCardLayout.Controls.Add(previewStrip, 0, 2);

            var linksBar = new TableLayoutPanel {
                Dock = DockStyle.Fill, ColumnCount = 5, Margin = new Padding(0, S(2), 0, 0), BackColor = Theme.Card
            };
            linksBar.ColumnStyles.Add(new ColumnStyle(SizeType.AutoSize));
            linksBar.ColumnStyles.Add(new ColumnStyle(SizeType.AutoSize));
            linksBar.ColumnStyles.Add(new ColumnStyle(SizeType.AutoSize));
            linksBar.ColumnStyles.Add(new ColumnStyle(SizeType.AutoSize));
            linksBar.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 100));

            addLink = MakeBtn(ButtonVariant.SoftAccent, S(148), S(30), true);
            addLink.Click += delegate { AddLinkRow("", true); };

            splitLinks = MakeBtn(ButtonVariant.Secondary, S(120), S(30), false);
            splitLinks.Click += delegate { SplitLinksAcrossRows(); };

            channelScopeLabel = new Label {
                AutoSize = true, Dock = DockStyle.Fill, TextAlign = ContentAlignment.MiddleLeft,
                Font = UiScale.Font(8.5F, FontStyle.Bold), ForeColor = Theme.TextSecondary,
                UseMnemonic = false, BackColor = Theme.Card, Margin = new Padding(S(6), 0, S(6), 0)
            };
            channelScopeBox = new ModernSelect {
                Width = S(162), Height = S(30), Font = UiScale.Font(9F),
                Margin = new Padding(0, 0, S(8), 0), AccessibleName = "YouTube channel filter"
            };
            channelScopeBox.SelectedIndexChanged += delegate {
                if (updatingLanguage || channelScopeBox.SelectedIndex < 0) return;
                savedChannelScope = (ChannelTabScope)Math.Min(3, Math.Max(0, channelScopeBox.SelectedIndex));
                RefreshLinksSummary();
                if (persistSettings) SaveSettings();
            };

            clearLinks = MakeBtn(ButtonVariant.Ghost, S(88), S(30), false);
            clearLinks.Anchor = AnchorStyles.Top | AnchorStyles.Right;
            clearLinks.Margin = Padding.Empty;
            clearLinks.Click += delegate { ClearAllLinks(); };

            linksBar.Controls.Add(addLink, 0, 0);
            linksBar.Controls.Add(splitLinks, 1, 0);
            linksBar.Controls.Add(channelScopeLabel, 2, 0);
            linksBar.Controls.Add(channelScopeBox, 3, 0);
            linksBar.Controls.Add(clearLinks, 4, 0);
            linksCardLayout.Controls.Add(linksBar, 0, 3);
            linksCard.Controls.Add(linksCardLayout);
            layout.Controls.Add(linksCard, 0, 2);

            AddLinkRow("", false);

            // ── Row 4: Export Settings, Smart Compression, File Naming & Save Location Card ──
            var settingsCard = new RoundedCard { Dock = DockStyle.Fill, Margin = Padding.Empty, Padding = new Padding(S(18), S(11), S(18), S(11)) };
            var settingsGrid = new TableLayoutPanel {
                Dock = DockStyle.Fill, ColumnCount = 1, RowCount = 12, Margin = Padding.Empty, BackColor = Theme.Card
            };
            settingsGrid.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 100));
            settingsGrid.RowStyles.Add(new RowStyle(SizeType.Absolute, S(18))); // 0: Quality / Format labels
            settingsGrid.RowStyles.Add(new RowStyle(SizeType.Absolute, S(39))); // 1: Quality | Format | No audio | Resolve
            settingsGrid.RowStyles.Add(new RowStyle(SizeType.Absolute, S(24))); // 2: Format hint
            settingsGrid.RowStyles.Add(new RowStyle(SizeType.Absolute, S(9)));  // 3: Divider 1
            settingsGrid.RowStyles.Add(new RowStyle(SizeType.Absolute, S(18))); // 4: Smart Compression header + GPU / Est. size
            settingsGrid.RowStyles.Add(new RowStyle(SizeType.Absolute, S(37))); // 5: Compress checkbox + Compression preset select
            settingsGrid.RowStyles.Add(new RowStyle(SizeType.Absolute, S(9)));  // 6: Divider 2
            settingsGrid.RowStyles.Add(new RowStyle(SizeType.Absolute, S(18))); // 7: File Naming header + preview example
            settingsGrid.RowStyles.Add(new RowStyle(SizeType.Absolute, S(36))); // 8: Custom name input + Replace title
            settingsGrid.RowStyles.Add(new RowStyle(SizeType.Absolute, S(9)));  // 9: Divider 3
            settingsGrid.RowStyles.Add(new RowStyle(SizeType.Absolute, S(18))); // 10: Save Location header
            settingsGrid.RowStyles.Add(new RowStyle(SizeType.Absolute, S(43))); // 11: Folder input + Browse + Default

            // Sub-row 0 & 1: Quality (42%) | Export Format (58%) | No audio (AutoSize) | Resolve (AutoSize)
            var choiceLabels = new TableLayoutPanel { Dock = DockStyle.Fill, ColumnCount = 3, Margin = Padding.Empty, BackColor = Theme.Card };
            choiceLabels.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 42));
            choiceLabels.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 58));
            choiceLabels.ColumnStyles.Add(new ColumnStyle(SizeType.AutoSize));
            qualityTitle = SectionTitle();
            formatTitle = SectionTitle();
            var spacerToggles = new Label { AutoSize = false, Width = 1, Dock = DockStyle.Fill, BackColor = Theme.Card };
            choiceLabels.Controls.Add(qualityTitle, 0, 0);
            choiceLabels.Controls.Add(formatTitle, 1, 0);
            choiceLabels.Controls.Add(spacerToggles, 2, 0);
            settingsGrid.Controls.Add(choiceLabels, 0, 0);

            quality = new ModernSelect { Dock = DockStyle.Fill, Height = S(36), Margin = new Padding(0, S(2), S(12), 0), AccessibleName = "Video quality" };
            format = new ModernSelect { Dock = DockStyle.Fill, Height = S(36), Margin = new Padding(0, S(2), S(10), 0), AccessibleName = "Export format" };
            noAudioBox = new ModernCheckBox {
                Checked = true, Height = S(36), Margin = new Padding(0, S(2), S(8), 0), AccessibleName = "No audio"
            };
            resolveBox = new ModernCheckBox {
                Checked = true, Height = S(36), Margin = new Padding(0, S(2), 0, 0), AccessibleName = "DaVinci Resolve compatibility"
            };
            Action syncTogglesSpacer = delegate { spacerToggles.Width = noAudioBox.Width + resolveBox.Width + S(18); };
            noAudioBox.SizeChanged += delegate { syncTogglesSpacer(); };
            resolveBox.SizeChanged += delegate { syncTogglesSpacer(); };

            quality.SelectedIndexChanged += delegate {
                if (updatingLanguage) return;
                RefreshFormats();
                UpdatePreviewQualityContext();
                if (persistSettings) SaveSettings();
            };
            format.SelectedIndexChanged += delegate {
                if (updatingLanguage || switchingFormats || format.SelectedIndex < 0) return;
                var picked = ((FormatOption)format.SelectedItem).Format;
                if (showingAudio) savedAudioOnlyFormat = picked;
                else savedVideoModeFormat = picked;
                SyncFormatTogglesState();
                UpdateHint();
                UpdateNamingPreview();
                UpdatePreviewQualityContext();
                if (persistSettings) SaveSettings();
            };
            noAudioBox.CheckedChanged += delegate {
                if (updatingLanguage || updatingToggles) return;
                if (!Engine.IsAudio(SelectedFormat)) savedNoAudio = noAudioBox.Checked;
                UpdateHint();
                UpdatePreviewQualityContext();
                if (persistSettings) SaveSettings();
            };
            resolveBox.CheckedChanged += delegate {
                if (updatingLanguage || updatingToggles) return;
                savedForResolve = resolveBox.Checked;
                RebuildFormatDropdownPreservingSelection();
                UpdateHint();
                UpdateNamingPreview();
                if (persistSettings) SaveSettings();
            };

            var choiceRow = new TableLayoutPanel { Dock = DockStyle.Fill, ColumnCount = 4, Margin = Padding.Empty, BackColor = Theme.Card };
            choiceRow.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 42));
            choiceRow.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 58));
            choiceRow.ColumnStyles.Add(new ColumnStyle(SizeType.AutoSize));
            choiceRow.ColumnStyles.Add(new ColumnStyle(SizeType.AutoSize));
            choiceRow.Controls.Add(quality, 0, 0);
            choiceRow.Controls.Add(format, 1, 0);
            choiceRow.Controls.Add(noAudioBox, 2, 0);
            choiceRow.Controls.Add(resolveBox, 3, 0);
            settingsGrid.Controls.Add(choiceRow, 0, 1);

            hint = new Label {
                Dock = DockStyle.Fill, ForeColor = Theme.TextSecondary, Font = UiScale.Font(8.6F),
                UseMnemonic = false, Padding = new Padding(0, S(3), 0, 0), BackColor = Theme.Card
            };
            settingsGrid.Controls.Add(hint, 0, 2);

            settingsGrid.Controls.Add(MakeDivider(), 0, 3);

            // Sub-row 4 & 5: Smart Compression toggle + strength/AI preset + GPU / Est. size indicator
            var compressHeader = new TableLayoutPanel { Dock = DockStyle.Fill, ColumnCount = 2, Margin = Padding.Empty, BackColor = Theme.Card };
            compressHeader.ColumnStyles.Add(new ColumnStyle(SizeType.AutoSize));
            compressHeader.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 100));
            compressTitle = SectionTitle();
            compressTitle.AutoSize = true;
            compressMetaLabel = new Label {
                Dock = DockStyle.Fill, Margin = new Padding(S(12), 0, 0, 0), BackColor = Theme.Card, UseMnemonic = false,
                Font = UiScale.Font(8.3F, FontStyle.Bold), ForeColor = Theme.TextSecondary, TextAlign = ContentAlignment.MiddleRight, AutoEllipsis = true
            };
            compressHeader.Controls.Add(compressTitle, 0, 0);
            compressHeader.Controls.Add(compressMetaLabel, 1, 0);
            settingsGrid.Controls.Add(compressHeader, 0, 4);

            compressBox = new ModernCheckBox {
                Checked = false, Height = S(34), Margin = new Padding(0, S(2), S(10), 0), AccessibleName = "Enable video compression"
            };
            compressPreset = new ModernSelect {
                Dock = DockStyle.Fill, Height = S(34), Margin = new Padding(0, S(2), 0, 0), AccessibleName = "Compression strength or AI preset"
            };
            compressBox.CheckedChanged += delegate {
                if (updatingLanguage || updatingToggles) return;
                savedCompressEnabled = compressBox.Checked;
                SyncFormatTogglesState();
                UpdatePreviewQualityContext();
                if (persistSettings) SaveSettings();
            };
            compressPreset.SelectedIndexChanged += delegate {
                if (updatingLanguage || compressPreset.SelectedIndex < 0) return;
                savedCompressPreset = CompressionPresetOrder[Math.Min(CompressionPresetOrder.Length - 1, compressPreset.SelectedIndex)];
                UpdatePreviewQualityContext();
                if (persistSettings) SaveSettings();
            };
            var compressRow = new TableLayoutPanel { Dock = DockStyle.Fill, ColumnCount = 2, Margin = Padding.Empty, BackColor = Theme.Card };
            compressRow.ColumnStyles.Add(new ColumnStyle(SizeType.AutoSize));
            compressRow.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 100));
            compressRow.Controls.Add(compressBox, 0, 0);
            compressRow.Controls.Add(compressPreset, 1, 0);
            settingsGrid.Controls.Add(compressRow, 0, 5);

            settingsGrid.Controls.Add(MakeDivider(), 0, 6);

            // Sub-row 7 & 8: File Naming + live example + Replace title checkbox
            var namingHeader = new TableLayoutPanel { Dock = DockStyle.Fill, ColumnCount = 2, Margin = Padding.Empty, BackColor = Theme.Card };
            namingHeader.ColumnStyles.Add(new ColumnStyle(SizeType.AutoSize));
            namingHeader.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 100));
            namingTitle = SectionTitle();
            namingTitle.AutoSize = true;
            namingPreviewLabel = new Label {
                Dock = DockStyle.Fill, Margin = new Padding(S(12), 0, 0, 0), BackColor = Theme.Card, UseMnemonic = false,
                Font = UiScale.Font(8.3F), ForeColor = Theme.TextSecondary, TextAlign = ContentAlignment.MiddleRight, AutoEllipsis = true
            };
            namingHeader.Controls.Add(namingTitle, 0, 0);
            namingHeader.Controls.Add(namingPreviewLabel, 1, 0);
            settingsGrid.Controls.Add(namingHeader, 0, 7);

            customNameFrame = new RoundedInputFrame(customNameInput) { Dock = DockStyle.Fill, Height = S(34), Margin = new Padding(0, S(2), S(10), 0) };
            replaceTitleBox = new ModernCheckBox {
                Checked = false, Height = S(34), Margin = new Padding(0, S(2), 0, 0), AccessibleName = "Replace title and number sequentially"
            };
            customNameInput.TextChanged += delegate {
                UpdateNamingPreview();
                if (!updatingLanguage && persistSettings) SaveSettings();
            };
            replaceTitleBox.CheckedChanged += delegate {
                UpdateNamingPreview();
                if (!updatingLanguage && !updatingToggles && persistSettings) SaveSettings();
            };
            var namingRow = new TableLayoutPanel { Dock = DockStyle.Fill, ColumnCount = 2, Margin = Padding.Empty, BackColor = Theme.Card };
            namingRow.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 100));
            namingRow.ColumnStyles.Add(new ColumnStyle(SizeType.AutoSize));
            namingRow.Controls.Add(customNameFrame, 0, 0);
            namingRow.Controls.Add(replaceTitleBox, 1, 0);
            settingsGrid.Controls.Add(namingRow, 0, 8);

            settingsGrid.Controls.Add(MakeDivider(), 0, 9);

            // Sub-row 10 & 11: Save Location (taller & high-contrast action buttons)
            folderTitle = SectionTitle();
            settingsGrid.Controls.Add(folderTitle, 0, 10);

            folder.Text = home;
            folder.AccessibleName = "Save folder";
            folderFrame = new RoundedInputFrame(folder) { Dock = DockStyle.Fill, Height = S(40), Margin = new Padding(0, S(2), S(10), 0) };
            browse = MakeBtn(ButtonVariant.HighContrastAccent, S(138), S(40), true);
            browse.CornerRadius = 9;
            browse.DrawFolderIcon = true;
            browse.Font = UiScale.Font(9.5F, FontStyle.Bold);
            browse.Margin = new Padding(0, S(2), S(8), 0);
            reset = MakeBtn(ButtonVariant.HighContrastNeutral, S(124), S(40), true);
            reset.CornerRadius = 9;
            reset.Font = UiScale.Font(9.5F, FontStyle.Bold);
            reset.Margin = new Padding(0, S(2), 0, 0);
            reset.Click += delegate { folder.Text = home; queueView.SetItems(downloadQueue, CurrentMainFolderPath()); if (persistSettings) SaveSettings(); };
            browse.Click += delegate {
                string picked = PickFolderDialog(folder.Text);
                if (picked != null) {
                    folder.Text = picked;
                    queueView.SetItems(downloadQueue, CurrentMainFolderPath());
                    if (persistSettings) SaveSettings();
                }
            };
            folder.TextChanged += delegate {
                if (queueView != null) queueView.SetItems(downloadQueue, CurrentMainFolderPath());
            };
            var folderRow = new TableLayoutPanel { Dock = DockStyle.Fill, ColumnCount = 3, Margin = Padding.Empty, BackColor = Theme.Card };
            folderRow.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 100));
            folderRow.ColumnStyles.Add(new ColumnStyle(SizeType.AutoSize));
            folderRow.ColumnStyles.Add(new ColumnStyle(SizeType.AutoSize));
            folderRow.Controls.Add(folderFrame, 0, 0);
            folderRow.Controls.Add(browse, 1, 0);
            folderRow.Controls.Add(reset, 2, 0);
            settingsGrid.Controls.Add(folderRow, 0, 11);

            settingsCard.Controls.Add(settingsGrid);
            layout.Controls.Add(settingsCard, 0, 4);

            // ── Row 6: Progress, Controls & Live Download Queue Card ───────────────────
            var actionCard = new RoundedCard { Dock = DockStyle.Fill, Margin = Padding.Empty, Padding = new Padding(S(18), S(11), S(18), S(12)) };
            actionGrid = new TableLayoutPanel {
                Dock = DockStyle.Fill, ColumnCount = 1, RowCount = 6, Margin = Padding.Empty, BackColor = Theme.Card
            };
            actionGrid.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 100));
            actionGrid.RowStyles.Add(new RowStyle(SizeType.Absolute, S(22))); // 0: Status + %
            actionGrid.RowStyles.Add(new RowStyle(SizeType.Absolute, S(18))); // 1: Progress bar
            actionGrid.RowStyles.Add(new RowStyle(SizeType.Absolute, S(43))); // 2: Action buttons
            actionGrid.RowStyles.Add(new RowStyle(SizeType.Absolute, 0));     // 3: Queue divider
            actionGrid.RowStyles.Add(new RowStyle(SizeType.Absolute, 0));     // 4: Queue header
            actionGrid.RowStyles.Add(new RowStyle(SizeType.Percent, 100));    // 5: Queue list

            var statusRow = new TableLayoutPanel { Dock = DockStyle.Fill, ColumnCount = 2, Margin = Padding.Empty, BackColor = Theme.Card };
            statusRow.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 100));
            statusRow.ColumnStyles.Add(new ColumnStyle(SizeType.Absolute, S(64)));
            status = new Label {
                Dock = DockStyle.Fill, ForeColor = Theme.Accent, Font = UiScale.Font(9.5F, FontStyle.Bold),
                AutoEllipsis = true, UseMnemonic = false, BackColor = Theme.Card, TextAlign = ContentAlignment.MiddleLeft
            };
            percentLabel = new Label {
                Dock = DockStyle.Fill, ForeColor = Theme.TextMuted, Font = UiScale.Font(9F, FontStyle.Bold),
                BackColor = Theme.Card, TextAlign = ContentAlignment.MiddleRight, Text = ""
            };
            statusRow.Controls.Add(status, 0, 0);
            statusRow.Controls.Add(percentLabel, 1, 0);
            actionGrid.Controls.Add(statusRow, 0, 0);

            bar.Dock = DockStyle.Fill;
            bar.Margin = new Padding(0, S(4), 0, S(6));
            actionGrid.Controls.Add(bar, 0, 1);

            var btnRow = new TableLayoutPanel { Dock = DockStyle.Fill, ColumnCount = 5, Margin = new Padding(0, S(3), 0, 0), BackColor = Theme.Card };
            btnRow.ColumnStyles.Add(new ColumnStyle(SizeType.AutoSize));
            btnRow.ColumnStyles.Add(new ColumnStyle(SizeType.AutoSize));
            btnRow.ColumnStyles.Add(new ColumnStyle(SizeType.AutoSize));
            btnRow.ColumnStyles.Add(new ColumnStyle(SizeType.AutoSize));
            btnRow.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 100));

            start = MakeBtn(ButtonVariant.Primary, S(162), S(38), true);
            start.CornerRadius = 9;
            start.DrawDownloadIcon = true;
            addQueueBtn = MakeBtn(ButtonVariant.SoftAccent, S(148), S(38), true);
            addQueueBtn.CornerRadius = 9;
            cancel = MakeBtn(ButtonVariant.Secondary, S(98), S(38), false);
            cancel.CornerRadius = 9;
            cancel.Enabled = false;
            open = MakeBtn(ButtonVariant.Secondary, S(132), S(38), false);
            open.CornerRadius = 9;
            update = MakeBtn(ButtonVariant.Secondary, S(148), S(38), false);
            update.CornerRadius = 9;
            update.DrawCheckWhenMuted = true;
            update.Anchor = AnchorStyles.Top | AnchorStyles.Right;
            update.Margin = Padding.Empty;

            btnRow.Controls.Add(start, 0, 0);
            btnRow.Controls.Add(addQueueBtn, 1, 0);
            btnRow.Controls.Add(cancel, 2, 0);
            btnRow.Controls.Add(open, 3, 0);
            btnRow.Controls.Add(update, 4, 0);
            actionGrid.Controls.Add(btnRow, 0, 2);

            queueDivider = MakeDivider();
            queueDivider.Visible = false;
            actionGrid.Controls.Add(queueDivider, 0, 3);

            queueHeader = new TableLayoutPanel {
                Dock = DockStyle.Fill, ColumnCount = 2, Margin = Padding.Empty, BackColor = Theme.Card, Visible = false
            };
            queueHeader.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 100));
            queueHeader.ColumnStyles.Add(new ColumnStyle(SizeType.AutoSize));
            queueTitle = SectionTitle();
            clearQueueBtn = MakeBtn(ButtonVariant.Ghost, S(120), S(22), false);
            clearQueueBtn.Font = UiScale.Font(8.2F);
            clearQueueBtn.Margin = Padding.Empty;
            clearQueueBtn.Click += delegate { ClearNonActiveQueueItems(); };
            queueHeader.Controls.Add(queueTitle, 0, 0);
            queueHeader.Controls.Add(clearQueueBtn, 1, 0);
            actionGrid.Controls.Add(queueHeader, 0, 4);

            queueView = new DownloadQueueView { Dock = DockStyle.Fill, Margin = new Padding(0, S(2), 0, 0), Visible = false };
            queueView.QualityClicked += OnQueueItemQualityClicked;
            queueView.FolderClicked += OnQueueItemFolderClicked;
            queueView.RemoveClicked += OnQueueItemRemoveClicked;
            queueView.RetryClicked += OnQueueItemRetryClicked;
            actionGrid.Controls.Add(queueView, 0, 5);

            start.Click += async delegate { await StartOrResumeQueue(); };
            addQueueBtn.Click += delegate { EnqueueFromAllRowsWithFeedback(); };
            cancel.Click += delegate { CancelWork(); };
            open.Click += delegate { OpenFolder(); };
            update.Click += async delegate { await UpdateEngine(); };

            actionCard.Controls.Add(actionGrid);
            layout.Controls.Add(actionCard, 0, 6);

            // ── Row 8: Activity Log Card ───────────────────────────────────────────────
            var logCard = new RoundedCard { Dock = DockStyle.Fill, Margin = Padding.Empty, Padding = new Padding(S(18), S(11), S(18), S(12)) };
            var logGrid = new TableLayoutPanel {
                Dock = DockStyle.Fill, ColumnCount = 1, RowCount = 2, Margin = Padding.Empty, BackColor = Theme.Card
            };
            logGrid.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 100));
            logGrid.RowStyles.Add(new RowStyle(SizeType.Absolute, S(26)));
            logGrid.RowStyles.Add(new RowStyle(SizeType.Percent, 100));

            var logHeader = new TableLayoutPanel { Dock = DockStyle.Fill, ColumnCount = 2, Margin = Padding.Empty, BackColor = Theme.Card };
            logHeader.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 100));
            logHeader.ColumnStyles.Add(new ColumnStyle(SizeType.AutoSize));
            logTitle = SectionTitle();
            copyLog = MakeBtn(ButtonVariant.Ghost, S(104), S(24), false);
            copyLog.Font = UiScale.Font(8.5F);
            copyLog.Margin = Padding.Empty;
            copyLog.Click += delegate { CopyActivityLog(); };
            logHeader.Controls.Add(logTitle, 0, 0);
            logHeader.Controls.Add(copyLog, 1, 0);
            logGrid.Controls.Add(logHeader, 0, 0);

            var logWell = new RoundedCard {
                Dock = DockStyle.Fill, Margin = new Padding(0, S(4), 0, 0), Padding = new Padding(S(10), S(8), S(6), S(8)),
                CornerRadius = 8, FillColor = Theme.InputBg, BorderColor = Theme.Divider
            };
            messages.ReadOnly = true;
            messages.Dock = DockStyle.Fill;
            messages.BackColor = Theme.InputBg;
            messages.ForeColor = Theme.TextSecondary;
            messages.BorderStyle = BorderStyle.None;
            messages.Font = UiScale.MonoFont(9F);
            messages.Multiline = true;
            messages.ScrollBars = ScrollBars.Vertical;
            messages.HandleCreated += delegate { DwmHelper.ApplyDarkScrollbar(messages.Handle); };
            logWell.Controls.Add(messages);
            logGrid.Controls.Add(logWell, 0, 1);

            logCard.Controls.Add(logGrid);
            layout.Controls.Add(logCard, 0, 8);

            // ── Row 9: Footer ──────────────────────────────────────────────────────────
            var footer = new TableLayoutPanel {
                Dock = DockStyle.Fill, ColumnCount = 2, Margin = new Padding(S(2), S(2), S(2), 0), BackColor = Theme.Bg
            };
            footer.ColumnStyles.Add(new ColumnStyle(SizeType.AutoSize));
            footer.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 100));
            footerLeft = new Label {
                AutoSize = true, ForeColor = Theme.TextMuted, Font = UiScale.Font(8.2F), UseMnemonic = false,
                Dock = DockStyle.Fill, TextAlign = ContentAlignment.MiddleLeft, BackColor = Theme.Bg
            };
            footerRight = new Label {
                Dock = DockStyle.Fill, ForeColor = Theme.TextMuted, Font = UiScale.Font(8.2F), UseMnemonic = false,
                TextAlign = ContentAlignment.MiddleRight, BackColor = Theme.Bg
            };
            footer.Controls.Add(footerLeft, 0, 0);
            footer.Controls.Add(footerRight, 1, 0);
            layout.Controls.Add(footer, 0, 9);

            // Initialize defaults: High 1080p, MP4 (H.264), No audio = true, Resolve = true, CustomName = "downloaded"
            PopulateLocalizedOptions(1);
            AcceptButton = start;
            if (loadSavedSettings) {
                LoadSettings();
                LoadQueueState();
            }
            ApplyLocalizedText();
            UpdatePreviewQualityContext();
            RefreshLinksSummary();
            SyncQueueLayout();
            Shown += async delegate {
                BeginBackgroundEngineCheck();
                BeginBackgroundGpuProbe();
                if (autoStartQueueOnShown && downloadQueue.Any(q => q.State == QueueItemState.Pending)) {
                    await Task.Delay(250);
                    if (!IsDisposed && cancellation == null && !isUpdatingEngine)
                        await StartOrResumeQueue();
                }
            };

            Resize += delegate { SyncQueueLayout(); };

            DragEnter += delegate(object sender, DragEventArgs e) {
                if (!isUpdatingEngine && e.Data != null &&
                    (e.Data.GetDataPresent(DataFormats.UnicodeText) || e.Data.GetDataPresent(DataFormats.Text)))
                    e.Effect = DragDropEffects.Copy;
                else
                    e.Effect = DragDropEffects.None;
            };
            DragDrop += delegate(object sender, DragEventArgs e) {
                if (isUpdatingEngine || e.Data == null) return;
                string dropped = e.Data.GetDataPresent(DataFormats.UnicodeText)
                    ? e.Data.GetData(DataFormats.UnicodeText) as string
                    : e.Data.GetData(DataFormats.Text) as string;
                if (String.IsNullOrWhiteSpace(dropped)) return;
                var emptyRow = linkRows.FirstOrDefault(r => String.IsNullOrWhiteSpace(r.Input.Text));
                if (emptyRow != null) emptyRow.Input.PasteNormalized(dropped, true);
                else AddLinkRow(SmartUrlBox.NormalizePastedText(dropped), true);
            };
            FormClosing += delegate(object sender, FormClosingEventArgs e) {
                if (cancellation != null) { e.Cancel = true; closeWhenDone = true; CancelWork(); return; }
                previewDebounceTimer.Stop();
                if (previewCts != null) { try { previewCts.Cancel(); previewCts.Dispose(); } catch { } previewCts = null; }
                if (persistSettings) {
                    SaveSettings();
                    SaveQueueState();
                }
            };
        }

        static Panel MakeDivider()
        {
            var p = new Panel { Dock = DockStyle.Fill, Margin = Padding.Empty, BackColor = Theme.Card };
            p.Paint += delegate(object s, PaintEventArgs e) {
                using (var pen = new Pen(Theme.Divider, 1F)) e.Graphics.DrawLine(pen, 0, S(5), p.Width, S(5));
            };
            return p;
        }

        protected override void OnHandleCreated(EventArgs e)
        {
            base.OnHandleCreated(e);
            DwmHelper.ApplyDarkTitleBar(Handle);
        }

        CompressionMode ActiveCompressionMode
        {
            get {
                bool isAud = (quality.SelectedIndex == 4) || (format.SelectedItem != null && Engine.IsAudio(SelectedFormat));
                return (!isAud && savedCompressEnabled) ? savedCompressPreset : CompressionMode.None;
            }
        }

        void UpdatePreviewQualityContext()
        {
            if (quality == null || format == null || previewStrip == null) return;
            int qIdx = quality.SelectedIndex >= 0 ? quality.SelectedIndex : 1;
            int cap = new[] { 0, 1080, 720, 480, 0 }[Math.Min(4, qIdx)];
            ExportFormat fmt = format.SelectedItem != null ? SelectedFormat : ExportFormat.Mp4H264;
            bool effNoAudio = !Engine.IsAudio(fmt) && savedNoAudio;
            previewStrip.SetExportContext(cap, fmt, effNoAudio, ActiveCompressionMode);
            UpdateEstimatedSizeSummary();
        }

        internal void UpdateEstimatedSizeSummary()
        {
            if (quality == null || format == null || compressMetaLabel == null) return;
            int qIdx = quality.SelectedIndex >= 0 ? quality.SelectedIndex : 1;
            int cap = new[] { 0, 1080, 720, 480, 0 }[Math.Min(4, qIdx)];
            ExportFormat fmt = format.SelectedItem != null ? SelectedFormat : ExportFormat.Mp4H264;
            bool effNoAudio = !Engine.IsAudio(fmt) && savedNoAudio;
            CompressionMode cmp = ActiveCompressionMode;

            long totalBytes = 0;
            int totalChannelVideos = 0;
            for (int i = 0; i < activePreviews.Count; i++) {
                totalBytes += activePreviews[i].EstimateBytes(cap, fmt, effNoAudio, cmp);
                if (activePreviews[i].IsPlaylist && activePreviews[i].PlaylistCount > 0)
                    totalChannelVideos += activePreviews[i].PlaylistCount;
            }

            string gpuText = gpuDetected ? Engine.GpuDisplayLabel(detectedGpu) : "GPU / FFmpeg";
            string estFormatted = SizeEstimator.FormatBytes(totalBytes);
            if (estFormatted.Length > 0) {
                compressMetaLabel.Text = Loc.F("cmp.meta_est", gpuText, estFormatted);
                compressMetaLabel.ForeColor = cmp != CompressionMode.None ? Theme.SuccessText : Theme.Accent;
            } else {
                compressMetaLabel.Text = Loc.F("cmp.meta_gpu", gpuText);
                compressMetaLabel.ForeColor = Theme.TextSecondary;
            }

            if (activePreviews.Count > 0 && baseLinksBadgeText.Length > 0) {
                string badge = baseLinksBadgeText;
                if (activePreviews.Count == 1 && activePreviews[0].IsChannel && totalChannelVideos > 0) {
                    badge += " · " + Loc.VideoCountLabel(totalChannelVideos);
                }
                if (estFormatted.Length > 0) {
                    badge += Loc.F("est.badge_suffix", estFormatted);
                }
                linksBadge.SetStyle(badge, Theme.SuccessBg, Theme.SuccessBorder, Theme.SuccessText);
            }
        }

        void BeginBackgroundGpuProbe()
        {
            Task.Run(delegate {
                GpuEncoderKind kind = Engine.ProbeBestGpuEncoder(Path.Combine(home, "tools"));
                Ui(delegate {
                    detectedGpu = kind;
                    gpuDetected = true;
                    UpdateEstimatedSizeSummary();
                });
            });
        }

        internal void SetFolderDisplayText(string path)
        {
            folder.Text = path ?? home;
        }

        void UpdateNamingPreview()
        {
            string ext = format.SelectedItem != null ? Engine.ExtensionFor(SelectedFormat) : ".mp4";
            string tag = Engine.SafeCustomTag(customNameInput.Text);
            string desiredPlaceholder = replaceTitleBox.Checked ? Loc.T("naming.placeholder_replace") : Loc.T("naming.placeholder");
            if (customNameInput.Placeholder != desiredPlaceholder)
                customNameInput.Placeholder = desiredPlaceholder;

            if (replaceTitleBox.Checked) {
                string baseName = tag.Length > 0 ? tag : "video";
                namingPreviewLabel.Text = Loc.F("naming.preview_replace", baseName, ext);
                namingPreviewLabel.ForeColor = Theme.Accent;
            } else if (tag.Length > 0) {
                namingPreviewLabel.Text = Loc.F("naming.preview_append", tag, ext);
                namingPreviewLabel.ForeColor = Theme.TextSecondary;
            } else {
                namingPreviewLabel.Text = Loc.F("naming.preview_original", ext);
                namingPreviewLabel.ForeColor = Theme.TextMuted;
            }
        }

        void BeginBackgroundEngineCheck()
        {
            if (checkingEngineUpdate) return;
            checkingEngineUpdate = true;
            RefreshUpdateButtonAppearance();
            Task.Run(delegate {
                EngineUpdateInfo info;
                using (var cts = new CancellationTokenSource(7000)) {
                    info = NewEngine().CheckUpdateStatus(cts.Token);
                }
                Ui(delegate {
                    checkingEngineUpdate = false;
                    engineUpdate = info;
                    RefreshUpdateButtonAppearance();
                });
            });
        }

        void RefreshUpdateButtonAppearance()
        {
            update.Text = Loc.T("btn.update");
            if (checkingEngineUpdate) {
                update.Variant = ButtonVariant.Secondary;
                update.VisualMuted = true;
                tips.SetToolTip(update, Loc.T("tip.update_checking"));
            } else if (engineUpdate.State == EngineUpdateState.UpToDate) {
                update.Variant = ButtonVariant.Secondary;
                update.VisualMuted = true;
                string tipText = !String.IsNullOrEmpty(engineUpdate.LocalVersion)
                    ? Loc.F("tip.update_uptodate", engineUpdate.LocalVersion)
                    : Loc.T("tip.update_uptodate_short");
                tips.SetToolTip(update, tipText);
            } else if (engineUpdate.State == EngineUpdateState.UpdateAvailable) {
                update.Variant = ButtonVariant.SoftAccent;
                update.VisualMuted = false;
                tips.SetToolTip(update, Loc.F("tip.update_available", engineUpdate.LocalVersion, engineUpdate.RemoteVersion));
            } else {
                update.Variant = ButtonVariant.Secondary;
                update.VisualMuted = false;
                tips.SetToolTip(update, Loc.T("tip.update_manual"));
            }
            update.Width = MeasureButtonWidth(update, S(148)) + (update.VisualMuted ? S(16) : 0);
        }

        static Label SectionTitle()
        {
            return new Label {
                Dock = DockStyle.Fill, Margin = Padding.Empty, BackColor = Theme.Card, UseMnemonic = false,
                Font = UiScale.Font(8.2F, FontStyle.Bold), ForeColor = Theme.TextMuted,
                TextAlign = ContentAlignment.MiddleLeft, AutoSize = false
            };
        }

        static ModernButton MakeBtn(ButtonVariant variant, int width, int height, bool bold)
        {
            return new ModernButton {
                Variant = variant, Width = width, Height = height,
                Font = UiScale.Font(9.2F, bold ? FontStyle.Bold : FontStyle.Regular),
                Margin = new Padding(0, 0, S(10), 0)
            };
        }

        static FormatOption[] BuildVideoModeFormats(bool resolveCompatibleOnly)
        {
            if (resolveCompatibleOnly) {
                return new[] {
                    new FormatOption(ExportFormat.Mp4H264, Loc.T("fmt.mp4_h264")),
                    new FormatOption(ExportFormat.Mp4Hevc, Loc.T("fmt.mp4_hevc")),
                    new FormatOption(ExportFormat.MovProRes, Loc.T("fmt.mov_prores")),
                    new FormatOption(ExportFormat.MovDnxhr, Loc.T("fmt.mov_dnxhr")),
                    new FormatOption(ExportFormat.Mp3, Loc.T("fmt.mp3")),
                    new FormatOption(ExportFormat.M4a, Loc.T("fmt.m4a")),
                    new FormatOption(ExportFormat.Flac, Loc.T("fmt.flac")),
                    new FormatOption(ExportFormat.Wav, Loc.T("fmt.wav"))
                };
            }
            return new[] {
                new FormatOption(ExportFormat.Mp4H264, Loc.T("fmt.mp4_h264")),
                new FormatOption(ExportFormat.Mp4Hevc, Loc.T("fmt.mp4_hevc")),
                new FormatOption(ExportFormat.MkvCopy, Loc.T("fmt.mkv_copy")),
                new FormatOption(ExportFormat.MovProRes, Loc.T("fmt.mov_prores")),
                new FormatOption(ExportFormat.MovDnxhr, Loc.T("fmt.mov_dnxhr")),
                new FormatOption(ExportFormat.WebmVp9, Loc.T("fmt.webm_vp9")),
                new FormatOption(ExportFormat.Mp3, Loc.T("fmt.mp3")),
                new FormatOption(ExportFormat.M4a, Loc.T("fmt.m4a")),
                new FormatOption(ExportFormat.Flac, Loc.T("fmt.flac")),
                new FormatOption(ExportFormat.Wav, Loc.T("fmt.wav"))
            };
        }

        static FormatOption[] BuildAudioOnlyFormats()
        {
            return new[] {
                new FormatOption(ExportFormat.Mp3, Loc.T("fmt.mp3")),
                new FormatOption(ExportFormat.M4a, Loc.T("fmt.m4a")),
                new FormatOption(ExportFormat.Flac, Loc.T("fmt.flac")),
                new FormatOption(ExportFormat.Wav, Loc.T("fmt.wav"))
            };
        }

        void PopulateLocalizedOptions(int selectedQuality)
        {
            updatingLanguage = true;
            try {
                quality.BeginUpdate();
                quality.Items.Clear();
                quality.Items.AddRange(new object[] {
                    Loc.T("q.best"), Loc.T("q.1080"), Loc.T("q.720"), Loc.T("q.480"), Loc.T("q.audio")
                });
                quality.SelectedIndex = Math.Max(0, Math.Min(quality.Items.Count - 1, selectedQuality));
                quality.EndUpdate();

                showingAudio = quality.SelectedIndex == 4;
                RebuildFormatDropdownPreservingSelection();

                channelScopeBox.BeginUpdate();
                channelScopeBox.Items.Clear();
                channelScopeBox.Items.AddRange(new object[] {
                    Loc.T("channel.videos"),
                    Loc.T("channel.shorts"),
                    Loc.T("channel.streams"),
                    Loc.T("channel.all")
                });
                channelScopeBox.SelectedIndex = Math.Min(3, Math.Max(0, (int)savedChannelScope));
                channelScopeBox.EndUpdate();

                compressPreset.BeginUpdate();
                compressPreset.Items.Clear();
                compressPreset.Items.AddRange(new object[] {
                    Loc.T("cmp.light"),
                    Loc.T("cmp.balanced"),
                    Loc.T("cmp.strong"),
                    Loc.T("cmp.max"),
                    Loc.T("cmp.mb50"),
                    Loc.T("cmp.mb25"),
                    Loc.T("cmp.mb10"),
                    Loc.T("cmp.ai720"),
                    Loc.T("cmp.ai480")
                });
                int cmpIdx = Array.IndexOf(CompressionPresetOrder, savedCompressPreset);
                compressPreset.SelectedIndex = cmpIdx >= 0 ? cmpIdx : 1;
                compressPreset.EndUpdate();
            } finally {
                updatingLanguage = false;
            }
            SyncFormatTogglesState();
            UpdateHint();
            UpdateNamingPreview();
        }

        void RebuildFormatDropdownPreservingSelection()
        {
            switchingFormats = true;
            format.BeginUpdate();
            try {
                var options = showingAudio ? BuildAudioOnlyFormats() : BuildVideoModeFormats(savedForResolve);
                format.Items.Clear();
                format.Items.AddRange(options);
                ExportFormat desired = showingAudio ? savedAudioOnlyFormat : savedVideoModeFormat;
                int found = Array.FindIndex(options, o => o.Format == desired);
                if (found < 0) {
                    found = 0;
                    if (!showingAudio) savedVideoModeFormat = options[0].Format;
                    else savedAudioOnlyFormat = options[0].Format;
                }
                format.SelectedIndex = found;
            } finally {
                format.EndUpdate();
                switchingFormats = false;
            }
        }

        void SyncFormatTogglesState()
        {
            bool isAudioFmt = (quality.SelectedIndex == 4) || (format.SelectedItem != null && Engine.IsAudio(SelectedFormat));
            updatingToggles = true;
            try {
                noAudioBox.Enabled = !isUpdatingEngine && !isAudioFmt;
                noAudioBox.Checked = !isAudioFmt && savedNoAudio;
                resolveBox.Enabled = !isUpdatingEngine;
                resolveBox.Checked = savedForResolve;
                compressBox.Enabled = !isUpdatingEngine && !isAudioFmt;
                compressBox.Checked = !isAudioFmt && savedCompressEnabled;
                compressPreset.Enabled = !isUpdatingEngine && !isAudioFmt && savedCompressEnabled;
            } finally {
                updatingToggles = false;
            }
        }

        internal void SetLanguageByCode(string code, bool save)
        {
            Loc.SetLanguage(code);
            int langIdx = Loc.GetLanguageIndex(Loc.CurrentCode);
            int curQ = quality.SelectedIndex >= 0 ? quality.SelectedIndex : 1;

            updatingLanguage = true;
            try {
                if (languageBox.SelectedIndex != langIdx) languageBox.SelectedIndex = langIdx;
            } finally {
                updatingLanguage = false;
            }

            PopulateLocalizedOptions(curQ);
            ApplyLocalizedText();
            RefreshLinksSummary();
            if (save) SaveSettings();
        }

        void ApplyLocalizedText()
        {
            Text = Loc.T("window.title");
            subtitleLabel.Text = Loc.T("header.subtitle");
            linksTitle.Text = Loc.T("section.links");
            channelScopeLabel.Text = Loc.T("channel.label");
            tips.SetToolTip(channelScopeBox, Loc.T("tip.channel_scope"));
            qualityTitle.Text = Loc.T("section.quality");
            formatTitle.Text = Loc.T("section.format");
            compressTitle.Text = Loc.T("section.compress");
            namingTitle.Text = Loc.T("section.naming");
            folderTitle.Text = Loc.T("section.folder");
            logTitle.Text = Loc.T("section.log");

            noAudioBox.Text = Loc.T("chk.no_audio");
            noAudioBox.ResizeToFit();
            tips.SetToolTip(noAudioBox, Loc.T("tip.no_audio"));

            resolveBox.Text = Loc.T("chk.resolve");
            resolveBox.ResizeToFit();
            tips.SetToolTip(resolveBox, Loc.T("tip.resolve"));

            compressBox.Text = Loc.T("chk.compress");
            compressBox.ResizeToFit();
            tips.SetToolTip(compressBox, Loc.T("tip.compress"));

            customNameInput.Placeholder = replaceTitleBox.Checked ? Loc.T("naming.placeholder_replace") : Loc.T("naming.placeholder");
            replaceTitleBox.Text = Loc.T("chk.replace_title");
            replaceTitleBox.ResizeToFit();
            tips.SetToolTip(replaceTitleBox, Loc.T("tip.replace_title"));

            addLink.Text = Loc.T("btn.add_link");
            tips.SetToolTip(addLink, Loc.T("btn.add_link_tip"));
            splitLinks.Text = Loc.T("btn.split");
            tips.SetToolTip(splitLinks, Loc.T("btn.split_tip"));
            clearLinks.Text = Loc.T("btn.clear");
            browse.Text = Loc.T("btn.browse");
            reset.Text = Loc.T("btn.default");
            start.Text = Loc.T("btn.download");
            addQueueBtn.Text = Loc.T("btn.add_queue");
            tips.SetToolTip(addQueueBtn, Loc.T("tip.add_queue"));
            clearQueueBtn.Text = Loc.T("btn.clear_queue");
            cancel.Text = Loc.T("btn.cancel");
            open.Text = Loc.T("btn.open_folder");
            copyLog.Text = Loc.T("btn.copy_log");
            tips.SetToolTip(languageBox, Loc.T("tip.language"));
            RefreshUpdateButtonAppearance();

            addLink.Width = MeasureButtonWidth(addLink, S(136));
            splitLinks.Width = MeasureButtonWidth(splitLinks, S(108));
            clearLinks.Width = MeasureButtonWidth(clearLinks, S(82));
            browse.Width = MeasureButtonWidth(browse, S(122)) + S(20);
            reset.Width = MeasureButtonWidth(reset, S(120)) + S(6);
            start.Width = MeasureButtonWidth(start, S(148)) + S(20);
            addQueueBtn.Width = MeasureButtonWidth(addQueueBtn, S(138));
            clearQueueBtn.Width = MeasureButtonWidth(clearQueueBtn, S(96));
            cancel.Width = MeasureButtonWidth(cancel, S(90));
            open.Width = MeasureButtonWidth(open, S(122));
            copyLog.Width = MeasureButtonWidth(copyLog, S(96));

            foreach (var row in linkRows) row.ApplyLanguage();
            previewStrip.Invalidate();
            SyncLinkRowsLayout();
            RefreshQueueHeaderText();
            if (queueView != null) queueView.Invalidate();

            if (!hasLogActivity) {
                messages.Text = Loc.T("log.welcome");
                int waitingCount = downloadQueue.Count(q => q.State == QueueItemState.Pending);
                int failedCount = downloadQueue.Count(q => q.State == QueueItemState.Failed);
                if (waitingCount > 0) {
                    status.Text = Loc.F("status.queued_ready", waitingCount);
                    status.ForeColor = Theme.Accent;
                } else if (failedCount > 0) {
                    status.Text = Loc.F("status.queued_failed", failedCount);
                    status.ForeColor = Theme.WarnText;
                } else {
                    status.Text = Loc.T("status.ready");
                    status.ForeColor = Theme.Accent;
                }
                percentLabel.Text = "";
            }

            footerLeft.Text = Loc.T("footer.left");
            footerRight.Text = Loc.T("footer.right");
            UpdateHint();
            UpdateNamingPreview();
            UpdatePreviewQualityContext();
        }

        static int MeasureButtonWidth(Button button, int minWidth)
        {
            Size sz = TextRenderer.MeasureText(button.Text, button.Font, Size.Empty, TextFormatFlags.NoPadding | TextFormatFlags.SingleLine);
            return Math.Max(minWidth, sz.Width + S(28));
        }

        internal LinkRow AddLinkRow(string initialText, bool focusNew)
        {
            var row = new LinkRow(this, initialText);
            linkRows.Add(row);
            linksHost.SuspendLayout();
            try {
                linksHost.Controls.Add(row.Container);
                linksHost.Controls.SetChildIndex(row.Container, 0);
                SyncLinkRowsLayout();
            } finally {
                linksHost.ResumeLayout(true);
            }
            if (focusNew) {
                linksHost.ScrollControlIntoView(row.Container);
                row.Input.Focus();
                row.Input.SelectionStart = row.Input.TextLength;
            }
            RefreshLinksSummary();
            return row;
        }

        internal void RemoveOrClearLinkRow(LinkRow row)
        {
            if (isUpdatingEngine) return;
            if (linkRows.Count <= 1) {
                row.Input.Clear();
                row.ResetOverrides();
                row.Input.Focus();
                RefreshLinksSummary();
                return;
            }
            int idx = linkRows.IndexOf(row);
            if (idx < 0) return;
            linkRows.RemoveAt(idx);
            linksHost.SuspendLayout();
            try {
                linksHost.Controls.Remove(row.Container);
                row.Container.Dispose();
                SyncLinkRowsLayout();
            } finally {
                linksHost.ResumeLayout(true);
            }
            int nextFocus = Math.Min(idx, linkRows.Count - 1);
            if (nextFocus >= 0) linkRows[nextFocus].Input.Focus();
            RefreshLinksSummary();
        }

        void RemoveSingleUrlFromInputs(string targetUrl)
        {
            if (isUpdatingEngine || String.IsNullOrEmpty(targetUrl)) return;
            var all = Engine.ExtractUrls(linkRows.Select(r => r.Input.Text)).Urls
                .Where(u => !String.Equals(u, targetUrl, StringComparison.OrdinalIgnoreCase)).ToList();
            if (all.Count == 0) {
                ClearAllLinks();
                return;
            }
            if (linkRows.Count == 1) {
                linkRows[0].Input.Text = String.Join(" ", all);
            } else {
                linksHost.SuspendLayout();
                try {
                    while (linkRows.Count > 1) {
                        var last = linkRows[linkRows.Count - 1];
                        linkRows.RemoveAt(linkRows.Count - 1);
                        linksHost.Controls.Remove(last.Container);
                        last.Container.Dispose();
                    }
                    linkRows[0].Input.Text = all[0];
                    for (int i = 1; i < all.Count; i++) {
                        var row = new LinkRow(this, all[i]);
                        linkRows.Add(row);
                        linksHost.Controls.Add(row.Container);
                        linksHost.Controls.SetChildIndex(row.Container, 0);
                    }
                    SyncLinkRowsLayout();
                } finally {
                    linksHost.ResumeLayout(true);
                }
            }
            RefreshLinksSummary();
        }

        internal void ClearAllLinks()
        {
            if (isUpdatingEngine) return;
            linksHost.SuspendLayout();
            try {
                while (linkRows.Count > 1) {
                    var last = linkRows[linkRows.Count - 1];
                    linkRows.RemoveAt(linkRows.Count - 1);
                    linksHost.Controls.Remove(last.Container);
                    last.Container.Dispose();
                }
                linkRows[0].Input.Clear();
                linkRows[0].ResetOverrides();
                SyncLinkRowsLayout();
            } finally {
                linksHost.ResumeLayout(true);
            }
            linkRows[0].Input.Focus();
            RefreshLinksSummary();
        }

        internal void SplitLinksAcrossRows()
        {
            if (isUpdatingEngine) return;
            var extracted = Engine.ExtractUrls(linkRows.Select(r => r.Input.Text));
            if (extracted.Urls.Count == 0) return;
            linksHost.SuspendLayout();
            try {
                while (linkRows.Count > 1) {
                    var last = linkRows[linkRows.Count - 1];
                    linkRows.RemoveAt(linkRows.Count - 1);
                    linksHost.Controls.Remove(last.Container);
                    last.Container.Dispose();
                }
                linkRows[0].Input.Text = extracted.Urls[0];
                for (int i = 1; i < extracted.Urls.Count; i++) {
                    var row = new LinkRow(this, extracted.Urls[i]);
                    linkRows.Add(row);
                    linksHost.Controls.Add(row.Container);
                    linksHost.Controls.SetChildIndex(row.Container, 0);
                }
                SyncLinkRowsLayout();
            } finally {
                linksHost.ResumeLayout(true);
            }
            RefreshLinksSummary();
        }

        void SyncLinkRowsLayout()
        {
            bool showNumbers = linkRows.Count > 1;
            for (int i = 0; i < linkRows.Count; i++) {
                linkRows[i].UpdateIndex(i + 1, showNumbers);
                tips.SetToolTip(linkRows[i].RemoveButton, showNumbers ? Loc.T("tip.remove_row") : Loc.T("tip.clear_row"));
            }
            bool hasPreviews = activePreviews.Count > 0;
            int maxVisible = hasPreviews ? 2 : 3;
            int visibleRows = Math.Min(Math.Max(1, linkRows.Count), maxVisible);
            previewStrip.Visible = hasPreviews;
            linksCardLayout.RowStyles[2].Height = hasPreviews ? previewRowHeight : 0;
            layout.RowStyles[2].Height = S(98) + visibleRows * linkRowHeight + (hasPreviews ? previewRowHeight : 0);

            bool scrolling = linkRows.Count > maxVisible;
            linksHost.AutoScroll = scrolling;
            if (!scrolling) linksHost.AutoScrollPosition = Point.Empty;
            SyncQueueLayout();
        }

        internal void RefreshLinksSummary()
        {
            var rawTexts = linkRows.Select(r => r.Input.Text).ToList();
            bool hasAnyText = rawTexts.Any(t => !String.IsNullOrWhiteSpace(t));
            var extracted = Engine.ExtractUrls(rawTexts);

            bool anyRowHasMultiple = rawTexts.Any(t => Engine.ExtractUrls(t).Urls.Count > 1);
            bool messySingleRow = extracted.Urls.Count > 0 && rawTexts.Any(t => {
                string trimmed = (t ?? "").Trim();
                if (trimmed.Length == 0) return false;
                var rowRes = Engine.ExtractUrls(trimmed);
                return rowRes.Urls.Count > 1 || (rowRes.Urls.Count == 1 && !String.Equals(trimmed, rowRes.Urls[0], StringComparison.OrdinalIgnoreCase));
            });

            if (!hasAnyText) {
                baseLinksBadgeText = "";
                linksBadge.SetStyle(Loc.T("links.empty_badge"), Theme.NeutralPillBg, Theme.NeutralPillBorder, Theme.TextMuted);
                tips.SetToolTip(linksBadge, "");
            } else if (extracted.Urls.Count == 0) {
                baseLinksBadgeText = "";
                linksBadge.SetStyle(Loc.T("links.none_badge"), Theme.WarnBg, Theme.WarnBorder, Theme.WarnText);
                tips.SetToolTip(linksBadge, Loc.T("links.none_tip"));
            } else {
                string text = Loc.LinkCountLabel(extracted.Urls.Count);
                if (extracted.PlaylistCount == 1) text += Loc.T("links.playlist_one_suffix");
                else if (extracted.PlaylistCount > 1) text += Loc.F("links.playlists_suffix", extracted.PlaylistCount);
                if (extracted.DuplicatesSkipped > 0) text += Loc.F("links.dups_suffix", extracted.DuplicatesSkipped);
                baseLinksBadgeText = text;
                linksBadge.SetStyle(text, Theme.SuccessBg, Theme.SuccessBorder, Theme.SuccessText);

                var preview = new StringBuilder();
                int limit = Math.Min(15, extracted.Urls.Count);
                for (int i = 0; i < limit; i++) {
                    if (i > 0) preview.AppendLine();
                    preview.Append((i + 1).ToString(CultureInfo.InvariantCulture)).Append(". ").Append(extracted.Urls[i]);
                }
                if (extracted.Urls.Count > limit)
                    preview.AppendLine().Append(Loc.F("links.more_tip", extracted.Urls.Count - limit));
                tips.SetToolTip(linksBadge, preview.ToString());
            }

            bool hadPreviews = activePreviews.Count > 0;
            activePreviews = extracted.Urls.Select(u => LinkPreviewService.GetOrCreatePlaceholder(u, savedChannelScope)).ToList();
            previewStrip.SetItems(activePreviews);
            if (hadPreviews != (activePreviews.Count > 0)) SyncLinkRowsLayout();
            UpdateEstimatedSizeSummary();

            previewDebounceTimer.Stop();
            if (activePreviews.Any(p => !p.Loaded)) previewDebounceTimer.Start();

            if (!isUpdatingEngine) {
                splitLinks.Enabled = anyRowHasMultiple || messySingleRow;
                clearLinks.Enabled = hasAnyText || linkRows.Count > 1;
            }
        }

        void TriggerPreviewFetch()
        {
            if (previewCts != null) { try { previewCts.Cancel(); previewCts.Dispose(); } catch { } }
            previewCts = new CancellationTokenSource();
            var snapshot = activePreviews.ToList();
            if (snapshot.Count == 0) return;
            var token = previewCts.Token;
            LinkPreviewService.FetchBatchAsync(snapshot, token, delegate {
                Ui(delegate {
                    if (!IsDisposed) {
                        previewStrip.Invalidate();
                        UpdateEstimatedSizeSummary();
                        SyncQueueTitlesFromPreviews();
                    }
                });
            });
        }

        internal bool AllPreviewsLoaded()
        {
            return activePreviews.Count > 0 && activePreviews.All(p => p.Loaded && !p.Scanning);
        }

        internal int PreviewCardCount { get { return activePreviews.Count; } }

        internal void LoadPreviewMultiSample(bool enableCompressDemo)
        {
            detectedGpu = GpuEncoderKind.NvidiaNvenc;
            gpuDetected = true;
            engineUpdate = new EngineUpdateInfo { State = EngineUpdateState.UpToDate, LocalVersion = "2026.12.15", RemoteVersion = "2026.12.15" };
            RefreshUpdateButtonAppearance();
            if (enableCompressDemo) {
                compressBox.Checked = true;
                compressPreset.SelectedIndex = 1; // Balanced (~60% smaller, same resolution)
            }
            linkRows[0].Input.Text = "https://www.youtube.com/watch?v=LXb3EKWsInQhttps://youtu.be/jNQXAC9IVRw";
            var secondRow = AddLinkRow(enableCompressDemo ? "https://www.youtube.com/@jawed" : "https://www.youtube.com/shorts/Shl_L-iR150", false);
            RefreshLinksSummary();
            if (enableCompressDemo) {
                string baseDir = CurrentMainFolderPath();
                string parentDir = Path.GetDirectoryName(baseDir) ?? "C:\\Downloads";
                string customDir = Path.Combine(parentDir, "B-Roll_4K");
                secondRow.CustomQualityIndex = 0;
                secondRow.CustomFolder = customDir;
                secondRow.RefreshOverrideVisuals();

                downloadQueue.Clear();
                downloadQueue.Add(new QueuedDownloadItem {
                    Id = "demo-1",
                    Url = "https://www.youtube.com/watch?v=LXb3EKWsInQ",
                    DisplayTitle = "COSTA RICA IN 4K 60fps HDR (ULTRA HD)",
                    Folder = baseDir,
                    QualityIndex = 1,
                    VideoFormat = ExportFormat.Mp4H264,
                    AudioFormat = ExportFormat.Mp3,
                    NoAudio = true,
                    ForResolve = true,
                    Compression = CompressionMode.Balanced,
                    ChannelScope = ChannelTabScope.VideosOnly,
                    State = QueueItemState.Downloading,
                    ProgressPercent = 64
                });
                downloadQueue.Add(new QueuedDownloadItem {
                    Id = "demo-2",
                    Url = "https://www.youtube.com/watch?v=aqz-KE-bpKQ",
                    DisplayTitle = "Big Buck Bunny 60fps 4K — Reference Clip",
                    Folder = customDir,
                    QualityIndex = 0,
                    VideoFormat = ExportFormat.Mp4H264,
                    AudioFormat = ExportFormat.Mp3,
                    NoAudio = false,
                    ForResolve = true,
                    Compression = CompressionMode.Balanced,
                    ChannelScope = ChannelTabScope.VideosOnly,
                    State = QueueItemState.Pending
                });
                SyncQueueLayout();
                status.Text = "[1 queued] Video 1 · Downloading 64%  ·  18.4 MiB/s";
                bar.Indeterminate = false;
                bar.Value = 64;
                percentLabel.Text = "64%";
                percentLabel.ForeColor = Theme.Accent;
            }
            previewDebounceTimer.Stop();
            TriggerPreviewFetch();
        }

        void RefreshFormats()
        {
            bool audio = quality.SelectedIndex == 4;
            if (audio != showingAudio || format.Items.Count == 0) {
                if (format.SelectedIndex >= 0 && format.SelectedItem != null) {
                    if (showingAudio) savedAudioOnlyFormat = SelectedFormat;
                    else savedVideoModeFormat = SelectedFormat;
                }
                showingAudio = audio;
                RebuildFormatDropdownPreservingSelection();
            }
            SyncFormatTogglesState();
            UpdateHint();
            UpdateNamingPreview();
        }

        void UpdateHint()
        {
            format.Enabled = !isUpdatingEngine;
            SyncFormatTogglesState();
            if (format.SelectedItem == null) return;
            var selected = SelectedFormat;
            switch (selected) {
                case ExportFormat.Mp3: hint.Text = Loc.T("hint.mp3"); return;
                case ExportFormat.M4a: hint.Text = Loc.T("hint.m4a"); return;
                case ExportFormat.Flac: hint.Text = Loc.T("hint.flac"); return;
                case ExportFormat.Wav: hint.Text = Loc.T("hint.wav"); return;
            }

            string sound;
            if (savedNoAudio) sound = Loc.T("sound.none");
            else if (selected == ExportFormat.MkvCopy) sound = Loc.T("sound.orig");
            else if (selected == ExportFormat.WebmVp9) sound = Loc.T("sound.opus");
            else if (Engine.IsMov(selected)) sound = Loc.T("sound.pcm");
            else sound = Loc.T("sound.aac");

            string desc;
            switch (selected) {
                case ExportFormat.Mp4Hevc: desc = Loc.F("hint.mp4_hevc", sound); break;
                case ExportFormat.MkvCopy: desc = Loc.F("hint.mkv_copy", sound); break;
                case ExportFormat.MovProRes: desc = Loc.F("hint.mov_prores", sound); break;
                case ExportFormat.MovDnxhr: desc = Loc.F("hint.mov_dnxhr", sound); break;
                case ExportFormat.WebmVp9: desc = Loc.F("hint.webm_vp9", sound); break;
                default: desc = Loc.F("hint.mp4_h264", sound); break;
            }
            if (savedForResolve) desc = "DaVinci Resolve CFR · " + desc;
            hint.Text = desc;
        }

        ExportFormat SelectedFormat { get { return ((FormatOption)format.SelectedItem).Format; } }

        Engine NewEngine() { return new Engine(Path.Combine(home, "tools"), Log, Progress); }

        internal string CurrentMainFolderPath()
        {
            return String.IsNullOrWhiteSpace(folder.Text)
                ? home
                : Path.GetFullPath(Environment.ExpandEnvironmentVariables(folder.Text.Trim().Trim('"')));
        }

        internal string PickFolderDialog(string initialFolder)
        {
            using (var dialog = new FolderBrowserDialog { Description = Loc.T("folder.dialog"), ShowNewFolderButton = true }) {
                if (!String.IsNullOrWhiteSpace(initialFolder) && Directory.Exists(initialFolder))
                    dialog.SelectedPath = initialFolder;
                else if (Directory.Exists(folder.Text))
                    dialog.SelectedPath = folder.Text;
                return dialog.ShowDialog(this) == DialogResult.OK ? dialog.SelectedPath : null;
            }
        }

        void RefreshQueueHeaderText()
        {
            if (queueTitle == null) return;
            int active = downloadQueue.Count(q => q.State == QueueItemState.Downloading);
            int waiting = downloadQueue.Count(q => q.State == QueueItemState.Pending);
            int failed = downloadQueue.Count(q => q.State == QueueItemState.Failed);
            if (active > 0) {
                queueTitle.Text = failed > 0
                    ? Loc.F("queue.header_active_failed", active, waiting, failed)
                    : Loc.F("queue.header_active", active, waiting);
            } else if (waiting > 0 && failed > 0) {
                queueTitle.Text = Loc.F("queue.header_waiting_failed", waiting, failed);
            } else if (waiting > 0) {
                queueTitle.Text = Loc.F("queue.header_waiting", waiting);
            } else if (failed > 0) {
                queueTitle.Text = Loc.F("queue.header_failed", failed);
            } else {
                queueTitle.Text = Loc.F("queue.header_done", 0);
            }
        }

        void SyncQueueTitlesFromPreviews()
        {
            bool changed = false;
            for (int i = 0; i < downloadQueue.Count; i++) {
                var q = downloadQueue[i];
                var prev = LinkPreviewService.GetOrCreatePlaceholder(q.Url, q.ChannelScope);
                if (prev != null && prev.Loaded && !String.IsNullOrWhiteSpace(prev.Title) && q.DisplayTitle != prev.Title) {
                    q.DisplayTitle = prev.Title;
                    changed = true;
                }
            }
            if (changed) {
                if (queueView != null) queueView.Invalidate();
                SaveQueueState();
            }
        }

        void SyncQueueLayout()
        {
            if (actionGrid == null || queueView == null) return;
            bool hasItems = downloadQueue.Count > 0;
            queueDivider.Visible = hasItems;
            queueHeader.Visible = hasItems;
            queueView.Visible = hasItems;

            string mainDir = home;
            try { mainDir = CurrentMainFolderPath(); } catch { }
            queueView.SetItems(downloadQueue, mainDir);
            RefreshQueueHeaderText();

            if (!hasItems) {
                actionGrid.RowStyles[3].Height = 0;
                actionGrid.RowStyles[4].Height = 0;
                layout.RowStyles[6].Height = S(108);
            } else {
                int otherFixed = S(62) + (int)layout.RowStyles[2].Height + S(312) + S(24) + S(32) + S(24);
                int maxActionH = Math.Max(S(180), ClientSize.Height - otherFixed - S(82));
                int maxRowsBySpace = Math.Max(1, Math.Min(3, (maxActionH - S(140)) / DownloadQueueView.RowStepHeight));
                int visRows = Math.Min(downloadQueue.Count, maxRowsBySpace);

                actionGrid.RowStyles[3].Height = S(10);
                actionGrid.RowStyles[4].Height = S(22);
                // Exact fit for visRows * RowStepHeight with zero partial peek of next row
                layout.RowStyles[6].Height = S(108) + S(32) + visRows * DownloadQueueView.RowStepHeight;
            }

            bool runningQueue = cancellation != null && !isUpdatingEngine;
            addQueueBtn.Variant = runningQueue ? ButtonVariant.Primary : ButtonVariant.SoftAccent;
            AcceptButton = runningQueue ? addQueueBtn : start;
            clearQueueBtn.Enabled = downloadQueue.Any(q => q.State != QueueItemState.Downloading);
        }

        void ClearNonActiveQueueItems()
        {
            downloadQueue.RemoveAll(q => q.State != QueueItemState.Downloading);
            SaveQueueState();
            SyncQueueLayout();
            if (cancellation == null && !downloadQueue.Any(q => q.State == QueueItemState.Pending)) {
                status.Text = Loc.T("status.ready");
                status.ForeColor = Theme.Accent;
            }
        }

        void OnQueueItemQualityClicked(QueuedDownloadItem item, Rectangle anchorRect)
        {
            if (item == null || (item.State != QueueItemState.Pending && item.State != QueueItemState.Failed)) return;
            var opts = new[] { Loc.T("q.best"), Loc.T("q.1080"), Loc.T("q.720"), Loc.T("q.480"), Loc.T("q.audio") };
            DarkMenuPopup.Show(queueView, anchorRect, opts, item.QualityIndex, delegate(int picked) {
                item.QualityIndex = Math.Max(0, Math.Min(4, picked));
                SaveQueueState();
                queueView.Invalidate();
            });
        }

        void OnQueueItemFolderClicked(QueuedDownloadItem item, Rectangle anchorRect)
        {
            if (item == null) return;
            if (item.State == QueueItemState.Completed) {
                try {
                    if (!String.IsNullOrEmpty(item.SavedFile) && File.Exists(item.SavedFile)) {
                        Process.Start(new ProcessStartInfo("explorer.exe", "/select," + Runner.Quote(item.SavedFile)) { UseShellExecute = false });
                    } else if (Directory.Exists(item.Folder)) {
                        Process.Start(new ProcessStartInfo("explorer.exe", Runner.Quote(item.Folder)) { UseShellExecute = false });
                    }
                } catch { }
                return;
            }
            if (item.State != QueueItemState.Pending && item.State != QueueItemState.Failed) return;
            string picked = PickFolderDialog(item.Folder);
            if (!String.IsNullOrWhiteSpace(picked)) {
                item.Folder = picked;
                SaveQueueState();
                queueView.Invalidate();
            }
        }

        void OnQueueItemRetryClicked(QueuedDownloadItem item)
        {
            if (item == null || item.State != QueueItemState.Failed) return;
            item.State = QueueItemState.Pending;
            item.ErrorText = "";
            item.ProgressPercent = -1;
            SaveQueueState();
            SyncQueueLayout();
            if (cancellation == null) {
                int waiting = downloadQueue.Count(q => q.State == QueueItemState.Pending);
                status.Text = Loc.F("status.queued_ready", waiting);
                status.ForeColor = Theme.Accent;
            }
        }

        void OnQueueItemRemoveClicked(QueuedDownloadItem item)
        {
            if (item == null) return;
            if (item.State == QueueItemState.Downloading) {
                if (currentItemCts != null && !currentItemCts.IsCancellationRequested) {
                    try { currentItemCts.Cancel(); } catch { }
                }
                return;
            }
            downloadQueue.Remove(item);
            SaveQueueState();
            SyncQueueLayout();
        }

        QueuedDownloadItem BuildQueuedItem(string targetUrl, int rowQualityOverride, string rowFolderOverride)
        {
            int qIdx = rowQualityOverride >= 0 ? rowQualityOverride : Math.Max(0, Math.Min(4, quality.SelectedIndex));
            string targetDir = !String.IsNullOrWhiteSpace(rowFolderOverride) ? rowFolderOverride : CurrentMainFolderPath();
            if (targetDir.Length > 140) throw new ArgumentException(Loc.T("err.folder_long"));

            ExportFormat curFmt = format.SelectedItem != null ? SelectedFormat : ExportFormat.Mp4H264;
            ExportFormat vidFmt = Engine.IsAudio(curFmt) ? savedVideoModeFormat : curFmt;
            ExportFormat audFmt = Engine.IsAudio(curFmt) ? curFmt : savedAudioOnlyFormat;
            if (qIdx != 4 && Engine.IsAudio(curFmt) && rowQualityOverride < 0) qIdx = 4;

            var ph = LinkPreviewService.GetOrCreatePlaceholder(targetUrl, savedChannelScope);
            string dispTitle = (ph != null && ph.Loaded && !String.IsNullOrWhiteSpace(ph.Title)) ? ph.Title : "";

            var item = new QueuedDownloadItem {
                Id = Guid.NewGuid().ToString("N"),
                Url = targetUrl,
                DisplayTitle = dispTitle,
                Folder = targetDir,
                QualityIndex = qIdx,
                VideoFormat = vidFmt,
                AudioFormat = audFmt,
                NoAudio = savedNoAudio,
                ForResolve = savedForResolve,
                Compression = (!savedCompressEnabled) ? CompressionMode.None : savedCompressPreset,
                ChannelScope = savedChannelScope,
                CustomName = customNameInput.Text,
                ReplaceTitle = replaceTitleBox.Checked,
                State = QueueItemState.Pending
            };

            if (ph != null && !ph.Loaded && !ph.Scanning) {
                LinkPreviewService.FetchBatchAsync(new List<LinkPreviewItem> { ph }, CancellationToken.None, delegate {
                    Ui(delegate { if (!IsDisposed) SyncQueueTitlesFromPreviews(); });
                });
            }
            return item;
        }

        internal void EnqueueSingleRow(LinkRow row)
        {
            if (isUpdatingEngine || row == null) return;
            var extracted = Engine.ExtractUrls(row.Input.Text);
            if (extracted.Urls.Count == 0) {
                string trimmed = (row.Input.Text ?? "").Trim();
                if (trimmed.Length == 0) { Report(Loc.T("err.need_url")); return; }
                try { Engine.ValidateUrl(trimmed); } catch (Exception ex) { Report(ex.Message); return; }
                Report(Loc.T("err.no_valid_urls"));
                return;
            }
            try {
                for (int i = 0; i < extracted.Urls.Count; i++) {
                    var item = BuildQueuedItem(extracted.Urls[i], row.CustomQualityIndex, row.CustomFolder);
                    downloadQueue.Add(item);
                    Log(Loc.F("log.queued_added", Loc.ShortQualityLabel(item.QualityIndex), item.Folder, item.Url));
                }
            } catch (Exception ex) { Report(ex.Message); return; }

            RemoveOrClearLinkRow(row);
            SaveQueueState();
            SyncQueueLayout();
            if (cancellation == null) {
                int waiting = downloadQueue.Count(q => q.State == QueueItemState.Pending);
                status.Text = Loc.F("status.queued_ready", waiting);
                status.ForeColor = Theme.Accent;
            }
        }

        internal IList<QueuedDownloadItem> EnqueueRowsFromInputs()
        {
            var added = new List<QueuedDownloadItem>();
            var seen = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
            for (int r = 0; r < linkRows.Count; r++) {
                var row = linkRows[r];
                var extracted = Engine.ExtractUrls(row.Input.Text);
                for (int i = 0; i < extracted.Urls.Count; i++) {
                    string u = extracted.Urls[i];
                    if (!seen.Add(u)) continue;
                    var item = BuildQueuedItem(u, row.CustomQualityIndex, row.CustomFolder);
                    downloadQueue.Add(item);
                    added.Add(item);
                    Log(Loc.F("log.queued_added", Loc.ShortQualityLabel(item.QualityIndex), item.Folder, item.Url));
                }
            }
            if (added.Count > 0) {
                ClearAllLinks();
                SaveQueueState();
                SyncQueueLayout();
            }
            return added;
        }

        void EnqueueFromAllRowsWithFeedback()
        {
            if (isUpdatingEngine) return;
            bool hasAnyText = linkRows.Any(r => !String.IsNullOrWhiteSpace(r.Input.Text));
            if (!hasAnyText) { Report(Loc.T("err.need_url")); return; }
            try {
                var added = EnqueueRowsFromInputs();
                if (added.Count == 0) { Report(Loc.T("err.no_valid_urls")); return; }
                if (cancellation == null) {
                    int waiting = downloadQueue.Count(q => q.State == QueueItemState.Pending);
                    status.Text = Loc.F("status.queued_ready", waiting);
                    status.ForeColor = Theme.Accent;
                }
            } catch (Exception ex) { Report(ex.Message); }
        }

        async Task StartOrResumeQueue()
        {
            if (isUpdatingEngine) return;
            if (cancellation != null) {
                // If already running, clicking Download with pasted links enqueues them right into the active queue!
                if (linkRows.Any(r => !String.IsNullOrWhiteSpace(r.Input.Text)))
                    EnqueueFromAllRowsWithFeedback();
                return;
            }

            try {
                NewEngine().CheckTools();
                if (linkRows.Any(r => !String.IsNullOrWhiteSpace(r.Input.Text))) {
                    var added = EnqueueRowsFromInputs();
                    if (added.Count == 0 && !downloadQueue.Any(q => q.State == QueueItemState.Pending || q.State == QueueItemState.Failed)) {
                        CreateRequest(); // triggers exact validation error message
                    }
                }
            } catch (Exception ex) { Report(ex.Message); return; }

            if (!downloadQueue.Any(q => q.State == QueueItemState.Pending)) {
                var retryItems = downloadQueue.Where(q => q.State == QueueItemState.Failed).ToList();
                if (retryItems.Count > 0) {
                    for (int i = 0; i < retryItems.Count; i++) {
                        retryItems[i].State = QueueItemState.Pending;
                        retryItems[i].ErrorText = "";
                        retryItems[i].ProgressPercent = -1;
                    }
                    SaveQueueState();
                    SyncQueueLayout();
                } else {
                    Report(Loc.T("err.need_url"));
                    return;
                }
            }

            folder.Text = CurrentMainFolderPath();
            if (persistSettings) SaveSettings();
            await ProcessQueueAsync();
        }

        static bool IsRateLimitErrorMessage(string text)
        {
            if (String.IsNullOrWhiteSpace(text)) return false;
            return text.IndexOf("HTTP Error 429", StringComparison.OrdinalIgnoreCase) >= 0 ||
                text.IndexOf("Too Many Requests", StringComparison.OrdinalIgnoreCase) >= 0 ||
                text.IndexOf("confirm you're not a bot", StringComparison.OrdinalIgnoreCase) >= 0 ||
                text.IndexOf("confirm you\u2019re not a bot", StringComparison.OrdinalIgnoreCase) >= 0;
        }

        async Task ProcessQueueAsync()
        {
            if (cancellation != null) return;
            hasLogActivity = true;
            cancellation = new CancellationTokenSource();
            status.ForeColor = Theme.Accent;
            percentLabel.ForeColor = Theme.TextSecondary;
            percentLabel.Text = "…";
            bar.BarColorStart = Theme.PrimaryTop;
            bar.BarColorEnd = Theme.Accent;
            bar.Value = 0;
            bar.Indeterminate = true;
            lastProgress = DateTime.MinValue;

            start.Enabled = false;
            update.Enabled = false;
            cancel.Enabled = true;
            SyncQueueLayout();
            taskbar.SetState(this, TaskbarProgressState.Indeterminate);
            Log(Loc.F("log.start", DateTime.Now.ToString("yyyy-MM-dd HH:mm:ss", CultureInfo.InvariantCulture)));

            int completedThisSession = 0;
            int failedThisSession = 0;
            bool abortedAll = false;
            bool rateLimitPaused = false;
            int consecutiveRateLimits = 0;
            var recentRateLimited = new List<QueuedDownloadItem>();

            try {
                while (!cancellation.IsCancellationRequested) {
                    var next = downloadQueue.FirstOrDefault(q => q.State == QueueItemState.Pending);
                    if (next == null) break;

                    activeQueueItem = next;
                    next.State = QueueItemState.Downloading;
                    next.ProgressPercent = -1;
                    SaveQueueState();
                    SyncQueueLayout();

                    var itemReq = new DownloadRequest {
                        Url = next.Url,
                        Urls = new List<string> { next.Url },
                        Folder = next.Folder,
                        Height = next.EffectiveHeight,
                        Format = next.EffectiveFormat,
                        NoAudio = next.EffectiveNoAudio,
                        ForResolve = next.ForResolve,
                        Compression = next.EffectiveCompression,
                        ChannelScope = next.ChannelScope,
                        CustomName = next.CustomName,
                        ReplaceTitle = next.ReplaceTitle
                    };

                    using (currentItemCts = CancellationTokenSource.CreateLinkedTokenSource(cancellation.Token)) {
                        var itemToken = currentItemCts.Token;
                        try {
                            var engine = new Engine(Path.Combine(home, "tools"), Log, delegate(string msg, int pct) {
                                int waitingNow = downloadQueue.Count(q => q.State == QueueItemState.Pending);
                                string prefix = waitingNow > 0 ? ("[" + waitingNow + " queued] ") : "";
                                next.ProgressPercent = pct;
                                Ui(delegate { if (queueView != null && !IsDisposed) queueView.Invalidate(); });
                                Progress(prefix + msg, pct);
                            });
                            var result = await Task.Run(() => engine.Download(itemReq, itemToken));
                            lastFile = result.LastFile;
                            completedThisSession++;
                            consecutiveRateLimits = 0;
                            recentRateLimited.Clear();
                            // Auto-remove completed items so only unfinished / failed downloads remain in queue
                            downloadQueue.Remove(next);
                        } catch (OperationCanceledException) {
                            if (cancellation.IsCancellationRequested) {
                                next.State = QueueItemState.Pending;
                                next.ProgressPercent = -1;
                                abortedAll = true;
                                SaveQueueState();
                                break;
                            } else {
                                // Only this single item was skipped via its × button
                                downloadQueue.Remove(next);
                                Log("Skipped active item: " + next.Url);
                            }
                        } catch (Exception ex) {
                            string rawErr = ex.Message ?? "";
                            next.State = QueueItemState.Failed;
                            next.ErrorText = FriendlyError(ex);
                            failedThisSession++;
                            Log(Loc.T("log.error_prefix") + next.ErrorText);
                            if (IsRateLimitErrorMessage(rawErr)) {
                                consecutiveRateLimits++;
                                recentRateLimited.Add(next);
                                if (consecutiveRateLimits >= 3) {
                                    for (int ri = 0; ri < recentRateLimited.Count; ri++) {
                                        recentRateLimited[ri].State = QueueItemState.Pending;
                                        recentRateLimited[ri].ErrorText = "";
                                        recentRateLimited[ri].ProgressPercent = -1;
                                    }
                                    failedThisSession = Math.Max(0, failedThisSession - recentRateLimited.Count);
                                    recentRateLimited.Clear();
                                    rateLimitPaused = true;
                                    SaveQueueState();
                                    SyncQueueLayout();
                                    break;
                                }
                            } else {
                                consecutiveRateLimits = 0;
                                recentRateLimited.Clear();
                            }
                        } finally {
                            activeQueueItem = null;
                        }
                    }
                    currentItemCts = null;
                    SaveQueueState();
                    SyncQueueLayout();
                }

                if (abortedAll) {
                    status.Text = Loc.T("status.cancelled");
                    status.ForeColor = Theme.TextSecondary;
                    bar.Indeterminate = false; bar.Value = 0;
                    percentLabel.Text = "";
                    taskbar.SetState(this, TaskbarProgressState.NoProgress);
                    Log(Loc.T("log.cancelled"));
                } else if (rateLimitPaused) {
                    string rlMsg = Loc.T("err.rate_limited");
                    Log(Loc.T("log.error_prefix") + rlMsg);
                    status.Text = Loc.T("status.rate_limited");
                    status.ForeColor = Theme.WarnText;
                    bar.Indeterminate = false;
                    bar.BarColorStart = Theme.WarnText; bar.BarColorEnd = Theme.WarnText;
                    percentLabel.Text = "";
                    taskbar.SetState(this, TaskbarProgressState.Paused);
                    MessageBox.Show(this, rlMsg, "YTDownload", MessageBoxButtons.OK, MessageBoxIcon.Warning);
                } else if (completedThisSession > 0) {
                    bool clean = failedThisSession == 0;
                    status.Text = Loc.F("eng.done_summary", Loc.FileCountLabel(completedThisSession)) +
                        (failedThisSession > 0 ? Loc.F("eng.skipped_suffix", failedThisSession) : "");
                    status.ForeColor = clean ? Theme.SuccessText : Theme.WarnText;
                    bar.Indeterminate = false;
                    bar.BarColorStart = clean ? Color.FromArgb(16, 185, 129) : Color.FromArgb(245, 158, 11);
                    bar.BarColorEnd = clean ? Theme.SuccessText : Theme.WarnText;
                    bar.Value = 100;
                    percentLabel.Text = "100%";
                    percentLabel.ForeColor = clean ? Theme.SuccessText : Theme.WarnText;
                    taskbar.SetState(this, clean ? TaskbarProgressState.NoProgress : TaskbarProgressState.Paused);
                } else if (failedThisSession > 0) {
                    bar.Indeterminate = false;
                    bar.BarColorStart = Theme.DangerText; bar.BarColorEnd = Theme.DangerText;
                    taskbar.SetState(this, TaskbarProgressState.Error);
                    var lastFailed = downloadQueue.LastOrDefault(q => q.State == QueueItemState.Failed);
                    Report(lastFailed != null && !String.IsNullOrEmpty(lastFailed.ErrorText) ? lastFailed.ErrorText : Loc.T("status.error"));
                }
            } finally {
                if (cancellation != null) { cancellation.Dispose(); cancellation = null; }
                activeQueueItem = null;
                currentItemCts = null;
                start.Enabled = true;
                update.Enabled = true;
                cancel.Enabled = false;
                SyncQueueLayout();
                if (closeWhenDone) Close();
            }
        }

        internal DownloadRequest CreateRequest()
        {
            var rawInputs = linkRows.Select(r => r.Input.Text).ToList();
            var extracted = Engine.ExtractUrls(rawInputs);
            if (extracted.Urls.Count == 0) {
                string firstNonEmpty = rawInputs.FirstOrDefault(s => !String.IsNullOrWhiteSpace(s));
                if (!String.IsNullOrWhiteSpace(firstNonEmpty)) {
                    string trimmed = firstNonEmpty.Trim();
                    if (trimmed.IndexOfAny(new[] { ' ', '\t', '\r', '\n' }) < 0)
                        Engine.ValidateUrl(trimmed);
                    throw new ArgumentException(Loc.T("err.no_valid_urls"));
                }
                throw new ArgumentException(Loc.T("err.need_url"));
            }
            var selected = SelectedFormat;
            var request = new DownloadRequest {
                Url = extracted.Urls[0],
                Urls = extracted.Urls,
                Folder = String.IsNullOrWhiteSpace(folder.Text) ? home : Path.GetFullPath(Environment.ExpandEnvironmentVariables(folder.Text.Trim().Trim('"'))),
                Height = new[] { 0, 1080, 720, 480, 0 }[quality.SelectedIndex],
                Format = selected,
                NoAudio = !Engine.IsAudio(selected) && savedNoAudio,
                ForResolve = savedForResolve,
                Compression = ActiveCompressionMode,
                ChannelScope = savedChannelScope,
                CustomName = customNameInput.Text,
                ReplaceTitle = replaceTitleBox.Checked
            };
            if (request.Folder.Length > 140) throw new ArgumentException(Loc.T("err.folder_long"));
            return request;
        }

        async Task UpdateEngine()
        {
            if (cancellation != null || isUpdatingEngine) return;
            isUpdatingEngine = true;
            BeginWork();
            try {
                await Task.Run(() => NewEngine().Update(cancellation.Token));
                EngineUpdateInfo refreshed = new EngineUpdateInfo { State = EngineUpdateState.UpToDate };
                try {
                    using (var cts = new CancellationTokenSource(5500))
                        refreshed = await Task.Run(() => NewEngine().CheckUpdateStatus(cts.Token));
                } catch { }
                engineUpdate = new EngineUpdateInfo {
                    State = EngineUpdateState.UpToDate,
                    LocalVersion = refreshed.LocalVersion,
                    RemoteVersion = String.IsNullOrEmpty(refreshed.RemoteVersion) ? refreshed.LocalVersion : refreshed.RemoteVersion
                };
                status.ForeColor = Theme.SuccessText;
                bar.Indeterminate = false;
                bar.BarColorStart = Color.FromArgb(16, 185, 129); bar.BarColorEnd = Theme.SuccessText;
                bar.Value = 100;
                percentLabel.Text = "100%";
                percentLabel.ForeColor = Theme.SuccessText;
                taskbar.SetState(this, TaskbarProgressState.NoProgress);
                Log(Loc.T("log.update_done"));
            } catch (OperationCanceledException) {
                status.Text = Loc.T("status.update_cancelled");
                bar.Indeterminate = false; bar.Value = 0; percentLabel.Text = "";
                taskbar.SetState(this, TaskbarProgressState.NoProgress);
            } catch (Exception ex) {
                bar.Indeterminate = false;
                taskbar.SetState(this, TaskbarProgressState.Error);
                Report(FriendlyError(ex));
            } finally {
                isUpdatingEngine = false;
                EndWork();
                RefreshUpdateButtonAppearance();
            }
        }

        void CopyActivityLog()
        {
            try {
                if (String.IsNullOrEmpty(messages.Text)) return;
                Clipboard.SetText(messages.Text);
                copyLog.Text = Loc.T("btn.copied");
                var t = new System.Windows.Forms.Timer { Interval = 1400 };
                t.Tick += delegate {
                    t.Stop(); t.Dispose();
                    if (!IsDisposed) copyLog.Text = Loc.T("btn.copy_log");
                };
                t.Start();
            } catch { }
        }

        void SetLinksEditable(bool editable)
        {
            foreach (var row in linkRows) row.SetEnabled(editable);
            previewStrip.Enabled = editable;
            addLink.Enabled = editable;
            channelScopeBox.Enabled = editable;
            if (!editable) splitLinks.Enabled = clearLinks.Enabled = false;
            else RefreshLinksSummary();
        }

        void BeginWork()
        {
            hasLogActivity = true;
            cancellation = new CancellationTokenSource();
            messages.Clear();
            status.ForeColor = Theme.Accent;
            percentLabel.ForeColor = Theme.TextSecondary;
            percentLabel.Text = "…";
            bar.BarColorStart = Theme.PrimaryTop;
            bar.BarColorEnd = Theme.Accent;
            bar.Value = 0;
            bar.Indeterminate = true;
            lastProgress = DateTime.MinValue;

            start.Enabled = addQueueBtn.Enabled = update.Enabled = quality.Enabled = format.Enabled =
                noAudioBox.Enabled = resolveBox.Enabled = compressBox.Enabled = compressPreset.Enabled = replaceTitleBox.Enabled =
                languageBox.Enabled = browse.Enabled = reset.Enabled = false;
            customNameFrame.SetLocked(true);
            folderFrame.SetLocked(true);
            SetLinksEditable(false);
            cancel.Enabled = true;
            taskbar.SetState(this, TaskbarProgressState.Indeterminate);
            Log(Loc.F("log.start", DateTime.Now.ToString("yyyy-MM-dd HH:mm:ss", CultureInfo.InvariantCulture)));
        }

        void EndWork()
        {
            if (cancellation != null) { cancellation.Dispose(); cancellation = null; }
            start.Enabled = addQueueBtn.Enabled = update.Enabled = quality.Enabled = replaceTitleBox.Enabled =
                languageBox.Enabled = browse.Enabled = reset.Enabled = true;
            customNameFrame.SetLocked(false);
            folderFrame.SetLocked(false);
            SetLinksEditable(true);
            cancel.Enabled = false;
            UpdateHint();
            SyncQueueLayout();
            if (closeWhenDone) Close();
        }

        void CancelWork()
        {
            if (cancellation == null || cancellation.IsCancellationRequested) return;
            cancel.Enabled = false; status.Text = Loc.T("status.cancelling"); cancellation.Cancel();
        }

        void Ui(Action action)
        {
            if (IsDisposed || Disposing) return;
            if (InvokeRequired) { try { BeginInvoke(action); } catch (InvalidOperationException) { } }
            else action();
        }

        void Log(string message)
        {
            if (String.IsNullOrWhiteSpace(message)) return;
            if (persistSettings) {
                lock (logLock) {
                    try {
                        string logs = Path.Combine(home, "logs"); Directory.CreateDirectory(logs);
                        string file = Path.Combine(logs, "last-run.log");
                        if (File.Exists(file) && new FileInfo(file).Length > 2 * 1024 * 1024) File.WriteAllText(file, "");
                        File.AppendAllText(file, DateTime.Now.ToString("HH:mm:ss") + " " + message + Environment.NewLine, Encoding.UTF8);
                    } catch { }
                }
            }
            Ui(delegate {
                hasLogActivity = true;
                if (messages.TextLength > 50000) messages.Text = messages.Text.Substring(messages.TextLength - 30000);
                messages.AppendText(message + Environment.NewLine);
                messages.SelectionStart = messages.TextLength;
                messages.ScrollToCaret();
            });
        }

        void Progress(string text, int value)
        {
            lock (progressLock) {
                if (value >= 0 && value < 100 && (DateTime.UtcNow - lastProgress).TotalMilliseconds < 150) return;
                lastProgress = DateTime.UtcNow;
            }
            Ui(delegate {
                if (cancellation != null && cancellation.IsCancellationRequested) return;
                status.Text = text;
                if (value >= 0) {
                    int clamped = Math.Min(100, Math.Max(0, value));
                    bar.Indeterminate = false;
                    bar.Value = clamped;
                    percentLabel.Text = clamped.ToString(CultureInfo.InvariantCulture) + "%";
                    taskbar.SetState(this, TaskbarProgressState.Normal);
                    taskbar.SetValue(this, (ulong)clamped, 100);
                } else {
                    bar.Indeterminate = true;
                    percentLabel.Text = "…";
                    taskbar.SetState(this, TaskbarProgressState.Indeterminate);
                }
            });
        }

        void Report(string message)
        {
            Log(Loc.T("log.error_prefix") + message);
            status.Text = Loc.T("status.error");
            status.ForeColor = Theme.DangerText;
            percentLabel.Text = "";
            bar.Indeterminate = false;
            MessageBox.Show(this, message, "YTDownload", MessageBoxButtons.OK, MessageBoxIcon.Warning);
        }

        static string FriendlyError(Exception exception)
        {
            string message = exception.Message ?? "";
            if (message.IndexOf("HTTP Error 429", StringComparison.OrdinalIgnoreCase) >= 0 ||
                message.IndexOf("Too Many Requests", StringComparison.OrdinalIgnoreCase) >= 0)
                return Loc.T("err.rate_limited") + "\r\n\r\n" + message;
            if (message.IndexOf("members-only", StringComparison.OrdinalIgnoreCase) >= 0 ||
                message.IndexOf("Join this channel", StringComparison.OrdinalIgnoreCase) >= 0)
                return Loc.F("err.members_only", message);
            if (message.Contains("Sign in") || message.Contains("not a bot"))
                return Loc.F("err.sign_in", message);
            if (message.Contains("No space left") || message.Contains("There is not enough space"))
                return Loc.F("err.no_space", message);
            return message;
        }

        void OpenFolder()
        {
            try {
                string destination = lastFile != null && File.Exists(lastFile) ? Path.GetDirectoryName(lastFile) :
                    String.IsNullOrWhiteSpace(folder.Text) ? home : Path.GetFullPath(Environment.ExpandEnvironmentVariables(folder.Text.Trim().Trim('"')));
                Directory.CreateDirectory(destination);
                Process.Start(new ProcessStartInfo("explorer.exe",
                    lastFile != null && File.Exists(lastFile) ? "/select," + Runner.Quote(lastFile) : Runner.Quote(destination)) { UseShellExecute = false });
            } catch (Exception ex) { Report(ex.Message); }
        }

        void SaveSettings()
        {
            try {
                File.WriteAllText(settingsPath, new JavaScriptSerializer().Serialize(CurrentSettings()), Encoding.UTF8);
            } catch (Exception ex) { Log(Loc.F("log.settings_err", ex.Message)); }
        }

        Settings CurrentSettings()
        {
            return new Settings {
                Folder = folder.Text,
                Quality = quality.SelectedIndex,
                Format = (int)savedVideoModeFormat,
                AudioFormat = (int)savedAudioOnlyFormat,
                NoAudio = savedNoAudio,
                ForResolve = savedForResolve,
                CompressEnabled = savedCompressEnabled,
                CompressMode = (int)savedCompressPreset,
                ChannelScope = (int)savedChannelScope,
                CustomName = customNameInput.Text,
                ReplaceTitle = replaceTitleBox.Checked,
                Language = Loc.CurrentCode,
                Version = PresetSettingsVersion
            };
        }

        void ApplySettings(Settings settings)
        {
            if (settings == null) return;
            if (!String.IsNullOrWhiteSpace(settings.Folder)) folder.Text = settings.Folder;
            string lang = String.IsNullOrWhiteSpace(settings.Language) ? Loc.DefaultCode : Loc.NormalizeCode(settings.Language);
            Loc.SetLanguage(lang);

            bool migratedNoAudio;
            savedVideoModeFormat = settings.ResolveVideoFormat(out migratedNoAudio);
            savedAudioOnlyFormat = settings.ResolveAudioFormat();
            savedNoAudio = migratedNoAudio;
            savedForResolve = settings.ForResolve ?? true;
            savedCompressEnabled = settings.CompressEnabled ?? false;
            CompressionMode candidateCmp = (CompressionMode)(settings.CompressMode ?? (int)CompressionMode.Balanced);
            savedCompressPreset = Array.IndexOf(CompressionPresetOrder, candidateCmp) >= 0 ? candidateCmp : CompressionMode.Balanced;
            int rawScope = settings.ChannelScope ?? (int)ChannelTabScope.VideosOnly;
            savedChannelScope = (rawScope >= 0 && rawScope <= 3) ? (ChannelTabScope)rawScope : ChannelTabScope.VideosOnly;

            updatingLanguage = true;
            updatingToggles = true;
            try {
                string loadedCustom = settings.CustomName ?? "";
                if (settings.Version < 7 && loadedCustom == "downloaded") loadedCustom = "";
                customNameInput.Text = settings.Version >= 6 ? loadedCustom : "";
                replaceTitleBox.Checked = settings.ReplaceTitle ?? false;
                languageBox.SelectedIndex = Loc.GetLanguageIndex(lang);
            } finally {
                updatingToggles = false;
                updatingLanguage = false;
            }

            int selectedQuality = settings.Quality >= 0 && settings.Quality < 5 ? settings.Quality : 1;
            PopulateLocalizedOptions(selectedQuality);
            ApplyLocalizedText();
            UpdatePreviewQualityContext();
        }

        void LoadSettings()
        {
            try {
                if (!File.Exists(settingsPath)) return;
                var settings = new JavaScriptSerializer().Deserialize<Settings>(File.ReadAllText(settingsPath));
                ApplySettings(settings);
            } catch { }
        }

        internal static string SerializeQueueEntries(IList<QueuedDownloadItem> source)
        {
            var list = new List<SavedQueueEntry>();
            if (source != null) {
                for (int i = 0; i < source.Count; i++) {
                    var q = source[i];
                    if (q == null || String.IsNullOrWhiteSpace(q.Url)) continue;
                    if (q.State == QueueItemState.Completed || q.State == QueueItemState.Cancelled) continue;
                    list.Add(new SavedQueueEntry {
                        Id = String.IsNullOrWhiteSpace(q.Id) ? Guid.NewGuid().ToString("N") : q.Id,
                        Url = q.Url,
                        DisplayTitle = q.DisplayTitle ?? "",
                        Folder = q.Folder ?? "",
                        QualityIndex = q.QualityIndex,
                        VideoFormat = (int)q.VideoFormat,
                        AudioFormat = (int)q.AudioFormat,
                        NoAudio = q.NoAudio,
                        ForResolve = q.ForResolve,
                        Compression = (int)q.Compression,
                        ChannelScope = (int)q.ChannelScope,
                        CustomName = q.CustomName ?? "",
                        ReplaceTitle = q.ReplaceTitle,
                        State = (int)q.State,
                        SavedFile = q.SavedFile ?? "",
                        ErrorText = q.ErrorText ?? ""
                    });
                }
            }
            var ser = new JavaScriptSerializer { MaxJsonLength = 16 * 1024 * 1024 };
            return ser.Serialize(list);
        }

        internal static List<QueuedDownloadItem> DeserializeQueueEntries(string rawJson, string fallbackFolder)
        {
            var restored = new List<QueuedDownloadItem>();
            if (String.IsNullOrWhiteSpace(rawJson)) return restored;
            var ser = new JavaScriptSerializer { MaxJsonLength = 16 * 1024 * 1024 };
            var entries = ser.Deserialize<List<SavedQueueEntry>>(rawJson);
            if (entries == null) return restored;

            var knownFormats = new[] {
                ExportFormat.Mp4H264, ExportFormat.Mp4Hevc, ExportFormat.MkvCopy,
                ExportFormat.MovProRes, ExportFormat.MovDnxhr, ExportFormat.WebmVp9,
                ExportFormat.Mp3, ExportFormat.M4a, ExportFormat.Flac, ExportFormat.Wav
            };

            for (int i = 0; i < entries.Count; i++) {
                var e = entries[i];
                if (e == null || String.IsNullOrWhiteSpace(e.Url)) continue;
                var vidFmt = Array.IndexOf(knownFormats, (ExportFormat)e.VideoFormat) >= 0 ? (ExportFormat)e.VideoFormat : ExportFormat.Mp4H264;
                var audFmt = Array.IndexOf(AudioFormatOrder, (ExportFormat)e.AudioFormat) >= 0 ? (ExportFormat)e.AudioFormat : ExportFormat.Mp3;
                var cmp = e.Compression == 0 ? CompressionMode.None
                    : (Array.IndexOf(CompressionPresetOrder, (CompressionMode)e.Compression) >= 0 ? (CompressionMode)e.Compression : CompressionMode.None);
                var scope = (e.ChannelScope >= 0 && e.ChannelScope <= 3) ? (ChannelTabScope)e.ChannelScope : ChannelTabScope.VideosOnly;

                if (e.State == (int)QueueItemState.Completed || e.State == (int)QueueItemState.Cancelled)
                    continue; // Auto-prune finished or skipped entries

                QueueItemState st = e.State == (int)QueueItemState.Failed
                    ? QueueItemState.Failed
                    : QueueItemState.Pending; // Both Pending (0) and interrupted Downloading (1) resume as Pending

                restored.Add(new QueuedDownloadItem {
                    Id = String.IsNullOrWhiteSpace(e.Id) ? Guid.NewGuid().ToString("N") : e.Id,
                    Url = Engine.NormalizeBilibiliUrlString(e.Url.Trim()),
                    DisplayTitle = e.DisplayTitle ?? "",
                    Folder = String.IsNullOrWhiteSpace(e.Folder) ? fallbackFolder : e.Folder,
                    QualityIndex = Math.Max(0, Math.Min(4, e.QualityIndex)),
                    VideoFormat = vidFmt,
                    AudioFormat = audFmt,
                    NoAudio = e.NoAudio,
                    ForResolve = e.ForResolve,
                    Compression = cmp,
                    ChannelScope = scope,
                    CustomName = e.CustomName ?? "",
                    ReplaceTitle = e.ReplaceTitle,
                    State = st,
                    ProgressPercent = -1,
                    SavedFile = e.SavedFile ?? "",
                    ErrorText = e.ErrorText ?? ""
                });
            }
            return restored;
        }

        void SaveQueueState()
        {
            if (!persistSettings) return;
            try {
                string payload = SerializeQueueEntries(downloadQueue);
                lock (queueSaveLock) {
                    string tmp = queuePath + ".tmp";
                    File.WriteAllText(tmp, payload, new UTF8Encoding(false));
                    File.Copy(tmp, queuePath, true);
                    try { File.Delete(tmp); } catch { }
                }
            } catch { }
        }

        void LoadQueueState()
        {
            if (!persistSettings) return;
            try {
                if (!File.Exists(queuePath)) return;
                string raw = File.ReadAllText(queuePath, Encoding.UTF8);
                var rawEntries = new JavaScriptSerializer { MaxJsonLength = 16 * 1024 * 1024 }.Deserialize<List<SavedQueueEntry>>(raw);
                int rawCount = rawEntries != null ? rawEntries.Count : 0;
                var restored = DeserializeQueueEntries(raw, home);
                downloadQueue.Clear();
                downloadQueue.AddRange(restored);
                if (restored.Count != rawCount) SaveQueueState();

                var missingTitlePreviews = new List<LinkPreviewItem>();
                for (int i = 0; i < downloadQueue.Count; i++) {
                    var q = downloadQueue[i];
                    if (String.IsNullOrWhiteSpace(q.DisplayTitle)) {
                        var ph = LinkPreviewService.GetOrCreatePlaceholder(q.Url, q.ChannelScope);
                        if (ph != null && !ph.Loaded && !ph.Scanning && missingTitlePreviews.Count < 16)
                            missingTitlePreviews.Add(ph);
                    }
                }
                if (missingTitlePreviews.Count > 0) {
                    LinkPreviewService.FetchBatchAsync(missingTitlePreviews, CancellationToken.None, delegate {
                        Ui(delegate { if (!IsDisposed) SyncQueueTitlesFromPreviews(); });
                    }, true);
                }
            } catch { }
        }

        public sealed class SavedQueueEntry
        {
            public string Id { get; set; }
            public string Url { get; set; }
            public string DisplayTitle { get; set; }
            public string Folder { get; set; }
            public int QualityIndex { get; set; }
            public int VideoFormat { get; set; }
            public int AudioFormat { get; set; }
            public bool NoAudio { get; set; }
            public bool ForResolve { get; set; }
            public int Compression { get; set; }
            public int ChannelScope { get; set; }
            public string CustomName { get; set; }
            public bool ReplaceTitle { get; set; }
            public int State { get; set; }
            public string SavedFile { get; set; }
            public string ErrorText { get; set; }
        }

        public sealed class Settings
        {
            public string Folder { get; set; }
            public int Quality { get; set; }
            public int Format { get; set; }
            public int AudioFormat { get; set; }
            public bool? NoAudio { get; set; }
            public bool? ForResolve { get; set; }
            public bool? CompressEnabled { get; set; }
            public int? CompressMode { get; set; }
            public int? ChannelScope { get; set; }
            public string CustomName { get; set; }
            public bool? ReplaceTitle { get; set; }
            public string Language { get; set; }
            public int Version { get; set; }

            internal ExportFormat ResolveVideoFormat(out bool resolvedNoAudio)
            {
                if (Version >= 5) {
                    resolvedNoAudio = NoAudio ?? true;
                    var known = new[] {
                        ExportFormat.Mp4H264, ExportFormat.Mp4Hevc, ExportFormat.MkvCopy,
                        ExportFormat.MovProRes, ExportFormat.MovDnxhr, ExportFormat.WebmVp9,
                        ExportFormat.Mp3, ExportFormat.M4a, ExportFormat.Flac, ExportFormat.Wav
                    };
                    var candidate = (ExportFormat)Format;
                    return Array.IndexOf(known, candidate) >= 0 ? candidate : ExportFormat.Mp4H264;
                }
                if (Version >= 3) {
                    if (Format == 4) { resolvedNoAudio = false; return ExportFormat.Mp4H264; }
                    if (Format == 5) { resolvedNoAudio = true; return ExportFormat.MovDnxhr; }
                    if (Format == 1) { resolvedNoAudio = false; return ExportFormat.MovDnxhr; }
                    resolvedNoAudio = true;
                    return ExportFormat.Mp4H264;
                }
                if (Format == 1) { resolvedNoAudio = false; return ExportFormat.MovDnxhr; }
                resolvedNoAudio = true;
                return ExportFormat.Mp4H264;
            }

            internal ExportFormat ResolveAudioFormat()
            {
                if (Version >= 5) {
                    var candidate = (ExportFormat)AudioFormat;
                    return Array.IndexOf(AudioFormatOrder, candidate) >= 0 ? candidate : ExportFormat.Mp3;
                }
                if (Version >= 2 && AudioFormat == 1) return ExportFormat.Wav;
                return ExportFormat.Mp3;
            }
        }

        sealed class FormatOption
        {
            public readonly ExportFormat Format;
            readonly string label;

            public FormatOption(ExportFormat format, string label) { Format = format; this.label = label; }
            public override string ToString() { return label; }
        }

        internal sealed class LinkRow
        {
            readonly MainWindow owner;
            public readonly TableLayoutPanel Container;
            public readonly PillBadge NumberBadge;
            public readonly RoundedInputFrame InputFrame;
            public readonly SmartUrlBox Input;
            public readonly ModernButton PasteButton;
            public readonly ModernButton QualityButton;
            public readonly ModernButton FolderButton;
            public readonly ModernButton QueueButton;
            public readonly ModernButton RemoveButton;

            public int CustomQualityIndex = -1; // -1 = Auto (inherit main Quality), 0..4 = per-link override
            public string CustomFolder = "";

            public LinkRow(MainWindow owner, string initialText)
            {
                this.owner = owner;
                Container = new TableLayoutPanel {
                    Dock = DockStyle.Top, Height = S(44), ColumnCount = 7, RowCount = 1,
                    Margin = Padding.Empty, Padding = new Padding(0, 0, 0, S(8)), BackColor = Theme.Card
                };
                Container.ColumnStyles.Add(new ColumnStyle(SizeType.Absolute, 0));
                Container.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 100));
                Container.ColumnStyles.Add(new ColumnStyle(SizeType.AutoSize));
                Container.ColumnStyles.Add(new ColumnStyle(SizeType.AutoSize));
                Container.ColumnStyles.Add(new ColumnStyle(SizeType.AutoSize));
                Container.ColumnStyles.Add(new ColumnStyle(SizeType.AutoSize));
                Container.ColumnStyles.Add(new ColumnStyle(SizeType.AutoSize));
                Container.RowStyles.Add(new RowStyle(SizeType.Percent, 100));

                NumberBadge = new PillBadge {
                    Anchor = AnchorStyles.Left, Margin = new Padding(0, 0, S(6), 0),
                    Font = UiScale.Font(8.5F, FontStyle.Bold), Height = S(24), HorizontalPadding = 6,
                    Visible = false
                };

                Input = new SmartUrlBox {
                    Text = initialText ?? "",
                    Placeholder = Loc.T("links.placeholder"),
                    AccessibleName = "Video or playlist link"
                };
                InputFrame = new RoundedInputFrame(Input) { Dock = DockStyle.Fill, Height = S(36), Margin = Padding.Empty };
                Input.TextChanged += delegate { owner.RefreshLinksSummary(); };
                Input.KeyDown += delegate(object sender, KeyEventArgs e) {
                    if (e.KeyCode == Keys.Enter && e.Shift) {
                        e.SuppressKeyPress = true;
                        e.Handled = true;
                        owner.AddLinkRow("", true);
                    }
                };

                PasteButton = new ModernButton {
                    Variant = ButtonVariant.Secondary, Text = Loc.T("btn.paste"),
                    Width = S(78), Height = S(36), Margin = new Padding(S(6), 0, 0, 0),
                    Font = UiScale.Font(8.8F)
                };
                PasteButton.Click += delegate {
                    string clip = TryReadClipboardText();
                    if (!String.IsNullOrEmpty(clip)) Input.PasteNormalized(clip, true);
                };

                // Small Button 1: Per-link Quality selector (Auto / 4K / 1080p / 720p / 480p / Audio)
                QualityButton = new ModernButton {
                    Variant = ButtonVariant.Secondary, Text = Loc.ShortQualityLabel(-1),
                    Width = S(70), Height = S(36), Margin = new Padding(S(5), 0, 0, 0),
                    Font = UiScale.Font(8.5F, FontStyle.Bold), DrawChevron = true
                };
                QualityButton.Click += delegate {
                    var opts = new[] {
                        Loc.T("q.menu_auto"), Loc.T("q.best"), Loc.T("q.1080"), Loc.T("q.720"), Loc.T("q.480"), Loc.T("q.audio")
                    };
                    DarkMenuPopup.Show(Container, QualityButton.Bounds, opts, CustomQualityIndex + 1, delegate(int picked) {
                        CustomQualityIndex = picked - 1;
                        RefreshOverrideVisuals();
                    });
                };

                // Small Button 2: Per-link Custom Save Folder picker
                FolderButton = new ModernButton {
                    Variant = ButtonVariant.Secondary, Text = "",
                    Width = S(36), Height = S(36), Margin = new Padding(S(5), 0, 0, 0),
                    DrawFolderIcon = true
                };
                FolderButton.Click += delegate {
                    if (String.IsNullOrWhiteSpace(CustomFolder)) {
                        string picked = owner.PickFolderDialog(owner.CurrentMainFolderPath());
                        if (!String.IsNullOrWhiteSpace(picked)) {
                            CustomFolder = picked;
                            RefreshOverrideVisuals();
                        }
                    } else {
                        var opts = new[] {
                            Loc.T("folder.menu_pick"),
                            Loc.F("folder.menu_reset", owner.CurrentMainFolderPath())
                        };
                        DarkMenuPopup.Show(Container, FolderButton.Bounds, opts, 0, delegate(int idx) {
                            if (idx == 0) {
                                string picked = owner.PickFolderDialog(CustomFolder);
                                if (!String.IsNullOrWhiteSpace(picked)) CustomFolder = picked;
                            } else {
                                CustomFolder = "";
                            }
                            RefreshOverrideVisuals();
                        });
                    }
                };

                // Small Button 3: Add this row directly to Live Queue (+ Queue)
                QueueButton = new ModernButton {
                    Variant = ButtonVariant.SoftAccent, Text = Loc.T("btn.row_queue"),
                    Width = S(84), Height = S(36), Margin = new Padding(S(5), 0, 0, 0),
                    Font = UiScale.Font(8.6F, FontStyle.Bold)
                };
                QueueButton.Click += delegate { owner.EnqueueSingleRow(this); };

                RemoveButton = new ModernButton {
                    Variant = ButtonVariant.DangerIcon, Text = "×",
                    Width = S(34), Height = S(36), Margin = new Padding(S(5), 0, 0, 0),
                    Font = UiScale.Font(12F, FontStyle.Bold)
                };
                RemoveButton.Click += delegate { owner.RemoveOrClearLinkRow(this); };

                Container.Controls.Add(NumberBadge, 0, 0);
                Container.Controls.Add(InputFrame, 1, 0);
                Container.Controls.Add(PasteButton, 2, 0);
                Container.Controls.Add(QualityButton, 3, 0);
                Container.Controls.Add(FolderButton, 4, 0);
                Container.Controls.Add(QueueButton, 5, 0);
                Container.Controls.Add(RemoveButton, 6, 0);
                RefreshOverrideVisuals();
            }

            public void ResetOverrides()
            {
                CustomQualityIndex = -1;
                CustomFolder = "";
                RefreshOverrideVisuals();
            }

            static string TryReadClipboardText()
            {
                for (int attempt = 0; attempt < 4; attempt++) {
                    try {
                        return Clipboard.ContainsText() ? Clipboard.GetText() : "";
                    } catch {
                        Thread.Sleep(20);
                    }
                }
                return "";
            }

            public void RefreshOverrideVisuals()
            {
                QualityButton.Text = Loc.ShortQualityLabel(CustomQualityIndex);
                QualityButton.Variant = CustomQualityIndex >= 0 ? ButtonVariant.SoftAccent : ButtonVariant.Secondary;
                Size qSz = TextRenderer.MeasureText(QualityButton.Text, QualityButton.Font, Size.Empty, TextFormatFlags.NoPadding | TextFormatFlags.SingleLine);
                QualityButton.Width = Math.Max(S(68), qSz.Width + S(28));

                bool hasFolder = !String.IsNullOrWhiteSpace(CustomFolder);
                FolderButton.Variant = hasFolder ? ButtonVariant.SoftAccent : ButtonVariant.Secondary;
                owner.tips.SetToolTip(QualityButton, Loc.T("tip.row_quality"));
                owner.tips.SetToolTip(FolderButton, hasFolder ? Loc.F("tip.row_folder_set", CustomFolder) : Loc.T("tip.row_folder"));
                owner.tips.SetToolTip(QueueButton, Loc.T("tip.row_queue"));
            }

            public void ApplyLanguage()
            {
                Input.Placeholder = Loc.T("links.placeholder");
                PasteButton.Text = Loc.T("btn.paste");
                Size pSz = TextRenderer.MeasureText(PasteButton.Text, PasteButton.Font, Size.Empty, TextFormatFlags.NoPadding | TextFormatFlags.SingleLine);
                PasteButton.Width = Math.Max(S(74), pSz.Width + S(20));

                QueueButton.Text = Loc.T("btn.row_queue");
                Size qSz = TextRenderer.MeasureText(QueueButton.Text, QueueButton.Font, Size.Empty, TextFormatFlags.NoPadding | TextFormatFlags.SingleLine);
                QueueButton.Width = Math.Max(S(80), qSz.Width + S(20));
                RefreshOverrideVisuals();
            }

            public void UpdateIndex(int number, bool showNumber)
            {
                NumberBadge.Visible = showNumber;
                NumberBadge.SetStyle(number.ToString(CultureInfo.InvariantCulture),
                    Theme.NeutralPillBg, Theme.NeutralPillBorder, Theme.TextSecondary);
                NumberBadge.Width = S(26);
                Container.ColumnStyles[0].Width = showNumber ? S(34) : 0;
                Input.AccessibleName = "Link " + number.ToString(CultureInfo.InvariantCulture);
            }

            public void SetEnabled(bool enabled)
            {
                InputFrame.SetLocked(!enabled);
                PasteButton.Enabled = QualityButton.Enabled = FolderButton.Enabled = QueueButton.Enabled = RemoveButton.Enabled = enabled;
            }
        }
    }
}
