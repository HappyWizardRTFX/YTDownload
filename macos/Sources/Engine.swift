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

enum CompressionMode: Int, CaseIterable {
    case none = 0
    case light = 1
    case balanced = 2
    case strong = 3
    case maximum = 4
    case target50MB = 5
    case target25MB = 6
    case target10MB = 7
    case aiVision720p = 8
    case aiVision480p = 9

    static let presetOrder: [CompressionMode] = [
        .light, .balanced, .strong, .maximum,
        .target50MB, .target25MB, .target10MB,
        .aiVision720p, .aiVision480p
    ]

    var localizedTitle: String {
        switch self {
        case .light: return Loc.t("cmp.light")
        case .balanced: return Loc.t("cmp.balanced")
        case .strong: return Loc.t("cmp.strong")
        case .maximum: return Loc.t("cmp.max")
        case .target50MB: return Loc.t("cmp.mb50")
        case .target25MB: return Loc.t("cmp.mb25")
        case .target10MB: return Loc.t("cmp.mb10")
        case .aiVision720p: return Loc.t("cmp.ai720")
        case .aiVision480p: return Loc.t("cmp.ai480")
        case .none: return Loc.t("cmp.balanced")
        }
    }
}

enum ChannelTabScope: Int, CaseIterable {
    case videosOnly = 0
    case shortsOnly = 1
    case streamsOnly = 2
    case all = 3
}

enum GpuEncoderKind: Int {
    case none = 0
    case appleVideoToolbox = 1
}

enum SizeEstimator {
    static func isAiVision(_ mode: CompressionMode) -> Bool {
        return mode == .aiVision720p || mode == .aiVision480p
    }

    static func targetMbFor(_ mode: CompressionMode) -> Int {
        switch mode {
        case .target50MB: return 50
        case .target25MB: return 25
        case .target10MB: return 10
        default: return 0
        }
    }

    static func estimateSingleVideoBytes(
        durationSeconds: Int, width: Int, height: Int, heightCap: Int,
        format: ExportFormat, noAudio: Bool, compression: CompressionMode
    ) -> Int64 {
        if durationSeconds <= 0 { return 0 }
        let dur = Double(durationSeconds)

        if format.isAudio {
            let audioKbps: Double
            switch format {
            case .wav: audioKbps = 2304
            case .flac: audioKbps = 920
            default: audioKbps = 320
            }
            return Int64((dur * audioKbps * 1000.0) / 8.0)
        }

        var effShortSide = (width > 0 && height > 0) ? min(width, height) : (heightCap > 0 ? heightCap : 1080)
        if heightCap > 0 && effShortSide > heightCap { effShortSide = heightCap }
        if compression == .aiVision720p && effShortSide > 720 { effShortSide = 720 }
        if compression == .aiVision480p && effShortSide > 480 { effShortSide = 480 }

        var origVideoKbps: Double
        if effShortSide >= 2000 { origVideoKbps = 15500 }
        else if effShortSide >= 1350 { origVideoKbps = 7500 }
        else if effShortSide >= 950 { origVideoKbps = 3400 }
        else if effShortSide >= 650 { origVideoKbps = 1750 }
        else if effShortSide >= 420 { origVideoKbps = 920 }
        else { origVideoKbps = 520 }

        if compression == .none {
            if format == .movProRes || format == .movDnxhr {
                origVideoKbps = effShortSide >= 2000 ? 480000 : (effShortSide >= 950 ? 145000 : 68000)
            } else if format == .mp4Hevc {
                origVideoKbps *= 0.72
            }
            let audKbps: Double = noAudio ? 0 : (format.isMov ? 2304 : (format == .mkvCopy || format == .webmVp9 ? 140 : 256))
            return Int64((dur * (origVideoKbps + audKbps) * 1000.0) / 8.0)
        }

        let targetMb = targetMbFor(compression)
        let uncompBytes = Int64((dur * (origVideoKbps + (noAudio ? 0 : 128)) * 1000.0) / 8.0)
        if targetMb > 0 {
            let ceilBytes = Int64(targetMb) * 1024 * 1024
            return min(ceilBytes, Int64(Double(uncompBytes) * 0.78))
        }

        if compression == .aiVision720p {
            let ai720Kbps: Double = 215 + (noAudio ? 0 : 48)
            return max(48 * 1024, Int64((dur * ai720Kbps * 1000.0) / 8.0))
        }
        if compression == .aiVision480p {
            let ai480Kbps: Double = 105 + (noAudio ? 0 : 48)
            return max(32 * 1024, Int64((dur * ai480Kbps * 1000.0) / 8.0))
        }

        let ratio: Double
        switch compression {
        case .light: ratio = 0.65
        case .balanced: ratio = 0.40
        case .strong: ratio = 0.26
        case .maximum: ratio = 0.17
        default: ratio = 0.40
        }
        let videoKbps = origVideoKbps * ratio
        let cmpAudKbps: Double = noAudio ? 0 : (compression == .light || compression == .balanced ? 128 : 96)
        return max(48 * 1024, Int64((dur * (videoKbps + cmpAudKbps) * 1000.0) / 8.0))
    }

    static func formatBytes(_ bytes: Int64) -> String {
        if bytes <= 0 { return "" }
        let mb = Double(bytes) / (1024.0 * 1024.0)
        if mb < 1.0 {
            let kb = max(1, Int((Double(bytes) / 1024.0).rounded()))
            return "~\(kb) KB"
        }
        if mb < 100.0 { return String(format: "~%.1f MB", mb) }
        if mb < 1024.0 { return "~\(Int(mb.rounded())) MB" }
        let gb = mb / 1024.0
        return gb < 10.0 ? String(format: "~%.2f GB", gb) : String(format: "~%.1f GB", gb)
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
        pattern: "(?:www\\.|m\\.|music\\.|player\\.|space\\.)?(?:youtube\\.com|youtu\\.be|vimeo\\.com|twitch\\.tv|tiktok\\.com|soundcloud\\.com|twitter\\.com|x\\.com|instagram\\.com|facebook\\.com|fb\\.watch|dailymotion\\.com|reddit\\.com|bilibili\\.com|b23\\.tv|rutube\\.ru|vk\\.com|ok\\.ru)/",
        options: [.caseInsensitive]
    )
    private static let biliLocaleRegex = try! NSRegularExpression(
        pattern: "^/([a-z]{2}(?:-[a-z]{2})?)/(video|bangumi|medialist|list|festival)(/.*)?$",
        options: [.caseInsensitive]
    )
    private static let vimeoIframeRegex = try! NSRegularExpression(
        pattern: "https://player\\.vimeo\\.com/video/\\d+[^\"'\\\\\\s<>]*",
        options: [.caseInsensitive]
    )
    private static let biliTrackingParams: Set<String> = [
        "spm_id_from", "vd_source", "from_spmid", "from", "seid", "share_source", "share_medium",
        "share_plat", "share_session_id", "share_tag", "share_times", "timestamp", "unique_k",
        "bbid", "ts", "is_story_h5", "mid", "plat_id", "buvid", "up_id"
    ]
    private static var vimeoPlayerCache: [String: String] = [:]
    private static let vimeoCacheLock = NSLock()
    private static let gluedYTRegex = try! NSRegularExpression(
        pattern: "(?:(?:www\\.|m\\.|music\\.)?youtube\\.com/(?:watch\\?|playlist\\?|shorts/|live/|@|channel/|c/|user/)|youtu\\.be/[A-Za-z0-9_-]{11})",
        options: [.caseInsensitive]
    )
    private static let ytIdRegex = try! NSRegularExpression(pattern: "^[A-Za-z0-9_-]{11}$", options: [])

    static func isYouTubeHost(_ host: String) -> Bool {
        let h = host.lowercased()
        return h == "youtu.be" || h == "youtube.com" || h.hasSuffix(".youtube.com") || h == "youtube-nocookie.com" || h.hasSuffix(".youtube-nocookie.com")
    }

    static func isBilibiliHost(_ host: String) -> Bool {
        let h = host.lowercased()
        return h == "bilibili.com" || h.hasSuffix(".bilibili.com") || h == "b23.tv"
    }

    static func isVimeoHost(_ host: String) -> Bool {
        let h = host.lowercased()
        return h == "vimeo.com" || h.hasSuffix(".vimeo.com")
    }

    private static func isAsciiDigits(_ s: String) -> Bool {
        !s.isEmpty && s.unicodeScalars.allSatisfy { $0.value >= 48 && $0.value <= 57 }
    }

    private static func isAsciiAlphaNum(_ s: String) -> Bool {
        !s.isEmpty && s.unicodeScalars.allSatisfy {
            ($0.value >= 48 && $0.value <= 57) || ($0.value >= 65 && $0.value <= 90) || ($0.value >= 97 && $0.value <= 122)
        }
    }

    static func normalizeBilibiliUrlString(_ rawUrl: String) -> String {
        let trimmed = rawUrl.trimmingCharacters(in: .whitespacesAndNewlines)
        guard let url = URL(string: trimmed), let host = url.host?.lowercased() else { return trimmed }
        if host != "bilibili.com" && !host.hasSuffix(".bilibili.com") { return url.absoluteString }

        let normHost = (host == "bilibili.com" || host == "m.bilibili.com") ? "www.bilibili.com" : host
        var path = url.path
        let nsPath = path as NSString
        if let m = biliLocaleRegex.firstMatch(in: path, options: [], range: NSRange(location: 0, length: nsPath.length)) {
            let sec = nsPath.substring(with: m.range(at: 2))
            let rest = m.range(at: 3).location != NSNotFound ? nsPath.substring(with: m.range(at: 3)) : ""
            path = "/" + sec + rest
        }
        if path.lowercased().hasPrefix("/video/") && path.count > 8 {
            while path.hasSuffix("/") { path.removeLast() }
        }

        var keptItems: [URLQueryItem] = []
        if let comps = URLComponents(url: url, resolvingAgainstBaseURL: false), let items = comps.queryItems {
            for item in items where !biliTrackingParams.contains(item.name.lowercased()) {
                keptItems.append(item)
            }
        }
        var out = URLComponents()
        out.scheme = "https"
        out.host = normHost
        out.path = path
        if !keptItems.isEmpty { out.queryItems = keptItems }
        return out.url?.absoluteString ?? url.absoluteString
    }

    static func tryExtractVimeoVideoId(_ url: URL) -> (videoId: String, hash: String)? {
        guard let host = url.host?.lowercased(), isVimeoHost(host) else { return nil }
        let qHash = queryParam(url, name: "h")
        let trimmed = url.path.trimmingCharacters(in: CharacterSet(charactersIn: "/"))
        if trimmed.isEmpty { return nil }
        let segs = trimmed.split(separator: "/").map(String.init)

        if host == "player.vimeo.com" {
            if segs.count >= 2 && segs[0].lowercased() == "video" && isAsciiDigits(segs[1]) {
                return (segs[1], qHash)
            }
            return nil
        }
        if segs.count == 1 && isAsciiDigits(segs[0]) {
            return (segs[0], qHash)
        }
        if segs.count == 2 && isAsciiDigits(segs[0]) && isAsciiAlphaNum(segs[1]) && segs[1].lowercased() != "videos" {
            return (segs[0], segs[1])
        }
        if segs.count >= 3 && segs[0].lowercased() == "channels" && isAsciiDigits(segs[2]) {
            let h = (segs.count >= 4 && isAsciiAlphaNum(segs[3])) ? segs[3] : qHash
            return (segs[2], h)
        }
        if segs.count >= 4 && segs[0].lowercased() == "groups" && segs[2].lowercased() == "videos" && isAsciiDigits(segs[3]) {
            let h = (segs.count >= 5 && isAsciiAlphaNum(segs[4])) ? segs[4] : qHash
            return (segs[3], h)
        }
        if segs.count >= 4 && ["album", "showcase"].contains(segs[0].lowercased()) && segs[2].lowercased() == "video" && isAsciiDigits(segs[3]) {
            let h = (segs.count >= 5 && isAsciiAlphaNum(segs[4])) ? segs[4] : qHash
            return (segs[3], h)
        }
        if segs.count >= 3 && segs[0].lowercased() == "manage" && segs[1].lowercased() == "videos" && isAsciiDigits(segs[2]) {
            let h = (segs.count >= 4 && isAsciiAlphaNum(segs[3])) ? segs[3] : qHash
            return (segs[2], h)
        }
        return nil
    }

    static func cacheVimeoPlayerFromOembedHtml(_ rawUrl: String, html: String) {
        guard let u = URL(string: rawUrl), let parsed = tryExtractVimeoVideoId(u) else { return }
        let decoded = html.replacingOccurrences(of: "&amp;", with: "&").replacingOccurrences(of: "&quot;", with: "\"")
        let ns = decoded as NSString
        if let m = vimeoIframeRegex.firstMatch(in: decoded, options: [], range: NSRange(location: 0, length: ns.length)) {
            let playerUrl = ns.substring(with: m.range)
            vimeoCacheLock.lock()
            vimeoPlayerCache["\(parsed.videoId):\(parsed.hash)"] = playerUrl
            vimeoCacheLock.unlock()
        }
    }

    static func buildFallbackVimeoPlayerUrl(videoId: String, hash: String) -> String {
        let qs = !hash.isEmpty ? "?h=\(hash)&app_id=122963" : "?app_id=122963"
        return "https://player.vimeo.com/video/\(videoId)\(qs)"
    }

    static func resolveMediaExtractorUrl(_ rawUrl: String) -> (url: String, referer: String?) {
        let normalized = normalizeBilibiliUrlString(rawUrl)
        guard let u = URL(string: normalized), let vimeo = tryExtractVimeoVideoId(u) else {
            return (normalized, nil)
        }
        if u.host?.lowercased() == "player.vimeo.com" {
            if (u.query ?? "").lowercased().contains("app_id=") {
                return (u.absoluteString, "https://vimeo.com/")
            }
            let sep = (u.query ?? "").isEmpty ? "?" : "&"
            return (u.absoluteString + sep + "app_id=122963", "https://vimeo.com/")
        }

        let key = "\(vimeo.videoId):\(vimeo.hash)"
        vimeoCacheLock.lock()
        let cached = vimeoPlayerCache[key]
        vimeoCacheLock.unlock()
        if let c = cached, !c.isEmpty {
            return (c, "https://vimeo.com/")
        }

        let webUrl = "https://vimeo.com/\(vimeo.videoId)" + (vimeo.hash.isEmpty ? "" : "/\(vimeo.hash)")
        if let encoded = webUrl.addingPercentEncoding(withAllowedCharacters: .urlQueryAllowed),
           let oeUrl = URL(string: "https://vimeo.com/api/oembed.json?url=\(encoded)") {
            var req = URLRequest(url: oeUrl, cachePolicy: .reloadIgnoringLocalCacheData, timeoutInterval: 3.5)
            req.setValue("Mozilla/5.0 (Macintosh; Intel Mac OS X 15_0) AppleWebKit/537.36 (KHTML, like Gecko) Chrome/131.0.0.0 Safari/537.36", forHTTPHeaderField: "User-Agent")
            let sem = DispatchSemaphore(value: 0)
            URLSession.shared.dataTask(with: req) { data, _, _ in
                if let d = data,
                   let obj = (try? JSONSerialization.jsonObject(with: d)) as? [String: Any],
                   let html = obj["html"] as? String {
                    Self.cacheVimeoPlayerFromOembedHtml(webUrl, html: html)
                }
                sem.signal()
            }.resume()
            _ = sem.wait(timeout: .now() + 4.0)
            vimeoCacheLock.lock()
            let afterFetch = vimeoPlayerCache[key]
            vimeoCacheLock.unlock()
            if let c = afterFetch, !c.isEmpty {
                return (c, "https://vimeo.com/")
            }
        }

        let fallback = buildFallbackVimeoPlayerUrl(videoId: vimeo.videoId, hash: vimeo.hash)
        vimeoCacheLock.lock()
        vimeoPlayerCache[key] = fallback
        vimeoCacheLock.unlock()
        return (fallback, "https://vimeo.com/")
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
        let h = host.lowercased()
        let p = url.path.lowercased()
        if h == "space.bilibili.com" || p.hasPrefix("/medialist/") || p.hasPrefix("/list/") {
            return true
        }
        if isVimeoHost(h) && tryExtractVimeoVideoId(url) != nil {
            return false
        }
        return p.contains("/playlist") || p.contains("/sets/") || p.contains("/album/") || p.contains("/showcase/")
    }

    static func isDirectYouTubeVideo(_ url: URL) -> Bool {
        guard let host = url.host, isYouTubeHost(host) else { return false }
        if !queryParam(url, name: "list").isEmpty { return false }
        return !extractYouTubeVideoId(url).isEmpty
    }

    static func isYouTubeChannelUrl(_ url: URL) -> Bool {
        guard let host = url.host, isYouTubeHost(host) else { return false }
        if host.lowercased() == "youtu.be" { return false }
        if !queryParam(url, name: "list").isEmpty || !extractYouTubeVideoId(url).isEmpty { return false }
        let trimmed = url.path.trimmingCharacters(in: CharacterSet(charactersIn: "/"))
        if trimmed.isEmpty { return false }
        let parts = trimmed.split(separator: "/").map(String.init)
        let first = parts[0].lowercased()
        if first.hasPrefix("@") { return true }
        if ["channel", "c", "user"].contains(first) && parts.count >= 2 { return true }
        let reserved: Set<String> = ["watch", "playlist", "shorts", "live", "embed", "v", "feed", "results", "gaming", "premium", "hashtag"]
        if !reserved.contains(first) { return true }
        return false
    }

    static func applyChannelTabScope(_ url: URL, scope: ChannelTabScope) -> String {
        if !isYouTubeChannelUrl(url) { return url.absoluteString }
        let trimmed = url.path.trimmingCharacters(in: CharacterSet(charactersIn: "/"))
        let parts = trimmed.split(separator: "/").map(String.init)
        if parts.isEmpty { return url.absoluteString }

        let tabs: Set<String> = ["videos", "shorts", "streams", "live", "featured", "playlists", "community", "releases", "podcasts", "about"]
        var baseCount = parts.count
        let lastLower = parts[parts.count - 1].lowercased()
        if parts.count >= 2 && parts[0].hasPrefix("@") && tabs.contains(lastLower) {
            baseCount = 1
        } else if parts.count >= 3 && ["channel", "c", "user"].contains(parts[0].lowercased()) && tabs.contains(lastLower) {
            baseCount = 2
        } else if parts.count >= 2 && tabs.contains(lastLower) {
            baseCount = parts.count - 1
        }

        // Preserve explicit /shorts or /streams URLs pasted directly by the user
        if lastLower == "shorts" || lastLower == "streams" || lastLower == "live" {
            return url.absoluteString
        }

        let basePath = "/" + parts.prefix(baseCount).joined(separator: "/")
        let suffix: String
        switch scope {
        case .videosOnly: suffix = "/videos"
        case .shortsOnly: suffix = "/shorts"
        case .streamsOnly: suffix = "/streams"
        case .all: suffix = ""
        }
        let scheme = url.scheme ?? "https"
        let host = url.host ?? "www.youtube.com"
        return "\(scheme)://\(host)\(basePath)\(suffix)"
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
        return normalizeBilibiliUrlString(url.absoluteString)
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
        if isVimeoHost(host), let vm = tryExtractVimeoVideoId(url) {
            return vm.hash.isEmpty ? "vimeo:\(vm.videoId)" : "vimeo:\(vm.videoId):\(vm.hash)"
        }
        if isBilibiliHost(host) {
            let parts = url.path.trimmingCharacters(in: CharacterSet(charactersIn: "/")).split(separator: "/").map(String.init)
            if parts.count >= 2 && parts[0].lowercased() == "video" {
                let p = queryParam(url, name: "p")
                return p.isEmpty ? "bili:\(parts[1])" : "bili:\(parts[1]):p\(p)"
            }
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

struct CachedPlaylistEntry {
    let id: String
    let url: String
    let title: String
    let durationSeconds: Int
    let isUnavailablePlaceholder: Bool
}

struct CachedCollectionInfo {
    let title: String
    let entries: [CachedPlaylistEntry]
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
    let scopedUrl: String
    var title: String
    var subtitle: String
    var thumbnail: NSImage?
    var durationSeconds: Int = 0
    var playlistCount: Int = 0
    var streams: [VideoStreamRes] = []
    var scannedEntries: [CachedPlaylistEntry] = []
    let isPlaylist: Bool
    let isChannel: Bool
    var scanning: Bool = false
    var tabEmpty: Bool = false
    var loaded: Bool = false
    private let lock = NSLock()

    init(url: String, scopedUrl: String, title: String, subtitle: String, isPlaylist: Bool, isChannel: Bool) {
        self.url = url
        self.scopedUrl = scopedUrl
        self.title = title
        self.subtitle = subtitle
        self.isPlaylist = isPlaylist
        self.isChannel = isChannel
    }

    func setStreams(_ list: [VideoStreamRes]) {
        lock.lock()
        streams = list
        lock.unlock()
    }

    func setEntries(_ list: [CachedPlaylistEntry]) {
        lock.lock()
        scannedEntries = list
        playlistCount = list.count
        lock.unlock()
    }

    func appendEntry(_ entry: CachedPlaylistEntry) {
        lock.lock()
        scannedEntries.append(entry)
        playlistCount = scannedEntries.count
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

    private func chooseStream(heightCap: Int) -> VideoStreamRes? {
        lock.lock()
        let copy = streams
        lock.unlock()
        if copy.isEmpty { return nil }
        let sortedAll = copy.sorted {
            if $0.effectiveRes != $1.effectiveRes { return $0.effectiveRes > $1.effectiveRes }
            let m0 = max($0.width, $0.height), m1 = max($1.width, $1.height)
            if m0 != m1 { return m0 > m1 }
            return $0.fps > $1.fps
        }
        if heightCap <= 0 { return sortedAll[0] }
        let matching = sortedAll.filter { $0.effectiveRes <= heightCap }
        return matching.first ?? sortedAll.last
    }

    func effectiveQualityLabel(heightCap: Int, audioMode: Bool, compression: CompressionMode = .none) -> String {
        if isPlaylist {
            if scanning && playlistCount > 0 { return Loc.f("preview.scanning_count", playlistCount) }
            if tabEmpty && loaded && playlistCount == 0 { return Loc.t("preview.empty_tab") }
            return playlistCount > 0 ? Loc.videoCountLabel(playlistCount) : ""
        }
        var effCap = heightCap
        if !audioMode {
            if compression == .aiVision480p { effCap = effCap > 0 ? min(effCap, 480) : 480 }
            else if compression == .aiVision720p { effCap = effCap > 0 ? min(effCap, 720) : 720 }
        }
        guard let chosen = chooseStream(heightCap: effCap) else {
            return audioMode ? Loc.t("preview.audio_tag") : ""
        }
        if !audioMode && SizeEstimator.isAiVision(compression) && chosen.width > 0 && chosen.height > 0 {
            let targetShort = compression == .aiVision480p ? 480 : 720
            let curShort = min(chosen.width, chosen.height)
            if curShort > targetShort {
                let scale = Double(targetShort) / Double(curShort)
                let sw = Int((Double(chosen.width) * scale / 2.0).rounded()) * 2
                let sh = Int((Double(chosen.height) * scale / 2.0).rounded()) * 2
                return "\(sw)×\(sh)"
            }
        }
        if chosen.width > 0 && chosen.height > 0 {
            return "\(chosen.width)×\(chosen.height)"
        }
        return chosen.label
    }

    func estimateBytes(heightCap: Int, format: ExportFormat, noAudio: Bool, compression: CompressionMode) -> Int64 {
        if isPlaylist {
            lock.lock()
            let entries = scannedEntries
            let count = playlistCount
            lock.unlock()
            if !entries.isEmpty {
                var knownSum = 0
                var knownCount = 0
                for e in entries where e.durationSeconds > 0 {
                    knownSum += e.durationSeconds
                    knownCount += 1
                }
                let fallbackDur = knownCount > 0 ? max(30, knownSum / knownCount) : 240
                var total: Int64 = 0
                for e in entries where !e.isUnavailablePlaceholder {
                    let d = e.durationSeconds > 0 ? e.durationSeconds : fallbackDur
                    total += SizeEstimator.estimateSingleVideoBytes(
                        durationSeconds: d, width: 0, height: 0, heightCap: heightCap,
                        format: format, noAudio: noAudio, compression: compression
                    )
                }
                return total
            }
            if count > 0 {
                return Int64(count) * SizeEstimator.estimateSingleVideoBytes(
                    durationSeconds: 240, width: 0, height: 0, heightCap: heightCap,
                    format: format, noAudio: noAudio, compression: compression
                )
            }
            return 0
        }
        if durationSeconds <= 0 { return 0 }
        let chosen = chooseStream(heightCap: heightCap)
        return SizeEstimator.estimateSingleVideoBytes(
            durationSeconds: durationSeconds, width: chosen?.width ?? 0, height: chosen?.height ?? 0,
            heightCap: heightCap, format: format, noAudio: noAudio, compression: compression
        )
    }
}

enum PreviewService {
    private static var cache: [String: LinkPreviewItem] = [:]
    private static var completedCollections: [String: CachedCollectionInfo] = [:]
    private static var youtubeWatchCooldownUntil: Date = .distantPast
    private static let cacheLock = NSLock()

    private static func isYouTubeWatchCoolingDown() -> Bool {
        cacheLock.lock()
        defer { cacheLock.unlock() }
        return Date() < youtubeWatchCooldownUntil
    }

    private static func markYouTubeWatchCooldown() {
        cacheLock.lock()
        youtubeWatchCooldownUntil = Date().addingTimeInterval(300)
        cacheLock.unlock()
    }
    private static let lengthRegex = try! NSRegularExpression(pattern: "\"lengthSeconds\"\\s*:\\s*\"(\\d+)\"", options: [])
    private static let ogTitleRegex = try! NSRegularExpression(pattern: "<meta\\s+property=\"og:title\"\\s+content=\"([^\"]+)\"", options: [.caseInsensitive])
    private static let ogImageRegex = try! NSRegularExpression(pattern: "<meta\\s+property=\"og:image\"\\s+content=\"([^\"]+)\"", options: [.caseInsensitive])

    static func tryGetCompletedCollection(_ scopedUrl: String) -> CachedCollectionInfo? {
        cacheLock.lock()
        defer { cacheLock.unlock() }
        return completedCollections[scopedUrl.lowercased()]
    }

    static func storeCompletedCollection(_ scopedUrl: String, info: CachedCollectionInfo) {
        cacheLock.lock()
        completedCollections[scopedUrl.lowercased()] = info
        cacheLock.unlock()
    }

    static func placeholder(for urlStr: String, channelScope: ChannelTabScope = .videosOnly) -> LinkPreviewItem {
        let cleanStr = URLParser.normalizeBilibiliUrlString(urlStr)
        let u = URL(string: cleanStr)
        let isCh = u.map { URLParser.isYouTubeChannelUrl($0) } ?? false
        let scoped = (isCh && u != nil) ? URLParser.applyChannelTabScope(u!, scope: channelScope) : cleanStr
        let key = scoped.lowercased()

        cacheLock.lock()
        defer { cacheLock.unlock() }
        if let existing = cache[key] { return existing }

        let isPl = isCh || (u.map { URLParser.isPlaylistUrl($0) } ?? false)
        let vid = u.map { URLParser.extractYouTubeVideoId($0) } ?? ""
        var host = u?.host?.lowercased() ?? "link"
        if host.hasPrefix("www.") { host = String(host.dropFirst(4)) }
        let fallback = !vid.isEmpty ? vid : (u?.lastPathComponent.isEmpty == false ? u!.lastPathComponent : host)
        let item = LinkPreviewItem(url: cleanStr, scopedUrl: scoped, title: fallback, subtitle: host, isPlaylist: isPl, isChannel: isCh)
        cache[key] = item
        return item
    }

    static func fetchBatch(_ items: [LinkPreviewItem], forceBulkLightMode: Bool = false, onUpdate: @escaping () -> Void) {
        let bulkLight = forceBulkLightMode || items.count > 4
        for item in items.prefix(16) {
            if item.loaded || item.scanning { continue }
            DispatchQueue.global(qos: .userInitiated).async {
                populateNetwork(item, bulkLight: bulkLight, onPartial: onUpdate)
                DispatchQueue.main.async { onUpdate() }
            }
        }
    }

    private static func populateNetwork(_ item: LinkPreviewItem, bulkLight: Bool, onPartial: @escaping () -> Void) {
        guard let u = URL(string: item.url), let host = u.host else { item.loaded = true; return }
        var thumbUrl: String? = nil
        var oembedUrl: String? = nil
        var ytVid = ""

        if item.isChannel {
            if let htmlData = downloadData(item.url, timeout: 4.5, maxBytes: 420 * 1024),
               let html = String(data: htmlData, encoding: .utf8) {
                let ns = html as NSString
                if let m = ogTitleRegex.firstMatch(in: html, options: [], range: NSRange(location: 0, length: ns.length)) {
                    let t = decodeHtmlEntities(ns.substring(with: m.range(at: 1)))
                    if !t.isEmpty { item.title = t }
                }
                if let m = ogImageRegex.firstMatch(in: html, options: [], range: NSRange(location: 0, length: ns.length)) {
                    thumbUrl = decodeHtmlEntities(ns.substring(with: m.range(at: 1)))
                }
            }
            if let th = thumbUrl, let imgData = downloadData(th, timeout: 4.0, maxBytes: 512 * 1024),
               let srcImg = NSImage(data: imgData) {
                item.thumbnail = cropThumbnail16x9(srcImg, targetW: 176, targetH: 100)
                DispatchQueue.main.async { onPartial() }
            }
            scanCollectionEntries(item, onPartial: onPartial)
            item.loaded = true
            return
        }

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
            if let html = obj["html"] as? String, URLParser.isVimeoHost(host) {
                URLParser.cacheVimeoPlayerFromOembedHtml(item.url, html: html)
            }
            if let t = obj["title"] as? String, !t.trimmingCharacters(in: .whitespaces).isEmpty { item.title = t }
            if let a = obj["author_name"] as? String, !a.trimmingCharacters(in: .whitespaces).isEmpty { item.subtitle = a }
            if let d = obj["duration"] as? Int, d > 0 { item.durationSeconds = d }
            if thumbUrl == nil, let th = obj["thumbnail_url"] as? String, !th.isEmpty { thumbUrl = th }
        }

        if let th = thumbUrl, let imgData = downloadData(normalizeThumbnailUrl(th), timeout: 4.0, maxBytes: 1536 * 1024),
           let srcImg = NSImage(data: imgData) {
            item.thumbnail = cropThumbnail16x9(srcImg, targetW: 176, targetH: 100)
            DispatchQueue.main.async { onPartial() }
        }

        if item.isPlaylist {
            scanCollectionEntries(item, onPartial: onPartial)
            item.loaded = true
            return
        }

        if !ytVid.isEmpty {
            if !bulkLight && !isYouTubeWatchCoolingDown() {
                if let htmlData = downloadData("https://www.youtube.com/watch?v=\(ytVid)&hl=en", timeout: 6.0, maxBytes: 1850 * 1024),
                   let html = String(data: htmlData, encoding: .utf8) {
                    parseYouTubeWatchHtml(item, html: html)
                }
                if !isYouTubeWatchCoolingDown() && (item.streams.isEmpty || item.durationSeconds <= 0) {
                    populateFallbackViaYtDlp(item, onPartial: onPartial)
                }
            }
        } else if !bulkLight && (item.durationSeconds <= 0 || item.streams.isEmpty || item.thumbnail == nil) {
            populateFallbackViaYtDlp(item, onPartial: onPartial)
        }
        item.loaded = true
    }

    private static func scanCollectionEntries(_ item: LinkPreviewItem, onPartial: @escaping () -> Void) {
        guard let ytdlp = ToolPaths.findTool("yt-dlp") else { return }
        item.scanning = true
        defer { item.scanning = false }

        let p = Process()
        p.executableURL = URL(fileURLWithPath: ytdlp)
        p.arguments = ["--ignore-config", "--no-warnings", "--yes-playlist", "--flat-playlist", "--lazy-playlist", "-j", "--", item.scopedUrl]
        p.environment = ToolPaths.environmentWithToolPath()
        let outPipe = Pipe()
        let errPipe = Pipe()
        p.standardOutput = outPipe
        p.standardError = errPipe
        guard (try? p.run()) != nil else { return }

        var count = 0
        var lastUiNotify = Date.distantPast
        var collectionTitle = ""
        let handle = outPipe.fileHandleForReading
        var buffer = Data()

        while true {
            let chunk = handle.availableData
            if chunk.isEmpty { break }
            buffer.append(chunk)
            while let nl = buffer.firstIndex(of: 0x0A) {
                let lineData = buffer.subdata(in: 0..<nl)
                buffer.removeSubrange(0...nl)
                guard let obj = (try? JSONSerialization.jsonObject(with: lineData)) as? [String: Any] else { continue }
                if let plTitle = obj["playlist_title"] as? String, !plTitle.isEmpty { collectionTitle = plTitle }
                else if collectionTitle.isEmpty, let chName = obj["playlist_uploader"] as? String, !chName.isEmpty { collectionTitle = chName }

                let liveStatus = (obj["live_status"] as? String) ?? ""
                if (obj["is_live"] as? Bool) == true || liveStatus == "is_live" || liveStatus == "is_upcoming" { continue }

                let id = (obj["id"] as? String) ?? ""
                var entryUrl = (obj["webpage_url"] as? String) ?? (obj["url"] as? String) ?? ""
                if !entryUrl.hasPrefix("http") && id.count == 11 {
                    entryUrl = "https://www.youtube.com/watch?v=\(id)"
                }
                if entryUrl.isEmpty { continue }

                let entryTitle = (obj["title"] as? String) ?? ""
                let unavailable = entryTitle == "[Private video]" || entryTitle == "[Deleted video]"
                var dur = (obj["duration"] as? Int) ?? Int((obj["duration"] as? Double) ?? 0)
                if dur <= 0 && entryUrl.lowercased().contains("/shorts/") { dur = 35 }

                item.appendEntry(CachedPlaylistEntry(id: id, url: entryUrl, title: entryTitle, durationSeconds: dur, isUnavailablePlaceholder: unavailable))
                count += 1
                if count >= 4000 { p.terminate(); break }

                if Date().timeIntervalSince(lastUiNotify) >= 0.25 {
                    lastUiNotify = Date()
                    if !collectionTitle.isEmpty { item.title = collectionTitle }
                    DispatchQueue.main.async { onPartial() }
                }
            }
            if count >= 4000 { break }
        }
        p.waitUntilExit()

        if !collectionTitle.isEmpty { item.title = collectionTitle }
        if count == 0 {
            item.tabEmpty = true
        } else {
            cacheLock.lock()
            completedCollections[item.scopedUrl.lowercased()] = CachedCollectionInfo(title: item.title, entries: item.scannedEntries)
            cacheLock.unlock()
        }
    }

    private static func decodeHtmlEntities(_ s: String) -> String {
        return s.replacingOccurrences(of: "&amp;", with: "&")
            .replacingOccurrences(of: "&quot;", with: "\"")
            .replacingOccurrences(of: "&#39;", with: "'")
            .replacingOccurrences(of: "&lt;", with: "<")
            .replacingOccurrences(of: "&gt;", with: ">")
    }

    private static func normalizeThumbnailUrl(_ raw: String) -> String {
        var u = raw.trimmingCharacters(in: .whitespacesAndNewlines)
        if u.hasPrefix("//") { u = "https:" + u }
        else if u.lowercased().hasPrefix("http://") && u.lowercased().contains(".hdslb.com/") {
            u = "https://" + String(u.dropFirst(7))
        }
        if u.lowercased().contains(".hdslb.com/"), let atIdx = u.firstIndex(of: "@") {
            u = String(u[..<atIdx])
        }
        return u
    }

    private static func unquoteJsonString(_ raw: String) -> String {
        let t = raw.trimmingCharacters(in: .whitespacesAndNewlines)
        if t.isEmpty || t == "null" || t == "NA" || t == "\"NA\"" { return "" }
        if t.hasPrefix("\"") && t.hasSuffix("\""),
           let data = t.data(using: .utf8),
           let decoded = (try? JSONSerialization.jsonObject(with: data, options: [.fragmentsAllowed])) as? String {
            return decoded
        }
        return t
    }

    private static func populateFallbackViaYtDlp(_ item: LinkPreviewItem, onPartial: @escaping () -> Void) {
        guard let ytdlp = ToolPaths.findTool("yt-dlp") else { return }
        let resolved = URLParser.resolveMediaExtractorUrl(item.url)
        let p = Process()
        p.executableURL = URL(fileURLWithPath: ytdlp)
        var args = ["--ignore-config", "--no-playlist", "--skip-download", "--no-warnings"]
        if let ref = resolved.referer { args += ["--referer", ref] }
        args += [
            "--print", "YTDUR:%(duration)s",
            "--print", "YTW:%(width)s",
            "--print", "YTH:%(height)s",
            "--print", "YTTITLE:%(title)j",
            "--print", "YTUP:%(uploader)j",
            "--print", "YTTHUMB:%(thumbnail)j",
            "--", resolved.url
        ]
        p.arguments = args
        p.environment = ToolPaths.environmentWithToolPath()
        let outPipe = Pipe()
        p.standardOutput = outPipe
        p.standardError = Pipe()
        guard (try? p.run()) != nil else { return }
        let deadline = Date().addingTimeInterval(9.0)
        while p.isRunning && Date() < deadline {
            Thread.sleep(forTimeInterval: 0.05)
        }
        if p.isRunning { p.terminate(); return }
        let data = outPipe.fileHandleForReading.readDataToEndOfFile()
        guard let text = String(data: data, encoding: .utf8) else { return }
        var w = 0, h = 0
        var thumbCandidate = ""
        for rawLine in text.components(separatedBy: .newlines) {
            let line = rawLine.trimmingCharacters(in: .whitespacesAndNewlines)
            if line.hasPrefix("YTDUR:") {
                if let d = Double(line.dropFirst(6).trimmingCharacters(in: .whitespaces)), d > 0 {
                    item.durationSeconds = Int(d.rounded())
                }
            } else if line.hasPrefix("YTW:") {
                w = Int(line.dropFirst(4).trimmingCharacters(in: .whitespaces)) ?? 0
            } else if line.hasPrefix("YTH:") {
                h = Int(line.dropFirst(4).trimmingCharacters(in: .whitespaces)) ?? 0
            } else if line.hasPrefix("YTTITLE:") {
                let t = unquoteJsonString(String(line.dropFirst(8)))
                if !t.isEmpty { item.title = t }
            } else if line.hasPrefix("YTUP:") {
                let u = unquoteJsonString(String(line.dropFirst(5)))
                if !u.isEmpty { item.subtitle = u }
            } else if line.hasPrefix("YTTHUMB:") {
                thumbCandidate = unquoteJsonString(String(line.dropFirst(8)))
            }
        }
        if h >= 120 {
            item.setStreams([VideoStreamRes(width: w, height: h, fps: 0, label: "\(min(w > 0 ? w : h, h))p")])
        }
        if item.thumbnail == nil && !thumbCandidate.isEmpty,
           let imgData = downloadData(normalizeThumbnailUrl(thumbCandidate), timeout: 4.0, maxBytes: 1536 * 1024),
           let srcImg = NSImage(data: imgData) {
            item.thumbnail = cropThumbnail16x9(srcImg, targetW: 176, targetH: 100)
            DispatchQueue.main.async { onPartial() }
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
        req.setValue("Mozilla/5.0 (Macintosh; Intel Mac OS X 15_0) AppleWebKit/537.36 (KHTML, like Gecko) Chrome/131.0.0.0 Safari/537.36", forHTTPHeaderField: "User-Agent")
        if urlStr.lowercased().contains(".hdslb.com/") {
            req.setValue("https://www.bilibili.com/", forHTTPHeaderField: "Referer")
        }
        let sem = DispatchSemaphore(value: 0)
        var out: Data? = nil
        let task = URLSession.shared.dataTask(with: req) { data, resp, _ in
            if let http = resp as? HTTPURLResponse, http.statusCode == 429,
               urlStr.lowercased().contains("youtube.com") {
                markYouTubeWatchCooldown()
            } else if let d = data {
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
    var compression: CompressionMode
    var channelScope: ChannelTabScope
    var customName: String
    var replaceTitle: Bool
}

struct DownloadResult {
    var files: [String] = []
    var skipped: Int = 0
    var duplicatesSkipped: Int = 0
    var lastFile: String? { files.last }
}

struct MediaProbe {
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

final class CancellationToken {
    private let lock = NSLock()
    private var cancelled = false
    private var activeProcesses: [Process] = []

    var isCancelled: Bool {
        lock.lock()
        defer { lock.unlock() }
        return cancelled
    }

    func register(_ p: Process?) {
        guard let proc = p else { return }
        lock.lock()
        activeProcesses.append(proc)
        let shouldKill = cancelled
        lock.unlock()
        if shouldKill { proc.terminate() }
    }

    func unregister(_ p: Process?) {
        guard let proc = p else { return }
        lock.lock()
        activeProcesses.removeAll { $0 === proc }
        lock.unlock()
    }

    func cancel() {
        lock.lock()
        cancelled = true
        let list = activeProcesses
        lock.unlock()
        for p in list { p.terminate() }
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

    static func findCookiesFile() -> String? {
        let fm = FileManager.default
        let candidates = [
            appSupportDir.appendingPathComponent("cookies.txt").path,
            writableToolsDir.appendingPathComponent("cookies.txt").path
        ]
        for path in candidates {
            if let attrs = try? fm.attributesOfItem(atPath: path),
               let sz = attrs[.size] as? NSNumber, sz.int64Value > 0 {
                return path
            }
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
    private static var cachedGpuKind: GpuEncoderKind?
    private static let gpuProbeLock = NSLock()

    init(log: @escaping (String) -> Void, progress: @escaping (String, Int) -> Void) {
        self.log = log
        self.progress = progress
    }

    static func probeBestGpuEncoder() -> GpuEncoderKind {
        gpuProbeLock.lock()
        if let cached = cachedGpuKind {
            gpuProbeLock.unlock()
            return cached
        }
        gpuProbeLock.unlock()

        var detected: GpuEncoderKind = .none
        if let ffmpeg = ToolPaths.findTool("ffmpeg") {
            let p = Process()
            p.executableURL = URL(fileURLWithPath: ffmpeg)
            p.arguments = [
                "-hide_banner", "-nostdin", "-v", "error",
                "-f", "lavfi", "-i", "color=c=black:s=128x128:d=0.05",
                "-frames:v", "1", "-pix_fmt", "yuv420p",
                "-c:v", "hevc_videotoolbox", "-q:v", "55",
                "-f", "null", "-"
            ]
            p.standardOutput = Pipe()
            p.standardError = Pipe()
            if (try? p.run()) != nil {
                let deadline = Date().addingTimeInterval(3.5)
                while p.isRunning && Date() < deadline { Thread.sleep(forTimeInterval: 0.04) }
                if p.isRunning { p.terminate() }
                else if p.terminationStatus == 0 { detected = .appleVideoToolbox }
            }
        }
        gpuProbeLock.lock()
        cachedGpuKind = detected
        gpuProbeLock.unlock()
        return detected
    }

    static func gpuDisplayLabel(_ kind: GpuEncoderKind) -> String {
        switch kind {
        case .appleVideoToolbox: return "GPU: Apple VideoToolbox"
        case .none: return "CPU: FFmpeg x265"
        }
    }

    static func effectiveDownloadHeight(requestedHeight: Int, compression: CompressionMode) -> Int {
        if compression == .aiVision480p {
            return requestedHeight > 0 ? min(requestedHeight, 480) : 480
        }
        if compression == .aiVision720p {
            return requestedHeight > 0 ? min(requestedHeight, 720) : 720
        }
        return requestedHeight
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

    static func compareYtDlpVersions(_ a: String, _ b: String) -> Int {
        let pa = a.trimmingCharacters(in: .whitespacesAndNewlines).split(separator: ".").map(String.init)
        let pb = b.trimmingCharacters(in: .whitespacesAndNewlines).split(separator: ".").map(String.init)
        let count = max(pa.count, pb.count)
        for i in 0..<count {
            let sa = i < pa.count ? pa[i] : ""
            let sb = i < pb.count ? pb[i] : ""
            if let va = Int64(sa), let vb = Int64(sb) {
                if va != vb { return va < vb ? -1 : 1 }
            } else if sa != sb {
                return sa < sb ? -1 : 1
            }
        }
        return 0
    }

    private static func fetchLatestGithubTag(_ repoSlug: String) -> String {
        guard let url = URL(string: "https://github.com/\(repoSlug)/releases/latest") else { return "" }
        var req = URLRequest(url: url, cachePolicy: .reloadIgnoringLocalCacheData, timeoutInterval: 4.5)
        req.httpMethod = "HEAD"
        req.setValue("YTDownload/3.4", forHTTPHeaderField: "User-Agent")
        let session = URLSession(configuration: .ephemeral, delegate: NoRedirectDelegate(), delegateQueue: nil)
        let sem = DispatchSemaphore(value: 0)
        var tag = ""
        session.dataTask(with: req) { _, resp, _ in
            if let http = resp as? HTTPURLResponse,
               let loc = http.value(forHTTPHeaderField: "Location"),
               let r = loc.range(of: "/tag/", options: .backwards) {
                tag = loc[r.upperBound...].trimmingCharacters(in: CharacterSet(charactersIn: "/ "))
            }
            sem.signal()
        }.resume()
        _ = sem.wait(timeout: .now() + 5.0)
        return tag
    }

    func checkUpdateStatus(token: CancellationToken) -> EngineUpdateInfo {
        var info = EngineUpdateInfo()
        guard let ytdlp = ToolPaths.findTool("yt-dlp") else { return info }
        guard let verOut = try? runProcess(ytdlp, ["--ignore-config", "--version"], onStdout: nil, onStderr: nil, token: token) else {
            return info
        }
        info.localVersion = verOut.trimmingCharacters(in: .whitespacesAndNewlines)
        if info.localVersion.isEmpty { return info }

        let stableTag = Self.fetchLatestGithubTag("yt-dlp/yt-dlp")
        let nightlyTag = Self.fetchLatestGithubTag("yt-dlp/yt-dlp-nightly-builds")
        var bestRemote = stableTag
        if !nightlyTag.isEmpty && (bestRemote.isEmpty || Self.compareYtDlpVersions(nightlyTag, bestRemote) > 0) {
            bestRemote = nightlyTag
        }
        info.remoteVersion = bestRemote

        if !info.remoteVersion.isEmpty {
            info.state = (Self.compareYtDlpVersions(info.localVersion, info.remoteVersion) >= 0) ? .upToDate : .updateAvailable
        }
        return info
    }

    func updateEngine(token: CancellationToken) throws {
        progress(Loc.t("eng.updating"), -1)
        let urls = [
            "https://github.com/yt-dlp/yt-dlp-nightly-builds/releases/latest/download/yt-dlp_macos",
            "https://github.com/yt-dlp/yt-dlp/releases/latest/download/yt-dlp_macos"
        ]
        var fetched: Data?
        var lastErr: Error?
        for urlStr in urls {
            guard let dlUrl = URL(string: urlStr) else { continue }
            var req = URLRequest(url: dlUrl, cachePolicy: .reloadIgnoringLocalCacheData, timeoutInterval: 45)
            req.setValue("YTDownload/3.4", forHTTPHeaderField: "User-Agent")
            let sem = DispatchSemaphore(value: 0)
            var candidate: Data?
            var errOut: Error?
            URLSession.shared.dataTask(with: req) { data, resp, err in
                if let http = resp as? HTTPURLResponse, http.statusCode >= 200 && http.statusCode < 300 {
                    candidate = data
                } else {
                    errOut = err
                }
                sem.signal()
            }.resume()
            _ = sem.wait(timeout: .now() + 50)
            try token.throwIfCancelled()
            if let bin = candidate, bin.count > 1_000_000 {
                fetched = bin
                break
            }
            lastErr = errOut
        }
        guard let bin = fetched else {
            if let e = lastErr { throw e }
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
                let u = URL(string: link)
                let isCh = u.map { URLParser.isYouTubeChannelUrl($0) } ?? false
                let isPl = isCh || (u.map { URLParser.isPlaylistUrl($0) } ?? false)
                let isBiliMultiCandidate = (u?.host).map { URLParser.isBilibiliHost($0) } == true && (u.map { URLParser.queryParam($0, name: "p").isEmpty } ?? false) && !isPl
                let saved: [String]
                if isPl, let validUrl = u {
                    let scoped = isCh ? URLParser.applyChannelTabScope(validUrl, scope: request.channelScope) : link
                    saved = try downloadCollection(
                        request: request, tools: tools, scopedUrl: scoped, isChannel: isCh,
                        folder: request.folder, nextSeq: &nextSeq, minDigits: minDigits,
                        report: { msg, pct in self.progress(total > 1 ? "\(caption) · \(msg)" : msg, pct) },
                        token: token
                    )
                } else if isBiliMultiCandidate,
                          let multiInfo = try? enumerateCollection(ytdlp: tools.ytdlp, scopedUrl: link, isChannel: false, scope: request.channelScope, token: token),
                          multiInfo.entries.count > 1 {
                    PreviewService.storeCompletedCollection(link, info: multiInfo)
                    saved = try downloadCollection(
                        request: request, tools: tools, scopedUrl: link, isChannel: false,
                        folder: request.folder, nextSeq: &nextSeq, minDigits: minDigits,
                        report: { msg, pct in self.progress(total > 1 ? "\(caption) · \(msg)" : msg, pct) },
                        token: token
                    )
                } else {
                    let file = try downloadSingleVideo(
                        request: request, tools: tools, url: link, folder: request.folder,
                        prefix: "", knownTitle: nil, nextSeq: &nextSeq, minDigits: minDigits,
                        report: { msg, pct in self.progress(total > 1 ? "\(caption) · \(msg)" : msg, pct) },
                        token: token
                    )
                    saved = [file]
                }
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

    private struct RawJob {
        let scratch: String
        let sourcePath: String
        let title: String
        let entryId: String
        let prefix: String
        let position: Int
        let caption: String
    }

    private func loadResumeArchive(_ archivePath: String) -> [String: String] {
        guard let content = try? String(contentsOfFile: archivePath, encoding: .utf8) else { return [:] }
        var map: [String: String] = [:]
        for line in content.components(separatedBy: .newlines) {
            let parts = line.split(separator: "\t", maxSplits: 1).map(String.init)
            if parts.count == 2 { map[parts[0]] = parts[1] }
        }
        return map
    }

    private func appendResumeArchive(_ archivePath: String, key: String, savedPath: String) {
        let line = "\(key)\t\(savedPath)\n"
        guard let data = line.data(using: .utf8) else { return }
        if FileManager.default.fileExists(atPath: archivePath),
           let fh = FileHandle(forWritingAtPath: archivePath) {
            _ = try? fh.seekToEnd()
            try? fh.write(contentsOf: data)
            try? fh.close()
        } else {
            try? data.write(to: URL(fileURLWithPath: archivePath))
        }
    }

    private func enumerateCollection(
        ytdlp: String, scopedUrl: String, isChannel: Bool, scope: ChannelTabScope, token: CancellationToken
    ) throws -> CachedCollectionInfo {
        if let cached = PreviewService.tryGetCompletedCollection(scopedUrl), !cached.entries.isEmpty {
            return cached
        }
        progress(Loc.t("eng.reading_playlist"), -1)
        var entries: [CachedPlaylistEntry] = []
        var title = ""
        do {
            var enumArgs = ["--ignore-config", "--no-warnings", "--sleep-requests", "1", "--yes-playlist", "--flat-playlist", "--lazy-playlist", "-j"]
            if let cookies = ToolPaths.findCookiesFile() {
                enumArgs += ["--cookies", cookies]
            }
            enumArgs += ["--", scopedUrl]
            _ = try runProcess(
                ytdlp,
                enumArgs,
                onStdout: { line in
                    guard let data = line.data(using: .utf8),
                          let obj = (try? JSONSerialization.jsonObject(with: data)) as? [String: Any] else { return }
                    if let pt = obj["playlist_title"] as? String, !pt.isEmpty { title = pt }
                    else if title.isEmpty, let ch = obj["playlist_uploader"] as? String, !ch.isEmpty { title = ch }
                    let liveStatus = (obj["live_status"] as? String) ?? ""
                    if (obj["is_live"] as? Bool) == true || liveStatus == "is_live" || liveStatus == "is_upcoming" { return }
                    var id = (obj["id"] as? String) ?? ""
                    var u = (obj["webpage_url"] as? String) ?? (obj["url"] as? String) ?? ""
                    if !u.hasPrefix("http") && id.count == 11 { u = "https://www.youtube.com/watch?v=\(id)" }
                    if u.isEmpty { return }
                    if id.isEmpty, let eu = URL(string: u), let eh = eu.host, URLParser.isBilibiliHost(eh) {
                        let p = URLParser.queryParam(eu, name: "p")
                        let lastSeg = eu.lastPathComponent
                        if !lastSeg.isEmpty && !p.isEmpty { id = "\(lastSeg)_p\(p)" }
                        else { id = u }
                    }
                    let t = (obj["title"] as? String) ?? ""
                    let unavail = t == "[Private video]" || t == "[Deleted video]"
                    var dur = (obj["duration"] as? Int) ?? Int((obj["duration"] as? Double) ?? 0)
                    if dur <= 0 && u.lowercased().contains("/shorts/") { dur = 35 }
                    entries.append(CachedPlaylistEntry(id: id, url: u, title: t, durationSeconds: dur, isUnavailablePlaceholder: unavail))
                },
                onStderr: { self.log($0) },
                token: token
            )
        } catch {
            if isChannel && error.localizedDescription.lowercased().contains("tab") {
                throw NSError(domain: "YTDownload", code: 33, userInfo: [NSLocalizedDescriptionKey: Loc.f("err.channel_tab_empty", "\(scope)")])
            }
            throw error
        }
        if entries.isEmpty {
            throw NSError(domain: "YTDownload", code: 34, userInfo: [NSLocalizedDescriptionKey: Loc.t("err.playlist_empty")])
        }
        return CachedCollectionInfo(title: title, entries: entries)
    }

    private func downloadCollection(
        request: DownloadRequest,
        tools: (ytdlp: String, ffmpeg: String, ffprobe: String),
        scopedUrl: String,
        isChannel: Bool,
        folder: String,
        nextSeq: inout Int,
        minDigits: Int,
        report: @escaping (String, Int) -> Void,
        token: CancellationToken
    ) throws -> [String] {
        let info = try enumerateCollection(ytdlp: tools.ytdlp, scopedUrl: scopedUrl, isChannel: isChannel, scope: request.channelScope, token: token)
        let entries = info.entries

        var targetFolder = folder
        if (entries.count > 1 || isChannel) && !info.title.trimmingCharacters(in: .whitespacesAndNewlines).isEmpty {
            targetFolder = (folder as NSString).appendingPathComponent(Self.safeName(info.title))
            try FileManager.default.createDirectory(atPath: targetFolder, withIntermediateDirectories: true)
            log(Loc.f("eng.channel_subfolder", targetFolder))
        }

        log(Loc.f("eng.playlist_header", info.title.isEmpty ? "" : " — \(info.title)", entries.count))
        let digits = max(minDigits, max(2, String(entries.count).count))
        let archivePath = (targetFolder as NSString).appendingPathComponent(".ytdownload-done.txt")
        let doneMap = loadResumeArchive(archivePath)
        let effH = Self.effectiveDownloadHeight(requestedHeight: request.height, compression: request.compression)
        let modeSig = "\(request.format.rawValue)|\(request.compression.rawValue)|\(effH)|\(request.noAudio ? 1 : 0)"

        var savedPaths: [String] = []
        var pendingIndices: [Int] = []
        var resumedCount = 0

        for (i, e) in entries.enumerated() {
            if !e.id.isEmpty, let prev = doneMap["\(e.id)|\(modeSig)"], FileManager.default.fileExists(atPath: prev) {
                savedPaths.append(prev)
                if request.replaceTitle { nextSeq += 1 }
                resumedCount += 1
                continue
            }
            pendingIndices.append(i)
        }
        if resumedCount > 0 { log(Loc.f("eng.resumed_skip", resumedCount)) }
        if pendingIndices.isEmpty { return savedPaths }

        if pendingIndices.count == 1 {
            let idx = pendingIndices[0]
            let e = entries[idx]
            let caption = Loc.f("eng.video_caption", idx + 1, entries.count)
            let prefix = entries.count > 1 ? String(format: "%0*d - ", digits, idx + 1) : ""
            let file = try downloadSingleVideo(
                request: request, tools: tools, url: e.url, folder: targetFolder,
                prefix: prefix, knownTitle: e.title, nextSeq: &nextSeq, minDigits: digits,
                report: { msg, pct in report("\(caption) · \(msg)", pct) }, token: token
            )
            savedPaths.append(file)
            if !e.id.isEmpty { appendResumeArchive(archivePath, key: "\(e.id)|\(modeSig)", savedPath: file) }
            return savedPaths
        }

        // 2-Stage Pipelined Producer/Consumer: download Video N+1 while VideoToolbox / FFmpeg compresses Video N
        final class JobQueueBox {
            let lock = NSLock()
            var items: [RawJob] = []
            var producerDone = false
        }
        let slotsSem = DispatchSemaphore(value: 2)
        let itemsSem = DispatchSemaphore(value: 0)
        let qBox = JobQueueBox()
        let hasZscale = supportsZscale(ffmpegPath: tools.ffmpeg, token: token)

        DispatchQueue.global(qos: .userInitiated).async {
            for idx in pendingIndices {
                if token.isCancelled { break }
                slotsSem.wait()
                if token.isCancelled { slotsSem.signal(); break }
                let e = entries[idx]
                let caption = Loc.f("eng.video_caption", idx + 1, entries.count)
                let prefix = entries.count > 1 ? String(format: "%0*d - ", digits, idx + 1) : ""
                do {
                    if e.isUnavailablePlaceholder {
                        throw NSError(domain: "YTDownload", code: 35, userInfo: [NSLocalizedDescriptionKey: "Unavailable video"])
                    }
                    let raw = try self.fetchRawVideoToScratch(
                        request: request, tools: tools, url: e.url, folder: targetFolder,
                        prefix: prefix, knownTitle: e.title, entryId: e.id, position: idx + 1, caption: caption,
                        report: { msg, pct in report("\(caption) · \(msg)", pct) }, token: token
                    )
                    qBox.lock.lock()
                    qBox.items.append(raw)
                    qBox.lock.unlock()
                    itemsSem.signal()
                } catch {
                    slotsSem.signal()
                    if !token.isCancelled {
                        let titleTag = e.title.isEmpty ? "" : " «\(e.title)»"
                        self.log(Loc.f("eng.skipped_video", idx + 1, titleTag, error.localizedDescription))
                    }
                }
            }
            qBox.lock.lock()
            qBox.producerDone = true
            qBox.lock.unlock()
            itemsSem.signal()
        }

        while true {
            itemsSem.wait()
            qBox.lock.lock()
            let job: RawJob? = qBox.items.isEmpty ? nil : qBox.items.removeFirst()
            let done = qBox.producerDone && qBox.items.isEmpty
            qBox.lock.unlock()

            guard let raw = job else {
                if done { break }
                continue
            }
            slotsSem.signal()
            do {
                try token.throwIfCancelled()
                let saved = try finalizeRawVideo(
                    request: request, tools: tools, job: raw, folder: targetFolder,
                    hasZscale: hasZscale, nextSeq: &nextSeq, minDigits: digits,
                    report: { msg, pct in report("\(raw.caption) · \(msg)", pct) }, token: token
                )
                savedPaths.append(saved)
                if !raw.entryId.isEmpty {
                    appendResumeArchive(archivePath, key: "\(raw.entryId)|\(modeSig)", savedPath: saved)
                }
            } catch is CancellationError {
                try? FileManager.default.removeItem(atPath: raw.scratch)
                throw CancellationError()
            } catch {
                try? FileManager.default.removeItem(atPath: raw.scratch)
                let titleTag = raw.title.isEmpty ? "" : " «\(raw.title)»"
                log(Loc.f("eng.skipped_video", raw.position, titleTag, error.localizedDescription))
            }
            if done { break }
        }

        return savedPaths
    }

    private func fetchRawVideoToScratch(
        request: DownloadRequest,
        tools: (ytdlp: String, ffmpeg: String, ffprobe: String),
        url: String,
        folder: String,
        prefix: String,
        knownTitle: String?,
        entryId: String,
        position: Int,
        caption: String,
        report: @escaping (String, Int) -> Void,
        token: CancellationToken
    ) throws -> RawJob {
        let scratch = (folder as NSString).appendingPathComponent(".ytdownload-" + UUID().uuidString)
        let fm = FileManager.default
        try fm.createDirectory(atPath: scratch, withIntermediateDirectories: true)

        do {
            report(Loc.t("eng.fetching"), -1)
            let resolved = URLParser.resolveMediaExtractorUrl(url)
            let ffmpegDir = (tools.ffmpeg as NSString).deletingLastPathComponent
            var args = [
                "--ignore-config", "--no-warnings", "--no-playlist",
                "--ffmpeg-location", ffmpegDir,
                "--socket-timeout", "20", "--retries", "3", "--fragment-retries", "3",
                "--sleep-requests", "1"
            ]
            if let cookies = ToolPaths.findCookiesFile() {
                args += ["--cookies", cookies]
            }
            if let ref = resolved.referer {
                args += ["--referer", ref]
            }
            args += [
                "--match-filter", "!is_live & live_status!=?is_upcoming",
                "--format", Self.selector(format: request.format, noAudio: request.noAudio)
            ]
            let effH = Self.effectiveDownloadHeight(requestedHeight: request.height, compression: request.compression)
            if effH > 0 && !request.format.isAudio {
                args += ["--format-sort", "res:\(effH)"]
            }
            let fragConcurrency = resolved.referer != nil ? "8" : "4"
            args += [
                "--concurrent-fragments", fragConcurrency,
                "--merge-output-format", "mkv",
                "--newline", "--progress",
                "--progress-template", "download:YT_PROGRESS:%(progress._percent_str)s|%(progress._speed_str)s|%(progress._eta_str)s",
                "--print", "before_dl:YTTITLE:%(title)s",
                "--print", "after_move:YTFILE:%(filepath)s",
                "--output", (scratch as NSString).appendingPathComponent("source.%(ext)s"),
                "--", resolved.url
            ]

            var sourceFile: String?
            var currentTitle = (knownTitle?.isEmpty == false) ? knownTitle! : "video"

            _ = try runProcess(tools.ytdlp, args, onStdout: { line in
                if line.hasPrefix("YTTITLE:") {
                    let t = String(line.dropFirst(8)).trimmingCharacters(in: .whitespacesAndNewlines)
                    if !t.isEmpty && t != "NA" {
                        currentTitle = t
                        self.log(Loc.f("eng.video_title", t))
                    }
                } else if line.hasPrefix("YTFILE:") {
                    let p = String(line.dropFirst(7)).trimmingCharacters(in: .whitespacesAndNewlines)
                    if !p.isEmpty { sourceFile = p }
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
            guard let src = sourceFile, fm.fileExists(atPath: src) else {
                throw NSError(domain: "YTDownload", code: 32, userInfo: [NSLocalizedDescriptionKey: Loc.t("err.downloaded_missing")])
            }
            return RawJob(scratch: scratch, sourcePath: src, title: currentTitle, entryId: entryId, prefix: prefix, position: position, caption: caption)
        } catch {
            try? fm.removeItem(atPath: scratch)
            throw error
        }
    }

    private func finalizeRawVideo(
        request: DownloadRequest,
        tools: (ytdlp: String, ffmpeg: String, ffprobe: String),
        job: RawJob,
        folder: String,
        hasZscale: Bool,
        nextSeq: inout Int,
        minDigits: Int,
        report: @escaping (String, Int) -> Void,
        token: CancellationToken
    ) throws -> String {
        defer { try? FileManager.default.removeItem(atPath: job.scratch) }
        let media = try probeMedia(ffprobe: tools.ffprobe, path: job.sourcePath, token: token)
        let ext = request.format.fileExtension
        let readyPath = (job.scratch as NSString).appendingPathComponent("ready\(ext)")
        try convertMedia(
            ffmpeg: tools.ffmpeg, source: job.sourcePath, destination: readyPath,
            format: request.format, noAudio: request.noAudio, forResolve: request.forResolve,
            compression: request.compression, media: media, hasZscale: hasZscale, report: report, token: token
        )

        let customTag = Self.safeCustomTag(request.customName)
        let finalPath: String
        if request.replaceTitle {
            let baseName = customTag.isEmpty ? "video" : customTag
            finalPath = try moveToNumberedPath(source: readyPath, folder: folder, baseName: baseName, ext: ext, nextSeq: &nextSeq, minDigits: minDigits)
        } else {
            let cleanTitle = Self.safeName(job.title)
            let suffix = customTag.isEmpty ? "" : " - \(customTag)"
            finalPath = try moveToUniquePath(source: readyPath, folder: folder, baseName: job.prefix + cleanTitle + suffix, ext: ext)
        }
        log(Loc.f("eng.saved", finalPath))
        return finalPath
    }

    private func downloadSingleVideo(
        request: DownloadRequest,
        tools: (ytdlp: String, ffmpeg: String, ffprobe: String),
        url: String,
        folder: String,
        prefix: String,
        knownTitle: String?,
        nextSeq: inout Int,
        minDigits: Int,
        report: @escaping (String, Int) -> Void,
        token: CancellationToken
    ) throws -> String {
        let raw = try fetchRawVideoToScratch(
            request: request, tools: tools, url: url, folder: folder,
            prefix: prefix, knownTitle: knownTitle, entryId: "", position: 1, caption: "", report: report, token: token
        )
        let hasZscale = supportsZscale(ffmpegPath: tools.ffmpeg, token: token)
        return try finalizeRawVideo(
            request: request, tools: tools, job: raw, folder: folder,
            hasZscale: hasZscale, nextSeq: &nextSeq, minDigits: minDigits, report: report, token: token
        )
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
                    info.isHdr = trc == "smpte2084" || trc == "arib-std-b67" || pri == "bt2020" || (pix.contains("10") && pri == "bt2020")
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

    static func conversionArguments(
        source: String, destination: String,
        format: ExportFormat, noAudio: Bool, forResolve: Bool,
        compression: CompressionMode, gpu: GpuEncoderKind,
        media: MediaProbe, hasZscale: Bool
    ) throws -> [String] {
        var args = ["-hide_banner", "-nostdin", "-y", "-i", source, "-map_metadata", "-1", "-map_chapters", "-1"]
        if format.isAudio {
            if !media.hasAudio { throw NSError(domain: "YTDownload", code: 40, userInfo: [NSLocalizedDescriptionKey: Loc.t("err.no_audio_track")]) }
            args += ["-map", "0:a:0", "-vn", "-ar", "48000", "-ac", "2"]
            switch format {
            case .mp3: args += ["-c:a", "libmp3lame", "-b:a", "320k", "-id3v2_version", "3"]
            case .m4a: args += ["-c:a", "aac", "-aac_coder", "fast", "-b:a", "320k", "-movflags", "+faststart"]
            case .flac: args += ["-c:a", "flac"]
            default: args += ["-c:a", "pcm_s24le", "-rf64", "auto"]
            }
        } else if compression != .none {
            if !media.hasVideo { throw NSError(domain: "YTDownload", code: 41, userInfo: [NSLocalizedDescriptionKey: Loc.t("err.no_video_track")]) }
            args += ["-map", "0:v:0"]
            let keepAudio = keepsVideoAudio(format, noAudio: noAudio) && media.hasAudio
            let vf = buildCompressedVideoFilter(media: media, pixel: "yuv420p", compression: compression, hasZscale: hasZscale)
            if media.isHdr {
                args += ["-color_primaries", "bt709", "-color_trc", "bt709", "-colorspace", "bt709"]
            }
            args += ["-vf", vf]
            if compression == .aiVision720p {
                args += ["-r", "5", "-fps_mode", "cfr"]
            } else if compression == .aiVision480p {
                args += ["-r", "4", "-fps_mode", "cfr"]
            } else if forResolve || format == .webmVp9 {
                args += ["-r", media.fps, "-fps_mode", "cfr"]
            }
            args += ["-pix_fmt", "yuv420p"]

            if format == .webmVp9 {
                let crf = compression == .light ? 30 : (compression == .balanced ? 35 : (compression == .strong ? 39 : 43))
                args += ["-c:v", "libvpx-vp9", "-crf", "\(crf)", "-b:v", "0", "-row-mt", "1", "-deadline", "good", "-cpu-used", "4"]
                if keepAudio {
                    let ai = SizeEstimator.isAiVision(compression)
                    args += ["-map", "0:a:0", "-c:a", "libopus", "-b:a", ai ? "48k" : "96k", "-ar", "48000", "-ac", ai ? "1" : "2"]
                } else { args.append("-an") }
            } else {
                let useHevc = (format == .mp4Hevc || format == .mkvCopy)
                let targetMb = SizeEstimator.targetMbFor(compression)
                var targetKbps = 0
                if targetMb > 0 {
                    let dur = max(1.0, media.duration > 0 ? media.duration : 60.0)
                    let audKbps = keepAudio ? 96 : 0
                    targetKbps = max(65, Int(floor((Double(targetMb) * 8192.0 * 0.94) / dur)) - audKbps)
                }

                if gpu == .appleVideoToolbox {
                    args += ["-c:v", useHevc ? "hevc_videotoolbox" : "h264_videotoolbox"]
                    if targetKbps > 0 {
                        let maxK = Int((Double(targetKbps) * 1.12).rounded())
                        args += ["-b:v", "\(targetKbps)k", "-maxrate", "\(maxK)k"]
                    } else {
                        let qv: Int
                        switch compression {
                        case .light: qv = 65
                        case .balanced: qv = 55
                        case .strong: qv = 45
                        case .maximum: qv = 35
                        case .aiVision720p: qv = 38
                        case .aiVision480p: qv = 36
                        default: qv = 55
                        }
                        args += ["-q:v", "\(qv)"]
                    }
                } else {
                    let crf: Int
                    if useHevc {
                        switch compression {
                        case .light: crf = 26
                        case .balanced: crf = 30
                        case .strong: crf = 34
                        case .maximum: crf = 38
                        case .aiVision720p: crf = 35
                        case .aiVision480p: crf = 36
                        default: crf = 26
                        }
                        args += ["-c:v", "libx265", "-preset", "fast", "-crf", "\(crf)", "-x265-params", "log-level=error"]
                    } else {
                        switch compression {
                        case .light: crf = 23
                        case .balanced: crf = 27
                        case .strong: crf = 31
                        case .maximum: crf = 35
                        case .aiVision720p: crf = 33
                        case .aiVision480p: crf = 34
                        default: crf = 24
                        }
                        args += ["-c:v", "libx264", "-preset", "fast", "-crf", "\(crf)", "-profile:v", "high"]
                    }
                    if targetKbps > 0 {
                        args += ["-maxrate", "\(targetKbps)k", "-bufsize", "\(targetKbps * 2)k"]
                    }
                }

                if SizeEstimator.isAiVision(compression) {
                    args += ["-g", "100"]
                }
                if format != .mkvCopy {
                    args += ["-tag:v", useHevc ? "hvc1" : "avc1", "-movflags", "+faststart"]
                }
                if keepAudio {
                    if SizeEstimator.isAiVision(compression) {
                        args += ["-map", "0:a:0", "-c:a", "aac", "-aac_coder", "fast", "-b:a", "64k", "-ar", "48000", "-ac", "1"]
                    } else {
                        let audBr = (compression == .light || compression == .balanced) ? "128k" : "96k"
                        args += ["-map", "0:a:0", "-c:a", "aac", "-aac_coder", "fast", "-b:a", audBr, "-ar", "48000", "-ac", "2"]
                    }
                } else { args.append("-an") }
            }
        } else {
            if !media.hasVideo { throw NSError(domain: "YTDownload", code: 41, userInfo: [NSLocalizedDescriptionKey: Loc.t("err.no_video_track")]) }
            args += ["-map", "0:v:0"]
            let keepAudio = keepsVideoAudio(format, noAudio: noAudio) && media.hasAudio
            let canFastCopyMp4 = !forResolve && !media.isHdr && (media.width % 2 == 0) && (media.height % 2 == 0) &&
                ((format == .mp4H264 && media.videoCodec == "h264") || (format == .mp4Hevc && media.videoCodec == "hevc"))

            if format == .mkvCopy {
                args += ["-c:v", "copy"]
                args += keepAudio ? ["-map", "0:a:0", "-c:a", "copy"] : ["-an"]
            } else if canFastCopyMp4 {
                args += ["-c:v", "copy", "-tag:v", format == .mp4Hevc ? "hvc1" : "avc1", "-movflags", "+faststart"]
                if keepAudio {
                    args += media.audioCodec == "aac" ? ["-map", "0:a:0", "-c:a", "copy"] : ["-map", "0:a:0", "-c:a", "aac", "-aac_coder", "fast", "-b:a", "320k", "-ar", "48000", "-ac", "2"]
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
                    if format.isMov {
                        args += ["-map", "0:a:0", "-c:a", "pcm_s24le", "-ar", "48000", "-ac", "2"]
                    } else {
                        args += ["-map", "0:a:0", "-c:a", "aac", "-aac_coder", "fast", "-b:a", "320k", "-ar", "48000", "-ac", "2"]
                    }
                } else { args.append("-an") }
            }
        }
        args += ["-progress", "pipe:1", "-nostats", destination]
        return args
    }

    private func convertMedia(
        ffmpeg: String, source: String, destination: String,
        format: ExportFormat, noAudio: Bool, forResolve: Bool,
        compression: CompressionMode, media: MediaProbe, hasZscale: Bool,
        report: @escaping (String, Int) -> Void, token: CancellationToken
    ) throws {
        if media.isHdr && !format.isAudio && (compression != .none || format != .mkvCopy) {
            log(Loc.t("eng.hdr_sdr"))
        }
        let gpu: GpuEncoderKind = (compression != .none && !format.isAudio) ? Self.probeBestGpuEncoder() : .none
        report(format.isAudio ? Loc.t("eng.converting_audio") : Loc.t("eng.converting_video"), -1)

        let onOut: (String) -> Void = { line in
            if line.hasPrefix("out_time_us="), media.duration > 0,
               let micros = Double(line.dropFirst(12)) {
                let pct = min(99, max(0, Int((micros / 1_000_000.0 / media.duration) * 100.0)))
                report(Loc.f(format.isAudio ? "eng.converting_audio_pct" : "eng.converting_video_pct", pct), pct)
            }
        }

        do {
            let args = try Self.conversionArguments(
                source: source, destination: destination, format: format, noAudio: noAudio,
                forResolve: forResolve, compression: compression, gpu: gpu, media: media, hasZscale: hasZscale
            )
            _ = try runProcess(ffmpeg, args, onStdout: onOut, onStderr: { self.log($0) }, token: token, stallTimeoutSeconds: 300)
        } catch is CancellationError {
            throw CancellationError()
        } catch {
            if gpu == .none { throw error }
            log(Loc.t("eng.gpu_fallback"))
            try? FileManager.default.removeItem(atPath: destination)
            let cpuArgs = try Self.conversionArguments(
                source: source, destination: destination, format: format, noAudio: noAudio,
                forResolve: forResolve, compression: compression, gpu: .none, media: media, hasZscale: hasZscale
            )
            _ = try runProcess(ffmpeg, cpuArgs, onStdout: onOut, onStderr: { self.log($0) }, token: token, stallTimeoutSeconds: 300)
        }
    }

    private static func buildCompressedVideoFilter(media: MediaProbe, pixel: String, compression: CompressionMode, hasZscale: Bool) -> String {
        var scalePart: String
        if compression == .aiVision720p {
            scalePart = "fps=5,scale='if(gt(iw,ih),-2,min(720,trunc(iw/2)*2))':'if(gt(iw,ih),min(720,trunc(ih/2)*2),-2)',setsar=1"
        } else if compression == .aiVision480p {
            scalePart = "fps=4,scale='if(gt(iw,ih),-2,min(480,trunc(iw/2)*2))':'if(gt(iw,ih),min(480,trunc(ih/2)*2),-2)',setsar=1"
        } else {
            scalePart = "scale=trunc(iw/2)*2:trunc(ih/2)*2,setsar=1"
        }
        if media.isHdr && hasZscale {
            scalePart = "zscale=t=linear:npl=100,format=gbrpf32le,zscale=p=bt709,tonemap=tonemap=mobius:desat=0,zscale=t=bt709:m=bt709:r=limited," + scalePart
        }
        return scalePart + ",format=\(pixel)"
    }

    private static func buildVideoFilter(media: MediaProbe, pixel: String, padDnxhr: Bool, hasZscale: Bool) -> String {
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

    private func runProcess(_ executable: String, _ args: [String], onStdout: ((String) -> Void)?, onStderr: ((String) -> Void)?, token: CancellationToken, stallTimeoutSeconds: TimeInterval = 0) throws -> String {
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
        var lastActivity = Date()
        let lock = NSLock()
        let crSet = CharacterSet(charactersIn: "\r")

        let group = DispatchGroup()
        let outHandle = outPipe.fileHandleForReading
        group.enter()
        DispatchQueue.global(qos: .userInitiated).async {
            var remainder = Data()
            var allData = Data()
            while true {
                let chunk = outHandle.availableData
                if chunk.isEmpty { break }
                lock.lock(); lastActivity = Date(); lock.unlock()
                if let cb = onStdout {
                    remainder.append(chunk)
                    while let nl = remainder.firstIndex(of: 0x0A) {
                        let lineData = remainder.subdata(in: 0..<nl)
                        remainder.removeSubrange(0...nl)
                        if let line = String(data: lineData, encoding: .utf8)?.trimmingCharacters(in: crSet), !line.isEmpty {
                            cb(line)
                        }
                    }
                } else {
                    allData.append(chunk)
                }
            }
            if let cb = onStdout {
                if !remainder.isEmpty, let line = String(data: remainder, encoding: .utf8)?.trimmingCharacters(in: .whitespacesAndNewlines), !line.isEmpty {
                    cb(line)
                }
            } else if let text = String(data: allData, encoding: .utf8) {
                lock.lock(); collected = text; lock.unlock()
            }
            group.leave()
        }

        let errHandle = errPipe.fileHandleForReading
        group.enter()
        DispatchQueue.global(qos: .userInitiated).async {
            var remainder = Data()
            let emitErr: (String) -> Void = { line in
                lock.lock()
                errLines.append(line)
                if errLines.count > 12 { errLines.removeFirst() }
                lock.unlock()
                onStderr?(line)
            }
            while true {
                let chunk = errHandle.availableData
                if chunk.isEmpty { break }
                lock.lock(); lastActivity = Date(); lock.unlock()
                remainder.append(chunk)
                while let nl = remainder.firstIndex(of: 0x0A) {
                    let lineData = remainder.subdata(in: 0..<nl)
                    remainder.removeSubrange(0...nl)
                    if let line = String(data: lineData, encoding: .utf8)?.trimmingCharacters(in: crSet), !line.isEmpty {
                        emitErr(line)
                    }
                }
            }
            if !remainder.isEmpty, let line = String(data: remainder, encoding: .utf8)?.trimmingCharacters(in: .whitespacesAndNewlines), !line.isEmpty {
                emitErr(line)
            }
            group.leave()
        }

        try p.run()
        token.register(p)
        var stalled = false
        while p.isRunning {
            Thread.sleep(forTimeInterval: 0.25)
            if token.isCancelled {
                p.terminate()
                break
            }
            if stallTimeoutSeconds > 0 {
                lock.lock()
                let idle = Date().timeIntervalSince(lastActivity)
                lock.unlock()
                if idle > stallTimeoutSeconds {
                    stalled = true
                    p.terminate()
                    break
                }
            }
        }
        p.waitUntilExit()
        group.wait()
        token.unregister(p)
        try token.throwIfCancelled()

        if stalled {
            throw NSError(domain: "YTDownload", code: 98,
                          userInfo: [NSLocalizedDescriptionKey: "\((executable as NSString).lastPathComponent) stalled without progress for \(Int(stallTimeoutSeconds))s."])
        }
        if p.terminationStatus != 0 {
            let msg = errLines.joined(separator: "\n")
            throw NSError(domain: "YTDownload", code: Int(p.terminationStatus),
                          userInfo: [NSLocalizedDescriptionKey: "\((executable as NSString).lastPathComponent) error:\n\(msg)"])
        }
        return collected
    }
}
