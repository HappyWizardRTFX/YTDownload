using System;
using System.Linq;
using System.Web.Script.Serialization;

namespace YTDownload
{
    internal sealed partial class MainWindow
    {
        internal object RunUiRegression()
        {
            // 1. URL extraction: glued links and non-URL text around links.
            var extracted = Engine.ExtractUrls(
                "https://youtu.be/dQw4w9WgXcQhttps://www.youtube.com/watch?v=jNQXAC9IVRw&t=12s" +
                "https://www.youtube.com/shorts/Shl_L-iR150https://www.youtube.com/playlist?list=PL1234567890");
            Require(extracted.Urls.Count == 4 && extracted.PlaylistCount == 1, "Glued YouTube/Shorts/Playlist URLs split cleanly");
            var cyr = Engine.ExtractUrls("дивисьhttps://youtu.be/dQw4w9WgXcQкрутевідео");
            Require(cyr.Urls.Count == 1 && cyr.Urls[0] == "https://youtu.be/dQw4w9WgXcQ", "Surrounding Cyrillic stripped cleanly");

            var bili = Engine.ExtractUrls("https://www.bilibili.com/en/video/BV1to1VY3E39/?spm_id_from=333.1387.collection.video_card.click&p=2 https://www.bilibili.com/video/BV1sh4y1278M https://vimeo.com/266717949");
            Require(bili.Urls.Count == 3 &&
                bili.Urls[0] == "https://www.bilibili.com/video/BV1to1VY3E39?p=2" &&
                bili.Urls[1] == "https://www.bilibili.com/video/BV1sh4y1278M" &&
                bili.Urls[2] == "https://vimeo.com/266717949",
                "Bilibili (/en/video/ and /video/) and Vimeo URLs validate and extract idempotently");
            string vimId, vimHash;
            Require(Engine.TryExtractVimeoVideoId(new Uri("https://vimeo.com/266717949/ab12cd34"), out vimId, out vimHash) &&
                vimId == "266717949" && vimHash == "ab12cd34" &&
                Engine.BuildFallbackVimeoPlayerUrl(vimId, vimHash) == "https://player.vimeo.com/video/266717949?h=ab12cd34&app_id=122963",
                "Vimeo public and unlisted URLs map to authenticated player.vimeo.com endpoint");

            // 2. YouTube watch HTML streamingData parser (4K + 9:16 vertical Shorts).
            string watchHtml = "var ytInitialPlayerResponse = {\"streamingData\":{\"adaptiveFormats\":[" +
                "{\"itag\":315,\"width\":3840,\"height\":2160,\"fps\":60,\"qualityLabel\":\"2160p60\",\"approxDurationMs\":\"313779\"}," +
                "{\"itag\":299,\"width\":1920,\"height\":1080,\"fps\":60,\"qualityLabel\":\"1080p60\",\"approxDurationMs\":\"313779\"}" +
                "]},\"videoDetails\":{\"lengthSeconds\":\"314\"}};";
            var parsed = new LinkPreviewItem();
            LinkPreviewService.ParseYouTubeWatchHtml(parsed, watchHtml);
            Require(parsed.DurationSeconds == 314 && parsed.EffectiveQualityLabel(0, false) == "3840×2160" &&
                parsed.EffectiveQualityLabel(1080, false) == "1920×1080", "YouTube streamingData JSON parses 4K/1080p caps and duration");

            // 3. FFmpeg conversion command pipeline (catches broken flags, broken NoAudio, or broken Resolve/Audio codecs).
            var sampleMedia = new MediaInfo { Width = 1920, Height = 1080, VideoStreams = 1, Audio = true, VideoCodec = "h264", Fps = "30" };
            var silentResolve = Engine.ConversionArguments("in.mkv", "out.mp4", ExportFormat.Mp4H264, true, true, sampleMedia);
            Require(silentResolve[0] == "-hide_banner" && silentResolve.Contains("-an") && !silentResolve.Contains("0:a:0") &&
                silentResolve.Last() == "out.mp4", "NoAudio Resolve MP4 strips audio (-an) with clean FFmpeg header");

            var withAudioFast = Engine.ConversionArguments("in.mkv", "out.mp4", ExportFormat.Mp4H264, false, false, sampleMedia);
            Require(!withAudioFast.Contains("-an") && withAudioFast.Contains("copy"), "Audio-enabled non-Resolve SDR H.264 preserves audio and fast-copies video");

            var mp3Args = Engine.ConversionArguments("in.webm", "out.mp3", ExportFormat.Mp3, false, false, sampleMedia);
            Require(mp3Args.Contains("-vn") && mp3Args.Contains("libmp3lame"), "MP3 extraction strips video (-vn) and encodes libmp3lame");

            var sameResCompress = Engine.ConversionArguments("in.mkv", "out.mp4", ExportFormat.Mp4H264, false, false,
                CompressionMode.Balanced, GpuEncoderKind.NvidiaNvenc, new MediaInfo { Width = 3840, Height = 2160, Duration = 120, VideoStreams = 1, Audio = true, VideoCodec = "vp9", Fps = "60" });
            Require(sameResCompress.Contains("h264_nvenc") && !sameResCompress.Any(a => a.Contains("min(")), "Same-resolution compression preserves 4K without downscaling");

            var aiCompress = Engine.ConversionArguments("in.mkv", "out.mp4", ExportFormat.Mp4Hevc, false, false,
                CompressionMode.AiVision480p, GpuEncoderKind.None, sampleMedia);
            Require(aiCompress.Contains("libx265") && aiCompress.Contains("4") && aiCompress.Any(a => a.Contains("min(480,")) &&
                aiCompress.Contains("-aac_coder") && aiCompress.Contains("fast") && aiCompress.Contains("48000"),
                "AI Vision 480p caps FPS/resolution and enforces fast 48 kHz AAC encoder without twoloop hang");
            Require(Engine.ApplyChannelTabScope(new Uri("https://www.youtube.com/@BlenderOfficial"), ChannelTabScope.VideosOnly) == "https://www.youtube.com/@BlenderOfficial/videos",
                "Channel default scope targets /videos");

            // 4. User settings serialization & legacy migration safety.
            SetLanguageByCode("uk", false);
            customNameInput.Text = "broll";
            replaceTitleBox.Checked = true;
            resolveBox.Checked = true;
            noAudioBox.Checked = false;
            compressBox.Checked = true;
            compressPreset.SelectedIndex = 2; // Strong
            channelScopeBox.SelectedIndex = 1; // Shorts only
            var serializer = new JavaScriptSerializer();
            var roundTrip = serializer.Deserialize<Settings>(serializer.Serialize(CurrentSettings()));
            SetLanguageByCode("en", false);
            customNameInput.Text = "";
            compressBox.Checked = false;
            compressPreset.SelectedIndex = 1;
            channelScopeBox.SelectedIndex = 0;
            ApplySettings(roundTrip);
            url.Text = "https://www.youtube.com/watch?v=jNQXAC9IVRw";
            folder.Text = home;
            var req = CreateRequest();
            Require(Loc.CurrentCode == "uk" && req.CustomName == "broll" && req.ReplaceTitle && req.ForResolve && !req.NoAudio &&
                req.Compression == CompressionMode.Strong && req.ChannelScope == ChannelTabScope.ShortsOnly,
                "User settings serialize and restore without data loss");

            ApplySettings(new Settings { Version = 6, Quality = 1, Format = 0, CustomName = "downloaded", Language = "en" });
            Require(customNameInput.Text == "" && !replaceTitleBox.Checked && resolveBox.Checked && noAudioBox.Checked &&
                !compressBox.Checked && channelScopeBox.SelectedIndex == 0,
                "v6 -> v8 migration clears legacy 'downloaded' tag and defaults Channel scope to Videos only");

            // 5. Live download queue: per-link folder & per-link quality isolation (video + audio-only in separate folders).
            ClearAllLinks();
            string dirA = System.IO.Path.Combine(home, "QueueA");
            string dirB = System.IO.Path.Combine(home, "QueueB");
            linkRows[0].Input.Text = "https://www.youtube.com/watch?v=jNQXAC9IVRw";
            linkRows[0].CustomQualityIndex = 0; // Best 4K
            linkRows[0].CustomFolder = dirA;
            var row2 = AddLinkRow("https://www.youtube.com/watch?v=LXb3EKWsInQ", false);
            row2.CustomQualityIndex = 4; // Audio only
            row2.CustomFolder = dirB;
            var queued = EnqueueRowsFromInputs();
            Require(queued.Count == 2 &&
                queued[0].Folder == dirA && queued[0].EffectiveHeight == 0 && queued[0].EffectiveFormat == ExportFormat.Mp4H264 &&
                queued[1].Folder == dirB && queued[1].QualityIndex == 4 && queued[1].EffectiveFormat == ExportFormat.Mp3 &&
                linkRows.Count == 1 && linkRows[0].Input.Text == "",
                "Queue isolates per-link custom folder and custom quality (4K video + MP3 audio)");

            queued[0].State = QueueItemState.Downloading;
            queued[0].DisplayTitle = "Test Crash Recovery";
            string savedQueueJson = SerializeQueueEntries(queued);
            var restoredQueue = DeserializeQueueEntries(savedQueueJson, home);
            Require(restoredQueue.Count == 2 &&
                restoredQueue[0].State == QueueItemState.Pending &&
                restoredQueue[0].DisplayTitle == "Test Crash Recovery" &&
                restoredQueue[0].Folder == dirA &&
                restoredQueue[1].QualityIndex == 4 && restoredQueue[1].Folder == dirB,
                "Queue persistence restores interrupted Downloading items as Pending without data loss");

            // 6. Auto-prune Completed & Cancelled items on queue load while preserving Pending & Failed, plus nightly version comparison.
            string legacyQueueJson = "[" +
                "{\"Id\":\"done1\",\"Url\":\"https://youtu.be/dQw4w9WgXcQ\",\"Folder\":\"" + dirA.Replace("\\", "\\\\") + "\",\"State\":2}," +
                "{\"Id\":\"skip1\",\"Url\":\"https://youtu.be/jNQXAC9IVRw\",\"Folder\":\"" + dirA.Replace("\\", "\\\\") + "\",\"State\":4}," +
                "{\"Id\":\"fail1\",\"Url\":\"https://youtu.be/LXb3EKWsInQ\",\"Folder\":\"" + dirB.Replace("\\", "\\\\") + "\",\"State\":3,\"ErrorText\":\"HTTP Error 429\"}," +
                "{\"Id\":\"wait1\",\"Url\":\"https://vimeo.com/266717949\",\"Folder\":\"" + dirB.Replace("\\", "\\\\") + "\",\"State\":0}" +
                "]";
            var prunedQueue = DeserializeQueueEntries(legacyQueueJson, home);
            Require(prunedQueue.Count == 2 &&
                prunedQueue[0].State == QueueItemState.Failed && prunedQueue[0].ErrorText == "HTTP Error 429" &&
                prunedQueue[1].State == QueueItemState.Pending &&
                Engine.CompareYtDlpVersions("2026.12.22.232701", "2026.12.12") > 0 &&
                Engine.CompareYtDlpVersions("2026.12.22.232701", "2026.12.22.232701") == 0,
                "Legacy Completed/Cancelled queue rows auto-prune while Pending/Failed persist and nightly versions compare accurately");

            return new { CoreChecksPassed = 9 };
        }

        static void Require(bool condition, string message)
        {
            if (!condition) throw new InvalidOperationException("Core regression: " + message);
        }
    }
}
