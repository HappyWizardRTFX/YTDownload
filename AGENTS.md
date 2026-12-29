# AGENTS.md — AI Agent & Developer Architecture Guide

This document provides a concise, machine-friendly blueprint of **YTDownload 3.4** so AI coding agents and contributors can navigate, modify, build, and verify both native desktop editions without guesswork.

## 1. Product Philosophy
- **Zero clutter, zero setup:** A clean, standalone portable desktop video, playlist & full-channel downloader with bundled media tools (`yt-dlp`, `ffmpeg`, `ffprobe`, `deno`) and zero runtime dependencies for end users.
- **Two 100% native desktop apps sharing identical UX and feature parity:**
  - **Windows (`windows/source/`):** Native C# / WinForms targeting `.NET Framework 4.0+` (`csc.exe`, C# 5.0, zero external NuGet packages).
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
│   ├── MainWindow.cs             # Main layout, settings v8 persistence, CLI flags (--ui-test, --preview-compress)
│   ├── ModernControls.cs         # Custom DPI-scaled dark controls (ModernSelect, ModernCheckBox, SmartUrlBox)
│   ├── PreviewService.cs         # Async CDN thumbnail + oEmbed + streamingData + progressive --lazy-playlist channel scanner
│   ├── Engine.cs                 # Multi-URL & channel tab parser, GPU probe, SizeEstimator, 2-stage batch pipeline, FFmpeg GPU/CPU
│   ├── Localization.cs           # 8 languages (en, uk, ko, es, de, fr, ja, zh)
│   └── UiRegression.cs           # Concise core pipeline, parser, compression & settings safety checks
└── macos/
    ├── build-macos.sh            # Compiles Universal YTDownload.app, generates AppIcon.icns, bundles universal tools
    ├── Resources/Info.plist      # macOS bundle metadata (io.github.happywizardrtfx.ytdownload, v3.4.0)
    └── Sources/
        ├── main.swift            # App entry, Edit menu, MainWindowController, --ui-test & --render-preview CLI modes
        ├── StudioControls.swift  # Custom dark AppKit views (StudioSelect, StudioButton, StudioCheckPill, PreviewStripView)
        ├── Engine.swift          # URLParser, SizeEstimator, PreviewService, VideoToolbox GPU probe, pipelined DownloadEngine
        └── Localization.swift    # Identical 8-language localization table
```

## 3. Core Technical Invariants (Keep in Sync Across Both Platforms)
1. **Offline Glued Multi-URL & Channel Scope Parser (`Engine.ExtractUrls` / `URLParser.extractUrls` + `ApplyChannelTabScope`):**
   - Splits arbitrarily glued links with zero spaces, bare domains, and mixed surrounding text while deduplicating canonical IDs.
   - Normalizes international Bilibili URLs (`bilibili.com/<locale>/video/BV...` -> `www.bilibili.com/video/BV...`, preserving `?p=` episodes and expanding multi-part anthologies), resolves public & unlisted Vimeo URLs through Vimeo's oEmbed `player.vimeo.com/video/<id>?app_id=122963` endpoint (no Vimeo login required), and uses optional filter semantics (`!is_live & live_status!=?is_upcoming`) across all non-YouTube extractors.
   - Detects YouTube channel URLs (`/@handle`, `/channel/UC...`, `/c/...`, `/user/...`) and scopes them via the `Channel:` selector (`Videos only` -> `/videos` by default, `Shorts only` -> `/shorts`, `Streams only` -> `/streams`, or `All`).
2. **Progressive Channel Scanner & Live Total Size Estimator (`PreviewService` + `SizeEstimator`):**
   - Streams `yt-dlp --yes-playlist --flat-playlist --lazy-playlist -j` line-by-line so channels with 2,000+ videos begin displaying counts and `~MB / ~GB` estimates within ~1.8 seconds, caching completed entry lists so clicking `Download` skips re-scanning.
   - Dynamically recalculates per-card and total `~MB / ~GB` estimates in 0 ms whenever `QUALITY`, `EXPORT FORMAT`, `No audio`, `Compress`, or `CompressionMode` changes.
3. **Smart GPU Video Compression & AI Dataset Presets (`CompressionMode`):**
   - **Same-Resolution Presets (`Light`, `Balanced`, `Strong`, `Maximum`, `Target Size Max 50 / 25 / 10 MB`):** Preserve exact selected pixel dimensions (e.g. `3840×2160` stays `3840×2160`) using hardware GPU encoders (`hevc_nvenc`/`h264_nvenc`, `amf`, `qsv`, `hevc_videotoolbox`/`h264_videotoolbox`) probed via a 1-frame lavfi encode, with automatic transparent fallback to CPU (`libx265`/`libx264`).
   - **AI Vision Presets (`AI Vision HD 720p · 5 fps`, `AI Vision Tiny 480p · 4 fps`):** Cap `yt-dlp` download resolution (`--format-sort res:720` / `res:480`) for fast network transfer and encode long-GOP CFR video (~94%–97% smaller) preserving sharp UI/text readability for vision models.
4. **Live Non-Blocking Download Queue & Per-Link Overrides (`QueuedDownloadItem` / `DownloadQueueView` / `QueueListView`):**
   - Editor controls stay **unlocked while downloading**: users can paste new links, switch folders, or enqueue items mid-download without interrupting active transfers.
   - Every input row (`LinkRow` / `LinkRowView`) and queued item exposes **3 compact per-link controls**: custom **Quality** (`Auto`, `4K`, `1080p`, `720p`, `480p`, `Audio` — automatically switching between video and audio export formats), custom **Save Folder**, and **`+ Queue` / Remove (Skip)**.
5. **2,000-Video Bulk Reliability:**
   - Multi-video playlists and channels save into `<Save Location>/<Channel or Playlist Name>/`, record completed video IDs + mode signatures in `.ytdownload-done.txt` for instant auto-resume, persist unfinished/failed items in `queue.json` (auto-removing completed rows), pace requests (`--sleep-requests 1`) with a 3-strike `HTTP 429` pause circuit breaker, support optional `cookies.txt`, and allow on-demand nightly `yt-dlp` updates via an always-clickable `Update Engine` button.
   - 2-stage Producer/Consumer queue downloads Video `N+1` while FFmpeg GPU/CPU compresses Video `N` using `-aac_coder fast` (48 kHz) and a 300-second process stall watchdog so digital-silence streams can never hang overnight batches.
6. **Export Formats, Toggles, Naming & Localization:**
   - 10 formats (`MP4 H.264`, `MP4 HEVC`, `MKV`, `MOV ProRes 422`, `MOV DNxHR HQX`, `WebM VP9`, `MP3`, `M4A`, `FLAC`, `WAV`), `No audio` + `Resolve` toggles, empty-by-default `FILE NAMING` + `Replace title` (`01, 02, 03…`), and 8 languages (`en` default, `uk`, `ko`, `es`, `de`, `fr`, `ja`, `zh`; no `ru`).

## 4. Build & Automated Verification Commands

### Windows
```powershell
powershell -NoProfile -ExecutionPolicy Bypass -File .\windows\source\build.ps1
$p = Start-Process -FilePath .\windows\YTDownload.exe -ArgumentList @('--ui-test', 'report.json') -Wait -PassThru
if ($p.ExitCode -ne 0) { throw "Core regression failed" }
```

### macOS
```bash
chmod +x macos/build-macos.sh
BUNDLE_TOOLS=1 PACKAGE_RELEASE=1 ./macos/build-macos.sh
./macos/dist/YTDownload.app/Contents/MacOS/YTDownload --ui-test macos-report.json
```
