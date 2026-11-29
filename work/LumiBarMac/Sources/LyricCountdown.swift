import Foundation
import CoreGraphics

struct LyricCountdown: Equatable {
    let nextIndex: Int
    let progress: Double
    let isIntro: Bool

    var caption: String { isIntro ? "开场倒计时" : "间奏倒计时" }

    static func current(in lyrics: [Lyric], track: Track, position: Double, offset: Double,
                        acceptsManualText: Bool) -> Self? {
        guard let first = Lyric.firstVocal(in: lyrics, for: track, acceptsManualText: acceptsManualText) else { return nil }
        return current(in: lyrics, track: track, position: position, offset: offset, firstVocal: first)
    }

    static func current(in lyrics: [Lyric], track: Track, position: Double, offset: Double,
                        firstVocal first: (index: Int, time: Double)) -> Self? {
        guard position.isFinite, offset.isFinite else { return nil }
        let isIntro = position < first.time
        let nextIndex: Int
        let start: Double
        let end: Double
        if isIntro {
            nextIndex = first.index
            // On the shifted lyric clock, playback starts at the offset.
            start = offset
            end = first.time
        } else {
            let upcoming = lyrics.indices.dropFirst(first.index + 1).lazy.compactMap { index -> (index: Int, time: Double)? in
                let line = lyrics[index]
                let time = line.vocalStartTime
                guard time > position, line.isVocalLine else { return nil }
                return (index, time)
            }.first
            guard let upcoming, let previous = lyrics[first.index..<upcoming.index].last(where: \.isVocalLine) else { return nil }
            nextIndex = upcoming.index
            end = upcoming.time
            // A line timestamp alone does not establish when the previous voice stops.
            let vocalEnd = previous.words.compactMap { word -> Double? in
                guard word.time.isFinite, word.duration.isFinite, word.duration > 0,
                      word.time >= max(0, previous.time - 0.3),
                      !word.text.trimmingCharacters(in: .whitespacesAndNewlines).isEmpty else { return nil }
                let ending = word.time + word.duration
                return ending.isFinite ? ending : nil
            }.max()
            guard let vocalEnd, end - vocalEnd >= 4 else { return nil }
            start = max(offset, vocalEnd)
        }

        let length = end - start
        guard start <= position, position < end, length.isFinite,
              track.duration <= 0 || end - offset < track.duration else { return nil }
        return Self(nextIndex: nextIndex, progress: (position - start) / length, isIntro: isIntro)
    }

}

enum LyricCountdownDots {
    static let size = CGSize(width: 20, height: 4)

    static func draw(in context: CGContext, origin: CGPoint = .zero, scale: CGFloat = 1,
                     progress: Double, ink: CGColor, highlightOnly: Bool = false) {
        for index in 0..<3 {
            let rect = CGRect(x: origin.x + CGFloat(index) * 8 * scale, y: origin.y,
                              width: size.height * scale, height: size.height * scale)
            if !highlightOnly {
                context.setFillColor(ink.copy(alpha: ink.alpha * 0.22) ?? ink)
                context.fillEllipse(in: rect)
            }
            let fill = min(1, max(0, progress * 3 - Double(index)))
            guard fill > 0 else { continue }
            context.saveGState()
            context.clip(to: CGRect(x: rect.minX, y: rect.minY, width: rect.width * fill, height: rect.height))
            context.setFillColor(ink)
            context.fillEllipse(in: rect)
            context.restoreGState()
        }
    }
}
