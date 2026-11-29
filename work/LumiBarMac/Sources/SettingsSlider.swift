import AppKit
import SwiftUI

struct SettingsSlider: View {
    let label: String
    @Binding var value: Double
    let range: ClosedRange<Double>
    let step: Double

    var body: some View {
        if (range.upperBound - range.lowerBound) / step > 15.5 {
            TicklessSettingsSlider(label: label, value: $value, range: range, step: step)
                .frame(maxWidth: .infinity)
        } else {
            Slider(value: $value, in: range, step: step).accessibilityLabel(label)
        }
    }
}

private struct TicklessSettingsSlider: NSViewRepresentable {
    let label: String
    @Binding var value: Double
    let range: ClosedRange<Double>
    let step: Double
    @Environment(\.isEnabled) private var enabled

    func makeCoordinator() -> Coordinator { Coordinator(self) }

    func makeNSView(context: Context) -> QuantizedSettingsSlider {
        let slider = QuantizedSettingsSlider()
        slider.isContinuous = true
        slider.numberOfTickMarks = 0
        slider.setContentHuggingPriority(.defaultLow, for: .horizontal)
        slider.target = context.coordinator
        slider.action = #selector(Coordinator.changed(_:))
        slider.setAccessibilityLabel(label)
        return slider
    }

    func updateNSView(_ slider: QuantizedSettingsSlider, context: Context) {
        context.coordinator.parent = self
        slider.minValue = range.lowerBound
        slider.maxValue = range.upperBound
        slider.step = step
        slider.altIncrementValue = step
        slider.doubleValue = value
        slider.isEnabled = enabled
        slider.setAccessibilityLabel(label)
    }

    @MainActor final class Coordinator: NSObject {
        var parent: TicklessSettingsSlider

        init(_ parent: TicklessSettingsSlider) { self.parent = parent }

        @objc func changed(_ sender: QuantizedSettingsSlider) {
            let snapped = sender.quantized(sender.doubleValue)
            if sender.doubleValue != snapped { sender.doubleValue = snapped }
            if parent.value != snapped { parent.value = snapped }
        }
    }
}

final class QuantizedSettingsSlider: NSSlider {
    var step = 1.0

    func quantized(_ value: Double) -> Double {
        let increments = ((value - minValue) / step).rounded()
        return min(maxValue, max(minValue, minValue + increments * step))
    }

    override func keyDown(with event: NSEvent) {
        guard event.modifierFlags.intersection([.command, .control]).isEmpty else {
            super.keyDown(with: event)
            return
        }
        let horizontal = userInterfaceLayoutDirection == .rightToLeft ? -step : step
        switch event.specialKey {
        case .leftArrow: _ = apply(doubleValue - horizontal)
        case .rightArrow: _ = apply(doubleValue + horizontal)
        case .downArrow: _ = apply(doubleValue - step)
        case .upArrow: _ = apply(doubleValue + step)
        default: super.keyDown(with: event)
        }
    }

    override func accessibilityPerformIncrement() -> Bool { apply(doubleValue + step) }
    override func accessibilityPerformDecrement() -> Bool { apply(doubleValue - step) }

    override func setAccessibilityValue(_ accessibilityValue: Any?) {
        guard let value = accessibilityValue as? NSNumber else {
            super.setAccessibilityValue(accessibilityValue)
            return
        }
        _ = apply(value.doubleValue)
    }

    private func apply(_ proposed: Double) -> Bool {
        guard isEnabled, proposed.isFinite else { return false }
        let next = quantized(proposed)
        guard next != doubleValue else { return true }
        doubleValue = next
        sendAction(action, to: target)
        NSAccessibility.post(element: self, notification: .valueChanged)
        return true
    }
}
