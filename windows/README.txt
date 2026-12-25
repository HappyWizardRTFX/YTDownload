YTDownload 3.0 — Video, Playlist & Channel Studio
=================================================

Launch: double-click YTDownload.exe.
Windows 10/11, 64-bit. No Python or separate FFmpeg install required.
Keep the tools folder next to YTDownload.exe.

Key Features
------------
- Paste one or multiple links back-to-back (even without spaces), add rows with «+ Add link», or paste any YouTube channel link (@handle, /channel/...) to download the entire channel.
- Channel filter selector («Videos only» by default, plus «Shorts only», «Streams only», «All») with live progressive channel scanning, clean channel subfolder organization, and automatic resume (.ytdownload-done.txt).
- On-the-fly Smart GPU Video Compression (NVIDIA NVENC / AMD AMF / Intel QSV / CPU fallback): compress 4K/1080p videos while keeping exact pixel resolution (Light, Balanced, Strong, Max, or Target Size Max 50/25/10 MB), plus AI Vision presets (720p 5 fps / 480p 4 fps, up to 97% smaller for 2,000+ video AI analysis).
- Live video & channel preview cards showing exact pixel resolution, duration, and estimated total download size (~MB / ~GB) dynamically updated as you adjust Quality, Format, and Compression.
- 10 export formats (MP4 H.264, MP4 HEVC, MKV, MOV ProRes 422, MOV DNxHR HQX, WebM VP9, MP3, M4A, FLAC, WAV) with «No audio» and «Resolve» (DaVinci Resolve CFR + HDR -> SDR) toggles, custom File Naming, and 8 interface languages.

Build from Source
-----------------
powershell -ExecutionPolicy Bypass -File .\source\build.ps1

License: MIT (see LICENSE.txt). Bundled tools keep their own licenses in tools\.
