YTDownload 3.1 — Video, Channel & Live Queue Studio
===================================================

Launch: double-click YTDownload.exe.
Windows 10/11, 64-bit. No Python or separate FFmpeg install required.
Keep the tools folder next to YTDownload.exe.

Key Features
------------
- Live Download Queue while downloading: the interface stays unlocked during downloads so you can paste new links, pick a different destination folder, or change settings and add items straight to the queue.
- Three compact per-link controls on every input row and queued item: custom per-link Quality («Auto / 4K / 1080p / 720p / 480p / Audio»), custom per-link Save Folder, and «+ Queue» / Remove.
- Paste one or multiple links back-to-back (even without spaces), add rows with «+ Add link», or paste any YouTube channel link (@handle, /channel/...) with «Videos only» (default), «Shorts only», «Streams only», or «All».
- On-the-fly Smart GPU Video Compression (NVIDIA NVENC / AMD AMF / Intel QSV / CPU fallback) keeping exact 4K/1080p resolution, plus AI Vision presets (720p 5 fps / 480p 4 fps, up to 97% smaller for 2,000+ video AI analysis).
- 10 export formats (MP4 H.264, MP4 HEVC, MKV, MOV ProRes 422, MOV DNxHR HQX, WebM VP9, MP3, M4A, FLAC, WAV) with «No audio» and «Resolve» toggles, custom File Naming, live ~MB/~GB size estimation, and 8 languages.

Build from Source
-----------------
powershell -ExecutionPolicy Bypass -File .\source\build.ps1

License: MIT (see LICENSE.txt). Bundled tools keep their own licenses in tools\.
