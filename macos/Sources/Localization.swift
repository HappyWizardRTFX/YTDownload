import Foundation

struct LanguageOption {
    let code: String
    let nativeName: String
}

enum Loc {
    static let defaultCode = "en"

    static let languages: [LanguageOption] = [
        LanguageOption(code: "en", nativeName: "English"),
        LanguageOption(code: "uk", nativeName: "Українська"),
        LanguageOption(code: "ko", nativeName: "한국어"),
        LanguageOption(code: "es", nativeName: "Español"),
        LanguageOption(code: "de", nativeName: "Deutsch"),
        LanguageOption(code: "fr", nativeName: "Français"),
        LanguageOption(code: "ja", nativeName: "日本語"),
        LanguageOption(code: "zh", nativeName: "中文 (简体)")
    ]

    private(set) static var currentCode: String = defaultCode

    static func normalizeCode(_ raw: String?) -> String {
        guard let trimmed = raw?.trimmingCharacters(in: .whitespacesAndNewlines).lowercased(), !trimmed.isEmpty else {
            return defaultCode
        }
        return languages.contains(where: { $0.code == trimmed }) ? trimmed : defaultCode
    }

    static func setLanguage(_ code: String?) {
        currentCode = normalizeCode(code)
    }

    static func languageIndex(_ code: String?) -> Int {
        let norm = normalizeCode(code)
        return languages.firstIndex(where: { $0.code == norm }) ?? 0
    }

    static func t(_ key: String) -> String {
        if let table = tables[currentCode], let val = table[key] {
            return val
        }
        if let fallback = tables[defaultCode]?[key] {
            return fallback
        }
        return key
    }

    static func f(_ key: String, _ args: CustomStringConvertible...) -> String {
        var result = t(key)
        for (idx, arg) in args.enumerated() {
            result = result.replacingOccurrences(of: "{\(idx)}", with: arg.description)
        }
        return result
    }

    static func linkCountLabel(_ count: Int) -> String {
        switch currentCode {
        case "uk": return "\(count) " + slavicPlural(count, "посилання", "посилання", "посилань")
        case "en": return "\(count)" + (count == 1 ? " link" : " links")
        case "es": return "\(count)" + (count == 1 ? " enlace" : " enlaces")
        case "de": return "\(count)" + (count == 1 ? " Link" : " Links")
        case "fr": return "\(count)" + (count == 1 ? " lien" : " liens")
        default: return f("count.links", count)
        }
    }

    static func fileCountLabel(_ count: Int) -> String {
        switch currentCode {
        case "uk": return "\(count) " + slavicPlural(count, "файл", "файли", "файлів")
        case "en": return "\(count)" + (count == 1 ? " file" : " files")
        case "es": return "\(count)" + (count == 1 ? " archivo" : " archivos")
        case "de": return "\(count)" + (count == 1 ? " Datei" : " Dateien")
        case "fr": return "\(count)" + (count == 1 ? " fichier" : " fichiers")
        default: return f("count.files", count)
        }
    }

    private static func slavicPlural(_ n: Int, _ one: String, _ few: String, _ many: String) -> String {
        let mod100 = abs(n) % 100
        let mod10 = mod100 % 10
        if mod100 >= 11 && mod100 <= 19 { return many }
        if mod10 == 1 { return one }
        if mod10 >= 2 && mod10 <= 4 { return few }
        return many
    }

    private static let tables: [String: [String: String]] = [
        "en": [
            "window.title": "YTDownload 2.4 · Video & Playlist Studio",
            "header.subtitle": "Videos & playlists, ready for editing and playback",
            "section.links": "LINKS & PLAYLISTS",
            "section.quality": "QUALITY",
            "section.format": "EXPORT FORMAT",
            "section.naming": "FILE NAMING",
            "section.folder": "SAVE LOCATION",
            "section.log": "ACTIVITY LOG",
            "links.placeholder": "Paste a video, playlist, or multiple glued links (even without spaces)…",
            "links.empty_badge": "Paste 1 or multiple links (even without spaces)",
            "links.none_badge": "No valid links detected",
            "links.playlists_suffix": " · {0} playlists",
            "links.playlist_one_suffix": " · 1 playlist",
            "links.dups_suffix": " · {0} dup skipped",
            "preview.playlist_tag": "PLAYLIST",
            "preview.audio_tag": "Audio",
            "preview.videos_count": "{0} videos",
            "preview.loading": "Loading preview…",
            "preview.remove_tip": "Click × to remove this link",
            "chk.no_audio": "No audio",
            "tip.no_audio": "Strip audio track and save silent video (remembered automatically)",
            "chk.resolve": "Resolve",
            "tip.resolve": "DaVinci Resolve mode: enforces Resolve-compatible codecs, constant frame rate (CFR), 48 kHz audio & HDR → SDR",
            "naming.placeholder": "Write custom text to add to filename, or leave empty for original filename…",
            "naming.placeholder_replace": "Write a new name for all files (numbered 01, 02, 03…)…",
            "chk.replace_title": "Replace title",
            "tip.replace_title": "Replace original titles completely and number files 01, 02, 03, 04…",
            "naming.preview_append": "Example: Video Title - {0}{1}",
            "naming.preview_original": "Original filename ({0})",
            "naming.preview_replace": "Example: {0} 01{1}, {0} 02{1}, {0} 03{1}…",
            "btn.paste": "Paste",
            "btn.add_link": "+  Add link",
            "btn.split": "Split rows",
            "btn.clear": "Clear",
            "btn.browse": "Browse…",
            "btn.default": "Default",
            "btn.download": "Download",
            "btn.cancel": "Cancel",
            "btn.open_folder": "Open Folder",
            "btn.update": "Update Engine",
            "btn.copy_log": "Copy Log",
            "btn.copied": "Copied!",
            "tip.language": "Interface language (saved automatically)",
            "tip.update_checking": "Checking for engine updates…",
            "tip.update_uptodate": "Updated (yt-dlp {0}) — no updates needed",
            "tip.update_uptodate_short": "Updated — engine is up to date",
            "tip.update_available": "Update available: {0} → {1} (click to update)",
            "tip.update_manual": "Click to check and update download engine",
            "q.best": "Best · up to 4K / 8K",
            "q.1080": "High · up to 1080p",
            "q.720": "Medium · up to 720p",
            "q.480": "Compact · up to 480p",
            "q.audio": "Audio only",
            "fmt.mp4_h264": "MP4 (H.264)",
            "fmt.mp4_hevc": "MP4 (H.265 / HEVC)",
            "fmt.mkv_copy": "MKV (Original · Fast Copy)",
            "fmt.mov_prores": "MOV (Apple ProRes 422)",
            "fmt.mov_dnxhr": "MOV (DNxHR HQX · Resolve)",
            "fmt.webm_vp9": "WebM (VP9)",
            "fmt.mp3": "MP3 (320 kbps)",
            "fmt.m4a": "M4A (AAC 320 kbps)",
            "fmt.flac": "FLAC (Lossless)",
            "fmt.wav": "WAV (PCM 24-bit / 48 kHz)",
            "hint.mp4_h264": "Universal MP4 · H.264 8-bit, {0}. Compatible with Resolve, Premiere, Final Cut & QuickTime; HDR → SDR.",
            "hint.mp4_hevc": "Compact MP4 · H.265/HEVC (hvc1), {0}. ~40% smaller files at high quality; HDR → SDR.",
            "hint.mkv_copy": "Instant lossless MKV remux · keeps original stream ({0}) with zero re-encoding.",
            "hint.mov_prores": "Studio editing MOV · Apple ProRes 422 HQ 10-bit, {0}. Ideal for Final Cut, Premiere & Resolve; HDR → SDR.",
            "hint.mov_dnxhr": "Studio editing MOV · Avid DNxHR HQX 10-bit, {0}. Ideal for DaVinci Resolve; HDR → SDR.",
            "hint.webm_vp9": "WebM · VP9, {0}. Direct copy when source is VP9, or clean VP9 encode.",
            "hint.mp3": "MP3 · 320 kbps, 48 kHz, stereo. Universal compact audio.",
            "hint.m4a": "M4A · AAC 320 kbps, 48 kHz, stereo. Clean modern audio for Apple, mobile & NLEs.",
            "hint.flac": "FLAC · 48 kHz, stereo. Lossless compressed audio container.",
            "hint.wav": "Uncompressed WAV · PCM 24-bit, 48 kHz, stereo (RF64). Ready for DaVinci Resolve.",
            "sound.none": "no audio (silent)",
            "sound.aac": "with audio (AAC 320k)",
            "sound.pcm": "with audio (PCM 24-bit)",
            "sound.opus": "with audio (Opus)",
            "sound.orig": "with original audio",
            "folder.dialog": "Choose destination folder for exported files",
            "status.ready": "Ready to download",
            "status.cancelled": "Cancelled",
            "status.cancelling": "Cancelling…",
            "status.error": "Error — see activity log below",
            "log.welcome": "Paste one or multiple links back-to-back (even without spaces), or add rows with «+ Add link».\nSupports YouTube videos, Shorts, playlists, channels, and other yt-dlp sites.",
            "log.start": "Session started: {0}",
            "log.cancelled": "Operation cancelled.",
            "log.update_done": "Engine update complete.",
            "log.error_prefix": "ERROR: ",
            "footer.left": "YTDownload 2.4 · macOS Universal · MP4 / MKV / MOV / WebM · MP3 / M4A / FLAC / WAV",
            "footer.right": "Cmd+V multi-link paste · Drag & drop supported",
            "count.links": "{0} links",
            "count.files": "{0} files",
            "err.need_url": "Paste at least one video or playlist link.",
            "err.no_valid_urls": "No valid video or playlist links found.",
            "err.tool_missing": "Missing {0} in tools folder.",
            "err.live_stream": "Wait until the live stream or premiere ends, then paste the recording link.",
            "err.downloaded_missing": "Downloaded file was not found. Please try again.",
            "err.no_audio_track": "This video has no audio track.",
            "err.no_video_track": "This file has no video track.",
            "err.empty_output": "Output file is empty.",
            "eng.dups_skipped": "Skipped duplicate links: {0}",
            "eng.queue_count": "Queued links: {0}",
            "eng.link_caption": "Link {0} of {1}",
            "eng.video_caption": "Video {0} of {1}",
            "eng.skipped_link": "Skipped link {0} — {1}",
            "eng.done_audio": "Done — audio saved",
            "eng.done_video": "Done — video saved",
            "eng.done_summary": "Done — saved {0}",
            "eng.skipped_suffix": " · skipped {0}",
            "eng.checking_link": "Inspecting link…",
            "eng.reading_playlist": "Reading playlist entries…",
            "eng.playlist_header": "Playlist{0} ({1})",
            "eng.fetching": "Fetching & downloading…",
            "eng.video_title": "Video: {0}",
            "eng.downloading": "Downloading {0}",
            "eng.eta": "ETA {0}",
            "eng.saved": "Saved: {0}",
            "eng.hdr_sdr": "HDR → SDR (Rec.709): tone-mapping colors for editing compatibility.",
            "eng.converting_audio": "Converting audio…",
            "eng.converting_video": "Converting video…",
            "eng.converting_audio_pct": "Converting audio: {0}%",
            "eng.converting_video_pct": "Converting video: {0}%",
            "eng.updating": "Updating download engine…",
            "eng.updated": "Download engine updated"
        ],
        "uk": [
            "window.title": "YTDownload 2.4 · Студія завантаження відео та плейлистів",
            "header.subtitle": "Відео та плейлисти — готові для монтажу й перегляду",
            "section.links": "ПОСИЛАННЯ ТА ПЛЕЙЛИСТИ",
            "section.quality": "ЯКІСТЬ",
            "section.format": "ФОРМАТ ЕКСПОРТУ",
            "section.naming": "НАЗВА ФАЙЛІВ",
            "section.folder": "ПАПКА ЗБЕРЕЖЕННЯ",
            "section.log": "ЖУРНАЛ ПОДІЙ",
            "links.placeholder": "Вставте одне або кілька посилань поспіль (можна навіть без пробілів)…",
            "links.empty_badge": "Вставляйте 1 або кілька посилань (навіть без пробілів)",
            "links.none_badge": "Посилання не розпізнано",
            "links.playlists_suffix": " · плейлистів: {0}",
            "links.playlist_one_suffix": " · 1 плейлист",
            "links.dups_suffix": " · дублів: {0}",
            "preview.playlist_tag": "ПЛЕЙЛИСТ",
            "preview.audio_tag": "Аудіо",
            "preview.videos_count": "{0} відео",
            "preview.loading": "Завантаження прев'ю…",
            "chk.no_audio": "Без звуку",
            "chk.resolve": "Resolve",
            "naming.placeholder": "Впишіть свій текст до назви файлу або залиште порожнім для оригінальної назви…",
            "naming.placeholder_replace": "Впишіть нову назву для всіх файлів (нумерація 01, 02, 03…)…",
            "chk.replace_title": "Замінити назву",
            "naming.preview_append": "Приклад: Назва відео - {0}{1}",
            "naming.preview_original": "Оригінальна назва ({0})",
            "naming.preview_replace": "Приклад: {0} 01{1}, {0} 02{1}, {0} 03{1}…",
            "btn.paste": "Вставити",
            "btn.add_link": "+  Додати посилання",
            "btn.split": "Розкласти",
            "btn.clear": "Очистити",
            "btn.browse": "Огляд…",
            "btn.default": "За замовч.",
            "btn.download": "Завантажити",
            "btn.cancel": "Скасувати",
            "btn.open_folder": "Відкрити папку",
            "btn.update": "Оновити рушій",
            "btn.copy_log": "Копіювати лог",
            "btn.copied": "Скопійовано!",
            "tip.update_uptodate": "Оновлено (yt-dlp {0}) — свіжа версія",
            "tip.update_uptodate_short": "Оновлено — встановлено актуальну версію",
            "q.best": "Максимальна · до 4K / 8K",
            "q.1080": "Висока · до 1080p",
            "q.720": "Середня · до 720p",
            "q.480": "Компактна · до 480p",
            "q.audio": "Лише аудіо",
            "fmt.mkv_copy": "MKV (Оригінал · без перекодування)",
            "fmt.mp3": "MP3 (320 кбіт/с)",
            "fmt.m4a": "M4A (AAC 320 кбіт/с)",
            "fmt.flac": "FLAC (Без втрат)",
            "fmt.wav": "WAV (PCM 24 біт / 48 кГц)",
            "hint.mp4_h264": "Універсальний MP4 · H.264 8 біт, {0}. Сумісний із Resolve, Final Cut, Premiere та вебом; HDR → SDR.",
            "sound.none": "без звуку",
            "sound.aac": "зі звуком (AAC 320k)",
            "sound.pcm": "зі звуком (PCM 24 біт)",
            "sound.opus": "зі звуком (Opus)",
            "sound.orig": "з оригінальним звуком",
            "status.ready": "Готовий до завантаження",
            "status.cancelled": "Скасовано",
            "status.cancelling": "Скасовую…",
            "status.error": "Помилка — дивіться журнал нижче",
            "log.welcome": "Вставте одне або одразу багато посилань поспіль (навіть без пробілів) або додайте рядки кнопкою «+ Додати посилання».\nПідтримуються відео, Shorts, плейлисти, канали YouTube та інші сайти.",
            "footer.left": "YTDownload 2.4 · macOS Universal · MP4 / MKV / MOV / WebM · MP3 / M4A / FLAC / WAV",
            "footer.right": "Cmd+V — вставка посилань · перетягування посилань підтримується",
            "count.links": "{0} посилань",
            "count.files": "{0} файлів"
        ],
        "ko": [
            "window.title": "YTDownload 2.4 · 비디오 & 플레이리스트 스튜디오",
            "header.subtitle": "영상과 재생목록을 편집 및 재생용으로 바로 저장",
            "section.links": "링크 및 재생목록",
            "section.quality": "화질",
            "section.format": "저장 형식",
            "section.naming": "파일 이름",
            "section.folder": "저장 폴더",
            "section.log": "진행 기록",
            "links.placeholder": "링크 하나 또는 여러 개를 연속으로 붙여넣으세요 (공백 없이도 가능)…",
            "links.empty_badge": "링크 1개 또는 여러 개 연속 붙여넣기 (공백 불필요)",
            "chk.no_audio": "소리 없음",
            "chk.resolve": "Resolve",
            "naming.placeholder": "파일 이름에 추가할 텍스트 입력 (원본 파일 이름을 쓰려면 비워두세요)…",
            "naming.placeholder_replace": "모든 파일에 적용할 새 이름 입력 (01, 02, 03… 자동 번호)…",
            "chk.replace_title": "제목 바꾸기",
            "naming.preview_append": "예시: 원본 제목 - {0}{1}",
            "naming.preview_original": "원본 파일 이름 ({0})",
            "naming.preview_replace": "예시: {0} 01{1}, {0} 02{1}, {0} 03{1}…",
            "btn.paste": "붙여넣기",
            "btn.add_link": "+  링크 추가",
            "btn.split": "줄 나누기",
            "btn.clear": "비우기",
            "btn.browse": "찾아보기…",
            "btn.default": "기본 폴더",
            "btn.download": "다운로드",
            "btn.cancel": "취소",
            "btn.open_folder": "폴더 열기",
            "btn.update": "엔진 업데이트",
            "btn.copy_log": "기록 복사",
            "q.best": "최고 화질 · 최대 4K / 8K",
            "q.1080": "고화질 · 최대 1080p",
            "q.720": "중간 화질 · 최대 720p",
            "q.480": "가벼운 화질 · 최대 480p",
            "q.audio": "오디오만",
            "status.ready": "다운로드 준비 완료",
            "count.links": "링크 {0}개",
            "count.files": "파일 {0}개"
        ],
        "es": [
            "window.title": "YTDownload 2.4 · Estudio de Videos y Listas",
            "header.subtitle": "Videos y listas listos para edición y reproducción",
            "section.links": "ENLACES Y LISTAS",
            "section.quality": "CALIDAD",
            "section.format": "FORMATO DE EXPORTACIÓN",
            "section.naming": "NOMBRE DE ARCHIVO",
            "section.folder": "CARPETA DE DESTINO",
            "section.log": "REGISTRO DE ACTIVIDAD",
            "links.placeholder": "Pega uno o varios enlaces seguidos (incluso sin espacios)…",
            "chk.no_audio": "Sin audio",
            "chk.resolve": "Resolve",
            "naming.placeholder": "Escribe texto para añadir al nombre, o déjalo vacío para el nombre original…",
            "naming.placeholder_replace": "Escribe un nuevo nombre para todos los archivos (01, 02, 03…)…",
            "chk.replace_title": "Reemplazar título",
            "naming.preview_original": "Nombre original ({0})",
            "btn.paste": "Pegar",
            "btn.add_link": "+  Añadir enlace",
            "btn.split": "Separar filas",
            "btn.clear": "Limpiar",
            "btn.browse": "Examinar…",
            "btn.default": "Predeterminada",
            "btn.download": "Descargar",
            "btn.cancel": "Cancelar",
            "btn.open_folder": "Abrir carpeta",
            "btn.update": "Actualizar motor",
            "btn.copy_log": "Copiar registro",
            "status.ready": "Listo para descargar"
        ],
        "de": [
            "window.title": "YTDownload 2.4 · Video- & Playlist-Studio",
            "header.subtitle": "Videos & Playlists bereit für Schnitt und Wiedergabe",
            "section.links": "LINKS & PLAYLISTS",
            "section.quality": "QUALITÄT",
            "section.format": "EXPORTFORMAT",
            "section.naming": "DATEINAME",
            "section.folder": "SPEICHERORT",
            "section.log": "AKTIVITÄTSPROTOKOLL",
            "links.placeholder": "Einen oder viele Links direkt hintereinander einfügen (auch ohne Leerzeichen)…",
            "chk.no_audio": "Ohne Ton",
            "chk.resolve": "Resolve",
            "naming.placeholder": "Eigenen Text zum Dateinamen hinzufügen, oder für Originalnamen leer lassen…",
            "naming.placeholder_replace": "Neuen Namen für alle Dateien eingeben (01, 02, 03…)…",
            "chk.replace_title": "Titel ersetzen",
            "naming.preview_original": "Originaldateiname ({0})",
            "btn.paste": "Einfügen",
            "btn.add_link": "+  Link hinzufügen",
            "btn.split": "Aufteilen",
            "btn.clear": "Leeren",
            "btn.browse": "Durchsuchen…",
            "btn.default": "Standard",
            "btn.download": "Herunterladen",
            "btn.cancel": "Abbrechen",
            "btn.open_folder": "Ordner öffnen",
            "btn.update": "Engine updaten",
            "btn.copy_log": "Log kopieren",
            "status.ready": "Bereit zum Herunterladen"
        ],
        "fr": [
            "window.title": "YTDownload 2.4 · Studio Vidéo & Playlists",
            "header.subtitle": "Vidéos et playlists prêtes pour le montage et la lecture",
            "section.links": "LIENS ET PLAYLISTS",
            "section.quality": "QUALITÉ",
            "section.format": "FORMAT D'EXPORT",
            "section.naming": "NOM DES FICHIERS",
            "section.folder": "DOSSIER DE DESTINATION",
            "section.log": "JOURNAL D'ACTIVITÉ",
            "links.placeholder": "Collez un ou plusieurs liens à la suite (même sans espaces)…",
            "chk.no_audio": "Sans audio",
            "chk.resolve": "Resolve",
            "naming.placeholder": "Écrivez un texte à ajouter au nom, ou laissez vide pour le nom d'origine…",
            "naming.placeholder_replace": "Écrivez un nouveau nom pour tous les fichiers (01, 02, 03…)…",
            "chk.replace_title": "Remplacer le titre",
            "naming.preview_original": "Nom d'origine ({0})",
            "btn.paste": "Coller",
            "btn.add_link": "+  Ajouter un lien",
            "btn.split": "Séparer",
            "btn.clear": "Effacer",
            "btn.browse": "Parcourir…",
            "btn.default": "Par défaut",
            "btn.download": "Télécharger",
            "btn.cancel": "Annuler",
            "btn.open_folder": "Ouvrir dossier",
            "btn.update": "Mettre à jour",
            "btn.copy_log": "Copier le log",
            "status.ready": "Prêt à télécharger"
        ],
        "ja": [
            "window.title": "YTDownload 2.4 · 動画・プレイリストスタジオ",
            "header.subtitle": "動画やプレイリストを編集・再生向けにすぐ保存",
            "section.links": "リンク・プレイリスト",
            "section.quality": "画質",
            "section.format": "出力形式",
            "section.naming": "ファイル名",
            "section.folder": "保存先フォルダ",
            "section.log": "アクティビティログ",
            "links.placeholder": "リンクを1つ、または複数連続で貼り付け（スペースなしでもOK）…",
            "chk.no_audio": "音声なし",
            "chk.resolve": "Resolve",
            "naming.placeholder": "ファイル名に追加する文字を入力（元のファイル名のままにする場合は空欄）…",
            "naming.placeholder_replace": "すべてのファイルに使う名前を入力（01, 02, 03… と連番）…",
            "chk.replace_title": "タイトルを置換",
            "naming.preview_original": "元のファイル名 ({0})",
            "btn.paste": "貼り付け",
            "btn.add_link": "+  リンクを追加",
            "btn.split": "行に分割",
            "btn.clear": "クリア",
            "btn.browse": "参照…",
            "btn.default": "デフォルト",
            "btn.download": "ダウンロード",
            "btn.cancel": "キャンセル",
            "btn.open_folder": "フォルダを開く",
            "btn.update": "エンジン更新",
            "btn.copy_log": "ログをコピー",
            "status.ready": "ダウンロード準備完了",
            "count.links": "リンク {0}件",
            "count.files": "{0} ファイル"
        ],
        "zh": [
            "window.title": "YTDownload 2.4 · 视频与播放列表工作室",
            "header.subtitle": "视频与播放列表，直接适配剪辑与播放",
            "section.links": "链接与播放列表",
            "section.quality": "画质",
            "section.format": "导出格式",
            "section.naming": "文件命名",
            "section.folder": "保存位置",
            "section.log": "运行日志",
            "links.placeholder": "粘贴单个或多个链接（无需空格也可连续粘贴）…",
            "chk.no_audio": "无声",
            "chk.resolve": "Resolve",
            "naming.placeholder": "输入要添加到文件名的文字，留空则保持原文件名…",
            "naming.placeholder_replace": "输入统一文件名（自动按 01, 02, 03… 编号）…",
            "chk.replace_title": "替换标题",
            "naming.preview_original": "保留原文件名 ({0})",
            "btn.paste": "粘贴",
            "btn.add_link": "+  添加链接",
            "btn.split": "拆分到各行",
            "btn.clear": "清空",
            "btn.browse": "浏览…",
            "btn.default": "默认",
            "btn.download": "开始下载",
            "btn.cancel": "取消",
            "btn.open_folder": "打开文件夹",
            "btn.update": "更新引擎",
            "btn.copy_log": "复制日志",
            "status.ready": "准备就绪",
            "count.links": "{0} 个链接",
            "count.files": "{0} 个文件"
        ]
    ]
}
