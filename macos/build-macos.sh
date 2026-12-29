#!/usr/bin/env bash
set -euo pipefail

SCRIPT_DIR="$(cd "$(dirname "${BASH_SOURCE[0]}")" && pwd)"
DIST_DIR="${SCRIPT_DIR}/dist"
APP_BUNDLE="${DIST_DIR}/YTDownload.app"
CONTENTS="${APP_BUNDLE}/Contents"
MACOS_DIR="${CONTENTS}/MacOS"
RES_DIR="${CONTENTS}/Resources"
TOOLS_DIR="${RES_DIR}/tools"

rm -rf "${DIST_DIR}"
mkdir -p "${MACOS_DIR}" "${TOOLS_DIR}"

SOURCES=(
  "${SCRIPT_DIR}/Sources/Localization.swift"
  "${SCRIPT_DIR}/Sources/Engine.swift"
  "${SCRIPT_DIR}/Sources/StudioControls.swift"
  "${SCRIPT_DIR}/Sources/main.swift"
)

echo "==> Compiling native Universal Binary (arm64 + x86_64) for macOS 12.0+..."
swiftc -swift-version 5 -O -target arm64-apple-macosx12.0 \
  -framework Cocoa "${SOURCES[@]}" -o "${DIST_DIR}/YTDownload-arm64"
swiftc -swift-version 5 -O -target x86_64-apple-macosx12.0 \
  -framework Cocoa "${SOURCES[@]}" -o "${DIST_DIR}/YTDownload-x86_64"

lipo -create -output "${MACOS_DIR}/YTDownload" \
  "${DIST_DIR}/YTDownload-arm64" "${DIST_DIR}/YTDownload-x86_64"
rm -f "${DIST_DIR}/YTDownload-arm64" "${DIST_DIR}/YTDownload-x86_64"
chmod 755 "${MACOS_DIR}/YTDownload"

cp "${SCRIPT_DIR}/Resources/Info.plist" "${CONTENTS}/Info.plist"

echo "==> Generating macOS AppIcon.icns..."
ICONSET="${DIST_DIR}/AppIcon.iconset"
mkdir -p "${ICONSET}"
swift - "${ICONSET}" <<'EOF'
import Cocoa
let outDir = CommandLine.arguments[1]
let sizes: [(Int, String)] = [
    (16, "icon_16x16.png"), (32, "icon_16x16@2x.png"),
    (32, "icon_32x32.png"), (64, "icon_32x32@2x.png"),
    (128, "icon_128x128.png"), (256, "icon_128x128@2x.png"),
    (256, "icon_256x256.png"), (512, "icon_256x256@2x.png"),
    (512, "icon_512x512.png"), (1024, "icon_512x512@2x.png")
]
for (px, name) in sizes {
    let rep = NSBitmapImageRep(
        bitmapDataPlanes: nil, pixelsWide: px, pixelsHigh: px,
        bitsPerSample: 8, samplesPerPixel: 4, hasAlpha: true, isPlanar: false,
        colorSpaceName: .deviceRGB, bytesPerRow: 0, bitsPerPixel: 0
    )!
    NSGraphicsContext.saveGraphicsState()
    NSGraphicsContext.current = NSGraphicsContext(bitmapImageRep: rep)
    let s = CGFloat(px)
    let pad = s * 0.08
    let rect = NSRect(x: pad, y: pad, width: s - pad * 2, height: s - pad * 2)
    let path = NSBezierPath(roundedRect: rect, xRadius: s * 0.22, yRadius: s * 0.22)
    let grad = NSGradient(
        starting: NSColor(srgbRed: 79/255, green: 70/255, blue: 229/255, alpha: 1),
        ending: NSColor(srgbRed: 79/255, green: 140/255, blue: 255/255, alpha: 1)
    )
    grad?.draw(in: path, angle: 135)
    NSColor.white.setStroke()
    let p = NSBezierPath()
    p.lineWidth = max(1.5, s * 0.052)
    p.lineCapStyle = .round
    p.lineJoinStyle = .round
    let cx = s * 0.5
    p.move(to: NSPoint(x: cx, y: s * 0.67))
    p.line(to: NSPoint(x: cx, y: s * 0.40))
    p.move(to: NSPoint(x: cx - s * 0.12, y: s * 0.49))
    p.line(to: NSPoint(x: cx, y: s * 0.38))
    p.line(to: NSPoint(x: cx + s * 0.12, y: s * 0.49))
    p.move(to: NSPoint(x: cx - s * 0.18, y: s * 0.32))
    p.line(to: NSPoint(x: cx - s * 0.18, y: s * 0.26))
    p.line(to: NSPoint(x: cx + s * 0.18, y: s * 0.26))
    p.line(to: NSPoint(x: cx + s * 0.18, y: s * 0.32))
    p.stroke()
    NSGraphicsContext.restoreGraphicsState()
    let png = rep.representation(using: .png, properties: [:])!
    try png.write(to: URL(fileURLWithPath: "\(outDir)/\(name)"))
}
EOF
iconutil -c icns "${ICONSET}" -o "${RES_DIR}/AppIcon.icns"
rm -rf "${ICONSET}"

if [[ "${BUNDLE_TOOLS:-1}" == "1" ]]; then
  echo "==> Bundling Universal (arm64 + x86_64) yt-dlp, ffmpeg, ffprobe & deno..."
  TMP_TOOLS="${DIST_DIR}/tmp_tools"
  mkdir -p "${TMP_TOOLS}"

  # 1. yt-dlp_macos (official Universal Mach-O binary, nightly preferred with stable fallback)
  curl -fsSL "https://github.com/yt-dlp/yt-dlp-nightly-builds/releases/latest/download/yt-dlp_macos" -o "${TOOLS_DIR}/yt-dlp" \
    || curl -fsSL "https://github.com/yt-dlp/yt-dlp/releases/latest/download/yt-dlp_macos" -o "${TOOLS_DIR}/yt-dlp"
  chmod 755 "${TOOLS_DIR}/yt-dlp"

  # 2. Static ffmpeg & ffprobe (Universal via lipo of arm64 + x64)
  curl -fsSL "https://github.com/eugeneware/ffmpeg-static/releases/latest/download/ffmpeg-darwin-arm64.gz" | gunzip > "${TMP_TOOLS}/ffmpeg-arm64"
  curl -fsSL "https://github.com/eugeneware/ffmpeg-static/releases/latest/download/ffmpeg-darwin-x64.gz"   | gunzip > "${TMP_TOOLS}/ffmpeg-x64"
  lipo -create -output "${TOOLS_DIR}/ffmpeg" "${TMP_TOOLS}/ffmpeg-arm64" "${TMP_TOOLS}/ffmpeg-x64"
  chmod 755 "${TOOLS_DIR}/ffmpeg"

  curl -fsSL "https://github.com/eugeneware/ffmpeg-static/releases/latest/download/ffprobe-darwin-arm64.gz" | gunzip > "${TMP_TOOLS}/ffprobe-arm64"
  curl -fsSL "https://github.com/eugeneware/ffmpeg-static/releases/latest/download/ffprobe-darwin-x64.gz"   | gunzip > "${TMP_TOOLS}/ffprobe-x64"
  lipo -create -output "${TOOLS_DIR}/ffprobe" "${TMP_TOOLS}/ffprobe-arm64" "${TMP_TOOLS}/ffprobe-x64"
  chmod 755 "${TOOLS_DIR}/ffprobe"

  # 3. Deno JS runtime (Universal via lipo of aarch64 + x86_64)
  mkdir -p "${TMP_TOOLS}/deno-arm" "${TMP_TOOLS}/deno-x64"
  curl -fsSL "https://github.com/denoland/deno/releases/latest/download/deno-aarch64-apple-darwin.zip" -o "${TMP_TOOLS}/deno-arm.zip"
  curl -fsSL "https://github.com/denoland/deno/releases/latest/download/deno-x86_64-apple-darwin.zip"  -o "${TMP_TOOLS}/deno-x64.zip"
  unzip -q -o "${TMP_TOOLS}/deno-arm.zip" -d "${TMP_TOOLS}/deno-arm"
  unzip -q -o "${TMP_TOOLS}/deno-x64.zip" -d "${TMP_TOOLS}/deno-x64"
  lipo -create -output "${TOOLS_DIR}/deno" "${TMP_TOOLS}/deno-arm/deno" "${TMP_TOOLS}/deno-x64/deno"
  chmod 755 "${TOOLS_DIR}/deno"

  if [[ -f "${SCRIPT_DIR}/../LICENSE" ]]; then
    cp "${SCRIPT_DIR}/../LICENSE" "${RES_DIR}/LICENSE.txt"
  fi
  cat > "${TOOLS_DIR}/THIRD_PARTY_NOTICES.txt" <<'EOT'
Bundled command-line media tools retain their respective open-source licenses:
- yt-dlp: Unlicense (https://github.com/yt-dlp/yt-dlp)
- FFmpeg / ffprobe: GPLv3 / LGPL (https://ffmpeg.org)
- Deno: MIT License (https://github.com/denoland/deno)
EOT

  rm -rf "${TMP_TOOLS}"
fi

echo "==> Ad-hoc signing YTDownload.app..."
codesign --force --deep --sign - "${APP_BUNDLE}"

if [[ "${PACKAGE_RELEASE:-0}" == "1" ]]; then
  echo "==> Packaging YTDownload-macOS-Universal.zip and YTDownload-macOS-Universal.dmg..."
  ditto -c -k --sequesterRsrc --keepParent "${APP_BUNDLE}" "${DIST_DIR}/YTDownload-macOS-Universal.zip"

  DMG_STAGE="${DIST_DIR}/dmg_stage"
  mkdir -p "${DMG_STAGE}"
  cp -R "${APP_BUNDLE}" "${DMG_STAGE}/YTDownload.app"
  ln -s /Applications "${DMG_STAGE}/Applications"
  hdiutil create -volname "YTDownload" -srcfolder "${DMG_STAGE}" -ov -format UDZO "${DIST_DIR}/YTDownload-macOS-Universal.dmg"
  rm -rf "${DMG_STAGE}"
fi

echo "==> YTDownload.app built successfully at: ${APP_BUNDLE}"
file "${MACOS_DIR}/YTDownload"
