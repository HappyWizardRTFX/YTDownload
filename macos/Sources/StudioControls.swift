import Cocoa

enum Theme {
    static func rgb(_ r: CGFloat, _ g: CGFloat, _ b: CGFloat, _ a: CGFloat = 1.0) -> NSColor {
        NSColor(srgbRed: r / 255.0, green: g / 255.0, blue: b / 255.0, alpha: a)
    }

    static let bg = rgb(11, 15, 23)
    static let card = rgb(18, 24, 38)
    static let cardBorder = rgb(32, 43, 64)
    static let divider = rgb(28, 38, 56)
    static let inputBg = rgb(13, 18, 29)
    static let inputDisabledBg = rgb(15, 20, 31)
    static let inputBorder = rgb(37, 50, 74)
    static let inputBorderHover = rgb(62, 84, 122)
    static let inputBorderFocus = rgb(79, 140, 255)

    static let textPrimary = rgb(241, 245, 249)
    static let textSecondary = rgb(148, 163, 184)
    static let textPlaceholder = rgb(124, 141, 166)
    static let textMuted = rgb(100, 116, 139)
    static let textDisabled = rgb(78, 93, 120)

    static let accent = rgb(96, 165, 250)
    static let primaryTop = rgb(59, 130, 246)
    static let primaryBottom = rgb(37, 99, 235)
    static let primaryHoverTop = rgb(96, 165, 250)
    static let primaryHoverBottom = rgb(59, 130, 246)

    static let softAccentBg = rgb(22, 37, 64)
    static let softAccentHover = rgb(30, 50, 86)
    static let softAccentBorder = rgb(44, 74, 124)

    static let secondaryBg = rgb(26, 34, 52)
    static let secondaryHover = rgb(36, 47, 71)
    static let secondaryBorder = rgb(42, 56, 82)
    static let secondaryDisabledBg = rgb(19, 25, 38)
    static let secondaryDisabledBorder = rgb(27, 36, 54)

    static let dangerHoverBg = rgb(62, 29, 41)
    static let dangerHoverBorder = rgb(118, 46, 66)
    static let dangerText = rgb(248, 113, 113)

    static let successBg = rgb(15, 42, 34)
    static let successBorder = rgb(29, 77, 61)
    static let successText = rgb(52, 211, 153)

    static let warnBg = rgb(44, 34, 17)
    static let warnBorder = rgb(92, 66, 24)
    static let warnText = rgb(251, 191, 36)

    static let neutralPillBg = rgb(22, 29, 44)
    static let neutralPillBorder = rgb(36, 48, 70)
}

class FlippedView: NSView {
    override var isFlipped: Bool { true }
}

final class BackgroundView: FlippedView {
    var fillColor: NSColor = Theme.bg { didSet { needsDisplay = true } }
    var onLayout: (() -> Void)?

    override func layout() {
        super.layout()
        onLayout?()
    }

    override func draw(_ dirtyRect: NSRect) {
        fillColor.setFill()
        dirtyRect.fill()
    }
}

final class StudioCardView: FlippedView {
    var cornerRadius: CGFloat = 12
    var fillColor: NSColor = Theme.card
    var borderColor: NSColor = Theme.cardBorder

    override func draw(_ dirtyRect: NSRect) {
        let r = bounds.insetBy(dx: 0.5, dy: 0.5)
        let path = NSBezierPath(roundedRect: r, xRadius: cornerRadius, yRadius: cornerRadius)
        fillColor.setFill()
        path.fill()
        borderColor.setStroke()
        path.lineWidth = 1.0
        path.stroke()
    }
}

final class StudioDivider: FlippedView {
    override func draw(_ dirtyRect: NSRect) {
        Theme.divider.setStroke()
        let path = NSBezierPath()
        let y = floor(bounds.height / 2) + 0.5
        path.move(to: NSPoint(x: 0, y: y))
        path.line(to: NSPoint(x: bounds.width, y: y))
        path.lineWidth = 1.0
        path.stroke()
    }
}

final class AppLogoView: FlippedView {
    override func draw(_ dirtyRect: NSRect) {
        let r = bounds.insetBy(dx: 1, dy: 1)
        let path = NSBezierPath(roundedRect: r, xRadius: 12, yRadius: 12)
        let grad = NSGradient(starting: Theme.rgb(79, 140, 255), ending: Theme.rgb(79, 70, 229))
        grad?.draw(in: path, angle: 45)
        NSColor(white: 1.0, alpha: 0.3).setStroke()
        path.lineWidth = 1.0
        path.stroke()

        let cx = bounds.midX
        NSColor.white.setStroke()
        let p = NSBezierPath()
        p.lineWidth = 1.85
        p.lineCapStyle = .round
        p.lineJoinStyle = .round
        p.move(to: NSPoint(x: cx, y: 14))
        p.line(to: NSPoint(x: cx, y: 25))
        p.move(to: NSPoint(x: cx - 4.2, y: 21))
        p.line(to: NSPoint(x: cx, y: 25.5))
        p.line(to: NSPoint(x: cx + 4.2, y: 21))
        p.move(to: NSPoint(x: cx - 7, y: 29))
        p.line(to: NSPoint(x: cx - 7, y: 32))
        p.line(to: NSPoint(x: cx + 7, y: 32))
        p.line(to: NSPoint(x: cx + 7, y: 29))
        p.stroke()
    }
}

final class PillBadgeView: FlippedView {
    var text: String = "" { didSet { resizeToFit(); needsDisplay = true } }
    var fillColor: NSColor = Theme.neutralPillBg
    var borderColor: NSColor = Theme.neutralPillBorder
    var textColor: NSColor = Theme.textSecondary
    var font: NSFont = .boldSystemFont(ofSize: 11)
    var horizontalPadding: CGFloat = 11

    func setStyle(text: String, fill: NSColor, border: NSColor, textCol: NSColor) {
        self.fillColor = fill
        self.borderColor = border
        self.textColor = textCol
        self.text = text
    }

    func resizeToFit() {
        let attrs: [NSAttributedString.Key: Any] = [.font: font]
        let sz = (text as NSString).size(withAttributes: attrs)
        frame.size.width = max(28, ceil(sz.width) + horizontalPadding * 2 + 4)
    }

    override func draw(_ dirtyRect: NSRect) {
        let r = bounds.insetBy(dx: 0.5, dy: 0.5)
        let rad = r.height / 2
        let path = NSBezierPath(roundedRect: r, xRadius: rad, yRadius: rad)
        fillColor.setFill()
        path.fill()
        borderColor.setStroke()
        path.lineWidth = 1.0
        path.stroke()

        let attrs: [NSAttributedString.Key: Any] = [.font: font, .foregroundColor: textColor]
        let sz = (text as NSString).size(withAttributes: attrs)
        let pt = NSPoint(x: (bounds.width - sz.width) / 2, y: (bounds.height - sz.height) / 2)
        (text as NSString).draw(at: pt, withAttributes: attrs)
    }
}

enum StudioButtonVariant {
    case secondary
    case primary
    case softAccent
    case highContrastAccent
    case highContrastNeutral
    case dangerIcon
    case ghost
}

final class StudioButton: FlippedView {
    var title: String = "" { didSet { needsDisplay = true } }
    var variant: StudioButtonVariant = .secondary { didSet { needsDisplay = true } }
    var font: NSFont = .systemFont(ofSize: 12.5, weight: .medium) { didSet { needsDisplay = true } }
    var cornerRadius: CGFloat = 8
    var drawDownloadIcon = false
    var drawFolderIcon = false
    var drawChevron = false
    var drawCheckWhenMuted = false
    var isEnabled: Bool = true { didSet { needsDisplay = true } }
    var visualMuted: Bool = false { didSet { needsDisplay = true } }
    var onClick: (() -> Void)?

    private var hovered = false
    private var pressed = false
    private var tracking: NSTrackingArea?

    override func updateTrackingAreas() {
        super.updateTrackingAreas()
        if let t = tracking { removeTrackingArea(t) }
        let t = NSTrackingArea(rect: bounds, options: [.mouseEnteredAndExited, .activeAlways, .inVisibleRect], owner: self, userInfo: nil)
        addTrackingArea(t)
        tracking = t
    }

    override func mouseEntered(with event: NSEvent) { hovered = true; needsDisplay = true }
    override func mouseExited(with event: NSEvent) { hovered = false; pressed = false; needsDisplay = true }

    override func mouseDown(with event: NSEvent) {
        guard isEnabled else { return }
        pressed = true
        needsDisplay = true
    }

    override func mouseUp(with event: NSEvent) {
        let wasPressed = pressed
        pressed = false
        needsDisplay = true
        if wasPressed && isEnabled && bounds.contains(convert(event.locationInWindow, from: nil)) {
            onClick?()
        }
    }

    func measureWidth(minWidth: CGFloat) -> CGFloat {
        let sz = (title as NSString).size(withAttributes: [.font: font])
        let extra: CGFloat = (drawDownloadIcon || drawFolderIcon) ? 20 : (visualMuted && drawCheckWhenMuted ? 16 : 0)
        return max(minWidth, ceil(sz.width) + 28 + extra)
    }

    override func draw(_ dirtyRect: NSRect) {
        let r = bounds.insetBy(dx: 0.5, dy: 0.5)
        let path = NSBezierPath(roundedRect: r, xRadius: cornerRadius, yRadius: cornerRadius)
        var textCol = Theme.textPrimary

        if !isEnabled {
            if variant != .ghost {
                Theme.secondaryDisabledBg.setFill()
                path.fill()
                Theme.secondaryDisabledBorder.setStroke()
                path.lineWidth = 1.0
                path.stroke()
            }
            textCol = Theme.textDisabled
        } else if visualMuted {
            if variant != .ghost {
                (pressed ? Theme.inputBg : (hovered ? Theme.secondaryHover : Theme.secondaryDisabledBg)).setFill()
                path.fill()
                (hovered ? Theme.inputBorderHover : Theme.secondaryDisabledBorder).setStroke()
                path.lineWidth = 1.0
                path.stroke()
            }
            textCol = hovered ? Theme.textPrimary : Theme.textMuted
        } else {
            switch variant {
            case .primary:
                let top = pressed ? Theme.primaryBottom : (hovered ? Theme.primaryHoverTop : Theme.primaryTop)
                let bot = pressed ? Theme.rgb(29, 78, 216) : (hovered ? Theme.primaryHoverBottom : Theme.primaryBottom)
                NSGradient(starting: top, ending: bot)?.draw(in: path, angle: 90)
                NSColor(white: 1.0, alpha: 0.25).setStroke()
                path.lineWidth = 1.0
                path.stroke()
                textCol = .white
            case .softAccent:
                (hovered ? Theme.softAccentHover : Theme.softAccentBg).setFill()
                path.fill()
                (hovered ? Theme.inputBorderFocus : Theme.softAccentBorder).setStroke()
                path.lineWidth = 1.0
                path.stroke()
                textCol = Theme.accent
            case .highContrastAccent:
                let top = pressed ? Theme.rgb(30, 56, 98) : (hovered ? Theme.rgb(50, 90, 154) : Theme.rgb(38, 70, 122))
                let bot = pressed ? Theme.rgb(24, 46, 82) : (hovered ? Theme.rgb(38, 72, 128) : Theme.rgb(29, 55, 98))
                NSGradient(starting: top, ending: bot)?.draw(in: path, angle: 90)
                (hovered ? Theme.rgb(125, 178, 255) : Theme.rgb(88, 146, 238)).setStroke()
                path.lineWidth = 1.3
                path.stroke()
                textCol = Theme.rgb(245, 250, 255)
            case .highContrastNeutral:
                (pressed ? Theme.rgb(32, 42, 64) : (hovered ? Theme.rgb(54, 70, 102) : Theme.rgb(41, 54, 80))).setFill()
                path.fill()
                (hovered ? Theme.rgb(118, 146, 196) : Theme.rgb(84, 106, 146)).setStroke()
                path.lineWidth = 1.25
                path.stroke()
                textCol = Theme.rgb(244, 247, 252)
            case .dangerIcon:
                (hovered ? Theme.dangerHoverBg : Theme.secondaryBg).setFill()
                path.fill()
                (hovered ? Theme.dangerHoverBorder : Theme.secondaryBorder).setStroke()
                path.lineWidth = 1.0
                path.stroke()
                textCol = hovered ? Theme.dangerText : Theme.textSecondary
            case .ghost:
                if hovered {
                    Theme.secondaryBg.setFill()
                    path.fill()
                    Theme.secondaryBorder.setStroke()
                    path.stroke()
                }
                textCol = hovered ? Theme.textPrimary : Theme.textSecondary
            case .secondary:
                (pressed ? Theme.inputBg : (hovered ? Theme.secondaryHover : Theme.secondaryBg)).setFill()
                path.fill()
                (hovered ? Theme.inputBorderHover : Theme.secondaryBorder).setStroke()
                path.lineWidth = 1.0
                path.stroke()
                textCol = Theme.textPrimary
            }
        }

        let attrs: [NSAttributedString.Key: Any] = [.font: font, .foregroundColor: textCol]
        let tSz = (title as NSString).size(withAttributes: attrs)
        let cy = bounds.midY

        if drawDownloadIcon {
            let hasText = !title.isEmpty
            let iconW: CGFloat = 12, gap: CGFloat = hasText ? 7 : 0
            let startX = hasText ? max(10, (bounds.width - (iconW + gap + tSz.width)) / 2) : (bounds.width - iconW) / 2
            let ix = startX + iconW / 2
            textCol.setStroke()
            let p = NSBezierPath()
            p.lineWidth = 1.45
            p.lineCapStyle = .round
            p.lineJoinStyle = .round
            p.move(to: NSPoint(x: ix, y: cy - 5))
            p.line(to: NSPoint(x: ix, y: cy + 2))
            p.move(to: NSPoint(x: ix - 3, y: cy - 1))
            p.line(to: NSPoint(x: ix, y: cy + 2.2))
            p.line(to: NSPoint(x: ix + 3, y: cy - 1))
            p.move(to: NSPoint(x: ix - 4, y: cy + 5))
            p.line(to: NSPoint(x: ix + 4, y: cy + 5))
            p.stroke()
            if hasText {
                (title as NSString).draw(at: NSPoint(x: startX + iconW + gap, y: (bounds.height - tSz.height) / 2), withAttributes: attrs)
            }
        } else if drawFolderIcon {
            let hasText = !title.isEmpty
            let iconW: CGFloat = 13, gap: CGFloat = hasText ? 7 : 0
            let startX = hasText ? max(10, (bounds.width - (iconW + gap + tSz.width)) / 2) : (bounds.width - iconW) / 2
            let strokeCol = !isEnabled ? Theme.textDisabled : (variant == .softAccent ? Theme.accent : Theme.rgb(147, 197, 253))
            strokeCol.setStroke()
            let p = NSBezierPath()
            p.lineWidth = 1.35
            p.lineCapStyle = .round
            p.lineJoinStyle = .round
            let x0 = startX, y0 = cy - 4.5, w: CGFloat = 13, h: CGFloat = 9
            p.move(to: NSPoint(x: x0, y: y0 + 2))
            p.line(to: NSPoint(x: x0, y: y0))
            p.line(to: NSPoint(x: x0 + 5, y: y0))
            p.line(to: NSPoint(x: x0 + 6.2, y: y0 + 2))
            p.line(to: NSPoint(x: x0 + w, y: y0 + 2))
            p.line(to: NSPoint(x: x0 + w, y: y0 + h))
            p.line(to: NSPoint(x: x0, y: y0 + h))
            p.close()
            p.stroke()
            if hasText {
                (title as NSString).draw(at: NSPoint(x: startX + iconW + gap, y: (bounds.height - tSz.height) / 2), withAttributes: attrs)
            }
        } else if drawChevron {
            let pStyle = NSMutableParagraphStyle()
            pStyle.lineBreakMode = .byTruncatingTail
            let cAttrs: [NSAttributedString.Key: Any] = [.font: font, .foregroundColor: textCol, .paragraphStyle: pStyle]
            let tRect = NSRect(x: 9, y: (bounds.height - tSz.height) / 2, width: max(10, bounds.width - 25), height: tSz.height + 2)
            (title as NSString).draw(in: tRect, withAttributes: cAttrs)
            let cx = bounds.width - 11.5
            let chevCol = !isEnabled ? Theme.textDisabled : (variant == .softAccent ? Theme.accent : Theme.textSecondary)
            chevCol.setStroke()
            let ch = NSBezierPath()
            ch.lineWidth = 1.25
            ch.lineCapStyle = .round
            ch.lineJoinStyle = .round
            ch.move(to: NSPoint(x: cx - 2.8, y: cy - 1.4))
            ch.line(to: NSPoint(x: cx, y: cy + 1.6))
            ch.line(to: NSPoint(x: cx + 2.8, y: cy - 1.4))
            ch.stroke()
        } else if visualMuted && drawCheckWhenMuted {
            let iconW: CGFloat = 11, gap: CGFloat = 6
            let startX = max(8, (bounds.width - (iconW + gap + tSz.width)) / 2)
            Theme.rgb(64, 150, 118).setStroke()
            let p = NSBezierPath()
            p.lineWidth = 1.6
            p.lineCapStyle = .round
            p.lineJoinStyle = .round
            p.move(to: NSPoint(x: startX + 1, y: cy))
            p.line(to: NSPoint(x: startX + 4, y: cy + 3))
            p.line(to: NSPoint(x: startX + 10, y: cy - 3))
            p.stroke()
            (title as NSString).draw(at: NSPoint(x: startX + iconW + gap, y: (bounds.height - tSz.height) / 2), withAttributes: attrs)
        } else {
            (title as NSString).draw(at: NSPoint(x: (bounds.width - tSz.width) / 2, y: (bounds.height - tSz.height) / 2), withAttributes: attrs)
        }
    }
}

final class StudioCheckPill: FlippedView {
    var title: String = "" { didSet { resizeToFit(); needsDisplay = true } }
    var isChecked: Bool = false { didSet { needsDisplay = true } }
    var isEnabled: Bool = true { didSet { needsDisplay = true } }
    var onToggle: ((Bool) -> Void)?
    private var hovered = false
    private var tracking: NSTrackingArea?
    private let font = NSFont.boldSystemFont(ofSize: 12.5)

    override func updateTrackingAreas() {
        super.updateTrackingAreas()
        if let t = tracking { removeTrackingArea(t) }
        let t = NSTrackingArea(rect: bounds, options: [.mouseEnteredAndExited, .activeAlways, .inVisibleRect], owner: self, userInfo: nil)
        addTrackingArea(t)
        tracking = t
    }

    override func mouseEntered(with event: NSEvent) { hovered = true; needsDisplay = true }
    override func mouseExited(with event: NSEvent) { hovered = false; needsDisplay = true }

    override func mouseDown(with event: NSEvent) {
        guard isEnabled else { return }
        isChecked.toggle()
        onToggle?(isChecked)
    }

    func resizeToFit() {
        let sz = (title as NSString).size(withAttributes: [.font: font])
        frame.size.width = max(106, ceil(sz.width) + 48)
    }

    override func draw(_ dirtyRect: NSRect) {
        let active = isEnabled && isChecked
        let r = bounds.insetBy(dx: 0.5, dy: 0.5)
        let path = NSBezierPath(roundedRect: r, xRadius: 8, yRadius: 8)
        let fill = !isEnabled ? Theme.inputDisabledBg
            : (active ? (hovered ? Theme.softAccentHover : Theme.softAccentBg)
                      : (hovered ? Theme.rgb(20, 28, 44) : Theme.inputBg))
        let border = !isEnabled ? Theme.secondaryDisabledBorder
            : (active ? Theme.softAccentBorder : (hovered ? Theme.inputBorderHover : Theme.inputBorder))

        fill.setFill(); path.fill()
        border.setStroke(); path.lineWidth = 1.0; path.stroke()

        let boxRect = NSRect(x: 12, y: (bounds.height - 16) / 2, width: 16, height: 16)
        let boxPath = NSBezierPath(roundedRect: boxRect, xRadius: 4, yRadius: 4)
        if active {
            Theme.primaryTop.setFill(); boxPath.fill()
            NSColor.white.setStroke()
            let p = NSBezierPath()
            p.lineWidth = 1.55
            p.lineCapStyle = .round
            p.lineJoinStyle = .round
            p.move(to: NSPoint(x: boxRect.minX + 3.2, y: boxRect.midY))
            p.line(to: NSPoint(x: boxRect.minX + 6.8, y: boxRect.maxY - 3.8))
            p.line(to: NSPoint(x: boxRect.maxX - 3.2, y: boxRect.minY + 4.0))
            p.stroke()
        } else {
            (!isEnabled ? Theme.secondaryDisabledBg : Theme.rgb(18, 25, 40)).setFill()
            boxPath.fill()
            (!isEnabled ? Theme.secondaryDisabledBorder : Theme.secondaryBorder).setStroke()
            boxPath.lineWidth = 1.2
            boxPath.stroke()
        }

        let textCol = !isEnabled ? Theme.textDisabled : (active ? Theme.textPrimary : Theme.textSecondary)
        let attrs: [NSAttributedString.Key: Any] = [.font: font, .foregroundColor: textCol]
        let tSz = (title as NSString).size(withAttributes: attrs)
        (title as NSString).draw(at: NSPoint(x: boxRect.maxX + 9, y: (bounds.height - tSz.height) / 2), withAttributes: attrs)
    }
}

final class StudioSelect: FlippedView {
    var items: [String] = [] {
        didSet {
            if selectedIndex >= items.count { selectedIndex = max(0, items.count - 1) }
            needsDisplay = true
        }
    }
    var selectedIndex: Int = 0 { didSet { needsDisplay = true } }
    var showGlobeIcon = false
    var isEnabled = true { didSet { needsDisplay = true } }
    var onSelect: ((Int) -> Void)?

    private var hovered = false
    private var tracking: NSTrackingArea?
    private let font = NSFont.systemFont(ofSize: 13)

    override func updateTrackingAreas() {
        super.updateTrackingAreas()
        if let t = tracking { removeTrackingArea(t) }
        let t = NSTrackingArea(rect: bounds, options: [.mouseEnteredAndExited, .activeAlways, .inVisibleRect], owner: self, userInfo: nil)
        addTrackingArea(t)
        tracking = t
    }

    override func mouseEntered(with event: NSEvent) { hovered = true; needsDisplay = true }
    override func mouseExited(with event: NSEvent) { hovered = false; needsDisplay = true }

    override func mouseDown(with event: NSEvent) {
        guard isEnabled && !items.isEmpty else { return }
        let menu = NSMenu()
        menu.appearance = NSAppearance(named: .darkAqua)
        for (i, title) in items.enumerated() {
            let mi = NSMenuItem(title: title, action: #selector(pickItem(_:)), keyEquivalent: "")
            mi.target = self
            mi.tag = i
            mi.state = (i == selectedIndex) ? .on : .off
            menu.addItem(mi)
        }
        menu.popUp(positioning: menu.item(at: max(0, min(items.count - 1, selectedIndex))),
                   at: NSPoint(x: 0, y: bounds.height + 4), in: self)
    }

    @objc private func pickItem(_ sender: NSMenuItem) {
        let idx = sender.tag
        if idx >= 0 && idx < items.count && idx != selectedIndex {
            selectedIndex = idx
            onSelect?(idx)
        }
    }

    override func draw(_ dirtyRect: NSRect) {
        let r = bounds.insetBy(dx: 0.5, dy: 0.5)
        let path = NSBezierPath(roundedRect: r, xRadius: 8, yRadius: 8)
        let fill = !isEnabled ? Theme.inputDisabledBg : (hovered ? Theme.rgb(20, 28, 44) : Theme.inputBg)
        let border = !isEnabled ? Theme.secondaryDisabledBorder : (hovered ? Theme.inputBorderHover : Theme.inputBorder)
        fill.setFill(); path.fill()
        border.setStroke(); path.lineWidth = 1.0; path.stroke()

        var textLeft: CGFloat = 12
        if showGlobeIcon {
            let gs: CGFloat = 15
            let gx: CGFloat = 12, gy = (bounds.height - gs) / 2
            (isEnabled ? Theme.accent : Theme.textDisabled).setStroke()
            let g1 = NSBezierPath(ovalIn: NSRect(x: gx, y: gy, width: gs, height: gs))
            g1.lineWidth = 1.25; g1.stroke()
            let g2 = NSBezierPath(ovalIn: NSRect(x: gx + gs * 0.25, y: gy, width: gs * 0.5, height: gs))
            g2.lineWidth = 1.25; g2.stroke()
            let gl = NSBezierPath()
            gl.move(to: NSPoint(x: gx + 1, y: gy + gs / 2))
            gl.line(to: NSPoint(x: gx + gs - 1, y: gy + gs / 2))
            gl.lineWidth = 1.25; gl.stroke()
            textLeft = 34
        }

        let title = (selectedIndex >= 0 && selectedIndex < items.count) ? items[selectedIndex] : ""
        let pStyle = NSMutableParagraphStyle()
        pStyle.lineBreakMode = .byTruncatingTail
        let attrs: [NSAttributedString.Key: Any] = [
            .font: font,
            .foregroundColor: isEnabled ? Theme.textPrimary : Theme.textDisabled,
            .paragraphStyle: pStyle
        ]
        let tSz = (title as NSString).size(withAttributes: attrs)
        let tRect = NSRect(x: textLeft, y: (bounds.height - tSz.height) / 2, width: max(10, bounds.width - textLeft - 28), height: tSz.height + 2)
        (title as NSString).draw(in: tRect, withAttributes: attrs)

        let cx = bounds.width - 15, cy = bounds.midY
        (isEnabled ? Theme.textSecondary : Theme.textDisabled).setStroke()
        let ch = NSBezierPath()
        ch.lineWidth = 1.3
        ch.lineCapStyle = .round
        ch.lineJoinStyle = .round
        ch.move(to: NSPoint(x: cx - 3.3, y: cy - 1.7))
        ch.line(to: NSPoint(x: cx, y: cy + 1.8))
        ch.line(to: NSPoint(x: cx + 3.3, y: cy - 1.7))
        ch.stroke()
    }
}

final class StudioInputBox: FlippedView, NSTextFieldDelegate {
    let textField = NSTextField()
    var placeholder: String = "" { didSet { updatePlaceholder(); needsDisplay = true } }
    var text: String {
        get { textField.stringValue }
        set { textField.stringValue = newValue; needsDisplay = true }
    }
    var isEditable: Bool = true {
        didSet {
            textField.isEditable = isEditable
            needsDisplay = true
        }
    }
    var onTextChanged: ((String) -> Void)?

    override init(frame frameRect: NSRect) {
        super.init(frame: frameRect)
        textField.isBordered = false
        textField.drawsBackground = false
        textField.focusRingType = .none
        textField.font = .systemFont(ofSize: 13)
        textField.textColor = Theme.textPrimary
        textField.cell?.isScrollable = true
        textField.cell?.wraps = false
        textField.cell?.usesSingleLineMode = true
        textField.delegate = self
        addSubview(textField)
    }

    required init?(coder: NSCoder) { fatalError() }

    private func updatePlaceholder() {
        let pStyle = NSMutableParagraphStyle()
        pStyle.lineBreakMode = .byTruncatingTail
        textField.placeholderAttributedString = NSAttributedString(
            string: placeholder,
            attributes: [
                .font: NSFont.systemFont(ofSize: 13),
                .foregroundColor: Theme.textPlaceholder,
                .paragraphStyle: pStyle
            ]
        )
    }

    override func layout() {
        super.layout()
        let h: CGFloat = 19
        textField.frame = NSRect(x: 11, y: floor((bounds.height - h) / 2), width: max(20, bounds.width - 22), height: h)
    }

    func controlTextDidChange(_ obj: Notification) {
        let cleaned = textField.stringValue.replacingOccurrences(of: "\n", with: " ").replacingOccurrences(of: "\r", with: " ")
        if cleaned != textField.stringValue { textField.stringValue = cleaned }
        needsDisplay = true
        onTextChanged?(textField.stringValue)
    }

    override func draw(_ dirtyRect: NSRect) {
        let r = bounds.insetBy(dx: 0.5, dy: 0.5)
        let path = NSBezierPath(roundedRect: r, xRadius: 8, yRadius: 8)
        (isEditable ? Theme.inputBg : Theme.inputDisabledBg).setFill()
        path.fill()
        let focused = window?.firstResponder == textField.currentEditor()
        (focused ? Theme.inputBorderFocus : Theme.inputBorder).setStroke()
        path.lineWidth = focused ? 1.5 : 1.0
        path.stroke()
    }
}

final class StudioProgressBar: FlippedView {
    var value: Int = 0 { didSet { needsDisplay = true } }
    var isIndeterminate: Bool = false { didSet { needsDisplay = true } }
    var barStart: NSColor = Theme.primaryTop
    var barEnd: NSColor = Theme.accent

    override func draw(_ dirtyRect: NSRect) {
        let h: CGFloat = 8
        let y = (bounds.height - h) / 2
        let track = NSRect(x: 0, y: y, width: max(4, bounds.width), height: h)
        let trackPath = NSBezierPath(roundedRect: track, xRadius: 4, yRadius: 4)
        Theme.rgb(26, 35, 54).setFill()
        trackPath.fill()

        if isIndeterminate {
            let seg = NSRect(x: track.width * 0.2, y: y, width: track.width * 0.35, height: h)
            let sp = NSBezierPath(roundedRect: seg, xRadius: 4, yRadius: 4)
            NSGradient(starting: barStart, ending: barEnd)?.draw(in: sp, angle: 0)
        } else if value > 0 {
            let w = max(h, track.width * CGFloat(min(100, value)) / 100.0)
            let fillRect = NSRect(x: 0, y: y, width: w, height: h)
            let fp = NSBezierPath(roundedRect: fillRect, xRadius: 4, yRadius: 4)
            NSGradient(starting: barStart, ending: barEnd)?.draw(in: fp, angle: 0)
        }
    }
}

final class PreviewStripView: FlippedView {
    private let cardW: CGFloat = 286
    private let cardH: CGFloat = 60
    private let cardGap: CGFloat = 10
    private let thumbW: CGFloat = 88
    private let thumbH: CGFloat = 50

    private var items: [LinkPreviewItem] = []
    private var heightCap: Int = 1080
    private var exportFormat: ExportFormat = .mp4H264
    private var noAudio: Bool = true
    private var compression: CompressionMode = .none
    private var scrollX: CGFloat = 0
    var onRemoveUrl: ((String) -> Void)?

    func setItems(_ list: [LinkPreviewItem]) {
        items = list
        clampScroll()
        needsDisplay = true
    }

    func setExportContext(heightCap: Int, format: ExportFormat, noAudio: Bool, compression: CompressionMode) {
        self.heightCap = heightCap
        self.exportFormat = format
        self.noAudio = noAudio
        self.compression = compression
        needsDisplay = true
    }

    private var maxScroll: CGFloat {
        let total = CGFloat(items.count) * cardW + CGFloat(max(0, items.count - 1)) * cardGap
        return max(0, total - bounds.width)
    }

    private func clampScroll() {
        scrollX = min(max(0, scrollX), maxScroll)
    }

    override func scrollWheel(with event: NSEvent) {
        guard maxScroll > 0 else { return }
        scrollX -= (event.scrollingDeltaX != 0 ? event.scrollingDeltaX : event.scrollingDeltaY * 12)
        clampScroll()
        needsDisplay = true
    }

    override func draw(_ dirtyRect: NSRect) {
        let titleFont = NSFont.boldSystemFont(ofSize: 11.5)
        let metaFont = NSFont.boldSystemFont(ofSize: 10.2)
        let subFont = NSFont.systemFont(ofSize: 10.2)
        let tagFont = NSFont.boldSystemFont(ofSize: 9.2)
        let trunc = NSMutableParagraphStyle()
        trunc.lineBreakMode = .byTruncatingTail
        let audioMode = exportFormat.isAudio

        for (i, item) in items.enumerated() {
            let x = CGFloat(i) * (cardW + cardGap) - scrollX
            let card = NSRect(x: x, y: 2, width: cardW, height: cardH)
            if card.maxX < 0 || card.minX > bounds.width { continue }

            let cardPath = NSBezierPath(roundedRect: card.insetBy(dx: 0.5, dy: 0.5), xRadius: 9, yRadius: 9)
            Theme.inputBg.setFill(); cardPath.fill()
            Theme.inputBorder.setStroke(); cardPath.lineWidth = 1.0; cardPath.stroke()

            let thumbRect = NSRect(x: card.minX + 6, y: card.minY + (card.height - thumbH) / 2, width: thumbW, height: thumbH)
            let thumbPath = NSBezierPath(roundedRect: thumbRect, xRadius: 6, yRadius: 6)
            NSGraphicsContext.saveGraphicsState()
            thumbPath.addClip()
            if let img = item.thumbnail {
                img.draw(in: thumbRect)
            } else {
                NSGradient(starting: Theme.rgb(24, 34, 54), ending: Theme.rgb(17, 24, 39))?.draw(in: thumbPath, angle: 45)
            }
            NSGraphicsContext.restoreGraphicsState()
            NSColor(white: 1.0, alpha: 0.18).setStroke()
            thumbPath.lineWidth = 1.0; thumbPath.stroke()

            let idxStr = "#\(i + 1)"
            let idxAttrs: [NSAttributedString.Key: Any] = [.font: tagFont, .foregroundColor: Theme.rgb(215, 226, 242)]
            let idxSz = (idxStr as NSString).size(withAttributes: idxAttrs)
            let idxRect = NSRect(x: thumbRect.minX + 3, y: thumbRect.minY + 3, width: idxSz.width + 7, height: 14)
            let idxPath = NSBezierPath(roundedRect: idxRect, xRadius: 3, yRadius: 3)
            Theme.rgb(11, 15, 23, 0.75).setFill(); idxPath.fill()
            (idxStr as NSString).draw(at: NSPoint(x: idxRect.minX + 3.5, y: idxRect.minY + (14 - idxSz.height) / 2), withAttributes: idxAttrs)

            let durStr = item.isChannel ? Loc.t("preview.channel_tag")
                : (item.isPlaylist ? Loc.t("preview.playlist_tag") : LinkPreviewItem.formatDuration(item.durationSeconds))
            if !durStr.isEmpty {
                let dAttrs: [NSAttributedString.Key: Any] = [.font: tagFont, .foregroundColor: NSColor.white]
                let dSz = (durStr as NSString).size(withAttributes: dAttrs)
                let bw = dSz.width + 8, bh: CGFloat = 15
                let bRect = NSRect(x: thumbRect.maxX - bw - 3, y: thumbRect.maxY - bh - 3, width: bw, height: bh)
                let bPath = NSBezierPath(roundedRect: bRect, xRadius: 4, yRadius: 4)
                let pillFill = item.isChannel ? Theme.rgb(124, 58, 237, 0.90)
                    : (item.isPlaylist ? Theme.rgb(37, 99, 235, 0.88) : Theme.rgb(9, 13, 20, 0.84))
                pillFill.setFill()
                bPath.fill()
                (durStr as NSString).draw(at: NSPoint(x: bRect.minX + 4, y: bRect.minY + (bh - dSz.height) / 2), withAttributes: dAttrs)
            }

            let textX = thumbRect.maxX + 9
            let textW = max(20, card.maxX - textX - 8)
            let displayTitle = item.title.isEmpty ? Loc.t("preview.loading") : item.title
            let tAttrs: [NSAttributedString.Key: Any] = [.font: titleFont, .foregroundColor: Theme.textPrimary, .paragraphStyle: trunc]
            (displayTitle as NSString).draw(in: NSRect(x: textX, y: card.minY + 10, width: textW, height: 18), withAttributes: tAttrs)

            let qual = item.effectiveQualityLabel(heightCap: heightCap, audioMode: audioMode, compression: compression)
            let time = item.isPlaylist ? "" : LinkPreviewItem.formatDuration(item.durationSeconds)
            let estBytes = item.estimateBytes(heightCap: heightCap, format: exportFormat, noAudio: noAudio, compression: compression)
            let estLabel = SizeEstimator.formatBytes(estBytes)
            let lead = (!qual.isEmpty && !time.isEmpty) ? "\(qual) · \(time)" : (!qual.isEmpty ? qual : time)

            var curX = textX
            let metaY = card.minY + 33
            if !lead.isEmpty {
                let mAttrs: [NSAttributedString.Key: Any] = [.font: metaFont, .foregroundColor: Theme.accent, .paragraphStyle: trunc]
                let mSz = (lead as NSString).size(withAttributes: mAttrs)
                let lw = min(textW, ceil(mSz.width) + 2)
                (lead as NSString).draw(in: NSRect(x: curX, y: metaY, width: lw, height: 16), withAttributes: mAttrs)
                curX += lw
            }

            if !estLabel.isEmpty && curX < textX + textW - 18 {
                let szText = (lead.isEmpty ? "" : " · ") + estLabel
                let szCol = compression != .none ? Theme.successText : Theme.rgb(125, 211, 252)
                let szAttrs: [NSAttributedString.Key: Any] = [.font: metaFont, .foregroundColor: szCol, .paragraphStyle: trunc]
                let szMeasure = (szText as NSString).size(withAttributes: szAttrs)
                let sw = min(textX + textW - curX, ceil(szMeasure.width) + 2)
                (szText as NSString).draw(in: NSRect(x: curX, y: metaY, width: sw, height: 16), withAttributes: szAttrs)
                curX += sw
            }

            if !item.subtitle.isEmpty && curX < textX + textW - 14 {
                let hasLead = !lead.isEmpty || !estLabel.isEmpty
                let sep = (hasLead ? " · " : "") + item.subtitle
                let cAttrs: [NSAttributedString.Key: Any] = [.font: subFont, .foregroundColor: Theme.textMuted, .paragraphStyle: trunc]
                (sep as NSString).draw(in: NSRect(x: curX, y: metaY, width: textX + textW - curX, height: 16), withAttributes: cAttrs)
            }
        }
    }
}

final class StudioPopupMenuHelper: NSObject {
    private let callback: (Int) -> Void

    private init(_ callback: @escaping (Int) -> Void) {
        self.callback = callback
    }

    @objc private func handlePick(_ sender: NSMenuItem) {
        callback(sender.tag)
    }

    static func show(options: [String], selectedIndex: Int, in view: NSView, anchorRect: NSRect, onPick: @escaping (Int) -> Void) {
        guard !options.isEmpty else { return }
        let helper = StudioPopupMenuHelper(onPick)
        let menu = NSMenu()
        menu.appearance = NSAppearance(named: .darkAqua)
        for (i, title) in options.enumerated() {
            let item = NSMenuItem(title: title, action: #selector(handlePick(_:)), keyEquivalent: "")
            item.target = helper
            item.tag = i
            item.state = (i == selectedIndex) ? .on : .off
            menu.addItem(item)
        }
        let posItem = (selectedIndex >= 0 && selectedIndex < options.count) ? menu.item(at: selectedIndex) : nil
        _ = withExtendedLifetime(helper) {
            menu.popUp(positioning: posItem, at: NSPoint(x: anchorRect.minX, y: anchorRect.maxY + 3), in: view)
        }
    }
}

enum QueueItemState {
    case pending
    case downloading
    case completed
    case failed
    case cancelled
}

final class QueuedDownloadItem {
    let id: String
    let url: String
    var displayTitle: String
    var folder: String
    var qualityIndex: Int // 0=4K, 1=1080p, 2=720p, 3=480p, 4=Audio
    var videoFormat: ExportFormat
    var audioFormat: ExportFormat
    var noAudio: Bool
    var forResolve: Bool
    var compression: CompressionMode
    var channelScope: ChannelTabScope
    var customName: String
    var replaceTitle: Bool
    var state: QueueItemState
    var progressPercent: Int = -1
    var savedFile: String?
    var errorText: String = ""

    init(
        id: String, url: String, displayTitle: String, folder: String, qualityIndex: Int,
        videoFormat: ExportFormat, audioFormat: ExportFormat, noAudio: Bool, forResolve: Bool,
        compression: CompressionMode, channelScope: ChannelTabScope, customName: String,
        replaceTitle: Bool, state: QueueItemState
    ) {
        self.id = id
        self.url = url
        self.displayTitle = displayTitle
        self.folder = folder
        self.qualityIndex = qualityIndex
        self.videoFormat = videoFormat
        self.audioFormat = audioFormat
        self.noAudio = noAudio
        self.forResolve = forResolve
        self.compression = compression
        self.channelScope = channelScope
        self.customName = customName
        self.replaceTitle = replaceTitle
        self.state = state
    }

    var effectiveFormat: ExportFormat { qualityIndex == 4 ? audioFormat : videoFormat }
    var effectiveHeight: Int { [0, 1080, 720, 480, 0][max(0, min(4, qualityIndex))] }
    var effectiveNoAudio: Bool { !effectiveFormat.isAudio && noAudio }
    var effectiveCompression: CompressionMode { effectiveFormat.isAudio ? .none : compression }
}

final class QueueListView: FlippedView {
    static let rowStepHeight: CGFloat = 34
    private let rowH: CGFloat = 30
    private let rowGap: CGFloat = 4

    private var items: [QueuedDownloadItem] = []
    private var defaultFolder: String = ""
    private var scrollY: CGFloat = 0
    private var hoverRow: Int = -1
    private var hoverZone: Int = 0 // 0=row, 1=quality, 2=folder, 3=remove, 4=retry-pill
    private var tracking: NSTrackingArea?

    var onQualityClick: ((QueuedDownloadItem, NSRect) -> Void)?
    var onFolderClick: ((QueuedDownloadItem, NSRect) -> Void)?
    var onRemoveClick: ((QueuedDownloadItem) -> Void)?
    var onRetryClick: ((QueuedDownloadItem) -> Void)?

    func setItems(_ list: [QueuedDownloadItem], defaultFolder: String) {
        self.items = list
        self.defaultFolder = defaultFolder
        clampScroll()
        needsDisplay = true
    }

    override func updateTrackingAreas() {
        super.updateTrackingAreas()
        if let t = tracking { removeTrackingArea(t) }
        let t = NSTrackingArea(rect: bounds, options: [.mouseMoved, .mouseEnteredAndExited, .activeAlways, .inVisibleRect], owner: self, userInfo: nil)
        addTrackingArea(t)
        tracking = t
    }

    private var maxScroll: CGFloat {
        let total = CGFloat(items.count) * (rowH + rowGap)
        return max(0, total - bounds.height)
    }

    private func clampScroll() {
        scrollY = min(max(0, scrollY), maxScroll)
    }

    override func scrollWheel(with event: NSEvent) {
        guard maxScroll > 0 else { return }
        scrollY -= event.scrollingDeltaY * 6
        clampScroll()
        needsDisplay = true
    }

    private func rowRect(_ idx: Int) -> NSRect {
        NSRect(x: 0, y: CGFloat(idx) * (rowH + rowGap) - scrollY, width: max(60, bounds.width), height: rowH)
    }

    private func removeRect(_ row: NSRect) -> NSRect {
        NSRect(x: row.maxX - 27, y: row.minY + (row.height - 22) / 2, width: 22, height: 22)
    }

    private func folderRect(_ row: NSRect) -> NSRect {
        let rem = removeRect(row)
        return NSRect(x: rem.minX - 5 - 124, y: row.minY + (row.height - 22) / 2, width: 124, height: 22)
    }

    private func pillRect(_ row: NSRect) -> NSRect {
        NSRect(x: row.minX + 6, y: row.minY + (row.height - 20) / 2, width: 78, height: 20)
    }

    private func qualityRect(_ row: NSRect) -> NSRect {
        let fld = folderRect(row)
        return NSRect(x: fld.minX - 5 - 68, y: row.minY + (row.height - 22) / 2, width: 68, height: 22)
    }

    private func isCustomFolder(_ item: QueuedDownloadItem) -> Bool {
        let a = item.folder.trimmingCharacters(in: CharacterSet(charactersIn: "/"))
        let b = defaultFolder.trimmingCharacters(in: CharacterSet(charactersIn: "/"))
        return !a.isEmpty && !b.isEmpty && a != b
    }

    private func folderLeaf(_ path: String) -> String {
        let clean = path.trimmingCharacters(in: CharacterSet(charactersIn: "/"))
        let leaf = (clean as NSString).lastPathComponent
        return leaf.isEmpty ? "Folder" : leaf
    }

    override func mouseMoved(with event: NSEvent) {
        let pt = convert(event.locationInWindow, from: nil)
        var rIdx = -1, zone = 0
        for i in 0..<items.count {
            let rr = rowRect(i)
            if rr.contains(pt) {
                rIdx = i
                let it = items[i]
                let editable = (it.state == .pending || it.state == .failed)
                if removeRect(rr).contains(pt) { zone = 3 }
                else if (editable || it.state == .completed) && folderRect(rr).contains(pt) { zone = 2 }
                else if editable && qualityRect(rr).contains(pt) { zone = 1 }
                else if it.state == .failed && pillRect(rr).contains(pt) { zone = 4 }
                break
            }
        }
        if rIdx != hoverRow || zone != hoverZone {
            hoverRow = rIdx
            hoverZone = zone
            if rIdx >= 0 {
                let it = items[rIdx]
                if zone == 1 { toolTip = Loc.t("tip.queue_quality") }
                else if zone == 2 { toolTip = Loc.f(it.state == .completed ? "tip.queue_folder_open" : "tip.queue_folder", it.folder) }
                else if zone == 3 { toolTip = Loc.t(it.state == .downloading ? "tip.queue_skip" : "tip.queue_remove") }
                else if zone == 4 { toolTip = Loc.f("tip.queue_retry", it.errorText.isEmpty ? Loc.t("queue.state_failed") : it.errorText) }
                else {
                    var tipStr = (it.displayTitle.isEmpty ? it.url : "\(it.displayTitle)\n\(it.url)") + "\n→ \(it.folder)"
                    if it.state == .failed && !it.errorText.isEmpty { tipStr += "\n! \(it.errorText)" }
                    toolTip = tipStr
                }
            } else {
                toolTip = nil
            }
            needsDisplay = true
        }
    }

    override func mouseExited(with event: NSEvent) {
        if hoverRow >= 0 || hoverZone != 0 {
            hoverRow = -1
            hoverZone = 0
            toolTip = nil
            needsDisplay = true
        }
    }

    override func mouseDown(with event: NSEvent) {
        let pt = convert(event.locationInWindow, from: nil)
        for i in 0..<items.count {
            let rr = rowRect(i)
            guard rr.contains(pt) else { continue }
            let it = items[i]
            let editable = (it.state == .pending || it.state == .failed)
            if removeRect(rr).contains(pt) {
                onRemoveClick?(it)
            } else if (editable || it.state == .completed) && folderRect(rr).contains(pt) {
                onFolderClick?(it, folderRect(rr))
            } else if editable && qualityRect(rr).contains(pt) {
                onQualityClick?(it, qualityRect(rr))
            } else if it.state == .failed && pillRect(rr).contains(pt) {
                onRetryClick?(it)
            }
            return
        }
    }

    override func draw(_ dirtyRect: NSRect) {
        let titleFont = NSFont.boldSystemFont(ofSize: 11.4)
        let pillFont = NSFont.boldSystemFont(ofSize: 10.0)
        let btnFont = NSFont.boldSystemFont(ofSize: 10.4)
        let trunc = NSMutableParagraphStyle()
        trunc.lineBreakMode = .byTruncatingTail

        for (i, it) in items.enumerated() {
            let row = rowRect(i)
            if row.maxY < 0 || row.minY > bounds.height { continue }
            let isRowHover = (i == hoverRow)

            let rPath = NSBezierPath(roundedRect: row.insetBy(dx: 0.5, dy: 0.5), xRadius: 7, yRadius: 7)
            let rowFill = (it.state == .downloading) ? Theme.rgb(18, 30, 52) : (isRowHover ? Theme.rgb(17, 23, 37) : Theme.inputBg)
            let rowBorder = (it.state == .downloading) ? Theme.softAccentBorder : (isRowHover ? Theme.inputBorderHover : Theme.inputBorder)
            rowFill.setFill(); rPath.fill()
            rowBorder.setStroke(); rPath.lineWidth = 1.0; rPath.stroke()

            // 1. Status pill
            let pillRect = self.pillRect(row)
            let pBg: NSColor, pBorder: NSColor, pText: NSColor, pLabel: String
            switch it.state {
            case .downloading:
                pBg = Theme.softAccentBg; pBorder = Theme.softAccentBorder; pText = Theme.accent
                pLabel = it.progressPercent >= 0 ? "● \(it.progressPercent)%" : "● " + Loc.t("queue.state_active")
            case .completed:
                pBg = Theme.successBg; pBorder = Theme.successBorder; pText = Theme.successText
                pLabel = "✓ " + Loc.t("queue.state_done")
            case .failed:
                let retryHover = isRowHover && hoverZone == 4
                pBg = retryHover ? Theme.softAccentBg : Theme.dangerHoverBg
                pBorder = retryHover ? Theme.inputBorderFocus : Theme.dangerHoverBorder
                pText = retryHover ? Theme.accent : Theme.dangerText
                pLabel = retryHover ? ("↻ " + Loc.t("queue.state_retry")) : ("! " + Loc.t("queue.state_failed"))
            case .cancelled:
                pBg = Theme.neutralPillBg; pBorder = Theme.neutralPillBorder; pText = Theme.textMuted
                pLabel = Loc.t("queue.state_cancelled")
            case .pending:
                pBg = Theme.neutralPillBg; pBorder = Theme.neutralPillBorder; pText = Theme.textSecondary
                pLabel = "#\(i + 1) · " + Loc.t("queue.state_waiting")
            }
            let pPath = NSBezierPath(roundedRect: pillRect.insetBy(dx: 0.5, dy: 0.5), xRadius: 10, yRadius: 10)
            pBg.setFill(); pPath.fill()
            pBorder.setStroke(); pPath.lineWidth = 1.0; pPath.stroke()
            let pAttrs: [NSAttributedString.Key: Any] = [.font: pillFont, .foregroundColor: pText]
            let pSz = (pLabel as NSString).size(withAttributes: pAttrs)
            (pLabel as NSString).draw(at: NSPoint(x: pillRect.minX + (pillRect.width - pSz.width) / 2, y: pillRect.minY + (pillRect.height - pSz.height) / 2), withAttributes: pAttrs)

            // 2. Three right-side mini buttons: [Quality ▾] [📁 Folder] [×]
            let qRect = qualityRect(row)
            let fRect = folderRect(row)
            let rRect = removeRect(row)
            let editable = (it.state == .pending || it.state == .failed)

            // Quality mini-button
            let qHover = isRowHover && hoverZone == 1 && editable
            let qPath = NSBezierPath(roundedRect: qRect.insetBy(dx: 0.5, dy: 0.5), xRadius: 5, yRadius: 5)
            (!editable ? Theme.secondaryDisabledBg : (qHover ? Theme.softAccentHover : Theme.secondaryBg)).setFill(); qPath.fill()
            (!editable ? Theme.secondaryDisabledBorder : (qHover ? Theme.inputBorderFocus : Theme.secondaryBorder)).setStroke(); qPath.stroke()
            let qLabel = Loc.shortQualityLabel(it.qualityIndex)
            let qAttrs: [NSAttributedString.Key: Any] = [.font: btnFont, .foregroundColor: editable ? Theme.textPrimary : Theme.textSecondary, .paragraphStyle: trunc]
            let qSz = (qLabel as NSString).size(withAttributes: qAttrs)
            if editable {
                (qLabel as NSString).draw(in: NSRect(x: qRect.minX + 7, y: qRect.minY + (qRect.height - qSz.height) / 2, width: qRect.width - 20, height: qSz.height + 2), withAttributes: qAttrs)
                let cx = qRect.maxX - 9, cy = qRect.midY
                (qHover ? Theme.accent : Theme.textSecondary).setStroke()
                let ch = NSBezierPath()
                ch.lineWidth = 1.2; ch.lineCapStyle = .round
                ch.move(to: NSPoint(x: cx - 2.4, y: cy - 1.1))
                ch.line(to: NSPoint(x: cx, y: cy + 1.3))
                ch.line(to: NSPoint(x: cx + 2.4, y: cy - 1.1))
                ch.stroke()
            } else {
                (qLabel as NSString).draw(at: NSPoint(x: qRect.minX + (qRect.width - qSz.width) / 2, y: qRect.minY + (qRect.height - qSz.height) / 2), withAttributes: qAttrs)
            }

            // Folder mini-button
            let canFld = editable || it.state == .completed
            let fHover = isRowHover && hoverZone == 2 && canFld
            let customFld = isCustomFolder(it)
            let fPath = NSBezierPath(roundedRect: fRect.insetBy(dx: 0.5, dy: 0.5), xRadius: 5, yRadius: 5)
            let fFill = !canFld ? Theme.secondaryDisabledBg : (customFld ? (fHover ? Theme.softAccentHover : Theme.softAccentBg) : (fHover ? Theme.secondaryHover : Theme.secondaryBg))
            let fBorder = !canFld ? Theme.secondaryDisabledBorder : (customFld ? (fHover ? Theme.inputBorderFocus : Theme.softAccentBorder) : (fHover ? Theme.inputBorderHover : Theme.secondaryBorder))
            fFill.setFill(); fPath.fill()
            fBorder.setStroke(); fPath.stroke()

            let fx0 = fRect.minX + 7, fy0 = fRect.midY - 3.8
            (customFld ? Theme.accent : Theme.rgb(147, 197, 253)).setStroke()
            let fp = NSBezierPath()
            fp.lineWidth = 1.2; fp.lineCapStyle = .round; fp.lineJoinStyle = .round
            fp.move(to: NSPoint(x: fx0, y: fy0 + 1.8))
            fp.line(to: NSPoint(x: fx0, y: fy0))
            fp.line(to: NSPoint(x: fx0 + 4, y: fy0))
            fp.line(to: NSPoint(x: fx0 + 5, y: fy0 + 1.8))
            fp.line(to: NSPoint(x: fx0 + 10.5, y: fy0 + 1.8))
            fp.line(to: NSPoint(x: fx0 + 10.5, y: fy0 + 7.6))
            fp.line(to: NSPoint(x: fx0, y: fy0 + 7.6))
            fp.close(); fp.stroke()

            let fTextCol = !canFld ? Theme.textSecondary : (customFld ? Theme.accent : Theme.textPrimary)
            let fAttrs: [NSAttributedString.Key: Any] = [.font: btnFont, .foregroundColor: fTextCol, .paragraphStyle: trunc]
            let fLabel = folderLeaf(it.folder)
            let fSz = (fLabel as NSString).size(withAttributes: fAttrs)
            (fLabel as NSString).draw(in: NSRect(x: fx0 + 14.5, y: fRect.minY + (fRect.height - fSz.height) / 2, width: max(10, fRect.maxX - (fx0 + 14.5) - 5), height: fSz.height + 2), withAttributes: fAttrs)

            // Remove / Skip mini-button (×)
            let rHover = isRowHover && hoverZone == 3
            let rmPath = NSBezierPath(roundedRect: rRect.insetBy(dx: 0.5, dy: 0.5), xRadius: 5, yRadius: 5)
            (rHover ? Theme.dangerHoverBg : Theme.secondaryBg).setFill(); rmPath.fill()
            (rHover ? Theme.dangerHoverBorder : Theme.secondaryBorder).setStroke(); rmPath.stroke()
            (rHover ? Theme.dangerText : Theme.textSecondary).setStroke()
            let xp = NSBezierPath()
            xp.lineWidth = 1.4; xp.lineCapStyle = .round
            let xcx = rRect.midX, xcy = rRect.midY, d: CGFloat = 3.0
            xp.move(to: NSPoint(x: xcx - d, y: xcy - d)); xp.line(to: NSPoint(x: xcx + d, y: xcy + d))
            xp.move(to: NSPoint(x: xcx + d, y: xcy - d)); xp.line(to: NSPoint(x: xcx - d, y: xcy + d))
            xp.stroke()

            // 3. Middle title / URL
            let titleX = pillRect.maxX + 9
            let titleW = max(30, qRect.minX - titleX - 8)
            let disp = it.displayTitle.isEmpty ? it.url : it.displayTitle
            let tAttrs: [NSAttributedString.Key: Any] = [
                .font: titleFont,
                .foregroundColor: it.state == .completed ? Theme.textSecondary : Theme.textPrimary,
                .paragraphStyle: trunc
            ]
            let tSz = (disp as NSString).size(withAttributes: tAttrs)
            (disp as NSString).draw(in: NSRect(x: titleX, y: row.minY + (row.height - tSz.height) / 2, width: titleW, height: tSz.height + 2), withAttributes: tAttrs)
        }
    }
}
