using System;
using System.Linq;
using System.Web.Script.Serialization;
using System.Windows.Forms;

namespace YTDownload
{
    internal sealed partial class MainWindow
    {
        internal object RunUiRegression()
        {
            int dropdownCycles = 0, selections = 0, requests = 0, parserChecks = 0, previewAndNamingChecks = 0, langChecks = 0;

            // 1. Default state: English, MP4 (H.264), No audio = true, Resolve = true, CustomName = "" (empty with gray placeholder), ReplaceTitle = false.
            Require(Loc.CurrentCode == "en" && start.Text == "Download", "Default language is English");
            Require(!Loc.Languages.Any(l => l.Code == "ru"), "Russian language is completely removed");
            Require(Loc.Languages.Any(l => l.Code == "uk" && l.NativeName == "Українська"), "Ukrainian language is available");
            Require(languageBox.Left >= 0 && languageBox.Right <= languageBox.Parent.ClientSize.Width,
                "Language selector is unclipped inside header");
            Require(format.Items[0].ToString() == "MP4 (H.264)", "Default #1 format is MP4 (H.264)");
            Require(noAudioBox.Checked && resolveBox.Checked, "No audio and Resolve checkboxes are checked by default");
            Require(customNameInput.Text == "" && !replaceTitleBox.Checked, "Custom name defaults to empty string with Replace title unchecked");
            Require(customNameInput.Placeholder.Contains("leave empty"), "Custom name shows clear gray placeholder explaining original filename behavior");
            Require(namingPreviewLabel.Text.Contains("(.mp4)"), "Empty custom name preview shows Original filename (.mp4)");
            Require(browse.Height == S(40) && reset.Height == S(40) && browse.Variant == ButtonVariant.HighContrastAccent,
                "Save Location buttons use larger S(40) high-contrast styling");
            langChecks++;

            // 2. Verify dynamic preview quality resolution & timing formatting!
            previewAndNamingChecks += VerifyDynamicPreviewQualityAndNaming();

            // 3. Smart URL parser checks.
            parserChecks += VerifyUrlParser();

            // 4. Multi-row UI + live preview cards checks.
            previewAndNamingChecks += VerifyMultiRowAndPreviews();

            // 5. Smart Update Engine button muted state + tooltip check.
            engineUpdate = new EngineUpdateInfo { State = EngineUpdateState.UpToDate, LocalVersion = "2026.12.15", RemoteVersion = "2026.12.15" };
            checkingEngineUpdate = false;
            RefreshUpdateButtonAppearance();
            Require(update.VisualMuted && tips.GetToolTip(update).Contains("Updated"), "Up-to-date engine mutes Update button and shows Updated tooltip");

            // 6. Language switching & auto-persistence checks across all 8 languages.
            langChecks += VerifyLanguagesAndPersistence();

            // 7. Verify Resolve checkbox filters raw MKV/WebM when ON and exposes all 10 formats when OFF.
            SetLanguageByCode("en", false);
            ClearAllLinks();
            url.Text = "https://www.youtube.com/watch?v=jNQXAC9IVRw";
            folder.Text = home;
            int[] heights = { 0, 1080, 720, 480, 0 };

            resolveBox.Checked = true;
            Require(format.Items.Count == 8, "Resolve mode exposes 8 Resolve-compatible formats (4 video + 4 audio)");
            resolveBox.Checked = false;
            Require(format.Items.Count == 10, "Unchecking Resolve unlocks all 10 formats including MKV Copy and WebM VP9");

            var allTen = new[] {
                ExportFormat.Mp4H264, ExportFormat.Mp4Hevc, ExportFormat.MkvCopy,
                ExportFormat.MovProRes, ExportFormat.MovDnxhr, ExportFormat.WebmVp9,
                ExportFormat.Mp3, ExportFormat.M4a, ExportFormat.Flac, ExportFormat.Wav
            };
            var audioFour = new[] {
                ExportFormat.Mp3, ExportFormat.M4a, ExportFormat.Flac, ExportFormat.Wav
            };

            for (int round = 0; round < 6; round++) {
                for (int q = 0; q < quality.Items.Count; q++) {
                    quality.Focus(); quality.DroppedDown = true; Application.DoEvents();
                    quality.SelectedIndex = q; selections++;
                    quality.DroppedDown = false; Application.DoEvents(); dropdownCycles++;
                    var expectedFormats = q == 4 ? audioFour : allTen;
                    Require(format.Items.Count == expectedFormats.Length, "Format dropdown item count matches mode");

                    for (int f = 0; f < expectedFormats.Length; f++) {
                        format.Focus(); format.DroppedDown = true; Application.DoEvents();
                        format.SelectedIndex = f; selections++;
                        format.DroppedDown = false; Application.DoEvents(); dropdownCycles++;

                        bool isAudioFmt = Engine.IsAudio(expectedFormats[f]);
                        if (!isAudioFmt) {
                            foreach (bool mute in new[] { true, false }) {
                                noAudioBox.Checked = mute;
                                var req = CreateRequest(); requests++;
                                Require(req.Format == expectedFormats[f] && req.Height == heights[q] && req.NoAudio == mute && !req.ForResolve,
                                    "Video request reflects format, height, NoAudio, and ForResolve");
                            }
                            noAudioBox.Checked = true;
                        } else {
                            Require(!noAudioBox.Enabled && !noAudioBox.Checked, "Audio format disables No audio checkbox");
                            var req = CreateRequest(); requests++;
                            Require(req.Format == expectedFormats[f] && !req.NoAudio, "Audio request sets NoAudio=false");
                        }
                    }
                }
            }
            for (int i = 0; i < 30; i++) {
                quality.Focus(); quality.DroppedDown = true; Application.DoEvents();
                quality.DroppedDown = false; Application.DoEvents(); dropdownCycles++;
                format.Focus(); format.DroppedDown = true; Application.DoEvents();
                format.DroppedDown = false; Application.DoEvents(); dropdownCycles++;
                languageBox.Focus(); languageBox.DroppedDown = true; Application.DoEvents();
                languageBox.DroppedDown = false; Application.DoEvents(); dropdownCycles++;
            }

            // Verify CustomName + ReplaceTitle + ForResolve + Ukrainian language survive settings serialization!
            resolveBox.Checked = true;
            quality.SelectedIndex = 0; format.SelectedIndex = 1; // HEVC
            noAudioBox.Checked = false;
            customNameInput.Text = "broll";
            replaceTitleBox.Checked = true;
            Require(namingPreviewLabel.Text.Contains("broll 01.mp4"), "Naming preview reflects 'broll 01.mp4'");
            SetLanguageByCode("uk", false);

            var serializer = new JavaScriptSerializer();
            var saved = serializer.Deserialize<Settings>(serializer.Serialize(CurrentSettings()));
            Require(saved.Language == "uk" && saved.CustomName == "broll" && saved.ReplaceTitle == true && saved.ForResolve == true,
                "Serialized settings preserve CustomName, ReplaceTitle, ForResolve, and Language");

            SetLanguageByCode("de", false);
            customNameInput.Text = "other";
            replaceTitleBox.Checked = false;
            resolveBox.Checked = false;
            ApplySettings(saved);
            var restoredReq = CreateRequest();
            Require(Loc.CurrentCode == "uk" && restoredReq.CustomName == "broll" && restoredReq.ReplaceTitle && restoredReq.ForResolve && !restoredReq.NoAudio,
                "All v2.3 settings restored accurately");

            // Reset cleanly & verify v6 -> v7 migration clears legacy auto-filled "downloaded" to empty ""
            ApplySettings(new Settings { Version = 6, Quality = 1, Format = 0, CustomName = "downloaded", Language = "en" });
            Require(customNameInput.Text == "" && !replaceTitleBox.Checked && resolveBox.Checked && noAudioBox.Checked,
                "v6 -> v7 migration clears default 'downloaded' tag to empty, ReplaceTitle=false, ForResolve=true, NoAudio=true");

            quality.DroppedDown = true; Application.DoEvents();
            return new {
                LanguageChecks = langChecks,
                SupportedLanguages = Loc.Languages.Select(l => l.Code).ToArray(),
                ParserChecks = parserChecks,
                PreviewAndNamingChecks = previewAndNamingChecks,
                DropdownOpenCloseCycles = dropdownCycles,
                QualityAndFormatSelections = selections,
                DownloadRequestsChecked = requests,
                SettingsMigration = true
            };
        }

        int VerifyDynamicPreviewQualityAndNaming()
        {
            int checks = 0;

            Require(LinkPreviewItem.FormatDuration(19) == "0:19", "19s formats as 0:19");
            Require(LinkPreviewItem.FormatDuration(314) == "5:14", "314s formats as 5:14");
            Require(LinkPreviewItem.FormatDuration(3735) == "1:02:15", "3735s formats as 1:02:15");
            checks++;

            // Video A has up to 4K60 (2160p60); Video B only has up to 240p.
            var vid4k = new LinkPreviewItem { DurationSeconds = 314 };
            vid4k.Streams.Add(new VideoStreamRes { Width = 3840, Height = 2160, Fps = 60, Label = "2160p60 HDR" });
            vid4k.Streams.Add(new VideoStreamRes { Width = 1920, Height = 1080, Fps = 60, Label = "1080p60" });
            vid4k.Streams.Add(new VideoStreamRes { Width = 1280, Height = 720, Fps = 60, Label = "720p60" });
            vid4k.Streams.Add(new VideoStreamRes { Width = 854, Height = 480, Fps = 30, Label = "480p" });

            var vid240 = new LinkPreviewItem { DurationSeconds = 19 };
            vid240.Streams.Add(new VideoStreamRes { Width = 320, Height = 240, Fps = 30, Label = "240p" });
            vid240.Streams.Add(new VideoStreamRes { Width = 192, Height = 144, Fps = 30, Label = "144p" });

            // Under "Best (up to 4K/8K)" (cap = 0):
            Require(vid4k.EffectiveQualityLabel(0, false) == "3840×2160" && vid240.EffectiveQualityLabel(0, false) == "320×240",
                "Best cap shows exact 3840×2160 pixel resolution for 4K video and 320×240 for low-res video");
            // Under "High · up to 1080p" (cap = 1080):
            Require(vid4k.EffectiveQualityLabel(1080, false) == "1920×1080" && vid240.EffectiveQualityLabel(1080, false) == "320×240",
                "1080p cap dynamically drops 4K video to 1920×1080 while keeping 240p video at 320×240");
            // Under "Medium · up to 720p" (cap = 720):
            Require(vid4k.EffectiveQualityLabel(720, false) == "1280×720" && vid240.EffectiveQualityLabel(720, false) == "320×240",
                "720p cap dynamically shows 1280×720 and 320×240");
            // Under "Compact · up to 480p" (cap = 480):
            Require(vid4k.EffectiveQualityLabel(480, false) == "854×480" && vid240.EffectiveQualityLabel(480, false) == "320×240",
                "480p cap dynamically shows 854×480 and 320×240");
            // Even when MP3 / Audio mode is selected on a video, keep showing its pixel resolution (and only show Audio when no video streams exist):
            Require(vid4k.EffectiveQualityLabel(0, true) == "3840×2160", "Audio mode on a video still displays video pixel resolution");
            var pureAudioTrack = new LinkPreviewItem { DurationSeconds = 180 };
            Require(pureAudioTrack.EffectiveQualityLabel(0, true) == "Audio", "Pure audio track without video streams shows Audio label");

            // Verify real YouTube watch HTML streamingData JSON parser (with nested initRange/indexRange/colorInfo & vertical Shorts 1080x1920):
            string sampleWatchHtml = "var ytInitialPlayerResponse = {\"streamingData\":{\"expiresInSeconds\":\"21540\",\"adaptiveFormats\":[" +
                "{\"itag\":315,\"width\":3840,\"height\":2160,\"initRange\":{\"start\":\"0\",\"end\":\"228\"},\"fps\":60,\"qualityLabel\":\"2160p60\",\"colorInfo\":{\"primaries\":\"BT709\"},\"approxDurationMs\":\"313779\"}," +
                "{\"itag\":299,\"width\":1920,\"height\":1080,\"initRange\":{\"start\":\"0\",\"end\":\"740\"},\"fps\":60,\"qualityLabel\":\"1080p60\",\"approxDurationMs\":\"313779\"}" +
                "]},\"videoDetails\":{\"lengthSeconds\":\"314\"}};";
            var parsed4k = new LinkPreviewItem();
            LinkPreviewService.ParseYouTubeWatchHtml(parsed4k, sampleWatchHtml);
            Require(parsed4k.DurationSeconds == 314 && parsed4k.EffectiveQualityLabel(0, false) == "3840×2160" && parsed4k.EffectiveQualityLabel(1080, false) == "1920×1080",
                "Real nested streamingData JSON parses 3840×2160, 1920×1080, and 5:14 duration");

            string sampleVerticalShortHtml = "{\"streamingData\":{\"adaptiveFormats\":[" +
                "{\"itag\":137,\"width\":1080,\"height\":1920,\"initRange\":{\"start\":\"0\",\"end\":\"741\"},\"fps\":24,\"qualityLabel\":\"1080p\",\"approxDurationMs\":\"28749\"}," +
                "{\"itag\":136,\"width\":720,\"height\":1280,\"initRange\":{\"start\":\"0\",\"end\":\"741\"},\"fps\":24,\"qualityLabel\":\"720p\",\"approxDurationMs\":\"28749\"}" +
                "]}}";
            var parsedShort = new LinkPreviewItem();
            LinkPreviewService.ParseYouTubeWatchHtml(parsedShort, sampleVerticalShortHtml);
            Require(parsedShort.DurationSeconds == 29 && parsedShort.EffectiveQualityLabel(1080, false) == "1080×1920" && parsedShort.EffectiveQualityLabel(720, false) == "720×1280",
                "Vertical 9:16 Short parses approxDurationMs fallback (29s) and caps accurately at 1080×1920 / 720×1280");
            checks++;

            return checks;
        }

        int VerifyLanguagesAndPersistence()
        {
            int checks = 0;
            quality.SelectedIndex = 1;
            format.SelectedIndex = 0;
            for (int i = 0; i < Loc.Languages.Length; i++) {
                languageBox.SelectedIndex = i;
                Application.DoEvents();
                string expected = Loc.Languages[i].Code;
                Require(Loc.CurrentCode == expected, "Switching language updates active language to " + expected);
                Require(start.Text == Loc.T("btn.download"), "Primary button text updates live for " + expected);
                Require(noAudioBox.Text == Loc.T("chk.no_audio") && resolveBox.Text == Loc.T("chk.resolve"), "Toggles localize for " + expected);
                Require(replaceTitleBox.Text == Loc.T("chk.replace_title"), "Replace title checkbox localizes for " + expected);
                Require(languageBox.Left >= 0 && languageBox.Right <= languageBox.Parent.ClientSize.Width,
                    "Language selector unclipped in " + expected);
                checks++;
            }
            return checks;
        }

        int VerifyUrlParser()
        {
            int checks = 0;
            var r1 = Engine.ExtractUrls(
                "https://youtu.be/dQw4w9WgXcQhttps://www.youtube.com/watch?v=jNQXAC9IVRw&t=12s" +
                "https://www.youtube.com/shorts/Shl_L-iR150https://www.youtube.com/playlist?list=PL1234567890");
            Require(r1.Urls.Count == 4 && r1.PlaylistCount == 1, "Glued https links split cleanly");
            checks++;

            var r2 = Engine.ExtractUrls("дивисьhttps://youtu.be/dQw4w9WgXcQкрутевідео");
            Require(r2.Urls.Count == 1 && r2.Urls[0] == "https://youtu.be/dQw4w9WgXcQ", "Glued Cyrillic around link stripped cleanly");
            checks++;

            return checks;
        }

        int VerifyMultiRowAndPreviews()
        {
            int checks = 0;
            ClearAllLinks();
            linkRows[0].Input.Text = "https://youtu.be/aaa11111111https://youtu.be/bbb22222222";
            Application.DoEvents();
            Require(previewStrip.Visible && PreviewCardCount == 2, "2 glued videos in 1 row show 2 preview cards");
            checks++;

            ClearAllLinks();
            Application.DoEvents();
            Require(linkRows.Count == 1 && !previewStrip.Visible && PreviewCardCount == 0, "ClearAllLinks resets cleanly");
            checks++;

            return checks;
        }

        static void Require(bool condition, string message)
        {
            if (!condition) throw new InvalidOperationException("UI regression: " + message);
        }
    }
}
