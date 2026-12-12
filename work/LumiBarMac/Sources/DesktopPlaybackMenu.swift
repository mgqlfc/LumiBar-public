import AppKit
import ApplicationServices

/// App-scoped transport for a known desktop player while a browser owns Now Playing.
/// Never use a global media key or the focused application's menu.
actor DesktopPlaybackMenu {
    static let shared = DesktopPlaybackMenu()

    private struct Controls {
        let playing: Bool
        let toggle: AXUIElement
        let previous: AXUIElement
        let next: AXUIElement
    }

    func playing(_ track: Track) -> Bool? { controls(for: track)?.playing }

    func send(_ command: SystemMedia.Command, to track: Track) -> Bool {
        if case .seek = command { return false }
        guard let controls = controls(for: track) else { return false }
        let target: AXUIElement
        switch command {
        case .playPause:
            // A just-arrived player event may have already performed the requested change.
            if controls.playing != track.playing { return true }
            target = controls.toggle
        case .previous: target = controls.previous
        case .next: target = controls.next
        case .seek: return false
        }
        var pid: pid_t = 0
        guard AXUIElementGetPid(target, &pid) == .success, pid == track.pid,
              enabled(target), !Task.isCancelled else { return false }
        return AXUIElementPerformAction(target, kAXPressAction as CFString) == .success
    }

    private func controls(for track: Track) -> Controls? {
        guard track.player != .netease, track.player.isKnownDesktopMusic, track.isVerifiedMusic,
              track.systemSession, track.pid > 0, !Task.isCancelled, AXIsProcessTrusted(),
              let running = NSRunningApplication(processIdentifier: track.pid),
              running.bundleIdentifier == track.player.rawValue, !running.isTerminated else { return nil }
        let app = AXUIElementCreateApplication(track.pid)
        AXUIElementSetMessagingTimeout(app, 0.2)
        guard let bar = attribute(app, kAXMenuBarAttribute),
              CFGetTypeID(bar) == AXUIElementGetTypeID() else { return nil }
        for header in children(bar as! AXUIElement) {
            guard !Task.isCancelled else { return nil }
            guard let title = attribute(header, kAXTitleAttribute) as? String,
                  ["控制", "播放控制", "播放器", "播放", "Controls", "Playback", "Player"].contains(title),
                  let menu = children(header).first else { continue }
            let items = children(menu)
            var play: AXUIElement?, pause: AXUIElement?, previous: AXUIElement?, next: AXUIElement?
            for item in items {
                guard let title = attribute(item, kAXTitleAttribute) as? String else { continue }
                switch title {
                case "播放", "开始播放", "继续播放", "Play", "Resume": if enabled(item) { play = item }
                case "暂停", "Pause": if enabled(item) { pause = item }
                case "上一首", "上一曲", "上一首歌曲", "上一个", "Previous", "Previous Track", "Previous Song": previous = item
                case "下一首", "下一曲", "下一首歌曲", "下一个", "Next", "Next Track", "Next Song": next = item
                default: break
                }
            }
            // Exclude ambiguous menus and generic "Play" actions on selected files.
            guard let previous, let next, (play == nil) != (pause == nil), let toggle = pause ?? play else { continue }
            return Controls(playing: pause != nil, toggle: toggle, previous: previous, next: next)
        }
        return nil
    }

    private func attribute(_ node: AXUIElement, _ key: String) -> CFTypeRef? {
        var value: CFTypeRef?
        guard AXUIElementCopyAttributeValue(node, key as CFString, &value) == .success else { return nil }
        return value
    }

    private func children(_ node: AXUIElement) -> [AXUIElement] {
        attribute(node, kAXChildrenAttribute) as? [AXUIElement] ?? []
    }

    private func enabled(_ node: AXUIElement) -> Bool {
        (attribute(node, kAXEnabledAttribute) as? NSNumber)?.boolValue == true
    }
}
