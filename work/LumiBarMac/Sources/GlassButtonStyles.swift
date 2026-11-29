import SwiftUI

struct GlassIconButtonStyle: ButtonStyle {
    func makeBody(configuration: Configuration) -> some View {
        configuration.label.modifier(GlassButtonFeedback(shape: Circle(), pressed: configuration.isPressed))
    }
}

struct GlassPillButtonStyle: ButtonStyle {
    func makeBody(configuration: Configuration) -> some View {
        configuration.label.modifier(GlassButtonFeedback(shape: Capsule(), pressed: configuration.isPressed))
    }
}

struct SidebarItemButtonStyle: ButtonStyle {
    let selected: Bool

    func makeBody(configuration: Configuration) -> some View {
        configuration.label.modifier(GlassButtonFeedback(shape: RoundedRectangle(cornerRadius: 10),
                                                        pressed: configuration.isPressed, drawsFill: !selected))
    }
}

private struct GlassButtonFeedback<Outline: Shape>: ViewModifier {
    let shape: Outline
    let pressed: Bool
    var drawsFill = true
    @ViewState private var hovered = false
    @Environment(\.isEnabled) private var enabled
    @Environment(\.accessibilityReduceMotion) private var reduceMotion

    func body(content: Content) -> some View {
        let fill = enabled && drawsFill ? (pressed ? 0.16 : hovered ? 0.085 : 0) : 0
        let scale = enabled && pressed && !reduceMotion ? 0.96 : 1.0
        content
            .background(.primary.opacity(fill), in: shape)
            .scaleEffect(scale)
            .contentShape(Rectangle())
            .opacity(enabled ? 1 : 0.46)
            .onHover { hovered = $0 }
            .animation(reduceMotion ? nil : .easeOut(duration: 0.12), value: fill)
            .animation(reduceMotion ? nil : .easeOut(duration: 0.12), value: scale)
    }
}
