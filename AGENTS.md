# AGENTS.md — AI Agent & Developer Architecture Guide

This document provides a concise, machine-friendly blueprint of **YTDownload** so AI coding agents and contributors can navigate, modify, build, and verify both native desktop editions without guesswork.

## 1. Product Philosophy
- **Zero clutter, zero setup:** A clean, standalone desktop video & playlist downloader with bundled media tools (`yt-dlp`, `ffmpeg`, `ffprobe`, `deno`) and zero runtime dependencies for end users.
- **Two 100% native desktop apps sharing identical UX and feature parity:**
  - **Windows (`windows/source/`):** Native C# / WinForms targeting `.NET Framework 4.0+` (`csc.exe`, zero external NuGet packages).
  - **macOS (`macos/`):** Native Swift 5 / AppKit targeting `macOS 12.0+` Universal Binary (`arm64` + `x86_64` via `swiftc` + `lipo`, zero external SwiftPM packages).

## 2. Repository Structure
```text
YTDownload/
├── README.md                     # Minimalist end-user landing page & 1-click downloads
├── AGENTS.md                     # AI agent & developer technical specification
├── LICENSE                       # MIT License
├── .github/workflows/release.yml # Clean-room CI/CD building Windows .zip & macOS .dmg/.zip
├── docs/images/                  # Hero banner, download badges, Windows & macOS UI screenshots
├── windows/source/
│   ├── build.ps1                 # Compiles windows/YTDownload.exe via Framework64 csc.exe (/debug- /optimize+)
│   ├── MainWindow.cs             # Main layout, settings v7 persistence, CLI flags (--ui-test, --preview-multi)
│   ├── ModernControls.cs         # Custom DPI-scaled dark controls (ModernSelect, ModernCheckBox, SmartUrlBox)
│   ├── PreviewService.cs         # Async CDN thumbnail + oEmbed + YouTube streamingData resolution/duration parser
│   ├── Engine.cs                 # Multi-URL parser, yt-dlp runner, FFmpeg Resolve CFR / HDR->SDR pipeline, file naming
│   ├── Localization.cs           # 8 languages (en, uk, ko, es, de, fr, ja, zh)
│   └── UiRegression.cs           # Automated UI, parser, resolution, and settings migration regression suite
└── macos/
    ├── build-macos.sh            # Compiles Universal YTDownload.app, generates AppIcon.icns, bundles universal tools
    ├── Resources/Info.plist      # macOS bundle metadata (io.github.happywizardrtfx.ytdownload)
    └── Sources/
        ├── main.swift            # App entry, Edit menu, MainWindowController, --ui-test & --render-preview CLI modes
        ├── StudioControls.swift  # Custom dark AppKit views (StudioSelect, StudioButton, StudioCheckPill, PreviewStripView)
        ├── Engine.swift          # URLParser, PreviewService, ToolPaths, DownloadEngine, writable yt-dlp updater
        └── Localization.swift    # Identical 8-language localization table
```

## 3. Core Technical Invariants (Keep in Sync Across Both Platforms)
1. **Offline Glued Multi-URL Parser (`Engine.ExtractUrls` / `URLParser.extractUrls`):**
   - Splits arbitrarily glued links with zero spaces (e.g. `https://youtu.be/AAAhttps://www.youtube.com/watch?v=BBB`), bare domains (`youtu.be/...`), mixed surrounding text (including glued non-ASCII/Cyrillic text), and strips invisible zero-width characters while deduplicating canonical video/playlist IDs.
2. **Dynamic Pixel Resolution & Timing Previews (`PreviewService`):**
   - Extracts real video stream dimensions (`Width×Height`, e.g. `3840×2160`, `1920×1080`, `1080×1920`, `320×240`) and exact duration (`5:14`) from YouTube `streamingData` JSON (balanced-brace extraction + JSON deserialization, with `approxDurationMs` and `yt-dlp` fallbacks).
   - Recalculates displayed pixel dimensions dynamically when `QUALITY` (`Best`, `1080p`, `720p`, `480p`, `Audio only`) changes, using `effectiveRes = min(width, height)` to match `yt-dlp --format-sort res:<cap>` across both horizontal 16:9 videos and vertical 9:16 Shorts.
   - Never hides video pixel dimensions when an audio export format (`MP3`, `WAV`, etc.) is selected; only displays `Audio` when a source has no video streams.
3. **Export Formats & Toggles:**
   - 10 formats: `MP4 (H.264)` (default), `MP4 (H.265 / HEVC)` (`hvc1` tag), `MKV (Original · Fast Copy)`, `MOV (Apple ProRes 422)`, `MOV (DNxHR HQX · Resolve)`, `WebM (VP9)`, `MP3 (320 kbps)`, `M4A (AAC 320 kbps)`, `FLAC (Lossless)`, `WAV (PCM 24-bit / 48 kHz)`.
   - `No audio` checkbox (checked by default for video formats): strips audio (`-an`) and downloads video-only stream (`bestvideo*/best`).
   - `Resolve` checkbox (checked by default): filters raw `MKV`/`WebM` out of video formats and enforces DaVinci Resolve compatibility (CFR `-fps_mode cfr`, even dimensions, 48 kHz audio, HDR → SDR Rec.709 tone-mapping). Unchecking unlocks all 10 formats and fast stream-copy remuxing for SDR H.264/HEVC MP4.
4. **File Naming (`customName` + `replaceTitle`):**
   - Starts **empty (`""`)** by default with an explicit gray placeholder explaining that leaving it empty preserves original filenames.
   - When non-empty and `Replace title` is unchecked: appends ` - <tag>` to original titles (`Video Title - tag.mp4`).
   - When `Replace title` is checked: replaces original titles and numbers files sequentially with zero-padded indices (`tag 01.mp4`, `tag 02.mp4`, `tag 03.mp4`…; falls back to `video 01.mp4` if input is empty).
5. **Localization:**
   - 8 languages (`en` default, `uk`, `ko`, `es`, `de`, `fr`, `ja`, `zh`). Russian (`ru`) is intentionally excluded. Selected language persists automatically to `settings.json`.

## 4. Build & Automated Verification Commands

### Windows
```powershell
powershell -NoProfile -ExecutionPolicy Bypass -File .\windows\source\build.ps1
$p = Start-Process -FilePath .\windows\YTDownload.exe -ArgumentList @('--ui-test', 'report.json') -Wait -PassThru
if ($p.ExitCode -ne 0) { throw "UI regression failed" }
```
*(Note: Windows `csc.exe` targets C# 5.0 — avoid C# 6+ syntax such as `?.` or `$""` string interpolation in `windows/source/*.cs`.)*

### macOS
```bash
chmod +x macos/build-macos.sh
BUNDLE_TOOLS=1 PACKAGE_RELEASE=1 ./macos/build-macos.sh
./macos/dist/YTDownload.app/Contents/MacOS/YTDownload --ui-test macos-report.json
```
