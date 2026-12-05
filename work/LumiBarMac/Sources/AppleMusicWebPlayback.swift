import AppKit
import ApplicationServices
import Foundation
import OSLog

enum AppleMusicWebPlayback {
    static let firefoxID = "org.mozilla.firefox"
    static let safariID = "com.apple.Safari"
    static let safariPlaybackID = "com.apple.WebKit.GPU"
    private static let checksWebPlayback = ProcessInfo.processInfo.arguments.contains("--check-web-playback")
    private static let logger = Logger(subsystem: "com.lumibar.macos", category: "web-playback")

    static func report(_ message: @autoclosure () -> String) {
        guard checksWebPlayback else { return }
        let entry = message()
        logger.notice("\(entry, privacy: .public)")
    }

    static var canReadWebControls: Bool { AXIsProcessTrusted() }

    static func requestWebControlAccess() -> Bool {
        AXIsProcessTrustedWithOptions(["AXTrustedCheckOptionPrompt": true] as CFDictionary)
    }

    struct Sample: Sendable {
        let duration: Double
        let position: Double
        let observedAt: Date
    }

    static func supportsBrowser(_ identifier: String?) -> Bool {
        identifier == firefoxID || identifier == safariID
    }

    static func reads(_ track: Track) -> Bool {
        track.systemSession && track.pid > 0
            && (supportsBrowser(track.player.rawValue) || track.player.rawValue == safariPlaybackID)
    }

    static func sameTrack(_ a: Track, _ b: Track) -> Bool {
        a.player == b.player && a.pid == b.pid && a.title == b.title && a.artist == b.artist && a.album == b.album
    }

    static func sample(for track: Track) -> Sample? {
        guard reads(track) else { return nil }
        guard canReadWebControls else {
            report("Accessibility unavailable")
            return nil
        }
        let browserPID: pid_t
        if track.player.rawValue == safariPlaybackID {
            let safari = NSRunningApplication.runningApplications(withBundleIdentifier: safariID)
            guard safari.count == 1, let pid = safari.first?.processIdentifier else { return nil }
            browserPID = pid
        } else {
            browserPID = track.pid
        }
        return Probe().sample(browserPID: browserPID, for: track)
    }

    private struct Probe {
        let deadline = ContinuousClock.now + .milliseconds(850)

        func sample(browserPID: pid_t, for track: Track) -> Sample? {
            let app = AXUIElementCreateApplication(browserPID)
            if track.player.rawValue == firefoxID {
                // Firefox starts exposing its web accessibility tree after the application role is queried.
                _ = attribute(app, kAXRoleAttribute)
            }
            let preferred = [element(app, kAXFocusedWindowAttribute), element(app, kAXMainWindowAttribute)].compactMap { $0 }
            let windows = preferred + (attribute(app, kAXWindowsAttribute) as? [AXUIElement] ?? [])
            var visited = Set<AXUIElement>()
            var match: Sample?
            for window in windows where visited.insert(window).inserted {
                guard ContinuousClock.now < deadline else { return nil }
                guard (attribute(window, kAXMinimizedAttribute) as? Bool) != true, let bounds = frame(window) else { continue }
                let pages = walk(window, limit: 450, before: deadline, stopsAtDocument: true).filter(isAppleMusicPage)
                for page in pages {
                    guard let sample = sample(in: page, bounds: bounds, for: track, before: deadline) else { continue }
                    guard match == nil else { return nil }
                    match = sample
                }
            }
            return ContinuousClock.now < deadline ? match : nil
        }

        private func isAppleMusicPage(_ node: AXUIElement) -> Bool {
            guard isDocument(node) else { return false }
            return [kAXURLAttribute, kAXDocumentAttribute].contains { name in
                guard let url = URL(string: string(node, name)) else { return false }
                return url.scheme == "https" && url.host?.lowercased() == "music.apple.com" &&
                    url.user == nil && url.password == nil && (url.port == nil || url.port == 443)
            }
        }

        private func sample(in page: AXUIElement, bounds: CGRect, for track: Track,
                                   before deadline: ContinuousClock.Instant) -> Sample? {
            let content = walk(page, limit: 1_200, before: deadline)
            let progressLabels: Set<String> = ["播放进度", "播放進度", "播放進展", "playback position", "playback progress"]
            let sliders = content.filter { node in
                guard role(node) == kAXSliderRole, let box = frame(node), box.width > 4,
                      bounds.contains(CGPoint(x: box.midX, y: box.midY)), box.maxY >= bounds.maxY - 145 else { return false }
                return labels(node).contains { progressLabels.contains($0.lowercased()) }
            }
            guard sliders.count == 1, let slider = sliders.first, let sliderFrame = frame(slider),
                  let maximum = (attribute(slider, kAXMaxValueAttribute) as? NSNumber)?.doubleValue,
                  let progress = (attribute(slider, kAXValueAttribute) as? NSNumber)?.doubleValue,
                  (6...86_400).contains(maximum), (0...maximum).contains(progress) else { return nil }
            let observedAt = Date.now

            let title = LyricRecording.identity(track.title)
            let artist = LyricRecording.identity(track.artist)
            guard !title.isEmpty, !artist.isEmpty else { return nil }
            let footer = CGRect(x: bounds.minX, y: sliderFrame.minY - 76, width: bounds.width,
                                height: sliderFrame.height + 96).intersection(bounds)
            let metadataRoles: Set<String> = [kAXStaticTextRole, "AXLink", kAXGroupRole, kAXButtonRole, kAXImageRole]
            let expectedToggle: Set<String> = track.playing ? ["pause", "暂停", "暫停"] : ["play", "播放"]
            var titles: [CGRect] = []
            var artists: [CGRect] = []
            var playbackStateAgrees = false
            for node in content {
                guard ContinuousClock.now < deadline else { return nil }
                let type = role(node)
                guard metadataRoles.contains(type), let box = frame(node), box.width > 0, box.height > 0,
                      footer.contains(CGPoint(x: box.midX, y: box.midY)) else { continue }
                let values = labels(node) + (type == kAXStaticTextRole ? [string(node, kAXValueAttribute)] : [])
                if type == kAXButtonRole, values.contains(where: { expectedToggle.contains($0.lowercased()) }) {
                    playbackStateAgrees = true
                }
                for value in values {
                    if LyricRecording.identity(value) == title { titles.append(box) }
                    let pieces = value.split(separator: "·", maxSplits: 1)
                    if LyricRecording.identity(pieces.first.map(String.init) ?? value) == artist { artists.append(box) }
                }
            }
            let metadataAgrees = titles.contains { title in
                artists.contains { artist in abs(title.minX - artist.minX) <= 24 && (0...37).contains(artist.minY - title.minY) }
            }
            guard metadataAgrees, playbackStateAgrees else {
                AppleMusicWebPlayback.report("Apple Music footer matches metadata: \(metadataAgrees), playback: \(playbackStateAgrees)")
                return nil
            }
            return Sample(duration: maximum, position: progress, observedAt: observedAt)
        }

        private func walk(_ root: AXUIElement, limit: Int, before deadline: ContinuousClock.Instant,
                                 stopsAtDocument: Bool = false) -> [AXUIElement] {
            var queue = [root]
            var cursor = 0
            var discovered = Set<AXUIElement>()
            var nodes: [AXUIElement] = []
            while cursor < queue.count, nodes.count < limit, ContinuousClock.now < deadline {
                let node = queue[cursor]
                cursor += 1
                guard discovered.insert(node).inserted else { continue }
                nodes.append(node)
                if !stopsAtDocument || !isDocument(node) {
                    queue.append(contentsOf: attribute(node, kAXChildrenAttribute) as? [AXUIElement] ?? [])
                }
            }
            return nodes
        }

        private func isDocument(_ node: AXUIElement) -> Bool { ["AXWebArea", "AXDocument"].contains(role(node)) }
        private func role(_ node: AXUIElement) -> String { string(node, kAXRoleAttribute) }
        private func labels(_ node: AXUIElement) -> [String] {
            [kAXTitleAttribute, kAXDescriptionAttribute, "AXLabel"].map { string(node, $0).trimmingCharacters(in: .whitespacesAndNewlines) }
        }

        private func attribute(_ node: AXUIElement, _ name: String) -> CFTypeRef? {
            let remaining = ContinuousClock.now.duration(to: deadline)
            guard remaining > .zero else { return nil }
            let (seconds, attoseconds) = remaining.components
            let timeout = min(0.20, Double(seconds) + Double(attoseconds) / 1e18)
            guard AXUIElementSetMessagingTimeout(node, Float(timeout)) == .success else { return nil }
            var value: CFTypeRef?
            return AXUIElementCopyAttributeValue(node, name as CFString, &value) == .success ? value : nil
        }

        private func string(_ node: AXUIElement, _ key: String) -> String {
            let value = attribute(node, key)
            return (value as? String) ?? (value as? URL)?.absoluteString ?? ""
        }

        private func element(_ node: AXUIElement, _ key: String) -> AXUIElement? {
            guard let value = attribute(node, key), CFGetTypeID(value) == AXUIElementGetTypeID() else { return nil }
            return (value as! AXUIElement)
        }

        private func frame(_ node: AXUIElement) -> CGRect? {
            guard let position = attribute(node, kAXPositionAttribute), CFGetTypeID(position) == AXValueGetTypeID(),
                  let size = attribute(node, kAXSizeAttribute), CFGetTypeID(size) == AXValueGetTypeID() else { return nil }
            var point = CGPoint.zero
            var dimensions = CGSize.zero
            guard AXValueGetValue(position as! AXValue, .cgPoint, &point), AXValueGetValue(size as! AXValue, .cgSize, &dimensions) else { return nil }
            return CGRect(origin: point, size: dimensions)
        }
    }
}
