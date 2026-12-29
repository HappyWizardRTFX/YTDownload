import Cocoa
import Foundation

struct AppSettings: Codable {
    var folder: String = ToolPaths.defaultDownloadsDir
    var quality: Int = 1
    var format: Int = ExportFormat.mp4H264.rawValue
    var audioFormat: Int = ExportFormat.mp3.rawValue
    var noAudio: Bool = true
    var forResolve: Bool = true
    var compressEnabled: Bool = false
    var compressMode: Int = CompressionMode.balanced.rawValue
    var channelScope: Int = ChannelTabScope.videosOnly.rawValue
    var customName: String = ""
    var replaceTitle: Bool = false
    var language: String = Loc.defaultCode
    var version: Int = 8
}

struct SavedQueueEntry: Codable {
    var id: String
    var url: String
    var displayTitle: String
    var folder: String
    var qualityIndex: Int
    var videoFormat: Int
    var audioFormat: Int
    var noAudio: Bool
    var forResolve: Bool
    var compression: Int
    var channelScope: Int
    var customName: String
    var replaceTitle: Bool
    var state: Int
    var savedFile: String?
    var errorText: String
}

final class LinkRowView: FlippedView {
    let badge = PillBadgeView()
    let input = StudioInputBox(frame: .zero)
    let pasteBtn = StudioButton()
    let qualityBtn = StudioButton()
    let folderBtn = StudioButton()
    let queueBtn = StudioButton()
    let removeBtn = StudioButton()
    var showIndex = false

    var customQualityIndex: Int = -1 // -1 = Auto, 0..4 = per-link override
    var customFolder: String = ""

    private let onPickFolder: (String) -> String?
    private let onCurrentMainFolder: () -> String

    init(
        initialText: String,
        onChanged: @escaping () -> Void,
        onPickFolder: @escaping (String) -> String?,
        onCurrentMainFolder: @escaping () -> String,
        onQueueRow: @escaping () -> Void,
        onRemove: @escaping () -> Void
    ) {
        self.onPickFolder = onPickFolder
        self.onCurrentMainFolder = onCurrentMainFolder
        super.init(frame: NSRect(x: 0, y: 0, width: 840, height: 38))

        badge.font = .boldSystemFont(ofSize: 11)
        badge.horizontalPadding = 6
        badge.isHidden = true

        input.text = initialText
        input.placeholder = Loc.t("links.placeholder")
        input.onTextChanged = { _ in onChanged() }

        pasteBtn.variant = .secondary
        pasteBtn.title = Loc.t("btn.paste")
        pasteBtn.font = .systemFont(ofSize: 11.6)
        pasteBtn.onClick = { [weak self] in
            guard let self = self, self.input.isEditable else { return }
            if let str = NSPasteboard.general.string(forType: .string) {
                let clean = str.replacingOccurrences(of: "\r", with: " ").replacingOccurrences(of: "\n", with: " ").trimmingCharacters(in: .whitespaces)
                if !clean.isEmpty {
                    self.input.text = self.input.text.isEmpty ? clean : (self.input.text + " " + clean)
                    onChanged()
                }
            }
        }

        qualityBtn.variant = .secondary
        qualityBtn.drawChevron = true
        qualityBtn.font = .boldSystemFont(ofSize: 11.4)
        qualityBtn.onClick = { [weak self] in
            guard let self = self else { return }
            let opts = [Loc.t("q.menu_auto"), Loc.t("q.best"), Loc.t("q.1080"), Loc.t("q.720"), Loc.t("q.480"), Loc.t("q.audio")]
            StudioPopupMenuHelper.show(options: opts, selectedIndex: self.customQualityIndex + 1, in: self, anchorRect: self.qualityBtn.frame) { picked in
                self.customQualityIndex = picked - 1
                self.refreshOverrideVisuals()
            }
        }

        folderBtn.variant = .secondary
        folderBtn.title = ""
        folderBtn.drawFolderIcon = true
        folderBtn.onClick = { [weak self] in
            guard let self = self else { return }
            if self.customFolder.isEmpty {
                if let picked = self.onPickFolder(self.onCurrentMainFolder()), !picked.isEmpty {
                    self.customFolder = picked
                    self.refreshOverrideVisuals()
                }
            } else {
                let opts = [Loc.t("folder.menu_pick"), Loc.f("folder.menu_reset", self.onCurrentMainFolder())]
                StudioPopupMenuHelper.show(options: opts, selectedIndex: 0, in: self, anchorRect: self.folderBtn.frame) { idx in
                    if idx == 0 {
                        if let picked = self.onPickFolder(self.customFolder), !picked.isEmpty {
                            self.customFolder = picked
                        }
                    } else {
                        self.customFolder = ""
                    }
                    self.refreshOverrideVisuals()
                }
            }
        }

        queueBtn.variant = .softAccent
        queueBtn.title = Loc.t("btn.row_queue")
        queueBtn.font = .boldSystemFont(ofSize: 11.5)
        queueBtn.onClick = onQueueRow

        removeBtn.variant = .dangerIcon
        removeBtn.title = "×"
        removeBtn.font = .boldSystemFont(ofSize: 15)
        removeBtn.onClick = onRemove

        for v in [badge, input, pasteBtn, qualityBtn, folderBtn, queueBtn, removeBtn] { addSubview(v) }
        refreshOverrideVisuals()
    }

    required init?(coder: NSCoder) { fatalError() }

    func resetOverrides() {
        customQualityIndex = -1
        customFolder = ""
        refreshOverrideVisuals()
    }

    func refreshOverrideVisuals() {
        qualityBtn.title = Loc.shortQualityLabel(customQualityIndex)
        qualityBtn.variant = customQualityIndex >= 0 ? .softAccent : .secondary
        qualityBtn.toolTip = Loc.t("tip.row_quality")

        folderBtn.variant = customFolder.isEmpty ? .secondary : .softAccent
        folderBtn.toolTip = customFolder.isEmpty ? Loc.t("tip.row_folder") : Loc.f("tip.row_folder_set", customFolder)
        queueBtn.toolTip = Loc.t("tip.row_queue")
        needsLayout = true
    }

    func applyLanguage() {
        input.placeholder = Loc.t("links.placeholder")
        pasteBtn.title = Loc.t("btn.paste")
        queueBtn.title = Loc.t("btn.row_queue")
        refreshOverrideVisuals()
    }

    func updateIndex(_ idx: Int, visible: Bool) {
        showIndex = visible
        badge.isHidden = !visible
        badge.setStyle(text: "\(idx)", fill: Theme.neutralPillBg, border: Theme.neutralPillBorder, textCol: Theme.textSecondary)
        needsLayout = true
    }

    func setEditable(_ editable: Bool) {
        input.isEditable = editable
        pasteBtn.isEnabled = editable
        qualityBtn.isEnabled = editable
        folderBtn.isEnabled = editable
        queueBtn.isEnabled = editable
        removeBtn.isEnabled = editable
    }

    override func layout() {
        super.layout()
        let h: CGFloat = 36
        let rmW: CGFloat = 34
        let qRowW = max(80, queueBtn.measureWidth(minWidth: 80) - 8)
        let fldW: CGFloat = 36
        let qSz = (qualityBtn.title as NSString).size(withAttributes: [.font: qualityBtn.font])
        let qualW = max(68, ceil(qSz.width) + 26)
        let pasteW = max(72, pasteBtn.measureWidth(minWidth: 72) - 8)

        var leftX: CGFloat = 0
        if showIndex {
            badge.frame = NSRect(x: 0, y: (h - 24) / 2, width: 26, height: 24)
            leftX = 34
        }
        removeBtn.frame = NSRect(x: bounds.width - rmW, y: 0, width: rmW, height: h)
        queueBtn.frame = NSRect(x: removeBtn.frame.minX - 5 - qRowW, y: 0, width: qRowW, height: h)
        folderBtn.frame = NSRect(x: queueBtn.frame.minX - 5 - fldW, y: 0, width: fldW, height: h)
        qualityBtn.frame = NSRect(x: folderBtn.frame.minX - 5 - qualW, y: 0, width: qualW, height: h)
        pasteBtn.frame = NSRect(x: qualityBtn.frame.minX - 5 - pasteW, y: 0, width: pasteW, height: h)
        input.frame = NSRect(x: leftX, y: 0, width: max(60, pasteBtn.frame.minX - 6 - leftX), height: h)
    }
}

final class MainWindowController: NSObject, NSWindowDelegate {
    let window: NSWindow
    let root = BackgroundView()

    private let logo = AppLogoView()
    private let titleLabel = NSTextField(labelWithString: "YTDownload")
    private let versionPill = PillBadgeView()
    private let subtitleLabel = NSTextField(labelWithString: "")
    private let languageBox = StudioSelect()

    private let linksCard = StudioCardView()
    private let linksTitle = NSTextField(labelWithString: "")
    private let linksBadge = PillBadgeView()
    private let rowsHost = FlippedView()
    private var linkRows: [LinkRowView] = []
    private let previewStrip = PreviewStripView()
    private let addLinkBtn = StudioButton()
    private let splitBtn = StudioButton()
    private let channelScopeLabel = NSTextField(labelWithString: "")
    private let channelScopeBox = StudioSelect()
    private let clearBtn = StudioButton()

    private let settingsCard = StudioCardView()
    private let qualityTitle = NSTextField(labelWithString: "")
    private let formatTitle = NSTextField(labelWithString: "")
    private let qualityBox = StudioSelect()
    private let formatBox = StudioSelect()
    private let noAudioPill = StudioCheckPill()
    private let resolvePill = StudioCheckPill()
    private let hintLabel = NSTextField(labelWithString: "")
    private let divider1 = StudioDivider()
    private let compressTitle = NSTextField(labelWithString: "")
    private let compressMetaLabel = NSTextField(labelWithString: "")
    private let compressPill = StudioCheckPill()
    private let compressPresetBox = StudioSelect()
    private let divider2 = StudioDivider()
    private let namingTitle = NSTextField(labelWithString: "")
    private let namingPreviewLabel = NSTextField(labelWithString: "")
    private let customNameBox = StudioInputBox(frame: .zero)
    private let replaceTitlePill = StudioCheckPill()
    private let divider3 = StudioDivider()
    private let folderTitle = NSTextField(labelWithString: "")
    private let folderBox = StudioInputBox(frame: .zero)
    private let browseBtn = StudioButton()
    private let defaultFolderBtn = StudioButton()

    private let actionCard = StudioCardView()
    private let statusLabel = NSTextField(labelWithString: "")
    private let percentLabel = NSTextField(labelWithString: "")
    private let progressBar = StudioProgressBar()
    private let downloadBtn = StudioButton()
    private let addQueueBtn = StudioButton()
    private let cancelBtn = StudioButton()
    private let openFolderBtn = StudioButton()
    private let updateBtn = StudioButton()
    private let queueDivider = StudioDivider()
    private let queueTitle = NSTextField(labelWithString: "")
    private let clearQueueBtn = StudioButton()
    private let queueListView = QueueListView()

    private let logCard = StudioCardView()
    private let logTitle = NSTextField(labelWithString: "")
    private let copyLogBtn = StudioButton()
    private let logWell = StudioCardView()
    private let logScroll = NSScrollView()
    private let logTextView = NSTextView()

    private let footerLeft = NSTextField(labelWithString: "")
    private let footerRight = NSTextField(labelWithString: "")

    private let persistSettings: Bool
    private let autoStartQueue: Bool
    private let settingsURL: URL
    private let queueURL: URL
    private var savedVideoFormat: ExportFormat = .mp4H264
    private var savedAudioFormat: ExportFormat = .mp3
    private var savedNoAudio = true
    private var savedForResolve = true
    private var savedCompressEnabled = false
    private var savedCompressMode: CompressionMode = .balanced
    private var savedChannelScope: ChannelTabScope = .videosOnly
    private var detectedGpu: GpuEncoderKind = .none
    private var gpuDetected = false
    private var baseLinksBadgeText = ""
    private var currentFormatOptions: [ExportFormat] = []
    private var activePreviews: [LinkPreviewItem] = []

    private var downloadQueue: [QueuedDownloadItem] = []
    private var activeQueueToken: CancellationToken?
    private var currentItemToken: CancellationToken?
    private var isUpdatingEngine = false

    private var engineUpdate = EngineUpdateInfo()
    private var checkingUpdate = false
    private var hasLogActivity = false
    private var lastSavedFile: String?

    init(persistSettings: Bool = true, autoStartQueue: Bool = false) {
        self.persistSettings = persistSettings
        self.autoStartQueue = autoStartQueue
        self.settingsURL = ToolPaths.appSupportDir.appendingPathComponent("settings.json")
        self.queueURL = ToolPaths.appSupportDir.appendingPathComponent("queue.json")

        let rect = NSRect(x: 0, y: 0, width: 968, height: 1026)
        window = NSWindow(
            contentRect: rect,
            styleMask: [.titled, .closable, .miniaturizable, .resizable],
            backing: .buffered,
            defer: false
        )
        super.init()

        window.appearance = NSAppearance(named: .darkAqua)
        window.backgroundColor = Theme.bg
        window.minSize = NSSize(width: 880, height: 820)
        window.delegate = self
        window.center()

        root.frame = rect
        root.onLayout = { [weak self] in self?.layoutUI() }
        window.contentView = root

        buildControls()
        if persistSettings {
            loadSettings()
            loadQueueState()
        } else {
            applySettings(AppSettings())
        }
        refreshLinksSummary()
        syncQueueState()
        let waiting = downloadQueue.filter { $0.state == .pending }.count
        let failed = downloadQueue.filter { $0.state == .failed }.count
        if waiting > 0 {
            statusLabel.stringValue = Loc.f("status.queued_ready", waiting)
            statusLabel.textColor = Theme.accent
        } else if failed > 0 {
            statusLabel.stringValue = Loc.f("status.queued_failed", failed)
            statusLabel.textColor = Theme.warnText
        }
    }

    func windowWillClose(_ notification: Notification) {
        if persistSettings {
            saveSettings()
            saveQueueState()
        }
    }

    private static func styleSection(_ lbl: NSTextField) {
        lbl.font = .boldSystemFont(ofSize: 10.8)
        lbl.textColor = Theme.textMuted
        lbl.drawsBackground = false
        lbl.isBezeled = false
        lbl.isEditable = false
    }

    private func buildControls() {
        titleLabel.font = .boldSystemFont(ofSize: 25)
        titleLabel.textColor = Theme.textPrimary

        versionPill.font = .boldSystemFont(ofSize: 10.5)
        versionPill.setStyle(text: "v3.4", fill: Theme.softAccentBg, border: Theme.softAccentBorder, textCol: Theme.accent)

        subtitleLabel.font = .systemFont(ofSize: 12.5)
        subtitleLabel.textColor = Theme.textSecondary

        languageBox.showGlobeIcon = true
        languageBox.items = Loc.languages.map { $0.nativeName }
        languageBox.selectedIndex = 0
        languageBox.onSelect = { [weak self] idx in
            guard let self = self else { return }
            self.setLanguageByCode(Loc.languages[idx].code, save: self.persistSettings)
        }

        for v in [logo, titleLabel, versionPill, subtitleLabel, languageBox] { root.addSubview(v) }

        // Links card
        Self.styleSection(linksTitle)
        addLinkBtn.variant = .softAccent
        addLinkBtn.font = .boldSystemFont(ofSize: 12)
        addLinkBtn.onClick = { [weak self] in _ = self?.addLinkRow("", focus: true) }

        splitBtn.variant = .secondary
        splitBtn.font = .systemFont(ofSize: 12)
        splitBtn.onClick = { [weak self] in self?.splitLinksAcrossRows() }

        channelScopeLabel.font = .boldSystemFont(ofSize: 11.2)
        channelScopeLabel.textColor = Theme.textSecondary
        channelScopeLabel.drawsBackground = false
        channelScopeLabel.isBezeled = false
        channelScopeLabel.isEditable = false

        channelScopeBox.onSelect = { [weak self] idx in
            guard let self = self else { return }
            self.savedChannelScope = ChannelTabScope(rawValue: max(0, min(3, idx))) ?? .videosOnly
            self.refreshLinksSummary()
            if self.persistSettings { self.saveSettings() }
        }

        clearBtn.variant = .ghost
        clearBtn.font = .systemFont(ofSize: 12)
        clearBtn.onClick = { [weak self] in self?.clearAllLinks() }

        for v in [linksTitle, linksBadge, rowsHost, previewStrip, addLinkBtn, splitBtn, channelScopeLabel, channelScopeBox, clearBtn] {
            linksCard.addSubview(v)
        }
        root.addSubview(linksCard)
        _ = addLinkRow("", focus: false)

        // Settings card
        for s in [qualityTitle, formatTitle, compressTitle, namingTitle, folderTitle, queueTitle] { Self.styleSection(s) }
        hintLabel.font = .systemFont(ofSize: 11.4)
        hintLabel.textColor = Theme.textSecondary
        hintLabel.lineBreakMode = .byTruncatingTail

        compressMetaLabel.font = .boldSystemFont(ofSize: 11.0)
        compressMetaLabel.textColor = Theme.textSecondary
        compressMetaLabel.alignment = .right
        compressMetaLabel.lineBreakMode = .byTruncatingMiddle
        compressMetaLabel.drawsBackground = false
        compressMetaLabel.isBezeled = false
        compressMetaLabel.isEditable = false

        namingPreviewLabel.font = .systemFont(ofSize: 11.2)
        namingPreviewLabel.textColor = Theme.textMuted
        namingPreviewLabel.alignment = .right
        namingPreviewLabel.lineBreakMode = .byTruncatingMiddle

        qualityBox.onSelect = { [weak self] _ in
            guard let self = self else { return }
            self.rebuildFormatDropdown()
            self.syncToggles()
            self.updateHint()
            self.updateNamingPreview()
            self.updatePreviewContext()
            if self.persistSettings { self.saveSettings() }
        }

        formatBox.onSelect = { [weak self] idx in
            guard let self = self, idx >= 0 && idx < self.currentFormatOptions.count else { return }
            let picked = self.currentFormatOptions[idx]
            if self.qualityBox.selectedIndex == 4 { self.savedAudioFormat = picked }
            else { self.savedVideoFormat = picked }
            self.syncToggles()
            self.updateHint()
            self.updateNamingPreview()
            self.updatePreviewContext()
            if self.persistSettings { self.saveSettings() }
        }

        noAudioPill.isChecked = true
        noAudioPill.onToggle = { [weak self] checked in
            guard let self = self else { return }
            if !self.selectedFormat.isAudio { self.savedNoAudio = checked }
            self.updateHint()
            self.updatePreviewContext()
            if self.persistSettings { self.saveSettings() }
        }

        resolvePill.isChecked = true
        resolvePill.onToggle = { [weak self] checked in
            guard let self = self else { return }
            self.savedForResolve = checked
            self.rebuildFormatDropdown()
            self.updateHint()
            self.updateNamingPreview()
            self.layoutUI()
            if self.persistSettings { self.saveSettings() }
        }

        compressPill.isChecked = false
        compressPill.onToggle = { [weak self] checked in
            guard let self = self else { return }
            self.savedCompressEnabled = checked
            self.syncToggles()
            self.updatePreviewContext()
            if self.persistSettings { self.saveSettings() }
        }

        compressPresetBox.onSelect = { [weak self] idx in
            guard let self = self else { return }
            let order = CompressionMode.presetOrder
            if idx >= 0 && idx < order.count {
                self.savedCompressMode = order[idx]
            }
            self.updatePreviewContext()
            if self.persistSettings { self.saveSettings() }
        }

        customNameBox.text = ""
        customNameBox.onTextChanged = { [weak self] _ in
            guard let self = self else { return }
            self.updateNamingPreview()
            if self.persistSettings { self.saveSettings() }
        }

        replaceTitlePill.isChecked = false
        replaceTitlePill.onToggle = { [weak self] _ in
            guard let self = self else { return }
            self.updateNamingPreview()
            if self.persistSettings { self.saveSettings() }
        }

        folderBox.text = ToolPaths.defaultDownloadsDir
        folderBox.onTextChanged = { [weak self] _ in
            guard let self = self else { return }
            self.queueListView.setItems(self.downloadQueue, defaultFolder: self.currentMainFolderPath())
            if self.persistSettings { self.saveSettings() }
        }

        browseBtn.variant = .highContrastAccent
        browseBtn.cornerRadius = 9
        browseBtn.drawFolderIcon = true
        browseBtn.font = .boldSystemFont(ofSize: 12.5)
        browseBtn.onClick = { [weak self] in self?.chooseFolder() }

        defaultFolderBtn.variant = .highContrastNeutral
        defaultFolderBtn.cornerRadius = 9
        defaultFolderBtn.font = .boldSystemFont(ofSize: 12.5)
        defaultFolderBtn.onClick = { [weak self] in
            guard let self = self else { return }
            self.folderBox.text = ToolPaths.defaultDownloadsDir
            self.queueListView.setItems(self.downloadQueue, defaultFolder: self.currentMainFolderPath())
            if self.persistSettings { self.saveSettings() }
        }

        for v in [qualityTitle, formatTitle, qualityBox, formatBox, noAudioPill, resolvePill, hintLabel,
                  divider1, compressTitle, compressMetaLabel, compressPill, compressPresetBox,
                  divider2, namingTitle, namingPreviewLabel, customNameBox, replaceTitlePill,
                  divider3, folderTitle, folderBox, browseBtn, defaultFolderBtn] {
            settingsCard.addSubview(v)
        }
        root.addSubview(settingsCard)

        // Action & Live Queue card
        statusLabel.font = .boldSystemFont(ofSize: 12.5)
        statusLabel.textColor = Theme.accent
        percentLabel.font = .boldSystemFont(ofSize: 12)
        percentLabel.textColor = Theme.textMuted
        percentLabel.alignment = .right

        downloadBtn.variant = .primary
        downloadBtn.cornerRadius = 9
        downloadBtn.drawDownloadIcon = true
        downloadBtn.font = .boldSystemFont(ofSize: 12.8)
        downloadBtn.onClick = { [weak self] in self?.startOrResumeQueue() }

        addQueueBtn.variant = .softAccent
        addQueueBtn.cornerRadius = 9
        addQueueBtn.font = .boldSystemFont(ofSize: 12.5)
        addQueueBtn.onClick = { [weak self] in self?.enqueueFromAllRowsWithFeedback() }

        cancelBtn.variant = .secondary
        cancelBtn.cornerRadius = 9
        cancelBtn.isEnabled = false
        cancelBtn.onClick = { [weak self] in self?.cancelWork() }

        openFolderBtn.variant = .secondary
        openFolderBtn.cornerRadius = 9
        openFolderBtn.onClick = { [weak self] in self?.openFolder() }

        updateBtn.variant = .secondary
        updateBtn.cornerRadius = 9
        updateBtn.drawCheckWhenMuted = true
        updateBtn.onClick = { [weak self] in self?.runEngineUpdate() }

        clearQueueBtn.variant = .ghost
        clearQueueBtn.font = .systemFont(ofSize: 11.2)
        clearQueueBtn.onClick = { [weak self] in self?.clearNonActiveQueueItems() }

        queueDivider.isHidden = true
        queueTitle.isHidden = true
        clearQueueBtn.isHidden = true
        queueListView.isHidden = true

        queueListView.onQualityClick = { [weak self] item, rect in
            guard let self = self, (item.state == .pending || item.state == .failed) else { return }
            let opts = [Loc.t("q.best"), Loc.t("q.1080"), Loc.t("q.720"), Loc.t("q.480"), Loc.t("q.audio")]
            StudioPopupMenuHelper.show(options: opts, selectedIndex: item.qualityIndex, in: self.queueListView, anchorRect: rect) { picked in
                item.qualityIndex = max(0, min(4, picked))
                self.saveQueueState()
                self.queueListView.needsDisplay = true
            }
        }
        queueListView.onFolderClick = { [weak self] item, _ in
            guard let self = self else { return }
            if item.state == .completed {
                if let f = item.savedFile, FileManager.default.fileExists(atPath: f) {
                    NSWorkspace.shared.activateFileViewerSelecting([URL(fileURLWithPath: f)])
                } else {
                    NSWorkspace.shared.open(URL(fileURLWithPath: item.folder))
                }
                return
            }
            guard item.state == .pending || item.state == .failed else { return }
            if let picked = self.pickFolderModal(initialPath: item.folder), !picked.isEmpty {
                item.folder = picked
                self.saveQueueState()
                self.queueListView.needsDisplay = true
            }
        }
        queueListView.onRemoveClick = { [weak self] item in
            guard let self = self else { return }
            if item.state == .downloading {
                self.currentItemToken?.cancel()
                return
            }
            self.downloadQueue.removeAll { $0 === item }
            self.saveQueueState()
            self.syncQueueState()
        }
        queueListView.onRetryClick = { [weak self] item in
            guard let self = self, item.state == .failed else { return }
            item.state = .pending
            item.errorText = ""
            item.progressPercent = -1
            self.saveQueueState()
            self.syncQueueState()
            if self.activeQueueToken == nil {
                let waiting = self.downloadQueue.filter { $0.state == .pending }.count
                self.statusLabel.stringValue = Loc.f("status.queued_ready", waiting)
                self.statusLabel.textColor = Theme.accent
            }
        }

        for v in [statusLabel, percentLabel, progressBar, downloadBtn, addQueueBtn, cancelBtn, openFolderBtn, updateBtn,
                  queueDivider, queueTitle, clearQueueBtn, queueListView] {
            actionCard.addSubview(v)
        }
        root.addSubview(actionCard)

        // Log card
        Self.styleSection(logTitle)
        copyLogBtn.variant = .ghost
        copyLogBtn.font = .systemFont(ofSize: 11.5)
        copyLogBtn.onClick = { [weak self] in
            guard let self = self else { return }
            NSPasteboard.general.clearContents()
            NSPasteboard.general.setString(self.logTextView.string, forType: .string)
            self.copyLogBtn.title = Loc.t("btn.copied")
            DispatchQueue.main.asyncAfter(deadline: .now() + 1.3) {
                self.copyLogBtn.title = Loc.t("btn.copy_log")
            }
        }

        logWell.cornerRadius = 8
        logWell.fillColor = Theme.inputBg
        logWell.borderColor = Theme.divider

        logScroll.drawsBackground = false
        logScroll.hasVerticalScroller = true
        logScroll.borderType = .noBorder
        logTextView.isEditable = false
        logTextView.drawsBackground = false
        logTextView.font = NSFont.monospacedSystemFont(ofSize: 11.8, weight: .regular)
        logTextView.textColor = Theme.textSecondary
        logTextView.isVerticallyResizable = true
        logTextView.isHorizontallyResizable = false
        logTextView.autoresizingMask = [.width]
        logScroll.documentView = logTextView
        logWell.addSubview(logScroll)

        for v in [logTitle, copyLogBtn, logWell] { logCard.addSubview(v) }
        root.addSubview(logCard)

        // Footer
        for f in [footerLeft, footerRight] {
            f.font = .systemFont(ofSize: 10.8)
            f.textColor = Theme.textMuted
            root.addSubview(f)
        }
        footerRight.alignment = .right
    }

    var selectedFormat: ExportFormat {
        let idx = formatBox.selectedIndex
        return (idx >= 0 && idx < currentFormatOptions.count) ? currentFormatOptions[idx] : .mp4H264
    }

    var activeCompressionMode: CompressionMode {
        let isAud = (qualityBox.selectedIndex == 4) || selectedFormat.isAudio
        return (!isAud && savedCompressEnabled) ? savedCompressMode : .none
    }

    func currentMainFolderPath() -> String {
        let trimmed = folderBox.text.trimmingCharacters(in: .whitespacesAndNewlines)
        return trimmed.isEmpty ? ToolPaths.defaultDownloadsDir : (trimmed as NSString).expandingTildeInPath
    }

    func pickFolderModal(initialPath: String) -> String? {
        let panel = NSOpenPanel()
        panel.canChooseFiles = false
        panel.canChooseDirectories = true
        panel.canCreateDirectories = true
        panel.allowsMultipleSelection = false
        panel.message = Loc.t("folder.dialog")
        let expanded = (initialPath as NSString).expandingTildeInPath
        if FileManager.default.fileExists(atPath: expanded) {
            panel.directoryURL = URL(fileURLWithPath: expanded)
        } else if FileManager.default.fileExists(atPath: currentMainFolderPath()) {
            panel.directoryURL = URL(fileURLWithPath: currentMainFolderPath())
        }
        return (panel.runModal() == .OK) ? panel.url?.path : nil
    }

    func setLanguageByCode(_ code: String, save: Bool) {
        Loc.setLanguage(code)
        languageBox.selectedIndex = Loc.languageIndex(Loc.currentCode)
        let curQ = max(0, min(4, qualityBox.selectedIndex))
        qualityBox.items = [Loc.t("q.best"), Loc.t("q.1080"), Loc.t("q.720"), Loc.t("q.480"), Loc.t("q.audio")]
        qualityBox.selectedIndex = curQ

        channelScopeBox.items = [Loc.t("channel.videos"), Loc.t("channel.shorts"), Loc.t("channel.streams"), Loc.t("channel.all")]
        channelScopeBox.selectedIndex = max(0, min(3, savedChannelScope.rawValue))

        let order = CompressionMode.presetOrder
        compressPresetBox.items = order.map { $0.localizedTitle }
        compressPresetBox.selectedIndex = order.firstIndex(of: savedCompressMode) ?? 1

        rebuildFormatDropdown()
        applyLocalizedText()
        refreshLinksSummary()
        syncQueueState()
        layoutUI()
        if save { saveSettings() }
    }

    private func rebuildFormatDropdown() {
        let audioOnly = (qualityBox.selectedIndex == 4)
        if audioOnly {
            currentFormatOptions = [.mp3, .m4a, .flac, .wav]
        } else if savedForResolve {
            currentFormatOptions = [.mp4H264, .mp4Hevc, .movProRes, .movDnxhr, .mp3, .m4a, .flac, .wav]
        } else {
            currentFormatOptions = [.mp4H264, .mp4Hevc, .mkvCopy, .movProRes, .movDnxhr, .webmVp9, .mp3, .m4a, .flac, .wav]
        }
        formatBox.items = currentFormatOptions.map { $0.localizedTitle }
        let desired = audioOnly ? savedAudioFormat : savedVideoFormat
        if let found = currentFormatOptions.firstIndex(of: desired) {
            formatBox.selectedIndex = found
        } else {
            formatBox.selectedIndex = 0
            if audioOnly { savedAudioFormat = currentFormatOptions[0] }
            else { savedVideoFormat = currentFormatOptions[0] }
        }
    }

    private func syncToggles() {
        let isAud = (qualityBox.selectedIndex == 4) || selectedFormat.isAudio
        noAudioPill.isEnabled = !isUpdatingEngine && !isAud
        noAudioPill.isChecked = !isAud && savedNoAudio
        resolvePill.isEnabled = !isUpdatingEngine
        resolvePill.isChecked = savedForResolve
        compressPill.isEnabled = !isUpdatingEngine && !isAud
        compressPill.isChecked = !isAud && savedCompressEnabled
        compressPresetBox.isEnabled = !isUpdatingEngine && !isAud && savedCompressEnabled
    }

    private func applyLocalizedText() {
        window.title = Loc.t("window.title")
        subtitleLabel.stringValue = Loc.t("header.subtitle")
        linksTitle.stringValue = Loc.t("section.links")
        channelScopeLabel.stringValue = Loc.t("channel.label")
        channelScopeBox.toolTip = Loc.t("tip.channel_scope")
        qualityTitle.stringValue = Loc.t("section.quality")
        formatTitle.stringValue = Loc.t("section.format")
        compressTitle.stringValue = Loc.t("section.compress")
        namingTitle.stringValue = Loc.t("section.naming")
        folderTitle.stringValue = Loc.t("section.folder")
        logTitle.stringValue = Loc.t("section.log")

        noAudioPill.title = Loc.t("chk.no_audio")
        noAudioPill.toolTip = Loc.t("tip.no_audio")
        resolvePill.title = Loc.t("chk.resolve")
        resolvePill.toolTip = Loc.t("tip.resolve")
        compressPill.title = Loc.t("chk.compress")
        compressPill.toolTip = Loc.t("tip.compress")
        replaceTitlePill.title = Loc.t("chk.replace_title")
        replaceTitlePill.toolTip = Loc.t("tip.replace_title")

        addLinkBtn.title = Loc.t("btn.add_link")
        splitBtn.title = Loc.t("btn.split")
        clearBtn.title = Loc.t("btn.clear")
        browseBtn.title = Loc.t("btn.browse")
        defaultFolderBtn.title = Loc.t("btn.default")
        downloadBtn.title = Loc.t("btn.download")
        addQueueBtn.title = Loc.t("btn.add_queue")
        addQueueBtn.toolTip = Loc.t("tip.add_queue")
        clearQueueBtn.title = Loc.t("btn.clear_queue")
        cancelBtn.title = Loc.t("btn.cancel")
        openFolderBtn.title = Loc.t("btn.open_folder")
        copyLogBtn.title = Loc.t("btn.copy_log")
        refreshUpdateButton()
        refreshQueueHeaderText()

        for r in linkRows { r.applyLanguage() }
        if !hasLogActivity {
            logTextView.string = Loc.t("log.welcome")
            let waiting = downloadQueue.filter { $0.state == .pending }.count
            let failed = downloadQueue.filter { $0.state == .failed }.count
            if waiting > 0 {
                statusLabel.stringValue = Loc.f("status.queued_ready", waiting)
                statusLabel.textColor = Theme.accent
            } else if failed > 0 {
                statusLabel.stringValue = Loc.f("status.queued_failed", failed)
                statusLabel.textColor = Theme.warnText
            } else {
                statusLabel.stringValue = Loc.t("status.ready")
                statusLabel.textColor = Theme.accent
            }
            percentLabel.stringValue = ""
        }
        footerLeft.stringValue = Loc.t("footer.left")
        footerRight.stringValue = Loc.t("footer.right")
        syncToggles()
        updateHint()
        updateNamingPreview()
        updatePreviewContext()
    }

    private func refreshUpdateButton() {
        updateBtn.title = Loc.t("btn.update")
        if checkingUpdate {
            updateBtn.variant = .secondary
            updateBtn.visualMuted = true
            updateBtn.toolTip = Loc.t("tip.update_checking")
        } else if engineUpdate.state == .upToDate {
            updateBtn.variant = .secondary
            updateBtn.visualMuted = true
            updateBtn.toolTip = engineUpdate.localVersion.isEmpty
                ? Loc.t("tip.update_uptodate_short")
                : Loc.f("tip.update_uptodate", engineUpdate.localVersion)
        } else if engineUpdate.state == .updateAvailable {
            updateBtn.variant = .softAccent
            updateBtn.visualMuted = false
            updateBtn.toolTip = Loc.f("tip.update_available", engineUpdate.localVersion, engineUpdate.remoteVersion)
        } else {
            updateBtn.variant = .secondary
            updateBtn.visualMuted = false
            updateBtn.toolTip = Loc.t("tip.update_manual")
        }
    }

    func beginBackgroundChecks() {
        DispatchQueue.global(qos: .utility).async { [weak self] in
            let gpu = DownloadEngine.probeBestGpuEncoder()
            DispatchQueue.main.async {
                guard let self = self else { return }
                self.detectedGpu = gpu
                self.gpuDetected = true
                self.updateEstimatedSizeSummary()
            }
        }
        guard !checkingUpdate else { return }
        checkingUpdate = true
        refreshUpdateButton()
        DispatchQueue.global(qos: .utility).async { [weak self] in
            let info = DownloadEngine(log: { _ in }, progress: { _, _ in }).checkUpdateStatus(token: CancellationToken())
            DispatchQueue.main.async {
                guard let self = self else { return }
                self.checkingUpdate = false
                self.engineUpdate = info
                self.refreshUpdateButton()
                self.layoutUI()
            }
        }
        if autoStartQueue && downloadQueue.contains(where: { $0.state == .pending }) {
            DispatchQueue.main.asyncAfter(deadline: .now() + 0.25) { [weak self] in
                guard let self = self, self.activeQueueToken == nil && !self.isUpdatingEngine else { return }
                self.startOrResumeQueue()
            }
        }
    }

    private func updateHint() {
        let fmt = selectedFormat
        switch fmt {
        case .mp3: hintLabel.stringValue = Loc.t("hint.mp3"); return
        case .m4a: hintLabel.stringValue = Loc.t("hint.m4a"); return
        case .flac: hintLabel.stringValue = Loc.t("hint.flac"); return
        case .wav: hintLabel.stringValue = Loc.t("hint.wav"); return
        default: break
        }
        let sound: String
        if savedNoAudio { sound = Loc.t("sound.none") }
        else if fmt == .mkvCopy { sound = Loc.t("sound.orig") }
        else if fmt == .webmVp9 { sound = Loc.t("sound.opus") }
        else if fmt.isMov { sound = Loc.t("sound.pcm") }
        else { sound = Loc.t("sound.aac") }

        var desc: String
        switch fmt {
        case .mp4Hevc: desc = Loc.f("hint.mp4_hevc", sound)
        case .mkvCopy: desc = Loc.f("hint.mkv_copy", sound)
        case .movProRes: desc = Loc.f("hint.mov_prores", sound)
        case .movDnxhr: desc = Loc.f("hint.mov_dnxhr", sound)
        case .webmVp9: desc = Loc.f("hint.webm_vp9", sound)
        default: desc = Loc.f("hint.mp4_h264", sound)
        }
        if savedForResolve { desc = "DaVinci Resolve CFR · " + desc }
        hintLabel.stringValue = desc
    }

    private func updateNamingPreview() {
        let ext = selectedFormat.fileExtension
        let tag = DownloadEngine.safeCustomTag(customNameBox.text)
        customNameBox.placeholder = replaceTitlePill.isChecked ? Loc.t("naming.placeholder_replace") : Loc.t("naming.placeholder")
        if replaceTitlePill.isChecked {
            let baseName = tag.isEmpty ? "video" : tag
            namingPreviewLabel.stringValue = Loc.f("naming.preview_replace", baseName, ext)
            namingPreviewLabel.textColor = Theme.accent
        } else if !tag.isEmpty {
            namingPreviewLabel.stringValue = Loc.f("naming.preview_append", tag, ext)
            namingPreviewLabel.textColor = Theme.textSecondary
        } else {
            namingPreviewLabel.stringValue = Loc.f("naming.preview_original", ext)
            namingPreviewLabel.textColor = Theme.textMuted
        }
    }

    private func updatePreviewContext() {
        let q = max(0, min(4, qualityBox.selectedIndex))
        let cap = [0, 1080, 720, 480, 0][q]
        let fmt = selectedFormat
        let effNoAudio = !fmt.isAudio && savedNoAudio
        previewStrip.setExportContext(heightCap: cap, format: fmt, noAudio: effNoAudio, compression: activeCompressionMode)
        updateEstimatedSizeSummary()
    }

    func updateEstimatedSizeSummary() {
        let q = max(0, min(4, qualityBox.selectedIndex))
        let cap = [0, 1080, 720, 480, 0][q]
        let fmt = selectedFormat
        let effNoAudio = !fmt.isAudio && savedNoAudio
        let cmp = activeCompressionMode

        var totalBytes: Int64 = 0
        var totalChannelVideos = 0
        for item in activePreviews {
            totalBytes += item.estimateBytes(heightCap: cap, format: fmt, noAudio: effNoAudio, compression: cmp)
            if item.isPlaylist && item.playlistCount > 0 { totalChannelVideos += item.playlistCount }
        }

        let gpuText = gpuDetected ? DownloadEngine.gpuDisplayLabel(detectedGpu) : "GPU / FFmpeg"
        let estStr = SizeEstimator.formatBytes(totalBytes)
        if !estStr.isEmpty {
            compressMetaLabel.stringValue = Loc.f("cmp.meta_est", gpuText, estStr)
            compressMetaLabel.textColor = cmp != .none ? Theme.successText : Theme.accent
        } else {
            compressMetaLabel.stringValue = Loc.f("cmp.meta_gpu", gpuText)
            compressMetaLabel.textColor = Theme.textSecondary
        }

        if !activePreviews.isEmpty && !baseLinksBadgeText.isEmpty {
            var badge = baseLinksBadgeText
            if activePreviews.count == 1 && activePreviews[0].isChannel && totalChannelVideos > 0 {
                badge += " · " + Loc.videoCountLabel(totalChannelVideos)
            }
            if !estStr.isEmpty {
                badge += Loc.f("est.badge_suffix", estStr)
            }
            linksBadge.setStyle(text: badge, fill: Theme.successBg, border: Theme.successBorder, textCol: Theme.successText)
            needsHeaderBadgeLayout()
        }
    }

    @discardableResult
    func addLinkRow(_ text: String, focus: Bool) -> LinkRowView {
        var rowRef: LinkRowView!
        let row = LinkRowView(
            initialText: text,
            onChanged: { [weak self] in self?.refreshLinksSummary() },
            onPickFolder: { [weak self] initial in self?.pickFolderModal(initialPath: initial) },
            onCurrentMainFolder: { [weak self] in self?.currentMainFolderPath() ?? ToolPaths.defaultDownloadsDir },
            onQueueRow: { [weak self] in
                guard let self = self, let r = rowRef else { return }
                self.enqueueSingleRow(r)
            },
            onRemove: { [weak self] in
                guard let self = self, let r = rowRef else { return }
                self.removeOrClearRow(r)
            }
        )
        rowRef = row
        linkRows.append(row)
        rowsHost.addSubview(row)
        refreshLinksSummary()
        layoutUI()
        if focus { window.makeFirstResponder(row.input.textField) }
        return row
    }

    private func removeOrClearRow(_ row: LinkRowView) {
        guard !isUpdatingEngine else { return }
        if linkRows.count <= 1 {
            row.input.text = ""
            row.resetOverrides()
            refreshLinksSummary()
            return
        }
        if let idx = linkRows.firstIndex(where: { $0 === row }) {
            linkRows.remove(at: idx)
            row.removeFromSuperview()
            refreshLinksSummary()
            layoutUI()
        }
    }

    func clearAllLinks() {
        guard !isUpdatingEngine else { return }
        while linkRows.count > 1 {
            let last = linkRows.removeLast()
            last.removeFromSuperview()
        }
        linkRows.first?.input.text = ""
        linkRows.first?.resetOverrides()
        refreshLinksSummary()
        layoutUI()
    }

    func splitLinksAcrossRows() {
        guard !isUpdatingEngine else { return }
        let extracted = URLParser.extractUrls(linkRows.map { $0.input.text })
        guard !extracted.urls.isEmpty else { return }
        while linkRows.count > 1 {
            let last = linkRows.removeLast()
            last.removeFromSuperview()
        }
        linkRows[0].input.text = extracted.urls[0]
        for u in extracted.urls.dropFirst() {
            _ = addLinkRow(u, focus: false)
        }
        refreshLinksSummary()
        layoutUI()
    }

    func refreshLinksSummary() {
        let texts = linkRows.map { $0.input.text }
        let hasAny = texts.contains { !$0.trimmingCharacters(in: .whitespacesAndNewlines).isEmpty }
        let extracted = URLParser.extractUrls(texts)

        if !hasAny {
            baseLinksBadgeText = ""
            linksBadge.setStyle(text: Loc.t("links.empty_badge"), fill: Theme.neutralPillBg, border: Theme.neutralPillBorder, textCol: Theme.textMuted)
        } else if extracted.urls.isEmpty {
            baseLinksBadgeText = ""
            linksBadge.setStyle(text: Loc.t("links.none_badge"), fill: Theme.warnBg, border: Theme.warnBorder, textCol: Theme.warnText)
        } else {
            var label = Loc.linkCountLabel(extracted.urls.count)
            if extracted.playlistCount == 1 { label += Loc.t("links.playlist_one_suffix") }
            else if extracted.playlistCount > 1 { label += Loc.f("links.playlists_suffix", extracted.playlistCount) }
            if extracted.duplicatesSkipped > 0 { label += Loc.f("links.dups_suffix", extracted.duplicatesSkipped) }
            baseLinksBadgeText = label
            linksBadge.setStyle(text: label, fill: Theme.successBg, border: Theme.successBorder, textCol: Theme.successText)
        }

        let hadPreviews = !activePreviews.isEmpty
        activePreviews = extracted.urls.map { PreviewService.placeholder(for: $0, channelScope: savedChannelScope) }
        previewStrip.setItems(activePreviews)
        previewStrip.isHidden = activePreviews.isEmpty
        if hadPreviews != !activePreviews.isEmpty { layoutUI() }
        updateEstimatedSizeSummary()

        if activePreviews.contains(where: { !$0.loaded && !$0.scanning }) {
            PreviewService.fetchBatch(activePreviews) { [weak self] in
                self?.previewStrip.needsDisplay = true
                self?.updateEstimatedSizeSummary()
                self?.syncQueueTitlesFromPreviews()
            }
        }

        if !isUpdatingEngine {
            let canSplit = texts.contains { URLParser.extractUrls($0).urls.count > 1 }
            splitBtn.isEnabled = canSplit
            clearBtn.isEnabled = hasAny || linkRows.count > 1
        }
        needsHeaderBadgeLayout()
    }

    private func needsHeaderBadgeLayout() {
        let inW = linksCard.bounds.width - 36
        if inW > 100 {
            linksBadge.frame = NSRect(x: 18 + inW - linksBadge.frame.width, y: 12, width: linksBadge.frame.width, height: 24)
        }
    }

    private func refreshQueueHeaderText() {
        let active = downloadQueue.filter { $0.state == .downloading }.count
        let waiting = downloadQueue.filter { $0.state == .pending }.count
        let failed = downloadQueue.filter { $0.state == .failed }.count
        if active > 0 {
            queueTitle.stringValue = failed > 0
                ? Loc.f("queue.header_active_failed", active, waiting, failed)
                : Loc.f("queue.header_active", active, waiting)
        } else if waiting > 0 && failed > 0 {
            queueTitle.stringValue = Loc.f("queue.header_waiting_failed", waiting, failed)
        } else if waiting > 0 {
            queueTitle.stringValue = Loc.f("queue.header_waiting", waiting)
        } else if failed > 0 {
            queueTitle.stringValue = Loc.f("queue.header_failed", failed)
        } else {
            queueTitle.stringValue = Loc.f("queue.header_done", 0)
        }
    }

    private func syncQueueTitlesFromPreviews() {
        var changed = false
        for q in downloadQueue {
            let ph = PreviewService.placeholder(for: q.url, channelScope: q.channelScope)
            if ph.loaded && !ph.title.isEmpty && q.displayTitle != ph.title {
                q.displayTitle = ph.title
                changed = true
            }
        }
        if changed {
            queueListView.needsDisplay = true
            saveQueueState()
        }
    }

    private func syncQueueState() {
        let hasItems = !downloadQueue.isEmpty
        queueDivider.isHidden = !hasItems
        queueTitle.isHidden = !hasItems
        clearQueueBtn.isHidden = !hasItems
        queueListView.isHidden = !hasItems
        queueListView.setItems(downloadQueue, defaultFolder: currentMainFolderPath())
        refreshQueueHeaderText()

        let runningQueue = (activeQueueToken != nil && !isUpdatingEngine)
        addQueueBtn.variant = runningQueue ? .primary : .softAccent
        clearQueueBtn.isEnabled = downloadQueue.contains { $0.state != .downloading }
        layoutUI()
    }

    private func clearNonActiveQueueItems() {
        downloadQueue.removeAll { $0.state != .downloading }
        saveQueueState()
        syncQueueState()
        if activeQueueToken == nil && !downloadQueue.contains(where: { $0.state == .pending }) {
            statusLabel.stringValue = Loc.t("status.ready")
            statusLabel.textColor = Theme.accent
        }
    }

    private func buildQueuedItem(url: String, rowQualityOverride: Int, rowFolderOverride: String) -> QueuedDownloadItem {
        var qIdx = rowQualityOverride >= 0 ? rowQualityOverride : max(0, min(4, qualityBox.selectedIndex))
        let folder = rowFolderOverride.trimmingCharacters(in: .whitespacesAndNewlines).isEmpty
            ? currentMainFolderPath()
            : (rowFolderOverride as NSString).expandingTildeInPath

        let curFmt = selectedFormat
        let vidFmt = curFmt.isAudio ? savedVideoFormat : curFmt
        let audFmt = curFmt.isAudio ? curFmt : savedAudioFormat
        if qIdx != 4 && curFmt.isAudio && rowQualityOverride < 0 { qIdx = 4 }

        let ph = PreviewService.placeholder(for: url, channelScope: savedChannelScope)
        let dispTitle = (ph.loaded && !ph.title.isEmpty) ? ph.title : ""

        let item = QueuedDownloadItem(
            id: UUID().uuidString,
            url: url,
            displayTitle: dispTitle,
            folder: folder,
            qualityIndex: qIdx,
            videoFormat: vidFmt,
            audioFormat: audFmt,
            noAudio: savedNoAudio,
            forResolve: savedForResolve,
            compression: savedCompressEnabled ? savedCompressMode : .none,
            channelScope: savedChannelScope,
            customName: customNameBox.text,
            replaceTitle: replaceTitlePill.isChecked,
            state: .pending
        )

        if !ph.loaded && !ph.scanning {
            PreviewService.fetchBatch([ph]) { [weak self] in
                self?.syncQueueTitlesFromPreviews()
            }
        }
        return item
    }

    private func showWarning(_ message: String) {
        let alert = NSAlert()
        alert.alertStyle = .warning
        alert.messageText = "YTDownload"
        alert.informativeText = message
        alert.runModal()
    }

    func enqueueSingleRow(_ row: LinkRowView) {
        guard !isUpdatingEngine else { return }
        let extracted = URLParser.extractUrls(row.input.text)
        if extracted.urls.isEmpty {
            showWarning(Loc.t("err.need_url"))
            return
        }
        for u in extracted.urls {
            let item = buildQueuedItem(url: u, rowQualityOverride: row.customQualityIndex, rowFolderOverride: row.customFolder)
            downloadQueue.append(item)
            appendLog(Loc.f("log.queued_added", Loc.shortQualityLabel(item.qualityIndex), item.folder, item.url))
        }
        removeOrClearRow(row)
        saveQueueState()
        syncQueueState()
        if activeQueueToken == nil {
            let waiting = downloadQueue.filter { $0.state == .pending }.count
            statusLabel.stringValue = Loc.f("status.queued_ready", waiting)
            statusLabel.textColor = Theme.accent
        }
    }

    @discardableResult
    func enqueueRowsFromInputs() -> [QueuedDownloadItem] {
        var added: [QueuedDownloadItem] = []
        var seen = Set<String>()
        for row in linkRows {
            let extracted = URLParser.extractUrls(row.input.text)
            for u in extracted.urls {
                let key = u.lowercased()
                if !seen.insert(key).inserted { continue }
                let item = buildQueuedItem(url: u, rowQualityOverride: row.customQualityIndex, rowFolderOverride: row.customFolder)
                downloadQueue.append(item)
                added.append(item)
                appendLog(Loc.f("log.queued_added", Loc.shortQualityLabel(item.qualityIndex), item.folder, item.url))
            }
        }
        if !added.isEmpty {
            clearAllLinks()
            saveQueueState()
            syncQueueState()
        }
        return added
    }

    private func enqueueFromAllRowsWithFeedback() {
        guard !isUpdatingEngine else { return }
        let hasAnyText = linkRows.contains { !$0.input.text.trimmingCharacters(in: .whitespacesAndNewlines).isEmpty }
        if !hasAnyText {
            showWarning(Loc.t("err.need_url"))
            return
        }
        let added = enqueueRowsFromInputs()
        if added.isEmpty {
            showWarning(Loc.t("err.no_valid_urls"))
            return
        }
        if activeQueueToken == nil {
            let waiting = downloadQueue.filter { $0.state == .pending }.count
            statusLabel.stringValue = Loc.f("status.queued_ready", waiting)
            statusLabel.textColor = Theme.accent
        }
    }

    func layoutUI() {
        let W = root.bounds.width
        let H = root.bounds.height
        let padX: CGFloat = 24
        let cardW = max(400, W - padX * 2)

        // Header
        var curY: CGFloat = 14
        logo.frame = NSRect(x: padX, y: curY + 6, width: 46, height: 46)
        titleLabel.sizeToFit()
        titleLabel.frame.origin = NSPoint(x: padX + 58, y: curY + 3)
        versionPill.frame = NSRect(x: titleLabel.frame.maxX + 8, y: curY + 9, width: versionPill.frame.width, height: 21)
        subtitleLabel.sizeToFit()
        subtitleLabel.frame.origin = NSPoint(x: padX + 60, y: curY + 36)
        languageBox.frame = NSRect(x: W - padX - 178, y: curY + 11, width: 178, height: 38)
        curY += 68

        // Links card
        let showIdx = linkRows.count > 1
        for (i, r) in linkRows.enumerated() { r.updateIndex(i + 1, visible: showIdx) }
        let hasPrev = !activePreviews.isEmpty
        let visRows = min(linkRows.count, hasPrev ? 2 : 3)
        let rowsH = CGFloat(max(1, visRows)) * 44
        let prevH: CGFloat = hasPrev ? 68 : 0
        let linksCardH: CGFloat = 94 + rowsH + prevH
        linksCard.frame = NSRect(x: padX, y: curY, width: cardW, height: linksCardH)

        let inW = cardW - 36
        linksTitle.frame = NSRect(x: 18, y: 15, width: 320, height: 18)
        linksBadge.frame = NSRect(x: 18 + inW - linksBadge.frame.width, y: 12, width: linksBadge.frame.width, height: 24)

        rowsHost.frame = NSRect(x: 18, y: 44, width: inW, height: rowsH)
        for (i, r) in linkRows.prefix(visRows).enumerated() {
            r.isHidden = false
            r.frame = NSRect(x: 0, y: CGFloat(i) * 44, width: inW, height: 38)
            r.layout()
        }
        for r in linkRows.dropFirst(visRows) { r.isHidden = true }

        var barY = 44 + rowsH
        if hasPrev {
            previewStrip.frame = NSRect(x: 18, y: barY + 2, width: inW, height: 64)
            barY += prevH
        }
        let addW = addLinkBtn.measureWidth(minWidth: 138)
        let splitW = splitBtn.measureWidth(minWidth: 112)
        let clearW = clearBtn.measureWidth(minWidth: 80)
        addLinkBtn.frame = NSRect(x: 18, y: barY + 4, width: addW, height: 30)
        splitBtn.frame = NSRect(x: addLinkBtn.frame.maxX + 10, y: barY + 4, width: splitW, height: 30)
        channelScopeLabel.sizeToFit()
        channelScopeLabel.frame = NSRect(x: splitBtn.frame.maxX + 14, y: barY + 11, width: channelScopeLabel.frame.width + 4, height: 17)
        channelScopeBox.frame = NSRect(x: channelScopeLabel.frame.maxX + 6, y: barY + 4, width: 162, height: 30)
        clearBtn.frame = NSRect(x: 18 + inW - clearW, y: barY + 4, width: clearW, height: 30)
        curY += linksCardH + 8

        // Settings card
        let settingsH: CGFloat = 314
        settingsCard.frame = NSRect(x: padX, y: curY, width: cardW, height: settingsH)

        noAudioPill.resizeToFit()
        resolvePill.resizeToFit()
        let togglesW = noAudioPill.frame.width + 8 + resolvePill.frame.width
        let selectsTotalW = max(260, inW - togglesW - 10)
        let qW = floor(selectsTotalW * 0.43)
        let fW = selectsTotalW - qW - 12

        qualityTitle.frame = NSRect(x: 18, y: 12, width: qW, height: 16)
        formatTitle.frame = NSRect(x: 18 + qW + 12, y: 12, width: fW, height: 16)
        qualityBox.frame = NSRect(x: 18, y: 31, width: qW, height: 36)
        formatBox.frame = NSRect(x: 18 + qW + 12, y: 31, width: fW, height: 36)
        noAudioPill.frame = NSRect(x: formatBox.frame.maxX + 10, y: 31, width: noAudioPill.frame.width, height: 36)
        resolvePill.frame = NSRect(x: noAudioPill.frame.maxX + 8, y: 31, width: resolvePill.frame.width, height: 36)

        hintLabel.frame = NSRect(x: 18, y: 72, width: inW, height: 18)
        divider1.frame = NSRect(x: 18, y: 93, width: inW, height: 10)

        compressTitle.sizeToFit()
        compressTitle.frame = NSRect(x: 18, y: 106, width: compressTitle.frame.width + 8, height: 16)
        compressMetaLabel.frame = NSRect(x: compressTitle.frame.maxX + 12, y: 106, width: max(120, 18 + inW - compressTitle.frame.maxX - 12), height: 16)

        compressPill.resizeToFit()
        compressPill.frame = NSRect(x: 18, y: 125, width: compressPill.frame.width, height: 34)
        compressPresetBox.frame = NSRect(x: compressPill.frame.maxX + 10, y: 125, width: max(160, 18 + inW - compressPill.frame.maxX - 10), height: 34)

        divider2.frame = NSRect(x: 18, y: 164, width: inW, height: 10)

        namingTitle.sizeToFit()
        namingTitle.frame = NSRect(x: 18, y: 177, width: namingTitle.frame.width + 8, height: 16)
        namingPreviewLabel.frame = NSRect(x: namingTitle.frame.maxX + 12, y: 177, width: max(100, 18 + inW - namingTitle.frame.maxX - 12), height: 16)

        replaceTitlePill.resizeToFit()
        replaceTitlePill.frame = NSRect(x: 18 + inW - replaceTitlePill.frame.width, y: 196, width: replaceTitlePill.frame.width, height: 34)
        customNameBox.frame = NSRect(x: 18, y: 196, width: max(120, replaceTitlePill.frame.minX - 10 - 18), height: 34)

        divider3.frame = NSRect(x: 18, y: 235, width: inW, height: 10)

        folderTitle.frame = NSRect(x: 18, y: 248, width: 260, height: 16)
        let defW = defaultFolderBtn.measureWidth(minWidth: 124)
        let brwW = browseBtn.measureWidth(minWidth: 142)
        defaultFolderBtn.frame = NSRect(x: 18 + inW - defW, y: 266, width: defW, height: 38)
        browseBtn.frame = NSRect(x: defaultFolderBtn.frame.minX - 8 - brwW, y: 266, width: brwW, height: 38)
        folderBox.frame = NSRect(x: 18, y: 266, width: max(140, browseBtn.frame.minX - 10 - 18), height: 38)
        curY += settingsH + 8

        // Action & Live Queue card
        let hasQueue = !downloadQueue.isEmpty
        var visQueueRows = 0
        var queueListH: CGFloat = 0
        var actionH: CGFloat = 108
        if hasQueue {
            let availForAction = max(180, H - curY - 24 - 12 - 96)
            let maxRows = max(1, min(3, Int(floor((availForAction - 144) / QueueListView.rowStepHeight))))
            visQueueRows = min(downloadQueue.count, maxRows)
            queueListH = CGFloat(visQueueRows) * QueueListView.rowStepHeight - 2
            actionH = 106 + 34 + queueListH + 8
        }

        actionCard.frame = NSRect(x: padX, y: curY, width: cardW, height: actionH)
        statusLabel.frame = NSRect(x: 18, y: 12, width: inW - 72, height: 18)
        percentLabel.frame = NSRect(x: 18 + inW - 68, y: 12, width: 68, height: 18)
        progressBar.frame = NSRect(x: 18, y: 34, width: inW, height: 14)

        let dlW = downloadBtn.measureWidth(minWidth: 162)
        let aqW = addQueueBtn.measureWidth(minWidth: 142)
        let cnW = cancelBtn.measureWidth(minWidth: 94)
        let opW = openFolderBtn.measureWidth(minWidth: 126)
        let upW = updateBtn.measureWidth(minWidth: 148)
        downloadBtn.frame = NSRect(x: 18, y: 56, width: dlW, height: 38)
        addQueueBtn.frame = NSRect(x: downloadBtn.frame.maxX + 8, y: 56, width: aqW, height: 38)
        cancelBtn.frame = NSRect(x: addQueueBtn.frame.maxX + 8, y: 56, width: cnW, height: 38)
        openFolderBtn.frame = NSRect(x: cancelBtn.frame.maxX + 8, y: 56, width: opW, height: 38)
        updateBtn.frame = NSRect(x: 18 + inW - upW, y: 56, width: upW, height: 38)

        if hasQueue {
            queueDivider.frame = NSRect(x: 18, y: 100, width: inW, height: 10)
            let cqW = clearQueueBtn.measureWidth(minWidth: 96)
            queueTitle.frame = NSRect(x: 18, y: 113, width: max(180, inW - cqW - 12), height: 17)
            clearQueueBtn.frame = NSRect(x: 18 + inW - cqW, y: 110, width: cqW, height: 22)
            queueListView.frame = NSRect(x: 18, y: 136, width: inW, height: queueListH)
        }
        curY += actionH + 8

        // Log card + Footer
        let footerH: CGFloat = 24
        let logH = max(92, H - curY - footerH - 12)
        logCard.frame = NSRect(x: padX, y: curY, width: cardW, height: logH)
        logTitle.frame = NSRect(x: 18, y: 12, width: 260, height: 18)
        let cpW = copyLogBtn.measureWidth(minWidth: 96)
        copyLogBtn.frame = NSRect(x: 18 + inW - cpW, y: 9, width: cpW, height: 24)
        logWell.frame = NSRect(x: 18, y: 36, width: inW, height: max(46, logH - 48))
        logScroll.frame = NSRect(x: 10, y: 8, width: max(40, logWell.bounds.width - 18), height: max(26, logWell.bounds.height - 16))
        logTextView.frame = NSRect(x: 0, y: 0, width: max(40, logScroll.bounds.width - 14), height: max(26, logScroll.bounds.height))
        logTextView.textContainer?.containerSize = NSSize(width: max(40, logScroll.bounds.width - 14), height: .greatestFiniteMagnitude)
        curY += logH + 4

        footerLeft.frame = NSRect(x: padX + 2, y: curY, width: cardW * 0.58, height: 18)
        footerRight.frame = NSRect(x: padX + cardW * 0.58, y: curY, width: cardW * 0.42 - 2, height: 18)
    }

    private func chooseFolder() {
        if let picked = pickFolderModal(initialPath: folderBox.text), !picked.isEmpty {
            folderBox.text = picked
            queueListView.setItems(downloadQueue, defaultFolder: currentMainFolderPath())
            if persistSettings { saveSettings() }
        }
    }

    private func openFolder() {
        if let f = lastSavedFile, FileManager.default.fileExists(atPath: f) {
            NSWorkspace.shared.activateFileViewerSelecting([URL(fileURLWithPath: f)])
            return
        }
        let dir = currentMainFolderPath()
        try? FileManager.default.createDirectory(atPath: dir, withIntermediateDirectories: true)
        NSWorkspace.shared.open(URL(fileURLWithPath: dir))
    }

    private func appendLog(_ text: String) {
        if text.trimmingCharacters(in: .whitespacesAndNewlines).isEmpty { return }
        DispatchQueue.main.async { [weak self] in
            guard let self = self else { return }
            if !self.hasLogActivity {
                self.hasLogActivity = true
                self.logTextView.string = ""
            }
            self.logTextView.string += text + "\n"
            self.logTextView.scrollToEndOfDocument(nil)
        }
    }

    private func setEngineUpdateLock(_ locked: Bool) {
        isUpdatingEngine = locked
        downloadBtn.isEnabled = !locked
        addQueueBtn.isEnabled = !locked
        updateBtn.isEnabled = !locked
        qualityBox.isEnabled = !locked
        formatBox.isEnabled = !locked
        languageBox.isEnabled = !locked
        channelScopeBox.isEnabled = !locked
        replaceTitlePill.isEnabled = !locked
        customNameBox.isEditable = !locked
        folderBox.isEditable = !locked
        browseBtn.isEnabled = !locked
        defaultFolderBtn.isEnabled = !locked
        addLinkBtn.isEnabled = !locked
        for r in linkRows { r.setEditable(!locked) }
        cancelBtn.isEnabled = locked
        syncToggles()
        if !locked { refreshLinksSummary() }
    }

    private func startOrResumeQueue() {
        guard !isUpdatingEngine else { return }
        if activeQueueToken != nil {
            if linkRows.contains(where: { !$0.input.text.trimmingCharacters(in: .whitespacesAndNewlines).isEmpty }) {
                enqueueFromAllRowsWithFeedback()
            }
            return
        }

        if linkRows.contains(where: { !$0.input.text.trimmingCharacters(in: .whitespacesAndNewlines).isEmpty }) {
            let added = enqueueRowsFromInputs()
            if added.isEmpty && !downloadQueue.contains(where: { $0.state == .pending || $0.state == .failed }) {
                showWarning(Loc.t("err.no_valid_urls"))
                return
            }
        }

        if !downloadQueue.contains(where: { $0.state == .pending }) {
            let failedItems = downloadQueue.filter { $0.state == .failed }
            if !failedItems.isEmpty {
                for item in failedItems {
                    item.state = .pending
                    item.errorText = ""
                    item.progressPercent = -1
                }
                saveQueueState()
                syncQueueState()
            } else {
                showWarning(Loc.t("err.need_url"))
                return
            }
        }

        folderBox.text = currentMainFolderPath()
        if persistSettings { saveSettings() }
        processQueue()
    }

    private static func isRateLimitErrorMessage(_ text: String) -> Bool {
        let lower = text.lowercased()
        return lower.contains("http error 429") ||
            lower.contains("too many requests") ||
            lower.contains("confirm you're not a bot") ||
            lower.contains("confirm you\u{2019}re not a bot")
    }

    private static func friendlyError(_ message: String) -> String {
        let lower = message.lowercased()
        if lower.contains("http error 429") || lower.contains("too many requests") {
            return Loc.t("err.rate_limited") + "\n\n" + message
        }
        if lower.contains("members-only") || lower.contains("join this channel") {
            return Loc.f("err.members_only", message)
        }
        if lower.contains("sign in") || lower.contains("not a bot") {
            return Loc.f("err.sign_in", message)
        }
        return message
    }

    private func processQueue() {
        guard activeQueueToken == nil else { return }
        let masterToken = CancellationToken()
        activeQueueToken = masterToken
        hasLogActivity = true

        progressBar.barStart = Theme.primaryTop
        progressBar.barEnd = Theme.accent
        progressBar.value = 0
        progressBar.isIndeterminate = true
        statusLabel.textColor = Theme.accent
        percentLabel.stringValue = "…"
        downloadBtn.isEnabled = false
        updateBtn.isEnabled = false
        cancelBtn.isEnabled = true
        syncQueueState()

        let df = DateFormatter()
        df.dateFormat = "yyyy-MM-dd HH:mm:ss"
        appendLog(Loc.f("log.start", df.string(from: Date())))

        DispatchQueue.global(qos: .userInitiated).async { [weak self] in
            guard let self = self else { return }
            var completedCount = 0
            var failedCount = 0
            var abortedAll = false
            var rateLimitPaused = false
            var consecutiveRateLimits = 0
            var recentRateLimited: [QueuedDownloadItem] = []

            while !masterToken.isCancelled {
                var nextItem: QueuedDownloadItem?
                DispatchQueue.main.sync {
                    nextItem = self.downloadQueue.first(where: { $0.state == .pending })
                    if let n = nextItem {
                        n.state = .downloading
                        n.progressPercent = -1
                        self.saveQueueState()
                        self.syncQueueState()
                    }
                }
                guard let current = nextItem else { break }

                var reqSnapshot: DownloadRequest!
                let itemToken = CancellationToken()
                DispatchQueue.main.sync {
                    self.currentItemToken = itemToken
                    reqSnapshot = DownloadRequest(
                        urls: [current.url],
                        folder: current.folder,
                        height: current.effectiveHeight,
                        format: current.effectiveFormat,
                        noAudio: current.effectiveNoAudio,
                        forResolve: current.forResolve,
                        compression: current.effectiveCompression,
                        channelScope: current.channelScope,
                        customName: current.customName,
                        replaceTitle: current.replaceTitle
                    )
                }

                let engine = DownloadEngine(log: { [weak self] in self?.appendLog($0) }, progress: { [weak self] msg, pct in
                    DispatchQueue.main.async {
                        guard let self = self else { return }
                        current.progressPercent = pct
                        self.queueListView.needsDisplay = true
                        let waitingNow = self.downloadQueue.filter { $0.state == .pending }.count
                        let prefix = waitingNow > 0 ? "[\(waitingNow) queued] " : ""
                        self.statusLabel.stringValue = prefix + msg
                        if pct >= 0 {
                            self.progressBar.isIndeterminate = false
                            self.progressBar.value = pct
                            self.percentLabel.stringValue = "\(pct)%"
                        } else {
                            self.progressBar.isIndeterminate = true
                            self.percentLabel.stringValue = "…"
                        }
                    }
                })

                do {
                    let res = try engine.download(reqSnapshot, token: itemToken)
                    DispatchQueue.main.sync {
                        self.lastSavedFile = res.lastFile
                        completedCount += 1
                        consecutiveRateLimits = 0
                        recentRateLimited.removeAll()
                        // Auto-remove finished items so only unfinished / failed items stay in the queue
                        self.downloadQueue.removeAll { $0 === current }
                        self.currentItemToken = nil
                        self.saveQueueState()
                        self.syncQueueState()
                    }
                } catch is CancellationError {
                    DispatchQueue.main.sync {
                        if masterToken.isCancelled {
                            current.state = .pending
                            current.progressPercent = -1
                            abortedAll = true
                        } else {
                            self.downloadQueue.removeAll { $0 === current }
                        }
                        self.currentItemToken = nil
                        self.saveQueueState()
                        self.syncQueueState()
                    }
                    if abortedAll { break }
                } catch {
                    let rawErr = error.localizedDescription
                    let friendly = Self.friendlyError(rawErr)
                    var shouldBreak = false
                    DispatchQueue.main.sync {
                        current.state = .failed
                        current.errorText = friendly
                        failedCount += 1
                        self.currentItemToken = nil
                        self.appendLog(Loc.t("log.error_prefix") + friendly)
                        if Self.isRateLimitErrorMessage(rawErr) {
                            consecutiveRateLimits += 1
                            recentRateLimited.append(current)
                            if consecutiveRateLimits >= 3 {
                                for rl in recentRateLimited {
                                    rl.state = .pending
                                    rl.errorText = ""
                                    rl.progressPercent = -1
                                }
                                failedCount = max(0, failedCount - recentRateLimited.count)
                                recentRateLimited.removeAll()
                                rateLimitPaused = true
                                shouldBreak = true
                            }
                        } else {
                            consecutiveRateLimits = 0
                            recentRateLimited.removeAll()
                        }
                        self.saveQueueState()
                        self.syncQueueState()
                    }
                    if shouldBreak { break }
                }
            }

            DispatchQueue.main.async {
                self.activeQueueToken = nil
                self.currentItemToken = nil
                self.downloadBtn.isEnabled = true
                self.updateBtn.isEnabled = true
                self.cancelBtn.isEnabled = false
                self.syncQueueState()

                if abortedAll {
                    self.progressBar.isIndeterminate = false
                    self.progressBar.value = 0
                    self.statusLabel.stringValue = Loc.t("status.cancelled")
                    self.statusLabel.textColor = Theme.textSecondary
                    self.percentLabel.stringValue = ""
                    self.appendLog(Loc.t("log.cancelled"))
                } else if rateLimitPaused {
                    let rlMsg = Loc.t("err.rate_limited")
                    self.appendLog(Loc.t("log.error_prefix") + rlMsg)
                    self.progressBar.isIndeterminate = false
                    self.progressBar.barStart = Theme.warnText
                    self.progressBar.barEnd = Theme.warnText
                    self.statusLabel.stringValue = Loc.t("status.rate_limited")
                    self.statusLabel.textColor = Theme.warnText
                    self.percentLabel.stringValue = ""
                    self.showWarning(rlMsg)
                } else if completedCount > 0 {
                    let clean = (failedCount == 0)
                    self.progressBar.isIndeterminate = false
                    self.progressBar.barStart = clean ? Theme.rgb(16, 185, 129) : Theme.warnText
                    self.progressBar.barEnd = clean ? Theme.successText : Theme.warnText
                    self.progressBar.value = 100
                    self.statusLabel.stringValue = Loc.f("eng.done_summary", Loc.fileCountLabel(completedCount)) +
                        (failedCount > 0 ? Loc.f("eng.skipped_suffix", failedCount) : "")
                    self.statusLabel.textColor = clean ? Theme.successText : Theme.warnText
                    self.percentLabel.stringValue = "100%"
                    self.percentLabel.textColor = clean ? Theme.successText : Theme.warnText
                } else if failedCount > 0 {
                    self.progressBar.isIndeterminate = false
                    self.progressBar.barStart = Theme.dangerText
                    self.progressBar.barEnd = Theme.dangerText
                    self.statusLabel.stringValue = Loc.t("status.error")
                    self.statusLabel.textColor = Theme.dangerText
                    self.percentLabel.stringValue = ""
                }
            }
        }
    }

    private func runEngineUpdate() {
        guard activeQueueToken == nil && !isUpdatingEngine else { return }
        let token = CancellationToken()
        activeQueueToken = token
        setEngineUpdateLock(true)
        progressBar.isIndeterminate = true
        statusLabel.stringValue = Loc.t("eng.updating")

        DispatchQueue.global(qos: .userInitiated).async { [weak self] in
            guard let self = self else { return }
            let engine = DownloadEngine(log: { [weak self] in self?.appendLog($0) }, progress: { _, _ in })
            do {
                try engine.updateEngine(token: token)
                let info = engine.checkUpdateStatus(token: CancellationToken())
                DispatchQueue.main.async {
                    self.engineUpdate = EngineUpdateInfo(state: .upToDate, localVersion: info.localVersion, remoteVersion: info.localVersion)
                    self.progressBar.isIndeterminate = false
                    self.progressBar.value = 100
                    self.statusLabel.stringValue = Loc.t("eng.updated")
                    self.statusLabel.textColor = Theme.successText
                    self.appendLog(Loc.t("log.update_done"))
                    self.activeQueueToken = nil
                    self.setEngineUpdateLock(false)
                    self.refreshUpdateButton()
                    self.layoutUI()
                }
            } catch {
                DispatchQueue.main.async {
                    self.progressBar.isIndeterminate = false
                    self.statusLabel.stringValue = Loc.t("status.error")
                    self.statusLabel.textColor = Theme.dangerText
                    self.appendLog(Loc.t("log.error_prefix") + error.localizedDescription)
                    self.activeQueueToken = nil
                    self.setEngineUpdateLock(false)
                }
            }
        }
    }

    private func cancelWork() {
        guard let master = activeQueueToken else { return }
        cancelBtn.isEnabled = false
        statusLabel.stringValue = Loc.t("status.cancelling")
        master.cancel()
        currentItemToken?.cancel()
    }

    private func currentSettings() -> AppSettings {
        AppSettings(
            folder: folderBox.text,
            quality: qualityBox.selectedIndex,
            format: savedVideoFormat.rawValue,
            audioFormat: savedAudioFormat.rawValue,
            noAudio: savedNoAudio,
            forResolve: savedForResolve,
            compressEnabled: savedCompressEnabled,
            compressMode: savedCompressMode.rawValue,
            channelScope: savedChannelScope.rawValue,
            customName: customNameBox.text,
            replaceTitle: replaceTitlePill.isChecked,
            language: Loc.currentCode,
            version: 8
        )
    }

    private func saveSettings() {
        if let data = try? JSONEncoder().encode(currentSettings()) {
            try? data.write(to: settingsURL, options: .atomic)
        }
    }

    private func loadSettings() {
        guard let data = try? Data(contentsOf: settingsURL),
              let decoded = try? JSONDecoder().decode(AppSettings.self, from: data) else {
            applySettings(AppSettings())
            return
        }
        applySettings(decoded)
    }

    static func stateToInt(_ st: QueueItemState) -> Int {
        switch st {
        case .pending: return 0
        case .downloading: return 1
        case .completed: return 2
        case .failed: return 3
        case .cancelled: return 4
        }
    }

    static func intToRestoredState(_ raw: Int) -> QueueItemState {
        switch raw {
        case 2: return .completed
        case 3: return .failed
        case 4: return .cancelled
        default: return .pending // Both pending (0) and interrupted downloading (1) resume as pending
        }
    }

    static func serializeQueueEntries(_ list: [QueuedDownloadItem]) throws -> Data {
        let entries: [SavedQueueEntry] = list.compactMap { q in
            let u = q.url.trimmingCharacters(in: .whitespacesAndNewlines)
            if u.isEmpty || q.state == .completed || q.state == .cancelled { return nil }
            return SavedQueueEntry(
                id: q.id.isEmpty ? UUID().uuidString : q.id,
                url: u,
                displayTitle: q.displayTitle,
                folder: q.folder,
                qualityIndex: q.qualityIndex,
                videoFormat: q.videoFormat.rawValue,
                audioFormat: q.audioFormat.rawValue,
                noAudio: q.noAudio,
                forResolve: q.forResolve,
                compression: q.compression.rawValue,
                channelScope: q.channelScope.rawValue,
                customName: q.customName,
                replaceTitle: q.replaceTitle,
                state: stateToInt(q.state),
                savedFile: q.savedFile,
                errorText: q.errorText
            )
        }
        return try JSONEncoder().encode(entries)
    }

    static func deserializeQueueEntries(_ data: Data, fallbackFolder: String) throws -> [QueuedDownloadItem] {
        let entries = try JSONDecoder().decode([SavedQueueEntry].self, from: data)
        var out: [QueuedDownloadItem] = []
        for e in entries {
            let u = URLParser.normalizeBilibiliUrlString(e.url.trimmingCharacters(in: .whitespacesAndNewlines))
            if u.isEmpty || e.state == 2 || e.state == 4 { continue }
            let st: QueueItemState = (e.state == 3) ? .failed : .pending
            let item = QueuedDownloadItem(
                id: e.id.isEmpty ? UUID().uuidString : e.id,
                url: u,
                displayTitle: e.displayTitle,
                folder: e.folder.isEmpty ? fallbackFolder : e.folder,
                qualityIndex: max(0, min(4, e.qualityIndex)),
                videoFormat: ExportFormat(rawValue: e.videoFormat) ?? .mp4H264,
                audioFormat: ExportFormat(rawValue: e.audioFormat) ?? .mp3,
                noAudio: e.noAudio,
                forResolve: e.forResolve,
                compression: CompressionMode(rawValue: e.compression) ?? .none,
                channelScope: ChannelTabScope(rawValue: max(0, min(3, e.channelScope))) ?? .videosOnly,
                customName: e.customName,
                replaceTitle: e.replaceTitle,
                state: st
            )
            item.progressPercent = -1
            item.savedFile = e.savedFile
            item.errorText = e.errorText
            out.append(item)
        }
        return out
    }

    private func saveQueueState() {
        guard persistSettings else { return }
        if let data = try? Self.serializeQueueEntries(downloadQueue) {
            try? data.write(to: queueURL, options: .atomic)
        }
    }

    private func loadQueueState() {
        guard persistSettings,
              let data = try? Data(contentsOf: queueURL),
              let restored = try? Self.deserializeQueueEntries(data, fallbackFolder: ToolPaths.defaultDownloadsDir) else {
            return
        }
        let rawCount = ((try? JSONDecoder().decode([SavedQueueEntry].self, from: data))?.count) ?? restored.count
        downloadQueue = restored
        if restored.count != rawCount { saveQueueState() }
        let missing = restored.filter { $0.displayTitle.isEmpty }.prefix(16).map {
            PreviewService.placeholder(for: $0.url, channelScope: $0.channelScope)
        }
        if !missing.isEmpty {
            PreviewService.fetchBatch(Array(missing), forceBulkLightMode: true) { [weak self] in
                self?.syncQueueTitlesFromPreviews()
            }
        }
    }

    func applySettings(_ s: AppSettings) {
        folderBox.text = s.folder.isEmpty ? ToolPaths.defaultDownloadsDir : s.folder
        savedVideoFormat = ExportFormat(rawValue: s.format) ?? .mp4H264
        savedAudioFormat = ExportFormat(rawValue: s.audioFormat) ?? .mp3
        savedNoAudio = s.noAudio
        savedForResolve = s.forResolve
        savedCompressEnabled = s.version >= 8 ? s.compressEnabled : false
        let parsedCmp = CompressionMode(rawValue: s.compressMode) ?? .balanced
        savedCompressMode = (parsedCmp == .none) ? .balanced : parsedCmp
        savedChannelScope = ChannelTabScope(rawValue: max(0, min(3, s.channelScope))) ?? .videosOnly
        customNameBox.text = (s.version < 7 && s.customName == "downloaded") ? "" : s.customName
        replaceTitlePill.isChecked = s.replaceTitle
        qualityBox.selectedIndex = max(0, min(4, s.quality))
        setLanguageByCode(s.language, save: false)
    }

    // MARK: - Automated Regression Test & Preview Renderer

    func loadPreviewSample(folderDisplay: String?) {
        detectedGpu = .appleVideoToolbox
        gpuDetected = true
        engineUpdate = EngineUpdateInfo(state: .upToDate, localVersion: "2026.12.15", remoteVersion: "2026.12.15")
        refreshUpdateButton()
        savedCompressEnabled = true
        savedCompressMode = .balanced
        compressPill.isChecked = true
        compressPresetBox.selectedIndex = 1
        syncToggles()

        let baseDisp = (folderDisplay?.isEmpty == false) ? folderDisplay! : "~/Downloads/YTDownload"
        folderBox.text = baseDisp
        linkRows[0].input.text = "https://www.youtube.com/watch?v=LXb3EKWsInQhttps://youtu.be/jNQXAC9IVRw"
        let secondRow = addLinkRow("https://www.youtube.com/@jawed", focus: false)
        secondRow.customQualityIndex = 0
        secondRow.customFolder = "~/Downloads/B-Roll_4K"
        secondRow.refreshOverrideVisuals()
        refreshLinksSummary()

        downloadQueue = [
            QueuedDownloadItem(
                id: "demo-1", url: "https://www.youtube.com/watch?v=LXb3EKWsInQ",
                displayTitle: "COSTA RICA IN 4K 60fps HDR (ULTRA HD)", folder: baseDisp,
                qualityIndex: 1, videoFormat: .mp4H264, audioFormat: .mp3,
                noAudio: true, forResolve: true, compression: .balanced, channelScope: .videosOnly,
                customName: "", replaceTitle: false, state: .downloading
            ),
            QueuedDownloadItem(
                id: "demo-2", url: "https://www.youtube.com/watch?v=aqz-KE-bpKQ",
                displayTitle: "Big Buck Bunny 60fps 4K — Reference Clip", folder: "~/Downloads/B-Roll_4K",
                qualityIndex: 0, videoFormat: .mp4H264, audioFormat: .mp3,
                noAudio: false, forResolve: true, compression: .balanced, channelScope: .videosOnly,
                customName: "", replaceTitle: false, state: .pending
            )
        ]
        downloadQueue[0].progressPercent = 64
        syncQueueState()
        statusLabel.stringValue = "[1 queued] Video 1 · Downloading 64%  ·  18.4 MiB/s"
        progressBar.isIndeterminate = false
        progressBar.value = 64
        percentLabel.stringValue = "64%"
        percentLabel.textColor = Theme.accent

        // Pre-seed stream metadata fallback for headless CI datacenter IPs
        if activePreviews.count >= 1 {
            if activePreviews[0].durationSeconds == 0 { activePreviews[0].durationSeconds = 314 }
            if activePreviews[0].streams.isEmpty {
                activePreviews[0].setStreams([
                    VideoStreamRes(width: 3840, height: 2160, fps: 60, label: "2160p60"),
                    VideoStreamRes(width: 1920, height: 1080, fps: 60, label: "1080p60")
                ])
            }
        }
        if activePreviews.count >= 2 {
            if activePreviews[1].durationSeconds == 0 { activePreviews[1].durationSeconds = 19 }
            if activePreviews[1].streams.isEmpty {
                activePreviews[1].setStreams([VideoStreamRes(width: 320, height: 240, fps: 15, label: "240p")])
            }
        }
        if activePreviews.count >= 3 && activePreviews[2].isChannel && activePreviews[2].playlistCount == 0 {
            activePreviews[2].title = "jawed - Videos"
            activePreviews[2].setEntries([
                CachedPlaylistEntry(id: "jNQXAC9IVRw", url: "https://www.youtube.com/watch?v=jNQXAC9IVRw", title: "Me at the zoo", durationSeconds: 19, isUnavailablePlaceholder: false)
            ])
        }
        updatePreviewContext()
        layoutUI()
    }

    var allPreviewsLoaded: Bool {
        !activePreviews.isEmpty && activePreviews.allSatisfy { $0.loaded && !$0.scanning }
    }

    func runUiRegression() throws -> [String: Any] {
        func require(_ cond: Bool, _ msg: String) throws {
            if !cond { throw NSError(domain: "YTDownloadTest", code: 1, userInfo: [NSLocalizedDescriptionKey: msg]) }
        }

        // 1. URL extraction + Channel scope default ("Videos only")
        let p1 = URLParser.extractUrls("https://youtu.be/dQw4w9WgXcQhttps://www.youtube.com/watch?v=jNQXAC9IVRw&t=12shttps://www.youtube.com/@BlenderOfficial")
        try require(p1.urls.count == 3 && p1.playlistCount == 1, "Glued video and channel URLs split cleanly")
        let p2 = URLParser.extractUrls("дивисьhttps://youtu.be/dQw4w9WgXcQкрутевідео")
        try require(p2.urls.count == 1 && p2.urls[0] == "https://youtu.be/dQw4w9WgXcQ", "Glued Cyrillic stripped")
        let bili = URLParser.extractUrls("https://www.bilibili.com/en/video/BV1to1VY3E39/?spm_id_from=333.1387.collection.video_card.click&p=2")
        try require(bili.urls.count == 1 && bili.urls[0] == "https://www.bilibili.com/video/BV1to1VY3E39?p=2", "Bilibili international /en/video/ normalizes cleanly")
        let vimParsed = URLParser.tryExtractVimeoVideoId(URL(string: "https://vimeo.com/266717949/ab12cd34")!)
        try require(vimParsed?.videoId == "266717949" && vimParsed?.hash == "ab12cd34" &&
            URLParser.buildFallbackVimeoPlayerUrl(videoId: "266717949", hash: "ab12cd34") == "https://player.vimeo.com/video/266717949?h=ab12cd34&app_id=122963",
            "Vimeo public and unlisted URLs map to authenticated player.vimeo.com endpoint")
        let chUrl = URL(string: "https://www.youtube.com/@BlenderOfficial")!
        try require(URLParser.applyChannelTabScope(chUrl, scope: .videosOnly) == "https://www.youtube.com/@BlenderOfficial/videos", "Channel default scope targets /videos")
        try require(channelScopeBox.selectedIndex == 0 && !compressPill.isChecked, "Startup defaults: Videos only + Compress off")

        // 2. StreamingData JSON + pixel resolution + size estimator
        let sampleHtml = """
        var ytInitialPlayerResponse = {"streamingData":{"adaptiveFormats":[
          {"itag":315,"width":3840,"height":2160,"initRange":{"start":"0","end":"228"},"fps":60,"qualityLabel":"2160p60","approxDurationMs":"313779"},
          {"itag":299,"width":1920,"height":1080,"initRange":{"start":"0","end":"740"},"fps":60,"qualityLabel":"1080p60","approxDurationMs":"313779"}
        ]},"videoDetails":{"lengthSeconds":"314"}};
        """
        let item = LinkPreviewItem(url: "https://youtu.be/LXb3EKWsInQ", scopedUrl: "https://youtu.be/LXb3EKWsInQ", title: "Test", subtitle: "Channel", isPlaylist: false, isChannel: false)
        PreviewService.parseYouTubeWatchHtml(item, html: sampleHtml)
        try require(item.durationSeconds == 314 && item.effectiveQualityLabel(heightCap: 0, audioMode: false) == "3840×2160", "4K pixel resolution")
        try require(item.effectiveQualityLabel(heightCap: 0, audioMode: false, compression: .aiVision480p) == "854×480", "AI Vision 480p scales resolution")

        // 3. FFmpeg conversion & GPU/CPU compression pipeline
        let media4k = MediaProbe(hasVideo: true, hasAudio: true, videoCodec: "vp9", audioCodec: "opus", width: 3840, height: 2160, fps: "60", duration: 120, isHdr: false)
        let sameResArgs = try DownloadEngine.conversionArguments(
            source: "in.mkv", destination: "out.mp4", format: .mp4H264, noAudio: false, forResolve: false,
            compression: .balanced, gpu: .appleVideoToolbox, media: media4k, hasZscale: false
        )
        try require(sameResArgs.contains("h264_videotoolbox") && !sameResArgs.contains(where: { $0.contains("min(") }), "Same-res compression keeps 4K without downscaling")

        let aiArgs = try DownloadEngine.conversionArguments(
            source: "in.mkv", destination: "out.mp4", format: .mp4Hevc, noAudio: false, forResolve: false,
            compression: .aiVision480p, gpu: .none, media: media4k, hasZscale: false
        )
        try require(aiArgs.contains("libx265") && aiArgs.contains("4") && aiArgs.contains(where: { $0.contains("min(480,") }) &&
            aiArgs.contains("-aac_coder") && aiArgs.contains("fast") && aiArgs.contains("48000"),
            "AI Vision 480p caps FPS/resolution and enforces fast 48 kHz AAC encoder")

        // 4. Settings v8 serialization round-trip
        savedCompressEnabled = true
        savedCompressMode = .strong
        savedChannelScope = .shortsOnly
        let data = try JSONEncoder().encode(currentSettings())
        let decoded = try JSONDecoder().decode(AppSettings.self, from: data)
        savedCompressEnabled = false
        savedCompressMode = .balanced
        savedChannelScope = .videosOnly
        applySettings(decoded)
        try require(savedCompressEnabled && savedCompressMode == .strong && savedChannelScope == .shortsOnly, "AppSettings v8 round-trip preserves compression and channel scope")

        // 5. Live download queue per-link folder & quality isolation
        clearAllLinks()
        let dirA = "/tmp/QueueA"
        let dirB = "/tmp/QueueB"
        linkRows[0].input.text = "https://www.youtube.com/watch?v=jNQXAC9IVRw"
        linkRows[0].customQualityIndex = 0 // 4K
        linkRows[0].customFolder = dirA
        let r2 = addLinkRow("https://www.youtube.com/watch?v=LXb3EKWsInQ", focus: false)
        r2.customQualityIndex = 4 // Audio only
        r2.customFolder = dirB
        let queued = enqueueRowsFromInputs()
        try require(
            queued.count == 2 &&
            queued[0].folder == dirA && queued[0].effectiveHeight == 0 && queued[0].effectiveFormat == .mp4H264 &&
            queued[1].folder == dirB && queued[1].qualityIndex == 4 && queued[1].effectiveFormat == .mp3 &&
            linkRows.count == 1 && linkRows[0].input.text.isEmpty,
            "Queue isolates per-link custom folder and custom quality (4K video + MP3 audio)"
        )

        queued[0].state = .downloading
        queued[0].displayTitle = "Test Crash Recovery"
        let qData = try Self.serializeQueueEntries(queued)
        let restoredQ = try Self.deserializeQueueEntries(qData, fallbackFolder: ToolPaths.defaultDownloadsDir)
        try require(
            restoredQ.count == 2 &&
            restoredQ[0].state == .pending &&
            restoredQ[0].displayTitle == "Test Crash Recovery" &&
            restoredQ[0].folder == dirA &&
            restoredQ[1].qualityIndex == 4 && restoredQ[1].folder == dirB,
            "Queue persistence restores interrupted Downloading items as Pending without data loss"
        )

        // 6. Auto-prune Completed & Cancelled entries while preserving Pending/Failed + nightly version comparison
        let legacyEntries = [
            SavedQueueEntry(id: "d1", url: "https://youtu.be/dQw4w9WgXcQ", displayTitle: "Done", folder: dirA, qualityIndex: 1, videoFormat: 0, audioFormat: 6, noAudio: true, forResolve: true, compression: 0, channelScope: 0, customName: "", replaceTitle: false, state: 2, savedFile: nil, errorText: ""),
            SavedQueueEntry(id: "s1", url: "https://youtu.be/jNQXAC9IVRw", displayTitle: "Skip", folder: dirA, qualityIndex: 1, videoFormat: 0, audioFormat: 6, noAudio: true, forResolve: true, compression: 0, channelScope: 0, customName: "", replaceTitle: false, state: 4, savedFile: nil, errorText: ""),
            SavedQueueEntry(id: "f1", url: "https://youtu.be/LXb3EKWsInQ", displayTitle: "Fail", folder: dirB, qualityIndex: 1, videoFormat: 0, audioFormat: 6, noAudio: true, forResolve: true, compression: 0, channelScope: 0, customName: "", replaceTitle: false, state: 3, savedFile: nil, errorText: "HTTP Error 429"),
            SavedQueueEntry(id: "w1", url: "https://vimeo.com/266717949", displayTitle: "Wait", folder: dirB, qualityIndex: 1, videoFormat: 0, audioFormat: 6, noAudio: true, forResolve: true, compression: 0, channelScope: 0, customName: "", replaceTitle: false, state: 0, savedFile: nil, errorText: "")
        ]
        let legacyData = try JSONEncoder().encode(legacyEntries)
        let prunedQ = try Self.deserializeQueueEntries(legacyData, fallbackFolder: ToolPaths.defaultDownloadsDir)
        try require(
            prunedQ.count == 2 &&
            prunedQ[0].state == .failed && prunedQ[0].errorText == "HTTP Error 429" &&
            prunedQ[1].state == .pending &&
            DownloadEngine.compareYtDlpVersions("2026.12.22.232701", "2026.12.12") > 0 &&
            DownloadEngine.compareYtDlpVersions("2026.12.22.232701", "2026.12.22.232701") == 0,
            "Legacy Completed/Cancelled queue rows auto-prune while Pending/Failed persist and nightly versions compare accurately"
        )

        return ["CoreChecksPassed": 7]
    }
}

private func buildMainMenu() -> NSMenu {
    let mainMenu = NSMenu()

    let appItem = NSMenuItem()
    mainMenu.addItem(appItem)
    let appMenu = NSMenu()
    appMenu.addItem(withTitle: "Quit YTDownload", action: #selector(NSApplication.terminate(_:)), keyEquivalent: "q")
    appItem.submenu = appMenu

    let editItem = NSMenuItem()
    mainMenu.addItem(editItem)
    let editMenu = NSMenu(title: "Edit")
    editMenu.addItem(withTitle: "Undo", action: Selector(("undo:")), keyEquivalent: "z")
    editMenu.addItem(withTitle: "Redo", action: Selector(("redo:")), keyEquivalent: "Z")
    editMenu.addItem(.separator())
    editMenu.addItem(withTitle: "Cut", action: #selector(NSText.cut(_:)), keyEquivalent: "x")
    editMenu.addItem(withTitle: "Copy", action: #selector(NSText.copy(_:)), keyEquivalent: "c")
    editMenu.addItem(withTitle: "Paste", action: #selector(NSText.paste(_:)), keyEquivalent: "v")
    editMenu.addItem(withTitle: "Select All", action: #selector(NSText.selectAll(_:)), keyEquivalent: "a")
    editItem.submenu = editMenu

    return mainMenu
}

final class AppDelegate: NSObject, NSApplicationDelegate {
    var controller: MainWindowController?

    func applicationDidFinishLaunching(_ notification: Notification) {
        let autoStart = CommandLine.arguments.contains("--autostart-queue")
        let controller = MainWindowController(persistSettings: true, autoStartQueue: autoStart)
        self.controller = controller
        controller.window.makeKeyAndOrderFront(nil)
        NSApp.activate(ignoringOtherApps: true)
        controller.beginBackgroundChecks()
    }

    func applicationShouldTerminateAfterLastWindowClosed(_ sender: NSApplication) -> Bool {
        true
    }
}

let args = Array(CommandLine.arguments.dropFirst())
let app = NSApplication.shared
app.setActivationPolicy(.regular)
app.appearance = NSAppearance(named: .darkAqua)
app.mainMenu = buildMainMenu()

if args.count >= 2 && args[0] == "--ui-test" {
    let reportPath = args[1]
    let ctrl = MainWindowController(persistSettings: false)
    ctrl.layoutUI()
    do {
        let checks = try ctrl.runUiRegression()
        let data = try JSONSerialization.data(withJSONObject: ["Success": true, "Checks": checks, "Errors": []], options: [.prettyPrinted])
        try data.write(to: URL(fileURLWithPath: reportPath))
        exit(0)
    } catch {
        let errJson: [String: Any] = ["Success": false, "Errors": [error.localizedDescription]]
        if let data = try? JSONSerialization.data(withJSONObject: errJson, options: [.prettyPrinted]) {
            try? data.write(to: URL(fileURLWithPath: reportPath))
        }
        fputs("UI test failed: \(error.localizedDescription)\n", stderr)
        exit(1)
    }
} else if args.count >= 2 && args[0] == "--render-preview" {
    let outPath = args[1]
    let lang = args.count >= 3 ? args[2] : "en"
    let folderDisp = args.count >= 4 ? args[3] : "~/Downloads/YTDownload"

    let ctrl = MainWindowController(persistSettings: false)
    ctrl.setLanguageByCode(lang, save: false)
    ctrl.loadPreviewSample(folderDisplay: folderDisp)

    let deadline = Date().addingTimeInterval(7.5)
    while Date() < deadline {
        RunLoop.current.run(mode: .default, before: Date().addingTimeInterval(0.05))
        if ctrl.allPreviewsLoaded { break }
    }
    RunLoop.current.run(mode: .default, before: Date().addingTimeInterval(0.1))

    ctrl.updateEstimatedSizeSummary()
    ctrl.window.makeFirstResponder(nil)
    ctrl.layoutUI()
    ctrl.root.layoutSubtreeIfNeeded()

    let bounds = ctrl.root.bounds
    guard let rep = ctrl.root.bitmapImageRepForCachingDisplay(in: bounds) else {
        fputs("Failed to allocate bitmapImageRep\n", stderr)
        exit(1)
    }
    ctrl.root.cacheDisplay(in: bounds, to: rep)
    guard let png = rep.representation(using: .png, properties: [:]) else {
        fputs("Failed to encode PNG\n", stderr)
        exit(1)
    }
    try png.write(to: URL(fileURLWithPath: outPath))
    exit(0)
} else {
    let delegate = AppDelegate()
    app.delegate = delegate
    app.run()
}
