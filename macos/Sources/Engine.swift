import Cocoa
import Foundation

enum ExportFormat: Int, CaseIterable {
    case mp4H264 = 0
    case mp4Hevc = 1
    case mkvCopy = 2
    case movProRes = 3
    case movDnxhr = 4
    case webmVp9 = 5
    case mp3 = 10
    case m4a = 11
    case flac = 12
    case wav = 13

    var isAudio: Bool { rawValue >= ExportFormat.mp3.rawValue }
    var isMov: Bool { self == .movProRes || self == .movDnxhr }

    var fileExtension: String {
        switch self {
        case .mkvCopy: return ".mkv"
        case .movProRes, .movDnxhr: return ".mov"
        case .webmVp9: return ".webm"
        case .mp3: return ".mp3"
        case .m4a: return ".m4a"
        case .flac: return ".flac"
        case .wav: return ".wav"
        case .mp4H264, .mp4Hevc: return ".mp4"
        }
    }

    var localizedTitle: String {
        switch self {
        case .mp4H264: return Loc.t("fmt.mp4_h264")
        case .mp4Hevc: return Loc.t("fmt.mp4_hevc")
        case .mkvCopy: return Loc.t("fmt.mkv_copy")
        case .movProRes: return Loc.t("fmt.mov_prores")
        case .movDnxhr: return Loc.t("fmt.mov_dnxhr")
        case .webmVp9: return Loc.t("fmt.webm_vp9")
        case .mp3: return Loc.t("fmt.mp3")
        case .m4a: return Loc.t("fmt.m4a")
        case .flac: return Loc.t("fmt.flac")
        case .wav: return Loc.t("fmt.wav")
        }
    }
}

struct UrlExtractionResult {
    var urls: [String] = []
    var duplicatesSkipped: Int = 0
    var playlistCount: Int = 0
    var rejectedCount: Int = 0
}

enum URLParser {
    private static let invisibleRegex = try! NSRegularExpression(pattern: "[\\u200B-\\u200D\\uFEFF]", options: [])
    private static let schemeRegex = try! NSRegularExpression(pattern: "https?://", options: [.caseInsensitive])
    private static let bareDomainRegex = try! NSRegularExpression(
        pattern: "(?:www\\.|m\\.|music\\.)?(?:youtube\\.com|youtu\\.be|vimeo\\.com|twitch\\.tv|tiktok\\.com|soundcloud\\.com|twitter\\.com|x\\.com|instagram\\.com|facebook\\.com|fb\\.watch|dailymotion\\.com|reddit\\.com|bilibili\\.com|rutube\\.ru|vk\\.com|ok\\.ru)/",
        options: [.caseInsensitive]
    )
    private static let gluedYTRegex = try! NSRegularExpression(
        pattern: "(?:(?:www\\.|m\\.|music\\.)?youtube\\.com/(?:watch\\?|playlist\\?|shorts/|live/|@|channel/|c/|user/)|youtu\\.be/[A-Za-z0-9_-]{11})",
        options: [.caseInsensitive]
    )
    private static let ytIdRegex = try! NSRegularExpression(pattern: "^[A-Za-z0-9_-]{11}$", options: [])

    static func isYouTubeHost(_ host: String) -> Bool {
        let h = host.lowercased()
        return h == "youtu.be" || h == "youtube.com" || h.hasSuffix(".youtube.com") || h == "youtube-nocookie.com" || h.hasSuffix(".youtube-nocookie.com")
    }

    static func queryParam(_ url: URL, name: String) -> String {
        guard let comps = URLComponents(url: url, resolvingAgainstBaseURL: false), let items = comps.queryItems else { return "" }
        return items.first(where: { $0.name.caseInsensitiveCompare(name) == .orderedSame })?.value ?? ""
    }

    static func extractYouTubeVideoId(_ url: URL) -> String {
        guard let host = url.host, isYouTubeHost(host) else { return "" }
        let h = host.lowercased()
        let path = url.path.trimmingCharacters(in: CharacterSet(charactersIn: "/"))
        if h == "youtu.be" {
            let seg = path.split(separator: "/").first.map(String.init) ?? ""
            return matchesFull(ytIdRegex, seg) ? seg : ""
        }
        let v = queryParam(url, name: "v")
        if matchesFull(ytIdRegex, v) { return v }
        let parts = path.split(separator: "/").map(String.init)
        if parts.count >= 2 && ["shorts", "live", "embed", "v"].contains(parts[0].lowercased()) && matchesFull(ytIdRegex, parts[1]) {
            return parts[1]
        }
        return ""
    }

    static func isPlaylistUrl(_ url: URL) -> Bool {
        guard let host = url.host else { return false }
        if isYouTubeHost(host) {
            if !queryParam(url, name: "list").isEmpty { return true }
            return !isDirectYouTubeVideo(url)
        }
        let p = url.path.lowercased()
        return p.contains("/playlist") || p.contains("/sets/") || p.contains("/album/")
    }

    static func isDirectYouTubeVideo(_ url: URL) -> Bool {
        guard let host = url.host, isYouTubeHost(host) else { return false }
        if !queryParam(url, name: "list").isEmpty { return false }
        return !extractYouTubeVideoId(url).isEmpty
    }

    static func validateUrl(_ raw: String) throws -> String {
        var cleaned = stripInvisible(raw).trimmingCharacters(in: .whitespacesAndNewlines)
        if !cleaned.lowercased().hasPrefix("http://") && !cleaned.lowercased().hasPrefix("https://") {
            let ns = cleaned as NSString
            if let m = bareDomainRegex.firstMatch(in: cleaned, options: [], range: NSRange(location: 0, length: ns.length)), m.range.location == 0 {
                cleaned = "https://" + cleaned
            }
        }
        guard let url = URL(string: cleaned), let scheme = url.scheme?.lowercased(), (scheme == "http" || scheme == "https"),
              let host = url.host, host.contains(".") else {
            throw NSError(domain: "YTDownload", code: 1, userInfo: [NSLocalizedDescriptionKey: Loc.t("err.no_valid_urls")])
        }
        let trimmedPath = url.path.trimmingCharacters(in: CharacterSet(charactersIn: "/"))
        if isYouTubeHost(host) {
            if trimmedPath.isEmpty && (url.query ?? "").isEmpty {
                throw NSError(domain: "YTDownload", code: 2, userInfo: [NSLocalizedDescriptionKey: Loc.t("err.no_valid_urls")])
            }
            if trimmedPath.lowercased() == "playlist" && queryParam(url, name: "list").isEmpty {
                throw NSError(domain: "YTDownload", code: 3, userInfo: [NSLocalizedDescriptionKey: Loc.t("err.no_valid_urls")])
            }
        } else if trimmedPath.isEmpty && (url.query ?? "").isEmpty {
            throw NSError(domain: "YTDownload", code: 4, userInfo: [NSLocalizedDescriptionKey: Loc.t("err.no_valid_urls")])
        }
        return url.absoluteString
    }

    static func extractUrls(_ text: String) -> UrlExtractionResult {
        return extractUrls([text])
    }

    static func extractUrls(_ inputs: [String]) -> UrlExtractionResult {
        var res = UrlExtractionResult()
        var seen = Set<String>()
        for input in inputs {
            let sanitized = stripInvisible(input)
            if sanitized.trimmingCharacters(in: .whitespacesAndNewlines).isEmpty { continue }
            for token in splitRawTokens(sanitized) {
                let cleaned = trimTrailingPunctuation(token)
                if cleaned.isEmpty { continue }
                guard let valid = try? validateUrl(cleaned), let u = URL(string: valid) else {
                    res.rejectedCount += 1
                    continue
                }
                let key = canonicalKey(u).lowercased()
                if !seen.insert(key).inserted {
                    res.duplicatesSkipped += 1
                    continue
                }
                res.urls.append(valid)
                if isPlaylistUrl(u) { res.playlistCount += 1 }
            }
        }
        return res
    }

    private static func canonicalKey(_ url: URL) -> String {
        guard let host = url.host else { return url.absoluteString }
        if isYouTubeHost(host) {
            let list = queryParam(url, name: "list")
            let vid = extractYouTubeVideoId(url)
            if !list.isEmpty {
                return list.hasPrefix("RD") ? "yt:mix:\(list):\(vid)" : "yt:list:\(list)"
            }
            if !vid.isEmpty { return "yt:v:\(vid)" }
        }
        var comps = URLComponents(url: url, resolvingAgainstBaseURL: false)
        comps?.fragment = nil
        return comps?.string ?? url.absoluteString
    }

    private static func splitRawTokens(_ text: String) -> [String] {
        let chars = Array(text.unicodeScalars)
        let n = chars.count
        var tokens: [String] = []
        var i = 0
        while i < n {
            guard let start = findNextStart(chars, from: i) else { break }
            let hasScheme = startsWithPrefix(chars, at: start, "https://") || startsWithPrefix(chars, at: start, "http://")
            var schemeEnd = start
            if hasScheme {
                if startsWithPrefix(chars, at: start, "https://") { schemeEnd = start + 8 }
                else { schemeEnd = start + 7 }
            }
            var firstSlash = -1
            var pos = schemeEnd
            while pos < n {
                let c = chars[pos]
                if !isUrlScalar(c) { break }
                if firstSlash < 0 && c == "/" { firstSlash = pos }
                if pos > schemeEnd {
                    if (c == "h" || c == "H") && (startsWithPrefix(chars, at: pos, "https://") || startsWithPrefix(chars, at: pos, "http://")) {
                        break
                    }
                    if firstSlash >= 0 && pos > firstSlash && chars[pos - 1] != "." && startsWithGluedYouTube(chars, at: pos) {
                        break
                    }
                }
                pos += 1
            }
            if pos > start {
                let slice = String(String.UnicodeScalarView(chars[start..<pos]))
                tokens.append(slice)
            }
            i = max(pos, start + 1)
        }
        return tokens
    }

    private static func findNextStart(_ chars: [UnicodeScalar], from: Int) -> Int? {
        let tail = String(String.UnicodeScalarView(chars[from..<chars.count]))
        let ns = tail as NSString
        var bestScalarOffset: Int? = nil

        if let sm = schemeRegex.firstMatch(in: tail, options: [], range: NSRange(location: 0, length: ns.length)) {
            let prefix = ns.substring(to: sm.range.location)
            bestScalarOffset = from + prefix.unicodeScalars.count
        }

        let bareMatches = bareDomainRegex.matches(in: tail, options: [], range: NSRange(location: 0, length: ns.length))
        for bm in bareMatches {
            let prefix = ns.substring(to: bm.range.location)
            let idx = from + prefix.unicodeScalars.count
            if let b = bestScalarOffset, idx >= b { break }
            let isYTBare = startsWithGluedYouTube(chars, at: idx)
            let validBoundary = idx == 0 || !isWordOrDot(chars[idx - 1])
            if validBoundary || (isYTBare && (idx == 0 || chars[idx - 1] != ".")) {
                if !(idx >= 3 && chars[idx - 3] == ":" && chars[idx - 2] == "/" && chars[idx - 1] == "/") {
                    bestScalarOffset = idx
                    break
                }
            }
        }
        return bestScalarOffset
    }

    private static func startsWithGluedYouTube(_ chars: [UnicodeScalar], at index: Int) -> Bool {
        let maxLen = min(chars.count - index, 48)
        if maxLen < 12 { return false }
        let sub = String(String.UnicodeScalarView(chars[index..<(index + maxLen)]))
        let ns = sub as NSString
        if let m = gluedYTRegex.firstMatch(in: sub, options: [], range: NSRange(location: 0, length: ns.length)) {
            return m.range.location == 0
        }
        return false
    }

    private static func startsWithPrefix(_ chars: [UnicodeScalar], at index: Int, _ prefix: String) -> Bool {
        let p = Array(prefix.lowercased().unicodeScalars)
        if index + p.count > chars.count { return false }
        for j in 0..<p.count {
            let c = Character(chars[index + j]).lowercased().unicodeScalars.first!
            if c != p[j] { return false }
        }
        return true
    }

    private static func isUrlScalar(_ c: UnicodeScalar) -> Bool {
        if c.value <= 0x20 || c.value >= 0x7F { return false }
        let forbidden: Set<UnicodeScalar> = ["\"", "'", "<", ">", "`", "|", "\\", "^", "{", "}", "[", "]"]
        return !forbidden.contains(c)
    }

    private static func isWordOrDot(_ c: UnicodeScalar) -> Bool {
        return CharacterSet.alphanumerics.contains(c) || c == "." || c == "_" || c == "-"
    }

    private static func trimTrailingPunctuation(_ token: String) -> String {
        var chars = Array(token)
        let punct: Set<Character> = [".", ",", ";", ":", "!", "?", "'", "\""]
        while let last = chars.last {
            if punct.contains(last) { chars.removeLast(); continue }
            if last == ")" {
                let opens = chars.filter { $0 == "(" }.count
                let closes = chars.filter { $0 == ")" }.count
                if closes > opens { chars.removeLast(); continue }
            }
            break
        }
        return String(chars)
    }

    private static func stripInvisible(_ text: String) -> String {
        let ns = text as NSString
        return invisibleRegex.stringByReplacingMatches(in: text, options: [], range: NSRange(location: 0, length: ns.length), withTemplate: "")
    }

    private static func matchesFull(_ regex: NSRegularExpression, _ s: String) -> Bool {
        let ns = s as NSString
        return regex.firstMatch(in: s, options: [], range: NSRange(location: 0, length: ns.length)) != nil
    }
}

struct VideoStreamRes {
    let width: Int
    let height: Int
    let fps: Int
    let label: String

    var effectiveRes: Int {
        (width > 0 && height > 0) ? min(width, height) : max(width, height)
    }
}

final class LinkPreviewItem {
    let url: String
    var title: String
    var subtitle: String
    var thumbnail: NSImage?
    var durationSeconds: Int = 0
    var playlistCount: Int = 0
    var streams: [VideoStreamRes] = []
    let isPlaylist: Bool
    var loaded: Bool = false
    private let lock = NSLock()

    init(url: String, title: String, subtitle: String, isPlaylist: Bool) {
        self.url = url
        self.title = title
        self.subtitle = subtitle
        self.isPlaylist = isPlaylist
    }

    func setStreams(_ list: [VideoStreamRes]) {
        lock.lock()
        streams = list
        lock.unlock()
    }

    static func formatDuration(_ seconds: Int) -> String {
        if seconds <= 0 { return "" }
        let h = seconds / 3600
        let m = (seconds % 3600) / 60
        let s = seconds % 60
        if h > 0 { return String(format: "%d:%02d:%02d", h, m, s) }
        return String(format: "%d:%02d", m, s)
    }

    func effectiveQualityLabel(heightCap: Int, audioMode: Bool) -> String {
        if isPlaylist {
            return playlistCount > 0 ? Loc.f("preview.videos_count", playlistCount) : ""
        }
        lock.lock()
        let copy = streams
        lock.unlock()
        if copy.isEmpty {
            return audioMode ? Loc.t("preview.audio_tag") : ""
        }
        let sortedAll = copy.sorted {
            if $0.effectiveRes != $1.effectiveRes { return $0.effectiveRes > $1.effectiveRes }
            let m0 = max($0.width, $0.height), m1 = max($1.width, $1.height)
            if m0 != m1 { return m0 > m1 }
            return $0.fps > $1.fps
        }
        let chosen: VideoStreamRes
        if heightCap <= 0 {
            chosen = sortedAll[0]
        } else {
            let matching = sortedAll.filter { $0.effectiveRes <= heightCap }
            chosen = matching.first ?? sortedAll.last!
        }
        if chosen.width > 0 && chosen.height > 0 {
            return "\(chosen.width)×\(chosen.height)"
        }
        return chosen.label
    }
}

enum PreviewService {
    private static var cache: [String: LinkPreviewItem] = [:]
    private static let cacheLock = NSLock()
    private static let lengthRegex = try! NSRegularExpression(pattern: "\"lengthSeconds\"\\s*:\\s*\"(\\d+)\"", options: [])

    static func placeholder(for urlStr: String) -> LinkPreviewItem {
        let key = urlStr.lowercased()
        cacheLock.lock()
        defer { cacheLock.unlock() }
        if let existing = cache[key] { return existing }

        let u = URL(string: urlStr)
        let isPl = u.map { URLParser.isPlaylistUrl($0) } ?? false
        let vid = u.map { URLParser.extractYouTubeVideoId($0) } ?? ""
        var host = u?.host?.lowercased() ?? "link"
        if host.hasPrefix("www.") { host = String(host.dropFirst(4)) }
        let fallback = !vid.isEmpty ? vid : (u?.lastPathComponent.isEmpty == false ? u!.lastPathComponent : host)
        let item = LinkPreviewItem(url: urlStr, title: fallback, subtitle: host, isPlaylist: isPl)
        cache[key] = item
        return item
    }

    static func fetchBatch(_ urls: [String], onUpdate: @escaping () -> Void) {
        for urlStr in urls.prefix(16) {
            let item = placeholder(for: urlStr)
            if item.loaded { continue }
            DispatchQueue.global(qos: .userInitiated).async {
                populateNetwork(item, onPartial: onUpdate)
                DispatchQueue.main.async { onUpdate() }
            }
        }
    }

    private static func populateNetwork(_ item: LinkPreviewItem, onPartial: @escaping () -> Void) {
        guard let u = URL(string: item.url), let host = u.host else { item.loaded = true; return }
        var thumbUrl: String? = nil
        var oembedUrl: String? = nil
        var ytVid = ""

        if URLParser.isYouTubeHost(host) {
            ytVid = URLParser.extractYouTubeVideoId(u)
            let ytList = URLParser.queryParam(u, name: "list")
            if item.isPlaylist && !ytList.isEmpty && !ytList.hasPrefix("RD") {
                let target = "https://www.youtube.com/playlist?list=\(ytList)"
                oembedUrl = "https://www.youtube.com/oembed?url=" + (target.addingPercentEncoding(withAllowedCharacters: .urlQueryAllowed) ?? "") + "&format=json"
            } else if !ytVid.isEmpty {
                thumbUrl = "https://i.ytimg.com/vi/\(ytVid)/mqdefault.jpg"
                let target = "https://www.youtube.com/watch?v=\(ytVid)"
                oembedUrl = "https://www.youtube.com/oembed?url=" + (target.addingPercentEncoding(withAllowedCharacters: .urlQueryAllowed) ?? "") + "&format=json"
            }
        } else if host.lowercased().hasSuffix("vimeo.com") {
            oembedUrl = "https://vimeo.com/api/oembed.json?url=" + (item.url.addingPercentEncoding(withAllowedCharacters: .urlQueryAllowed) ?? "")
        }

        if let oe = oembedUrl, let data = downloadData(oe, timeout: 4.0, maxBytes: 65536),
           let obj = (try? JSONSerialization.jsonObject(with: data)) as? [String: Any] {
            if let t = obj["title"] as? String, !t.trimmingCharacters(in: .whitespaces).isEmpty { item.title = t }
            if let a = obj["author_name"] as? String, !a.trimmingCharacters(in: .whitespaces).isEmpty { item.subtitle = a }
            if let d = obj["duration"] as? Int, d > 0 { item.durationSeconds = d }
            if thumbUrl == nil, let th = obj["thumbnail_url"] as? String, !th.isEmpty { thumbUrl = th }
        }

        if let th = thumbUrl, let imgData = downloadData(th, timeout: 4.0, maxBytes: 512 * 1024),
           let srcImg = NSImage(data: imgData) {
            item.thumbnail = cropThumbnail16x9(srcImg, targetW: 176, targetH: 100)
            DispatchQueue.main.async { onPartial() }
        }

        if !ytVid.isEmpty && !item.isPlaylist {
            if let htmlData = downloadData("https://www.youtube.com/watch?v=\(ytVid)&hl=en", timeout: 6.0, maxBytes: 1850 * 1024),
               let html = String(data: htmlData, encoding: .utf8) {
                parseYouTubeWatchHtml(item, html: html)
            }
            if item.streams.isEmpty || item.durationSeconds <= 0 {
                populateFallbackViaYtDlp(item)
            }
        } else if !item.isPlaylist && item.durationSeconds <= 0 {
            populateFallbackViaYtDlp(item)
        }
        item.loaded = true
    }

    private static func populateFallbackViaYtDlp(_ item: LinkPreviewItem) {
        guard let ytdlp = ToolPaths.findTool("yt-dlp") else { return }
        let p = Process()
        p.executableURL = URL(fileURLWithPath: ytdlp)
        p.arguments = ["--ignore-config", "--no-playlist", "--skip-download", "--no-warnings",
                       "--print", "%(duration)s|%(width)s|%(height)s", "--", item.url]
        p.environment = ToolPaths.environmentWithToolPath()
        let outPipe = Pipe()
        p.standardOutput = outPipe
        p.standardError = Pipe()
        guard (try? p.run()) != nil else { return }
        let deadline = Date().addingTimeInterval(6.5)
        while p.isRunning && Date() < deadline {
            Thread.sleep(forTimeInterval: 0.05)
        }
        if p.isRunning { p.terminate(); return }
        let data = outPipe.fileHandleForReading.readDataToEndOfFile()
        guard let line = String(data: data, encoding: .utf8)?.components(separatedBy: .newlines).first else { return }
        let parts = line.split(separator: "|").map(String.init)
        if parts.count >= 3 {
            if item.durationSeconds <= 0, let d = Double(parts[0]), d > 0 {
                item.durationSeconds = Int(d.rounded())
            }
            if item.streams.isEmpty, let w = Int(parts[1]), let h = Int(parts[2]), w >= 120, h >= 120 {
                item.setStreams([VideoStreamRes(width: w, height: h, fps: 0, label: "\(min(w, h))p")])
            }
        }
    }

    static func parseYouTubeWatchHtml(_ item: LinkPreviewItem, html: String) {
        let ns = html as NSString
        if let m = lengthRegex.firstMatch(in: html, options: [], range: NSRange(location: 0, length: ns.length)),
           let secs = Int(ns.substring(with: m.range(at: 1))), secs > 0 {
            item.durationSeconds = secs
        }

        guard let sdJson = extractNamedJsonObject(html, quotedKey: "\"streamingData\""),
              let data = sdJson.data(using: .utf8),
              let sd = (try? JSONSerialization.jsonObject(with: data)) as? [String: Any] else { return }

        var parsed: [VideoStreamRes] = []
        var seen = Set<String>()
        var bestApproxMs: Int64 = 0

        for key in ["adaptiveFormats", "formats"] {
            guard let arr = sd[key] as? [[String: Any]] else { continue }
            for fmt in arr {
                if let msStr = fmt["approxDurationMs"] as? String, let ms = Int64(msStr), ms > bestApproxMs {
                    bestApproxMs = ms
                }
                let w = (fmt["width"] as? Int) ?? Int((fmt["width"] as? String) ?? "") ?? 0
                let h = (fmt["height"] as? Int) ?? Int((fmt["height"] as? String) ?? "") ?? 0
                if w < 120 || h < 120 { continue }
                let fps = (fmt["fps"] as? Int) ?? Int((fmt["fps"] as? String) ?? "") ?? 0
                let lbl = (fmt["qualityLabel"] as? String) ?? ""
                let k = "\(w)x\(h):\(fps):\(lbl)"
                if seen.insert(k).inserted {
                    parsed.append(VideoStreamRes(width: w, height: h, fps: fps, label: lbl))
                }
            }
        }

        if item.durationSeconds <= 0 && bestApproxMs >= 500 {
            item.durationSeconds = max(1, Int((Double(bestApproxMs) / 1000.0).rounded()))
        }
        if !parsed.isEmpty {
            item.setStreams(parsed)
        }
    }

    private static func extractNamedJsonObject(_ text: String, quotedKey: String) -> String? {
        guard let keyRange = text.range(of: quotedKey) else { return nil }
        let scalars = Array(text[keyRange.upperBound...].unicodeScalars)
        var pos = 0
        while pos < scalars.count && CharacterSet.whitespacesAndNewlines.contains(scalars[pos]) { pos += 1 }
        if pos >= scalars.count || scalars[pos] != ":" { return nil }
        pos += 1
        while pos < scalars.count && CharacterSet.whitespacesAndNewlines.contains(scalars[pos]) { pos += 1 }
        if pos >= scalars.count || scalars[pos] != "{" { return nil }

        let start = pos
        var depth = 0
        var inStr = false
        var escape = false
        let limit = min(scalars.count, start + 350_000)
        for i in start..<limit {
            let c = scalars[i]
            if inStr {
                if escape { escape = false }
                else if c == "\\" { escape = true }
                else if c == "\"" { inStr = false }
                continue
            }
            if c == "\"" { inStr = true }
            else if c == "{" { depth += 1 }
            else if c == "}" {
                depth -= 1
                if depth == 0 {
                    return String(String.UnicodeScalarView(scalars[start...i]))
                }
            }
        }
        return nil
    }

    private static func downloadData(_ urlStr: String, timeout: TimeInterval, maxBytes: Int) -> Data? {
        guard let url = URL(string: urlStr) else { return nil }
        var req = URLRequest(url: url, cachePolicy: .reloadIgnoringLocalCacheData, timeoutInterval: timeout)
        req.setValue("Mozilla/5.0 (Macintosh; Intel Mac OS X 14_0) YTDownload/2.4", forHTTPHeaderField: "User-Agent")
        let sem = DispatchSemaphore(value: 0)
        var out: Data? = nil
        let task = URLSession.shared.dataTask(with: req) { data, _, _ in
            if let d = data {
                out = d.count > maxBytes ? d.prefix(maxBytes) : d
            }
            sem.signal()
        }
        task.resume()
        _ = sem.wait(timeout: .now() + timeout + 0.8)
        return out
    }

    private static func cropThumbnail16x9(_ src: NSImage, targetW: Int, targetH: Int) -> NSImage {
        let out = NSImage(size: NSSize(width: targetW, height: targetH))
        out.lockFocus()
        NSGraphicsContext.current?.imageInterpolation = .high
        let sw = max(1, src.size.width), sh = max(1, src.size.height)
        let srcAspect = sw / sh
        let dstAspect = CGFloat(targetW) / CGFloat(targetH)
        let srcRect: NSRect
        if srcAspect > dstAspect {
            let cw = sh * dstAspect
            srcRect = NSRect(x: (sw - cw) / 2, y: 0, width: cw, height: sh)
        } else {
            let ch = sw / dstAspect
            srcRect = NSRect(x: 0, y: (sh - ch) / 2, width: sw, height: ch)
        }
        src.draw(in: NSRect(x: 0, y: 0, width: targetW, height: targetH), from: srcRect, operation: .copy, fraction: 1.0)
        out.unlockFocus()
        return out
    }
}

enum EngineUpdateState {
    case unknown
    case upToDate
    case updateAvailable
}

struct EngineUpdateInfo {
    var state: EngineUpdateState = .unknown
    var localVersion: String = ""
    var remoteVersion: String = ""
}

struct DownloadRequest {
    var urls: [String]
    var folder: String
    var height: Int
    var format: ExportFormat
    var noAudio: Bool
    var forResolve: Bool
    var customName: String
    var replaceTitle: Bool
}

struct DownloadResult {
    var files: [String] = []
    var skipped: Int = 0
    var duplicatesSkipped: Int = 0
    var lastFile: String? { files.last }
}

final class CancellationToken {
    private let lock = NSLock()
    private var cancelled = false
    private var activeProcess: Process?

    var isCancelled: Bool {
        lock.lock()
        defer { lock.unlock() }
        return cancelled
    }

    func register(_ p: Process?) {
        lock.lock()
        activeProcess = p
        let shouldKill = cancelled
        lock.unlock()
        if shouldKill { p?.terminate() }
    }

    func cancel() {
        lock.lock()
        cancelled = true
        let p = activeProcess
        lock.unlock()
        p?.terminate()
    }

    func throwIfCancelled() throws {
        if isCancelled { throw CancellationError() }
    }
}

enum ToolPaths {
    static var appSupportDir: URL {
        let base = FileManager.default.urls(for: .applicationSupportDirectory, in: .userDomainMask).first!
        let dir = base.appendingPathComponent("YTDownload", isDirectory: true)
        try? FileManager.default.createDirectory(at: dir, withIntermediateDirectories: true)
        return dir
    }

    static var writableToolsDir: URL {
        let dir = appSupportDir.appendingPathComponent("tools", isDirectory: true)
        try? FileManager.default.createDirectory(at: dir, withIntermediateDirectories: true)
        return dir
    }

    static var defaultDownloadsDir: String {
        let dl = FileManager.default.urls(for: .downloadsDirectory, in: .userDomainMask).first?.path ?? (NSHomeDirectory() + "/Downloads")
        return (dl as NSString).appendingPathComponent("YTDownload")
    }

    private static var searchDirs: [String] {
        var dirs: [String] = [writableToolsDir.path]
        if let resTools = Bundle.main.resourceURL?.appendingPathComponent("tools").path {
            dirs.append(resTools)
        }
        let exeDir = URL(fileURLWithPath: CommandLine.arguments[0]).deletingLastPathComponent().path
        dirs.append((exeDir as NSString).appendingPathComponent("tools"))
        dirs.append("/opt/homebrew/bin")
        dirs.append("/usr/local/bin")
        dirs.append("/usr/bin")
        return dirs
    }

    static func findTool(_ name: String) -> String? {
        let fm = FileManager.default
        for d in searchDirs {
            let candidate = (d as NSString).appendingPathComponent(name)
            if fm.isExecutableFile(atPath: candidate) { return candidate }
        }
        return nil
    }

    static func environmentWithToolPath() -> [String: String] {
        var env = ProcessInfo.processInfo.environment
        let existing = env["PATH"] ?? "/usr/bin:/bin"
        env["PATH"] = (searchDirs + [existing]).joined(separator: ":")
        env["PYTHONIOENCODING"] = "utf-8"
        return env
    }
}

private final class NoRedirectDelegate: NSObject, URLSessionTaskDelegate {
    func urlSession(_ session: URLSession, task: URLSessionTask, willPerformHTTPRedirection response: HTTPURLResponse,
                    newRequest request: URLRequest, completionHandler: @escaping (URLRequest?) -> Void) {
        completionHandler(nil)
    }
}

final class DownloadEngine {
    private let log: (String) -> Void
    private let progress: (String, Int) -> Void
    private static var cachedZscaleSupport: Bool?

    init(log: @escaping (String) -> Void, progress: @escaping (String, Int) -> Void) {
        self.log = log
        self.progress = progress
    }

    static func keepsVideoAudio(_ format: ExportFormat, noAudio: Bool) -> Bool {
        return !format.isAudio && !noAudio
    }

    static func selector(format: ExportFormat, noAudio: Bool) -> String {
        if format.isAudio { return "bestaudio/best" }
        if !keepsVideoAudio(format, noAudio: noAudio) { return "bestvideo*/best" }
        return "bestvideo+bestaudio/bestvideo/best"
    }

    static func safeName(_ raw: String) -> String {
        let bad = CharacterSet(charactersIn: "/:\\?%*|\"<>").union(.controlCharacters)
        let scalars = raw.unicodeScalars.filter { !bad.contains($0) }
        var s = String(String.UnicodeScalarView(scalars)).trimmingCharacters(in: .whitespacesAndNewlines)
        while s.hasSuffix(".") { s.removeLast() }
        if s.isEmpty { s = "video" }
        if s.count > 110 { s = String(s.prefix(110)).trimmingCharacters(in: .whitespacesAndNewlines) }
        return s
    }

    static func safeCustomTag(_ raw: String) -> String {
        if raw.trimmingCharacters(in: .whitespacesAndNewlines).isEmpty { return "" }
        let bad = CharacterSet(charactersIn: "/:\\?%*|\"<>").union(.controlCharacters)
        let scalars = raw.unicodeScalars.filter { !bad.contains($0) }
        var s = String(String.UnicodeScalarView(scalars)).trimmingCharacters(in: .whitespacesAndNewlines)
        while s.hasSuffix(".") { s.removeLast() }
        if s.count > 70 { s = String(s.prefix(70)).trimmingCharacters(in: .whitespacesAndNewlines) }
        return s
    }

    func checkTools() throws -> (ytdlp: String, ffmpeg: String, ffprobe: String) {
        guard let ytdlp = ToolPaths.findTool("yt-dlp") else {
            throw NSError(domain: "YTDownload", code: 10, userInfo: [NSLocalizedDescriptionKey: Loc.f("err.tool_missing", "yt-dlp")])
        }
        guard let ffmpeg = ToolPaths.findTool("ffmpeg") else {
            throw NSError(domain: "YTDownload", code: 11, userInfo: [NSLocalizedDescriptionKey: Loc.f("err.tool_missing", "ffmpeg")])
        }
        guard let ffprobe = ToolPaths.findTool("ffprobe") else {
            throw NSError(domain: "YTDownload", code: 12, userInfo: [NSLocalizedDescriptionKey: Loc.f("err.tool_missing", "ffprobe")])
        }
        return (ytdlp, ffmpeg, ffprobe)
    }

    func checkUpdateStatus(token: CancellationToken) -> EngineUpdateInfo {
        var info = EngineUpdateInfo()
        guard let ytdlp = ToolPaths.findTool("yt-dlp") else { return info }
        guard let verOut = try? runProcess(ytdlp, ["--ignore-config", "--version"], onStdout: nil, onStderr: nil, token: token) else {
            return info
        }
        info.localVersion = verOut.trimmingCharacters(in: .whitespacesAndNewlines)
        if info.localVersion.isEmpty { return info }

        if let url = URL(string: "https://github.com/yt-dlp/yt-dlp/releases/latest") {
            var req = URLRequest(url: url, cachePolicy: .reloadIgnoringLocalCacheData, timeoutInterval: 4.5)
            req.httpMethod = "HEAD"
            req.setValue("YTDownload/2.4", forHTTPHeaderField: "User-Agent")
            let session = URLSession(configuration: .ephemeral, delegate: NoRedirectDelegate(), delegateQueue: nil)
            let sem = DispatchSemaphore(value: 0)
            session.dataTask(with: req) { _, resp, _ in
                if let http = resp as? HTTPURLResponse,
                   let loc = http.value(forHTTPHeaderField: "Location"),
                   let r = loc.range(of: "/tag/", options: .backwards) {
                    info.remoteVersion = loc[r.upperBound...].trimmingCharacters(in: CharacterSet(charactersIn: "/ "))
                }
                sem.signal()
            }.resume()
            _ = sem.wait(timeout: .now() + 5.0)
        }

        if !info.remoteVersion.isEmpty {
            info.state = (info.localVersion >= info.remoteVersion) ? .upToDate : .updateAvailable
        }
        return info
    }

    func updateEngine(token: CancellationToken) throws {
        progress(Loc.t("eng.updating"), -1)
        guard let dlUrl = URL(string: "https://github.com/yt-dlp/yt-dlp/releases/latest/download/yt-dlp_macos") else { return }
        var req = URLRequest(url: dlUrl, cachePolicy: .reloadIgnoringLocalCacheData, timeoutInterval: 45)
        req.setValue("YTDownload/2.4", forHTTPHeaderField: "User-Agent")
        let sem = DispatchSemaphore(value: 0)
        var fetched: Data?
        var fetchErr: Error?
        URLSession.shared.dataTask(with: req) { data, _, err in
            fetched = data
            fetchErr = err
            sem.signal()
        }.resume()
        _ = sem.wait(timeout: .now() + 50)
        try token.throwIfCancelled()
        if let e = fetchErr { throw e }
        guard let bin = fetched, bin.count > 1_000_000 else {
            throw NSError(domain: "YTDownload", code: 20, userInfo: [NSLocalizedDescriptionKey: "Failed to download yt-dlp_macos update."])
        }
        let dest = ToolPaths.writableToolsDir.appendingPathComponent("yt-dlp")
        try bin.write(to: dest, options: .atomic)
        try FileManager.default.setAttributes([.posixPermissions: 0o755], ofItemAtPath: dest.path)
        progress(Loc.t("eng.updated"), 100)
    }

    func download(_ request: DownloadRequest, token: CancellationToken) throws -> DownloadResult {
        let tools = try checkTools()
        let extracted = URLParser.extractUrls(request.urls)
        if extracted.urls.isEmpty {
            throw NSError(domain: "YTDownload", code: 30, userInfo: [NSLocalizedDescriptionKey: Loc.t("err.no_valid_urls")])
        }
        let fm = FileManager.default
        try fm.createDirectory(atPath: request.folder, withIntermediateDirectories: true)

        var result = DownloadResult()
        result.duplicatesSkipped = extracted.duplicatesSkipped
        if extracted.duplicatesSkipped > 0 {
            log(Loc.f("eng.dups_skipped", extracted.duplicatesSkipped))
        }

        let total = extracted.urls.count
        var nextSeq = 1
        let minDigits = max(2, String(total).count)

        for (i, link) in extracted.urls.enumerated() {
            try token.throwIfCancelled()
            let caption = Loc.f("eng.link_caption", i + 1, total)
            if total > 1 { log("— \(caption): \(link)") }
            do {
                let saved = try downloadSingleVideo(
                    request: request, tools: tools, url: link, folder: request.folder,
                    nextSeq: &nextSeq, minDigits: minDigits,
                    report: { msg, pct in
                        self.progress(total > 1 ? "\(caption) · \(msg)" : msg, pct)
                    },
                    token: token
                )
                result.files.append(contentsOf: saved)
            } catch is CancellationError {
                throw CancellationError()
            } catch {
                if total == 1 { throw error }
                result.skipped += 1
                log(Loc.f("eng.skipped_link", i + 1, error.localizedDescription))
            }
        }

        if result.files.isEmpty {
            throw NSError(domain: "YTDownload", code: 31, userInfo: [NSLocalizedDescriptionKey: Loc.t("err.downloaded_missing")])
        }
        let summary = result.files.count == 1 && result.skipped == 0
            ? (request.format.isAudio ? Loc.t("eng.done_audio") : Loc.t("eng.done_video"))
            : (Loc.f("eng.done_summary", Loc.fileCountLabel(result.files.count)) + (result.skipped > 0 ? Loc.f("eng.skipped_suffix", result.skipped) : ""))
        log(summary)
        progress(summary, 100)
        return result
    }

    private func downloadSingleVideo(
        request: DownloadRequest,
        tools: (ytdlp: String, ffmpeg: String, ffprobe: String),
        url: String,
        folder: String,
        nextSeq: inout Int,
        minDigits: Int,
        report: @escaping (String, Int) -> Void,
        token: CancellationToken
    ) throws -> [String] {
        let scratch = (folder as NSString).appendingPathComponent(".ytdownload-" + UUID().uuidString)
        let fm = FileManager.default
        try fm.createDirectory(atPath: scratch, withIntermediateDirectories: true)
        defer { try? fm.removeItem(atPath: scratch) }

        report(Loc.t("eng.fetching"), -1)
        let ffmpegDir = (tools.ffmpeg as NSString).deletingLastPathComponent
        var args = [
            "--ignore-config", "--no-warnings",
            "--ffmpeg-location", ffmpegDir,
            "--socket-timeout", "20", "--retries", "3", "--fragment-retries", "3",
            "--match-filter", "!is_live & live_status!=is_upcoming",
            "--format", Self.selector(format: request.format, noAudio: request.noAudio)
        ]
        if request.height > 0 && !request.format.isAudio {
            args += ["--format-sort", "res:\(request.height)"]
        }
        args += [
            "--concurrent-fragments", "4",
            "--merge-output-format", "mkv",
            "--newline", "--progress",
            "--progress-template", "download:YT_PROGRESS:%(progress._percent_str)s|%(progress._speed_str)s|%(progress._eta_str)s",
            "--print", "before_dl:YTTITLE:%(title)s",
            "--print", "after_move:YTFILE:%(filepath)s",
            "--output", (scratch as NSString).appendingPathComponent("%(autonumber)03d.%(ext)s"),
            "--", url
        ]

        var downloadedFiles: [(path: String, title: String)] = []
        var currentTitle = "video"

        _ = try runProcess(tools.ytdlp, args, onStdout: { line in
            if line.hasPrefix("YTTITLE:") {
                let t = String(line.dropFirst(8)).trimmingCharacters(in: .whitespacesAndNewlines)
                if !t.isEmpty && t != "NA" {
                    currentTitle = t
                    self.log(Loc.f("eng.video_title", t))
                }
            } else if line.hasPrefix("YTFILE:") {
                let p = String(line.dropFirst(7)).trimmingCharacters(in: .whitespacesAndNewlines)
                if !p.isEmpty { downloadedFiles.append((p, currentTitle)) }
            } else if line.hasPrefix("YT_PROGRESS:") {
                let parts = String(line.dropFirst(12)).split(separator: "|", omittingEmptySubsequences: false).map(String.init)
                let pctStr = parts.first?.trimmingCharacters(in: .whitespaces).replacingOccurrences(of: "%", with: "") ?? ""
                let pct = Double(pctStr).map { min(100, Int($0)) } ?? -1
                var detail = Loc.f("eng.downloading", parts.first?.trimmingCharacters(in: .whitespaces) ?? "")
                if parts.count > 1 && parts[1].trimmingCharacters(in: .whitespaces) != "N/A" {
                    detail += "  ·  " + parts[1].trimmingCharacters(in: .whitespaces)
                }
                if parts.count > 2 && parts[2].trimmingCharacters(in: .whitespaces) != "N/A" {
                    detail += "  ·  " + Loc.f("eng.eta", parts[2].trimmingCharacters(in: .whitespaces))
                }
                report(detail, pct)
            } else {
                self.log(line)
            }
        }, onStderr: { self.log($0) }, token: token)

        try token.throwIfCancelled()
        if downloadedFiles.isEmpty {
            throw NSError(domain: "YTDownload", code: 32, userInfo: [NSLocalizedDescriptionKey: Loc.t("err.downloaded_missing")])
        }

        let hasZscale = supportsZscale(ffmpegPath: tools.ffmpeg, token: token)
        var savedPaths: [String] = []
        let ext = request.format.fileExtension
        let customTag = Self.safeCustomTag(request.customName)

        for (idx, item) in downloadedFiles.enumerated() {
            try token.throwIfCancelled()
            let media = try probeMedia(ffprobe: tools.ffprobe, path: item.path, token: token)
            let readyPath = (scratch as NSString).appendingPathComponent("ready-\(idx)\(ext)")
            try convertMedia(
                ffmpeg: tools.ffmpeg, source: item.path, destination: readyPath,
                format: request.format, noAudio: request.noAudio, forResolve: request.forResolve,
                media: media, hasZscale: hasZscale, report: report, token: token
            )
            let finalPath: String
            if request.replaceTitle {
                let baseName = customTag.isEmpty ? "video" : customTag
                finalPath = try moveToNumberedPath(source: readyPath, folder: folder, baseName: baseName, ext: ext, nextSeq: &nextSeq, minDigits: minDigits)
            } else {
                let cleanTitle = Self.safeName(item.title)
                let prefix = downloadedFiles.count > 1 ? String(format: "%02d - ", idx + 1) : ""
                let suffix = customTag.isEmpty ? "" : " - \(customTag)"
                finalPath = try moveToUniquePath(source: readyPath, folder: folder, baseName: prefix + cleanTitle + suffix, ext: ext)
            }
            log(Loc.f("eng.saved", finalPath))
            savedPaths.append(finalPath)
        }
        return savedPaths
    }

    private struct MediaProbe {
        var hasVideo = false
        var hasAudio = false
        var videoCodec = ""
        var audioCodec = ""
        var width = 0
        var height = 0
        var fps = "30"
        var duration: Double = 0
        var isHdr = false
    }

    private func probeMedia(ffprobe: String, path: String, token: CancellationToken) throws -> MediaProbe {
        let out = try runProcess(ffprobe, ["-v", "error", "-show_streams", "-show_format", "-of", "json", path], onStdout: nil, onStderr: nil, token: token)
        guard let data = out.data(using: .utf8),
              let root = (try? JSONSerialization.jsonObject(with: data)) as? [String: Any] else {
            return MediaProbe()
        }
        var info = MediaProbe()
        if let streams = root["streams"] as? [[String: Any]] {
            for s in streams {
                let type = (s["codec_type"] as? String) ?? ""
                if type == "audio" {
                    if !info.hasAudio { info.audioCodec = ((s["codec_name"] as? String) ?? "").lowercased() }
                    info.hasAudio = true
                } else if type == "video" {
                    if let disp = s["disposition"] as? [String: Any], (disp["attached_pic"] as? Int) == 1 { continue }
                    if info.hasVideo { continue }
                    info.hasVideo = true
                    info.videoCodec = ((s["codec_name"] as? String) ?? "").lowercased()
                    info.width = (s["width"] as? Int) ?? 0
                    info.height = (s["height"] as? Int) ?? 0
                    let trc = ((s["color_transfer"] as? String) ?? "").lowercased()
                    let pri = ((s["color_primaries"] as? String) ?? "").lowercased()
                    let pix = ((s["pix_fmt"] as? String) ?? "").lowercased()
                    info.isHdr = trc == "smpte2084" || trc == "arib-std-b67" || pri == "bt2020" || pix.contains("10") && pri == "bt2020"
                    let rate = (s["avg_frame_rate"] as? String) ?? (s["r_frame_rate"] as? String) ?? "30"
                    if parseRate(rate) >= 1 { info.fps = rate }
                }
            }
        }
        if let fmt = root["format"] as? [String: Any], let durStr = fmt["duration"] as? String, let d = Double(durStr) {
            info.duration = d
        }
        return info
    }

    private func parseRate(_ r: String) -> Double {
        let p = r.split(separator: "/")
        if p.count == 2, let a = Double(p[0]), let b = Double(p[1]), b != 0 { return a / b }
        return Double(r) ?? 0
    }

    private func supportsZscale(ffmpegPath: String, token: CancellationToken) -> Bool {
        if let cached = Self.cachedZscaleSupport { return cached }
        let out = (try? runProcess(ffmpegPath, ["-hide_banner", "-filters"], onStdout: nil, onStderr: nil, token: token)) ?? ""
        let ok = out.contains(" zscale ") && out.contains(" tonemap ")
        Self.cachedZscaleSupport = ok
        return ok
    }

    private func convertMedia(
        ffmpeg: String, source: String, destination: String,
        format: ExportFormat, noAudio: Bool, forResolve: Bool,
        media: MediaProbe, hasZscale: Bool,
        report: @escaping (String, Int) -> Void, token: CancellationToken
    ) throws {
        var args = ["-hide_banner", "-nostdin", "-y", "-i", source, "-map_metadata", "-1", "-map_chapters", "-1"]
        if format.isAudio {
            if !media.hasAudio { throw NSError(domain: "YTDownload", code: 40, userInfo: [NSLocalizedDescriptionKey: Loc.t("err.no_audio_track")]) }
            args += ["-map", "0:a:0", "-vn", "-ar", "48000", "-ac", "2"]
            switch format {
            case .mp3: args += ["-c:a", "libmp3lame", "-b:a", "320k", "-id3v2_version", "3"]
            case .m4a: args += ["-c:a", "aac", "-b:a", "320k", "-movflags", "+faststart"]
            case .flac: args += ["-c:a", "flac"]
            default: args += ["-c:a", "pcm_s24le", "-rf64", "auto"]
            }
        } else {
            if !media.hasVideo { throw NSError(domain: "YTDownload", code: 41, userInfo: [NSLocalizedDescriptionKey: Loc.t("err.no_video_track")]) }
            args += ["-map", "0:v:0"]
            let keepAudio = Self.keepsVideoAudio(format, noAudio: noAudio) && media.hasAudio
            let canFastCopyMp4 = !forResolve && !media.isHdr && (media.width % 2 == 0) && (media.height % 2 == 0) &&
                ((format == .mp4H264 && media.videoCodec == "h264") || (format == .mp4Hevc && media.videoCodec == "hevc"))

            if format == .mkvCopy {
                args += ["-c:v", "copy"]
                args += keepAudio ? ["-map", "0:a:0", "-c:a", "copy"] : ["-an"]
            } else if canFastCopyMp4 {
                args += ["-c:v", "copy", "-tag:v", format == .mp4Hevc ? "hvc1" : "avc1", "-movflags", "+faststart"]
                if keepAudio {
                    args += media.audioCodec == "aac" ? ["-map", "0:a:0", "-c:a", "copy"] : ["-map", "0:a:0", "-c:a", "aac", "-b:a", "320k", "-ar", "48000", "-ac", "2"]
                } else { args.append("-an") }
            } else if format == .webmVp9 {
                if media.videoCodec == "vp9" && !media.isHdr {
                    args += ["-c:v", "copy"]
                } else {
                    let vf = buildVideoFilter(media: media, pixel: "yuv420p", padDnxhr: false, hasZscale: hasZscale)
                    args += ["-vf", vf, "-r", media.fps, "-fps_mode", "cfr", "-pix_fmt", "yuv420p", "-c:v", "libvpx-vp9", "-crf", "28", "-b:v", "0"]
                }
                args += keepAudio ? ["-map", "0:a:0", "-c:a", "libopus", "-b:a", "192k", "-ar", "48000", "-ac", "2"] : ["-an"]
            } else {
                let pixel = format.isMov ? "yuv422p10le" : "yuv420p"
                let vf = buildVideoFilter(media: media, pixel: pixel, padDnxhr: format == .movDnxhr, hasZscale: hasZscale)
                if media.isHdr {
                    log(Loc.t("eng.hdr_sdr"))
                    args += ["-color_primaries", "bt709", "-color_trc", "bt709", "-colorspace", "bt709"]
                }
                args += ["-vf", vf, "-r", media.fps, "-fps_mode", "cfr", "-pix_fmt", pixel]
                switch format {
                case .movProRes: args += ["-c:v", "prores_ks", "-profile:v", "3", "-vendor", "apl0"]
                case .movDnxhr: args += ["-c:v", "dnxhd", "-profile:v", "dnxhr_hqx"]
                case .mp4Hevc: args += ["-c:v", "libx265", "-preset", "fast", "-crf", "20", "-tag:v", "hvc1", "-movflags", "+faststart"]
                default: args += ["-c:v", "libx264", "-preset", "fast", "-crf", "18", "-profile:v", "high", "-tag:v", "avc1", "-movflags", "+faststart"]
                }
                if keepAudio {
                    args += ["-map", "0:a:0", "-c:a", format.isMov ? "pcm_s24le" : "aac", "-ar", "48000", "-ac", "2"]
                    if !format.isMov { args += ["-b:a", "320k"] }
                } else { args.append("-an") }
            }
        }
        args += ["-progress", "pipe:1", "-nostats", destination]

        report(format.isAudio ? Loc.t("eng.converting_audio") : Loc.t("eng.converting_video"), -1)
        _ = try runProcess(ffmpeg, args, onStdout: { line in
            if line.hasPrefix("out_time_us="), media.duration > 0,
               let micros = Double(line.dropFirst(12)) {
                let pct = min(99, max(0, Int((micros / 1_000_000.0 / media.duration) * 100.0)))
                report(Loc.f(format.isAudio ? "eng.converting_audio_pct" : "eng.converting_video_pct", pct), pct)
            }
        }, onStderr: { self.log($0) }, token: token)
    }

    private func buildVideoFilter(media: MediaProbe, pixel: String, padDnxhr: Bool, hasZscale: Bool) -> String {
        var filter = "scale=trunc(iw/2)*2:trunc(ih/2)*2,setsar=1"
        if media.isHdr && hasZscale {
            filter = "zscale=t=linear:npl=100,format=gbrpf32le,zscale=p=bt709,tonemap=tonemap=mobius:desat=0,zscale=t=bt709:m=bt709:r=limited," + filter
        }
        filter += ",format=\(pixel)"
        if padDnxhr { filter += ",pad=max(iw\\,256):max(ih\\,120):(ow-iw)/2:(oh-ih)/2" }
        return filter
    }

    private func moveToNumberedPath(source: String, folder: String, baseName: String, ext: String, nextSeq: inout Int, minDigits: Int) throws -> String {
        let fm = FileManager.default
        var n = max(1, nextSeq)
        while true {
            let digits = max(minDigits, String(n).count)
            let numStr = String(format: "%0*d", digits, n)
            let dest = (folder as NSString).appendingPathComponent("\(baseName) \(numStr)\(ext)")
            if !fm.fileExists(atPath: dest) {
                try fm.moveItem(atPath: source, toPath: dest)
                nextSeq = n + 1
                return dest
            }
            n += 1
        }
    }

    private func moveToUniquePath(source: String, folder: String, baseName: String, ext: String) throws -> String {
        let fm = FileManager.default
        var i = 1
        while true {
            let suffix = i == 1 ? "" : " (\(i))"
            let dest = (folder as NSString).appendingPathComponent("\(baseName)\(suffix)\(ext)")
            if !fm.fileExists(atPath: dest) {
                try fm.moveItem(atPath: source, toPath: dest)
                return dest
            }
            i += 1
        }
    }

    private func runProcess(_ executable: String, _ args: [String], onStdout: ((String) -> Void)?, onStderr: ((String) -> Void)?, token: CancellationToken) throws -> String {
        try token.throwIfCancelled()
        let p = Process()
        p.executableURL = URL(fileURLWithPath: executable)
        p.arguments = args
        p.environment = ToolPaths.environmentWithToolPath()

        let outPipe = Pipe()
        let errPipe = Pipe()
        p.standardOutput = outPipe
        p.standardError = errPipe

        var collected = ""
        var errLines: [String] = []
        let lock = NSLock()

        let group = DispatchGroup()
        group.enter()
        DispatchQueue.global(qos: .userInitiated).async {
            let data = outPipe.fileHandleForReading.readDataToEndOfFile()
            if let text = String(data: data, encoding: .utf8) {
                if let cb = onStdout {
                    for line in text.components(separatedBy: .newlines) where !line.isEmpty { cb(line) }
                } else {
                    lock.lock(); collected = text; lock.unlock()
                }
            }
            group.leave()
        }

        group.enter()
        DispatchQueue.global(qos: .userInitiated).async {
            let data = errPipe.fileHandleForReading.readDataToEndOfFile()
            if let text = String(data: data, encoding: .utf8) {
                for line in text.components(separatedBy: .newlines) where !line.isEmpty {
                    lock.lock()
                    errLines.append(line)
                    if errLines.count > 12 { errLines.removeFirst() }
                    lock.unlock()
                    onStderr?(line)
                }
            }
            group.leave()
        }

        try p.run()
        token.register(p)
        p.waitUntilExit()
        group.wait()
        token.register(nil)
        try token.throwIfCancelled()

        if p.terminationStatus != 0 {
            let msg = errLines.joined(separator: "\n")
            throw NSError(domain: "YTDownload", code: Int(p.terminationStatus),
                          userInfo: [NSLocalizedDescriptionKey: "\((executable as NSString).lastPathComponent) error:\n\(msg)"])
        }
        return collected
    }
}
