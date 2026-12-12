import AppKit
import QuartzCore

@MainActor
final class AttachedLyricsTools: NSView, NSMenuDelegate {
    static let optionsTitle = "歌词与音量"

    private struct Tool {
        let item: AttachedLyricsHeader.Item
        let name: String
        let symbol: String
        let identifier: String
        let x: CGFloat
        let width: CGFloat

        func frame(in bounds: CGRect) -> CGRect {
            CGRect(x: bounds.minX + AttachedLyricsTools.sideInset + x, y: bounds.midY - 13,
                   width: width, height: 26).intersection(bounds)
        }
    }

    private static let tools = [
        Tool(item: .options, name: optionsTitle, symbol: "ellipsis", identifier: "options", x: 0, width: 20),
        Tool(item: .offsetDown, name: "歌词时移减 0.2 秒", symbol: "minus", identifier: "offsetDown", x: 23, width: 22),
        Tool(item: .offsetUp, name: "歌词时移加 0.2 秒", symbol: "plus", identifier: "offsetUp", x: 48, width: 22)
    ]
    nonisolated static let sideInset: CGFloat = 6
    static let width: CGFloat = 70 + 2 * sideInset

    static func target(at point: CGPoint, in frame: CGRect) -> (item: AttachedLyricsHeader.Item, frame: CGRect)? {
        for tool in tools {
            let hit = tool.frame(in: frame)
            if hit.contains(point) { return (tool.item, hit) }
        }
        return nil
    }

    private let music: MusicModel
    private let prepareMenu: () -> Void
    private let openLyricLibrary: () -> Void
    private let openLyricImport: () -> Void
    private var buttons: [ToolButton] = []
    private var currentHover: AttachedLyricsHeader.Item?
    private var currentCover: NSColor?
    private weak var optionsMenu: NSMenu?
    private var afterOptionsMenu: (() -> Void)?
    var isShowingOptions: Bool { optionsMenu != nil }

    init(music: MusicModel, prepareMenu: @escaping () -> Void, openLyricLibrary: @escaping () -> Void,
         openLyricImport: @escaping () -> Void) {
        self.music = music
        self.prepareMenu = prepareMenu
        self.openLyricLibrary = openLyricLibrary
        self.openLyricImport = openLyricImport
        super.init(frame: .zero)
        for (index, tool) in Self.tools.enumerated() {
            let button = ToolButton(symbol: tool.symbol, name: tool.name, identifier: tool.identifier,
                                    pointSize: tool.item == .options ? 10 : 13, weight: tool.item == .options ? .medium : .semibold)
            button.tag = index
            button.target = self
            button.action = #selector(activateTool(_:))
            addSubview(button)
            buttons.append(button)
        }
    }

    required init?(coder: NSCoder) { nil }

    override func viewDidChangeEffectiveAppearance() {
        super.viewDidChangeEffectiveAppearance()
        needsDisplay = true
    }

    override func draw(_ dirtyRect: NSRect) {
        super.draw(dirtyRect)
        let capsule = bounds.insetBy(dx: 0, dy: 2)
        guard capsule.width > 0, capsule.height > 0 else { return }
        let radius = min(capsule.height, capsule.width) / 2
        let dark = effectiveAppearance.bestMatch(from: [.aqua, .darkAqua]) == .darkAqua
        let path = NSBezierPath(roundedRect: capsule, xRadius: radius, yRadius: radius)
        let footprint = Self.tools.reduce(CGRect.null) { $0.union($1.frame(in: bounds)) }
        if !footprint.isEmpty {
            // Keep the corners of the native targets hittable where they extend beyond the visible capsule.
            NSGraphicsContext.saveGraphicsState()
            let outside = NSBezierPath(rect: bounds)
            outside.append(path)
            outside.windingRule = .evenOdd
            outside.addClip()
            let coverage = dark ? NSColor.black.withAlphaComponent(0.02)
                : NSColor(srgbRed: 0.62, green: 0.66, blue: 0.73, alpha: 0.02)
            coverage.setFill()
            footprint.fill()
            NSGraphicsContext.restoreGraphicsState()
        }
        let tint = dark ? NSColor(srgbRed: 0.64, green: 0.64, blue: 0.64, alpha: 0.032)
            : NSColor(srgbRed: 0.35, green: 0.37, blue: 0.41, alpha: 0.069)
        tint.setFill()
        path.fill()
    }

    override func layout() {
        super.layout()
        for (tool, button) in zip(Self.tools, buttons) {
            let frame = tool.frame(in: bounds)
            button.isHidden = frame.isEmpty
            button.frame = frame.isEmpty ? .zero : frame
        }
    }

    func offsetUnavailableReason(for item: AttachedLyricsHeader.Item) -> String? {
        guard let delta = item.offsetDelta else { return nil }
        guard music.currentTrackAllowsLyrics, !music.currentTrackIsInstrumental else {
            return "当前曲目不支持调整歌词时移"
        }
        if delta < 0 ? music.offset <= -60 : music.offset >= 60 { return "已达到歌词时移上限" }
        return nil
    }

    func update(header: AttachedLyricsHeader, cover: NSColor?, animated: Bool) {
        let tintChanged = currentHover != header.hovered || currentCover != cover
        for (tool, button) in zip(Self.tools, buttons) {
            if tintChanged || button.contentTintColor == nil {
                button.contentTintColor = header.tint(for: tool.item, cover: cover)
            }
            if tool.item.offsetDelta != nil {
                let reason = offsetUnavailableReason(for: tool.item)
                let enabled = reason == nil
                if button.isEnabled != enabled { button.isEnabled = enabled }
                let help = reason ?? tool.item.offsetHint(at: music.offset)
                if button.accessibilityHelp() != help { button.setAccessibilityHelp(help) }
                if button.toolTip != reason { button.toolTip = reason }
            }
            button.updateFeedback(button.isEnabled ? header.backgroundOpacity(for: tool.item) : 0, animated: animated)
        }
        currentHover = header.hovered
        currentCover = cover
    }

    @objc private func activateTool(_ sender: NSButton) {
        let item = Self.tools[sender.tag].item
        switch item {
        case .options: showOptions(from: sender)
        case .offsetDown, .offsetUp:
            if offsetUnavailableReason(for: item) == nil, let delta = item.offsetDelta { music.adjustOffset(delta) }
        default: break
        }
    }

    private func showOptions(from button: NSButton) {
        prepareMenu()
        let menu = NSMenu()
        menu.autoenablesItems = false
        menu.font = .menuFont(ofSize: 12)
        let volume = MenuVolumeView()
        let volumeItem = NSMenuItem(title: "系统音量", action: nil, keyEquivalent: "")
        volumeItem.view = volume
        menu.addItem(volumeItem)
        menu.addItem(.separator())
        let reset = add("重置歌词时移", to: menu, action: #selector(resetOffset(_:)),
                        enabled: music.currentTrackAllowsLyrics && music.offset != 0)
        if music.currentTrackAllowsLyrics, let track = music.track {
            reset.representedObject = music.lyricLibrary.id(for: track)
            reset.badge = NSMenuItemBadge(string: "目前 \(AttachedLyricsHeader.offsetLabel(music.offset))")
        }
        let sources = NSMenu()
        sources.autoenablesItems = false
        sources.font = menu.font
        sources.delegate = self
        menuNeedsUpdate(sources)
        let sourceMenu = add("切换歌词来源", to: menu, action: nil, enabled: music.currentTrackAllowsLyrics)
        sourceMenu.submenu = sources
        add("打开歌词管理…", to: menu, action: #selector(showLyricLibrary))
        optionsMenu = menu
        volume.start(preview: music.previewSpectrum != nil)
        let menuY = button.isFlipped ? button.bounds.maxY + 3 : button.bounds.minY - 3
        menu.popUp(positioning: nil, at: CGPoint(x: button.bounds.minX, y: menuY), in: button)
        volume.stop()
        optionsMenu = nil
        let action = afterOptionsMenu
        afterOptionsMenu = nil
        action?()
    }

    func menuNeedsUpdate(_ menu: NSMenu) {
        menu.removeAllItems()
        for source in music.lyricSourceChoices {
            let item = add(source.title, to: menu, action: #selector(selectSource(_:)))
            item.representedObject = source.rawValue
            item.state = source == music.selectedLyricSource ? .on : .off
        }
        if let message = music.lyricSourceMessage {
            menu.addItem(withTitle: message, action: nil, keyEquivalent: "").isEnabled = false
        }
        if !menu.items.isEmpty { menu.addItem(.separator()) }
        add("导入本地歌词…", to: menu, action: #selector(importLyrics), enabled: music.currentTrackAllowsLyrics).keyEquivalent = "i"
    }

    @discardableResult
    private func add(_ title: String, to menu: NSMenu, action: Selector?, enabled: Bool = true) -> NSMenuItem {
        let item = menu.addItem(withTitle: title, action: action, keyEquivalent: "")
        item.target = self
        item.isEnabled = enabled
        return item
    }

    @objc private func resetOffset(_ item: NSMenuItem) {
        guard let key = item.representedObject as? String else { return }
        music.adjustOffset(-music.lyricOffset(for: key), for: key)
    }

    @objc private func importLyrics() {
        afterOptionsMenu = openLyricImport
        optionsMenu?.cancelTracking()
    }

    @objc private func showLyricLibrary() {
        if isShowingOptions { afterOptionsMenu = openLyricLibrary }
        else { openLyricLibrary() }
    }

    @objc private func selectSource(_ sender: NSMenuItem) {
        guard let identifier = sender.representedObject as? String,
              let source = MusicModel.LyricSource(rawValue: identifier) else { return }
        music.chooseLyricSource(source)
    }

    private final class MenuVolumeView: NSView {
        private let audio = SystemOutputVolume()
        private let slider = NSSlider(value: 0, minValue: 0, maxValue: 100, target: nil, action: nil)
        private let speaker = NSImageView()
        private let readout = NSTextField(labelWithString: "")

        init() {
            super.init(frame: NSRect(x: 0, y: 0, width: 182, height: 32))
            autoresizingMask = [.width]
            speaker.imageScaling = .scaleNone
            speaker.contentTintColor = .secondaryLabelColor
            speaker.setAccessibilityElement(false)
            slider.controlSize = .small
            slider.isContinuous = true
            slider.target = self
            slider.action = #selector(changeVolume(_:))
            slider.setAccessibilityLabel("系统音量")
            slider.setAccessibilityIdentifier("LumiBar.attached.volumeSlider")
            readout.font = .monospacedDigitSystemFont(ofSize: 11, weight: .regular)
            readout.textColor = .secondaryLabelColor
            readout.lineBreakMode = .byTruncatingTail
            addSubview(speaker)
            addSubview(slider)
            addSubview(readout)
            audio.onChange = { [weak self] in self?.update() }
        }

        required init?(coder: NSCoder) { nil }

        func start(preview: Bool) {
            audio.start(preview: preview)
            update()
        }

        func stop() { audio.stop() }

        override func layout() {
            super.layout()
            let center = bounds.midY
            let right = bounds.maxX - 12
            speaker.frame = NSRect(x: 12, y: center - 8, width: 16, height: 16)
            slider.frame = NSRect(x: 35, y: center - 11, width: max(0, right - 35 - 38), height: 22)
            let readoutX: CGFloat = slider.isHidden ? 35 : right - 32
            readout.frame = NSRect(x: readoutX, y: center - 7, width: right - readoutX, height: 14)
        }

        private func update() {
            let name = audio.muted ? "speaker.slash.fill" : "speaker.wave.2.fill"
            speaker.image = NSImage(systemSymbolName: name, accessibilityDescription: nil)?
                .withSymbolConfiguration(.init(pointSize: 11, weight: .medium))
            let hidesSlider = audio.level == nil
            if slider.isHidden != hidesSlider {
                slider.isHidden = hidesSlider
                needsLayout = true
            }
            readout.alignment = slider.isHidden ? .left : .right
            readout.setAccessibilityElement(slider.isHidden)
            if let level = audio.level {
                slider.doubleValue = audio.muted ? 0 : level * 100
                readout.stringValue = Int(slider.doubleValue.rounded()).formatted() + "%"
            } else {
                readout.stringValue = "音量由输出设备控制"
            }
        }

        @objc private func changeVolume(_ sender: NSSlider) {
            audio.setLevel(sender.doubleValue / 100)
            if let level = audio.level { sender.doubleValue = audio.muted ? 0 : level * 100 }
        }
    }

    private final class ToolButton: NSButton {
        private let feedback = CALayer()

        init(symbol: String, name: String, identifier: String, pointSize: CGFloat = 13, weight: NSFont.Weight = .semibold) {
            super.init(frame: .zero)
            image = NSImage(systemSymbolName: symbol, accessibilityDescription: nil)?
                .withSymbolConfiguration(.init(pointSize: pointSize, weight: weight))
            setAccessibilityLabel(name)
            setAccessibilityIdentifier("LumiBar.attached." + identifier)
            imagePosition = .imageOnly
            isBordered = false
            focusRingType = .none
            clipsToBounds = true
        }

        required init?(coder: NSCoder) { nil }

        override func acceptsFirstMouse(for event: NSEvent?) -> Bool { true }

        override func layout() {
            super.layout()
            if feedback.superlayer == nil {
                wantsLayer = true
                feedback.cornerRadius = 5
                feedback.opacity = 0
                layer?.addSublayer(feedback)
            }
            CATransaction.begin()
            CATransaction.setDisableActions(true)
            feedback.frame = bounds.insetBy(dx: 0, dy: 3)
            effectiveAppearance.performAsCurrentDrawingAppearance {
                feedback.backgroundColor = NSColor.labelColor.cgColor
            }
            CATransaction.commit()
        }

        override func viewDidChangeEffectiveAppearance() {
            super.viewDidChangeEffectiveAppearance()
            needsLayout = true
            needsDisplay = true
        }

        func updateFeedback(_ opacity: Double, animated: Bool) {
            guard feedback.opacity != Float(opacity) else { return }
            let previous = feedback.presentation()?.opacity ?? feedback.opacity
            CATransaction.begin()
            CATransaction.setDisableActions(true)
            feedback.opacity = Float(opacity)
            CATransaction.commit()
            if animated {
                let animation = CABasicAnimation(keyPath: "opacity")
                animation.fromValue = previous
                animation.duration = 0.13
                animation.timingFunction = CAMediaTimingFunction(name: .easeOut)
                feedback.add(animation, forKey: "opacity")
            } else {
                feedback.removeAnimation(forKey: "opacity")
            }
        }
    }
}
