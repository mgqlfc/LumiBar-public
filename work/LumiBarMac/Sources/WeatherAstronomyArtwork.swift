import ImageIO
import SwiftUI

@MainActor
enum WeatherAstronomyArtwork {
    private static let moonTexture: Image? = {
        guard let url = Bundle.main.url(forResource: "WeatherMoonTexture", withExtension: "png"),
              let source = CGImageSourceCreateWithURL(url as CFURL, nil),
              let bitmap = CGImageSourceCreateImageAtIndex(source, 0, nil) else { return nil }
        return Image(decorative: bitmap, scale: 1)
    }()

    struct SunPosition {
        let progress: Double
        let twilight: Double
        let belowHorizon: CGFloat
        let isDawn: Bool

        var isTwilight: Bool { twilight > 0 }
    }

    static func sunPosition(at time: Date?, sunrise: Date?, sunset: Date?) -> SunPosition? {
        guard let time, let sunrise, let sunset, sunset > sunrise else { return nil }
        let fromRise = time.timeIntervalSince(sunrise)
        let untilSet = sunset.timeIntervalSince(time)
        let daylight = sunset.timeIntervalSince(sunrise)
        let minutesBelowHorizon = max(0, -min(fromRise, untilSet)) / 60
        let twilightMinutes = 48.0
        guard minutesBelowHorizon < twilightMinutes else { return nil }

        let distance = min(abs(fromRise), abs(untilSet)) / 60
        let transition = max(0, 1 - distance / twilightMinutes)
        return SunPosition(progress: min(1, max(0, fromRise / daylight)),
                           twilight: transition * transition * (3 - 2 * transition),
                           belowHorizon: min(14, minutesBelowHorizon / 12 * 7),
                           isDawn: abs(fromRise) <= abs(untilSet))
    }

    static func drawDaylight(in context: GraphicsContext, size: CGSize, sun: SunPosition?, dark: Bool) {
        let inset: CGFloat = 15
        let ground = size.height - 7
        let span = max(0, size.width - inset * 2)
        func point(_ progress: Double) -> CGPoint {
            CGPoint(x: inset + progress * span, y: ground - sin(progress * .pi) * (ground - 12))
        }

        let rise = point(0)
        let set = point(1)
        var arc = Path()
        arc.addLines((0...52).map { point(Double($0) / 52) })
        var sweep = arc
        sweep.closeSubpath()

        let warm = Color.rgb(sun?.isDawn == false ? 0xED7255 : 0xFF9E63)
        let twilight = sun?.twilight ?? 0
        let gold = Color.rgb(dark ? 0xFFC65E : 0xF4BE60)
        let sweepColor = gold.mix(with: warm, by: twilight)
        context.fill(sweep, with: .linearGradient(
            Gradient(stops: [
                .init(color: sweepColor.opacity(dark ? 0.15 : 0.22), location: 0),
                .init(color: sweepColor.opacity(dark ? 0.07 : 0.11), location: 0.53),
                .init(color: sweepColor.opacity(0), location: 1)
            ]),
            startPoint: CGPoint(x: 0, y: 12), endPoint: CGPoint(x: 0, y: ground)
        ))

        let horizon = Path { path in
            path.move(to: rise)
            path.addLine(to: set)
        }
        context.stroke(horizon, with: .color(.secondary.opacity(0.23)), lineWidth: 0.5)
        let horizonColor = Color.rgb(dark ? 0xFF8257 : 0xED693D)
        let shoulder = Color.rgb(dark ? 0xFFAB46 : 0xF89432)
        let noon = Color.rgb(dark ? 0xFFDC52 : 0xF1BD21)
        var sky = context
        sky.clip(to: Path(CGRect(x: 0, y: 0, width: size.width, height: ground)))
        sky.stroke(arc, with: .linearGradient(
            Gradient(colors: [horizonColor, shoulder, noon, shoulder, horizonColor]),
            startPoint: rise, endPoint: set
        ), style: StrokeStyle(lineWidth: 1.55, lineCap: .round))

        guard let sun else { return }
        let position = point(sun.progress)
        let center = CGPoint(x: position.x, y: position.y + sun.belowHorizon)
        if sun.isTwilight, span > 0 {
            let minReach = min(35, size.width / 2)
            let glowX = min(size.width - minReach, max(minReach, position.x))
            let reach = min(57, glowX, size.width - glowX)
            let glow = Gradient(stops: [
                .init(color: warm.opacity(twilight * (dark ? 0.22 : 0.28)), location: 0),
                .init(color: warm.opacity(twilight * 0.075), location: 0.48),
                .init(color: warm.opacity(0), location: 1)
            ])
            var horizonGlow = sky
            horizonGlow.translateBy(x: glowX, y: ground - 0.5)
            horizonGlow.scaleBy(x: reach, y: 13)
            horizonGlow.fill(disc(at: .zero, radius: 1),
                             with: .radialGradient(glow, center: .zero, startRadius: 0, endRadius: 1))
        }

        let amber = Color.rgb(0xFFAD49).mix(with: warm, by: twilight)
        let highlights = Color.rgb(0xFFF3BF).mix(with: .rgb(sun.isDawn ? 0xFFDBA1 : 0xFFC0A0), by: twilight)
        let corona = Gradient(stops: [
            .init(color: highlights.opacity(0.69), location: 0),
            .init(color: amber.opacity(dark ? 0.31 : 0.28), location: 0.37),
            .init(color: amber.opacity(0.09), location: 0.65),
            .init(color: amber.opacity(0), location: 1)
        ])
        sky.fill(disc(at: center, radius: 14),
                 with: .radialGradient(corona, center: center, startRadius: 0, endRadius: 14))
        let surface = Gradient(colors: [.white.mix(with: highlights, by: twilight), highlights, amber])
        let highlight = CGPoint(x: center.x - 1, y: center.y - 1.2)
        sky.fill(disc(at: center, radius: 5.7),
                 with: .radialGradient(surface, center: highlight, startRadius: 0, endRadius: 6.8))
    }

    static func moonPhase(_ rawPhase: String?, at date: Date?) -> (cycle: Double, estimated: Bool)? {
        guard let phase = rawPhase?.trimmingCharacters(in: .whitespacesAndNewlines).lowercased() else { return nil }
        let estimate = date.map(estimatedLunarCycle)
        if let number = Double(phase), (0...1).contains(number) {
            // Keep the original value but unwrap it into the day's lunation for date-to-date animation.
            let cycleOffset = estimate.map { ($0 - number).rounded() } ?? 0
            return (number + cycleOffset, false)
        }

        let representativePhase: Double
        switch phase {
        case "new-moon", "new": representativePhase = 0
        case "waxing-crescent": representativePhase = 0.14
        case "first-quarter": representativePhase = 0.25
        case "waxing-gibbous": representativePhase = 0.37
        case "full-moon", "full": representativePhase = 0.5
        case "waning-gibbous": representativePhase = 0.64
        case "last-quarter", "third-quarter": representativePhase = 0.75
        case "waning-crescent": representativePhase = 0.88
        default: return nil
        }
        return (estimate ?? representativePhase, true)
    }

    private static func estimatedLunarCycle(at date: Date) -> Double {
        // Meeus, Astronomical Formulae for Calculators, 31.4. Keep elongation unwrapped across new moon.
        let days = date.timeIntervalSince1970 / 86400 - 10957.5
        let t = days / 36525
        let t2 = t * t
        let elongation = 297.8501921 + 445267.1114034 * t - 0.0018819 * t2
        let solarAnomaly = 357.5291092 + 35999.0502909 * t - 0.0001536 * t2
        let lunarAnomaly = 134.9633964 + 477198.8675055 * t + 0.0087414 * t2
        func sine(_ degrees: Double) -> Double { sin(degrees * .pi / 180) }
        let correction = 6.289 * sine(lunarAnomaly)
            - 2.100 * sine(solarAnomaly)
            + 1.274 * sine(2 * elongation - lunarAnomaly)
            + 0.658 * sine(2 * elongation)
            + 0.214 * sine(2 * lunarAnomaly)
            + 0.110 * sine(elongation)
        return (elongation + correction) / 360
    }

    static func normalizedPhase(_ cycle: Double) -> Double { cycle - floor(cycle) }

    static func lunarIllumination(_ cycle: Double) -> Double {
        (1 - cos(normalizedPhase(cycle) * 2 * .pi)) / 2
    }

    static func drawMoonWithLight(in context: GraphicsContext, size: CGSize, phase: Double?, dark: Bool) {
        let inset: CGFloat = 16
        let artSize = CGSize(width: size.width - 2 * inset, height: size.height - 2 * inset)
        let center = CGPoint(x: size.width / 2, y: size.height / 2)
        let radius = min(artSize.width, artSize.height) * 0.44
        var moon = context
        moon.translateBy(x: inset, y: inset)

        guard let phase, phase > 0, phase < 1 else {
            drawMoon(in: moon, size: artSize, phase: phase, dark: dark)
            return
        }

        let illumination = lunarIllumination(phase)
        let strength = sqrt(illumination)
        let rimCoverage = 0.54 + 0.34 * strength
        let side: CGFloat = phase <= 0.5 ? 1 : -1
        let farRimStrength = max(0, 1 - abs(phase - 0.5) / 0.055)
        func litRim(at r: CGFloat, side: CGFloat) -> Path {
            var rim = Path()
            rim.addLines((0...32).map { index in
                let angle = (Double(index) / 32 - 0.5) * .pi * rimCoverage
                return CGPoint(x: center.x + side * r * cos(angle), y: center.y + r * sin(angle))
            })
            return rim
        }

        let moonlight = Color.rgb(dark ? 0xC2D8F7 : 0xA7C5F0)
        let rimStroke = StrokeStyle(lineWidth: 4 + 4 * strength, lineCap: .round)
        context.drawLayer { bloom in
            bloom.addFilter(.blur(radius: 6))
            bloom.stroke(litRim(at: radius + 1, side: side), with: .color(moonlight.opacity(strength * 0.68)),
                         style: rimStroke)
            if farRimStrength > 0 {
                bloom.stroke(litRim(at: radius + 1, side: -side),
                             with: .color(moonlight.opacity(strength * farRimStrength * 0.68)), style: rimStroke)
            }
        }

        drawMoon(in: moon, size: artSize, phase: phase, dark: dark)
        let silver = Color.rgb(0xE9F4FF)
        context.drawLayer { edge in
            edge.addFilter(.blur(radius: 1))
            edge.stroke(litRim(at: radius - 0.65, side: side), with: .linearGradient(
                Gradient(colors: [silver.opacity(0), silver.opacity(strength * 0.51 * (1 - farRimStrength)), silver.opacity(0)]),
                startPoint: CGPoint(x: center.x, y: center.y - radius * 0.88),
                endPoint: CGPoint(x: center.x, y: center.y + radius * 0.88)
            ), lineWidth: 1)
        }
    }

    static func drawMoon(in context: GraphicsContext, size: CGSize, phase: Double?, dark: Bool) {
        let center = CGPoint(x: size.width / 2, y: size.height / 2)
        let radius = min(size.width, size.height) * 0.44
        let silhouette = disc(at: center, radius: radius)
        guard let phase else {
            context.stroke(silhouette, with: .color(.secondary.opacity(0.32)),
                           style: StrokeStyle(lineWidth: 1, dash: [3, 3]))
            return
        }

        var moon = context
        moon.clip(to: silhouette)
        let shadowFace = Color.rgb(dark ? 0x303A4C : 0x5B6778)
        let shadowLimb = Color.rgb(dark ? 0x1A222F : 0x414E60)
        moon.fill(silhouette, with: .radialGradient(Gradient(colors: [shadowFace, shadowLimb]),
                                                     center: center, startRadius: 0, endRadius: radius))
        if let moonTexture {
            var earthshine = moon
            earthshine.opacity = 0.13
            earthshine.draw(moonTexture, in: silhouette.boundingRect)
        }

        guard phase > 0, phase < 1 else { return }
        var sunlight = moon
        if phase != 0.5 {
            let illuminated = illuminatedDisc(at: center, radius: radius, phase: phase)
            sunlight.clipToLayer { mask in
                mask.addFilter(.blur(radius: 0.95))
                mask.fill(illuminated, with: .color(.white))
            }
        }
        if let moonTexture {
            sunlight.draw(moonTexture, in: silhouette.boundingRect)
        } else {
            sunlight.fill(silhouette, with: .color(Color.rgb(0xDAD8CF)))
        }
        let litSide: CGFloat = phase <= 0.5 ? 1 : -1
        let highlight = CGPoint(x: center.x + radius * 0.24 * litSide, y: center.y - radius * 0.18)
        let lighting = Gradient(stops: [
            .init(color: Color.rgb(0xFFF6E5).opacity(0.39), location: 0),
            .init(color: Color.rgb(0xFFF6E5).opacity(0.12), location: 0.56),
            .init(color: Color.rgb(0x273449).opacity(0.12), location: 1)
        ])
        sunlight.fill(silhouette, with: .radialGradient(lighting, center: highlight,
                                                        startRadius: 0, endRadius: radius * 1.18))
    }

    private static func disc(at center: CGPoint, radius: CGFloat) -> Path {
        Path(ellipseIn: CGRect(x: center.x - radius, y: center.y - radius,
                               width: radius * 2, height: radius * 2))
    }

    private static func illuminatedDisc(at center: CGPoint, radius: CGFloat, phase: Double) -> Path {
        let side: CGFloat = phase <= 0.5 ? 1 : -1
        let terminator = cos(phase * 2 * .pi)
        let steps = 40
        let limb = (0...steps).map { step -> CGPoint in
            let angle = (Double(step) / Double(steps) - 0.5) * .pi
            return CGPoint(x: center.x + side * radius * cos(angle), y: center.y + radius * sin(angle))
        }
        let shadowEdge = limb.reversed().map { point in
            CGPoint(x: center.x + (point.x - center.x) * terminator, y: point.y)
        }
        var shape = Path()
        shape.addLines(limb + shadowEdge)
        shape.closeSubpath()
        return shape
    }
}

struct WeatherMoonPhaseArtwork: View, Animatable {
    nonisolated var cycle: Double
    let dark: Bool

    nonisolated var animatableData: Double {
        get { cycle }
        set { cycle = newValue }
    }

    var body: some View {
        Canvas { context, size in
            WeatherAstronomyArtwork.drawMoonWithLight(in: context, size: size,
                                                     phase: WeatherAstronomyArtwork.normalizedPhase(cycle), dark: dark)
        }
    }
}

struct WeatherAstronomyHalo: View {
    let colors: (Color, Color)
    let radius: CGFloat
    let strength: Double
    let phaseOffset: Double
    let allowsMotion: Bool
    @ViewState private var visible = false

    var body: some View {
        let moving = allowsMotion && visible
        TimelineView(.animation(minimumInterval: 1 / 20, paused: !moving)) { tick in
            let angle = phaseOffset + (moving ? tick.date.timeIntervalSinceReferenceDate * 2 * .pi / 9 : 0)
            Canvas { context, size in
                let center = CGPoint(x: size.width / 2, y: size.height / 2)
                let dx = cos(angle) * radius * 0.16
                let dy = sin(angle) * radius * 0.12
                let primary = CGPoint(x: center.x + dx, y: center.y + dy)
                let secondary = CGPoint(x: center.x - dx, y: center.y - dy)
                let bounds = Path(CGRect(origin: .zero, size: size))
                context.fill(bounds, with: .radialGradient(spot(colors.0, strength: strength),
                                                            center: primary, startRadius: 0, endRadius: radius))
                context.fill(bounds, with: .radialGradient(spot(colors.1, strength: strength * 0.66),
                                                            center: secondary, startRadius: 0, endRadius: radius * 0.86))
            }
        }
        .frame(width: radius * 2.4, height: radius * 2.4)
        .onScrollVisibilityChange(threshold: 0.15) { visible = $0 }
        .allowsHitTesting(false)
        .accessibilityHidden(true)
    }

    private func spot(_ color: Color, strength: Double) -> Gradient {
        Gradient(stops: [
            .init(color: color.opacity(strength), location: 0),
            .init(color: color.opacity(strength * 0.60), location: 0.46),
            .init(color: color.opacity(strength * 0.20), location: 0.73),
            .init(color: color.opacity(0), location: 1)
        ])
    }
}
