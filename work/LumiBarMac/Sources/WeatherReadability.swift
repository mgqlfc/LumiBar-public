import SwiftUI

enum WeatherReadability {
    static func matte(dark: Bool, opaque: Bool) -> Color {
        Color.rgb(dark ? 0x25252A : 0xFAF8F5)
            .opacity(opaque ? 1 : (dark ? 0.92 : 0.88))
    }

    static func sectionCard(dark: Bool, opaque: Bool) -> Color {
        Color.rgb(dark ? 0x25252A : 0xFFFFFF)
            .opacity(opaque ? 1 : (dark ? 0.64 : 0.58))
    }

    static func readingInk(dark: Bool) -> Color {
        Color.rgb(dark ? 0xD6D2DA : 0x514D54)
    }

    static func selectedInk(tint: Color, dark: Bool) -> Color {
        tint.mix(with: dark ? .white : .black, by: dark ? 0.30 : 0.44)
    }
}

struct AirQualityStyle {
    let tint: Color
    let limeInk: Color?
    var ink: Color { limeInk ?? tint }

    init(_ value: Double?, dark: Bool) {
        guard let value, value.isFinite, value >= 0 else {
            tint = .secondary
            limeInk = nil
            return
        }
        // The light chart yellow is too pale for small labels on glass.
        if value > 50 && value <= 100 {
            tint = Color.rgb(dark ? 0xD6E575 : 0xC5CF21)
            limeInk = Color.rgb(dark ? 0xE4EF99 : 0x45484E)
            return
        }
        limeInk = nil
        tint = switch value {
        case ...50: Color.rgb(dark ? 0x82D1A7 : 0x257956)
        case ...150: Color.rgb(dark ? 0xF4A067 : 0xB65016)
        case ...200: Color.rgb(dark ? 0xF58E95 : 0xAE3C4A)
        case ...300: Color.rgb(dark ? 0xCE9AEB : 0x7C438B)
        default: Color.rgb(dark ? 0xD46A8E : 0x1C1C1E)
        }
    }
}
