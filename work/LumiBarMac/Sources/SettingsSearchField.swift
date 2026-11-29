import AppKit
import SwiftUI

struct SettingsAnchor: ViewModifier {
    let id: String
    let highlighted: Bool
    let isSection: Bool

    func body(content: Content) -> some View {
        content
            .overlay {
                if highlighted {
                    RoundedRectangle(cornerRadius: 7)
                        .strokeBorder(Color.accentColor.opacity(0.72), lineWidth: 1.5)
                        .padding(-3)
                        .allowsHitTesting(false)
                        .accessibilityHidden(true)
                }
            }
            .padding(.top, isSection ? SettingsFormTopFade.height + 5 : 0)
            .id(id)
            .padding(.top, isSection ? -(SettingsFormTopFade.height + 5) : 0)
    }
}

struct SettingsFormTopFade: ViewModifier {
    static let height: CGFloat = 9
    @ViewState private var scrolled = false
    @Environment(\.accessibilityReduceMotion) private var reduceMotion

    func body(content: Content) -> some View {
        content
            .onScrollGeometryChange(for: Bool.self) { $0.contentOffset.y + $0.contentInsets.top > 1 } action: { _, next in
                scrolled = next
            }
            .mask {
                VStack(spacing: 0) {
                    LinearGradient(colors: [.white.opacity(scrolled ? 0 : 1), .white], startPoint: .top, endPoint: .bottom)
                        .frame(height: Self.height)
                    Rectangle().fill(.white)
                }
                .animation(reduceMotion ? nil : .easeOut(duration: 0.12), value: scrolled)
            }
    }
}

@MainActor
protocol SettingsSearchHost: AnyObject {
    var settingsSearchField: NSSearchField? { get set }
}

private final class HostedSettingsSearchField: NSSearchField {
    override func viewDidMoveToWindow() {
        super.viewDidMoveToWindow()
        (window as? SettingsSearchHost)?.settingsSearchField = self
    }
}

struct SettingsSearchField: NSViewRepresentable {
    @Binding var query: String
    var blurRequest: Int
    var move: (Int) -> Bool
    var submit: () -> Bool
    var cancel: () -> Bool

    func makeCoordinator() -> Coordinator { Coordinator(self) }

    func makeNSView(context: Context) -> NSSearchField {
        let field = HostedSettingsSearchField()
        field.delegate = context.coordinator
        field.placeholderString = "搜索设置…  ⌘F"
        field.font = .systemFont(ofSize: 12)
        field.setAccessibilityLabel("搜索设置")
        field.setAccessibilityIdentifier("LumiBar.settings.search")
        return field
    }

    func updateNSView(_ field: NSSearchField, context: Context) {
        let coordinator = context.coordinator
        coordinator.parent = self
        if field.stringValue != query { field.stringValue = query }

        if coordinator.blurRequest != blurRequest {
            coordinator.blurRequest = blurRequest
            Task { @MainActor [weak field] in
                guard let field, let editor = field.currentEditor(),
                      field.window?.firstResponder === editor else { return }
                field.window?.makeFirstResponder(nil)
            }
        }
    }

    final class Coordinator: NSObject, NSSearchFieldDelegate {
        var parent: SettingsSearchField
        var blurRequest = 0

        init(_ parent: SettingsSearchField) { self.parent = parent }

        func controlTextDidChange(_ notification: Notification) {
            guard let field = notification.object as? NSSearchField else { return }
            parent.query = field.stringValue
        }

        func control(_ control: NSControl, textView: NSTextView, doCommandBy command: Selector) -> Bool {
            guard !textView.hasMarkedText() else { return false }
            switch command {
            case #selector(NSResponder.moveDown(_:)): return parent.move(1)
            case #selector(NSResponder.moveUp(_:)): return parent.move(-1)
            case #selector(NSResponder.insertNewline(_:)): return parent.submit()
            case #selector(NSResponder.cancelOperation(_:)): return parent.cancel()
            default: return false
            }
        }
    }
}
