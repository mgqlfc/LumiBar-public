import AppKit
import Foundation
import ImageIO
import Observation
import Synchronization
import UniformTypeIdentifiers

enum LyricLibraryRematchGroup: String, CaseIterable {
    case missing = "缺少歌词"
    case matched = "已有歌词"
    case manual = "手动选择"
    case adjusted = "其他已调整"
}

struct LyricLibraryEntry: Codable, Identifiable, Sendable {
    struct Decision: Codable, Identifiable, Sendable {
        let id: String
        let source: MusicModel.LyricSource
        let recordingTitle: String?
        let album: String
        let artist: String
        let points: Int?
        let reasons: [String]
        let duration: Double?
        let hasWordTiming: Bool?
        let hasTranslation: Bool?

        init(_ match: RankedLyric) {
            id = match.id
            source = match.candidate.source
            recordingTitle = match.candidate.recording.title
            album = match.candidate.recording.album
            artist = match.candidate.recording.artist
            points = match.score?.points
            let context = match.manualSearchTrackKey == nil ? [] : ["按手动搜索词评分"]
            reasons = match.rejected ? ["已标记为匹配错误"] : context + (match.score?.reasons ?? ["录音或时间轴不匹配"])
            let candidate = match.candidate
            duration = candidate.recording.duration.isFinite && candidate.recording.duration > 0 ? candidate.recording.duration : nil
            hasWordTiming = match.score?.hasWordTiming
            hasTranslation = candidate.lines.contains { $0.translation?.isEmpty == false }
        }

        func showsWordTiming(lines: [Lyric], track: Track) -> Bool {
            // Old files used any word fragment as a positive flag, even for line-only scores.
            if reasons.contains("逐行时间轴") { return false }
            if reasons.contains(where: { $0.contains("真实逐字") }) { return true }
            if points != nil, let hasWordTiming { return hasWordTiming }
            return LyricCandidate.hasWordTiming(in: lines, for: track)
        }
    }

    let id: String
    let title: String
    let artist: String
    let album: String
    let duration: Double
    let playerID: String
    let playerName: String
    let catalogID: String?
    var webDurationVerified: Bool?
    var updated = Date.now
    var written: Date?
    var source: MusicModel.LyricSource?
    var translationSource: MusicModel.LyricSource?
    var selectionID: String?
    var locked = false
    var manuallySelectedSource: Bool?
    var edited: Bool?
    var instrumental: Bool?
    var lines: [Lyric] = [] { didSet { qualifiedTiming = nil } }
    fileprivate var qualifiedTiming: Bool?
    var decisions: [Decision] = []
    var cover: Data?

    init(track: Track) {
        id = track.key
        title = track.title
        artist = track.artist
        album = track.album
        duration = track.duration
        playerID = track.player.rawValue
        playerName = track.player.name
        catalogID = track.catalogID
        webDurationVerified = track.webDurationVerified ? true : nil
    }

    var track: Track {
        Track(player: Player(rawValue: playerID, name: playerName), title: title, artist: artist, album: album,
              duration: duration, position: 0, playing: false, artworkURL: nil, pid: 0,
              observedAt: updated, catalogID: catalogID, webDurationVerified: webDurationVerified == true)
    }

    var hasWordTiming: Bool {
        qualifiedTiming ?? LyricCandidate.hasWordTiming(in: lines, for: track)
    }

    // Preserve the existing tie-break when grouping copies of a recording.
    private var hasTimedPair: Bool {
        lines.contains { line in
            Set(line.words.lazy.filter { $0.time.isFinite && $0.duration > 0 }.map(\.time)).count > 1
        }
    }
    var hasTranslation: Bool { lines.contains { $0.translation?.isEmpty == false } }
    var selectionScore: Int? { decisions.first { $0.id == selectionID }?.points }
    var missingSelectionReport: Bool {
        guard !lines.isEmpty, !isInstrumental, edited != true, source != .local else { return false }
        guard let selectionID else { return source != nil }
        return !decisions.contains { $0.id == selectionID && $0.points != nil && !$0.reasons.isEmpty }
    }
    var isInstrumental: Bool { instrumental == true }

    func retainingTimeline(from saved: Self) -> Self {
        var merged = lines.isEmpty && !saved.lines.isEmpty ? saved : self
        if !decisions.isEmpty { merged.decisions = decisions }
        merged.instrumental = instrumental ?? saved.instrumental
        merged.cover = cover ?? saved.cover
        merged.written = written ?? saved.written
        return merged
    }

    private var credits: [String] {
        artist.split { "/&、，;".contains($0) }.map { LyricRecording.identity(String($0)) }.filter { !$0.isEmpty }
    }

    fileprivate var identity: RecordingIdentity {
        RecordingIdentity(player: playerID, title: LyricRecording.identity(title), album: LyricRecording.identity(album))
    }

    fileprivate struct RecordingIdentity: Hashable {
        let player, title, album: String
    }

    func canGroup(with other: Self) -> Bool {
        guard identity == other.identity, !identity.title.isEmpty, !identity.album.isEmpty,
              catalogID == nil || other.catalogID == nil || catalogID == other.catalogID else { return false }
        if duration > 0, other.duration > 0, abs(duration - other.duration) > 1,
           !canAbsorbUnverifiedWebRecord(other) && !other.canAbsorbUnverifiedWebRecord(self) { return false }
        let left = credits
        let right = other.credits
        guard let first = left.first, first == right.first else { return false }
        let a = Set(left)
        let b = Set(right)
        return a == b || (first.count >= 4 && (a.isSubset(of: b) || b.isSubset(of: a)))
    }

    fileprivate func canAbsorbUnverifiedWebRecord(_ other: Self) -> Bool {
        webDurationVerified == true && other.webDurationVerified != true && playerID == AppleMusicWebPlayback.firefoxID &&
            identity == other.identity && credits == other.credits && !credits.isEmpty &&
            other.lines.isEmpty && !other.locked && other.edited != true && other.manuallySelectedSource != true
    }

    fileprivate static func preferredMetadata(_ lhs: Self, _ rhs: Self) -> Bool {
        if (lhs.webDurationVerified == true) != (rhs.webDurationVerified == true) { return lhs.webDurationVerified == true }
        if (lhs.catalogID != nil) != (rhs.catalogID != nil) { return lhs.catalogID != nil }
        if (lhs.duration > 0) != (rhs.duration > 0) { return lhs.duration > 0 }
        if lhs.credits.count != rhs.credits.count { return lhs.credits.count > rhs.credits.count }
        return lhs.id < rhs.id
    }

    fileprivate static func preferredLyrics(_ lhs: Self, _ rhs: Self) -> Bool {
        if lhs.lines.isEmpty != rhs.lines.isEmpty { return !lhs.lines.isEmpty }
        if lhs.locked != rhs.locked { return lhs.locked }
        if (lhs.manuallySelectedSource == true) != (rhs.manuallySelectedSource == true) { return lhs.manuallySelectedSource == true }
        if (lhs.duration > 0) != (rhs.duration > 0) { return lhs.duration > 0 }
        let left = lhs.selectionScore
        let right = rhs.selectionScore
        if lhs.hasTimedPair != rhs.hasTimedPair { return lhs.hasTimedPair }
        if lhs.hasTranslation != rhs.hasTranslation { return lhs.hasTranslation }
        if (left ?? -1) != (right ?? -1) { return (left ?? -1) > (right ?? -1) }
        if lhs.updated != rhs.updated { return lhs.updated > rhs.updated }
        return preferredMetadata(lhs, rhs)
    }

    fileprivate func displayingLyrics(from preferred: Self, alongside records: [Self]) -> Self {
        var visible = self
        visible.lines = preferred.lines
        visible.qualifiedTiming = preferred.qualifiedTiming
        visible.source = preferred.source
        visible.translationSource = preferred.translationSource
        visible.selectionID = preferred.selectionID
        visible.locked = preferred.locked
        visible.manuallySelectedSource = preferred.manuallySelectedSource
        visible.edited = preferred.edited
        visible.instrumental = records.contains(where: \.isInstrumental)
        visible.updated = preferred.updated
        visible.cover = preferred.cover ?? records.compactMap(\.cover).first
        var seen = Set<String>()
        visible.decisions = ([preferred] + records).flatMap(\.decisions).filter { seen.insert($0.id).inserted }
        return visible
    }
}

private enum LibraryWriteFailure: Error {
    case tooLarge, encoding, storage
}

@MainActor
@Observable
final class LyricLibrary {
    private(set) var entries: [String: LyricLibraryEntry] = [:]
    private(set) var loading = false
    private var loaded = false
    private var pendingCover: (key: String, data: Data)?
    private var records: [String: LyricLibraryEntry] = [:]
    private var memberKeys: [String: [String]] = [:]
    private var groupIDs: [String: String] = [:]
    private typealias Identity = LyricLibraryEntry.RecordingIdentity
    @ObservationIgnored private var bucketKeys: [Identity: Set<String>] = [:]
    @ObservationIgnored private var deletingKeys: [String: Int] = [:]
    @ObservationIgnored private let disk: LyricLibraryDisk
    @ObservationIgnored private var loadTask: Task<Void, Never>?
    @ObservationIgnored private var erasedDuringLoad: Set<String> = []
    @ObservationIgnored private var pendingWrite: Task<Result<Void, any Error>, Never>?
    @ObservationIgnored private let diskWrites = DispatchGroup()
    @ObservationIgnored private var pendingErases: [PendingLyricErase] = []
    @ObservationIgnored private var pendingLocalWrites: [() -> (() -> Void)?] = []
    private var writeFailures: [String: LibraryWriteFailure] = [:]
    private(set) var retryingWrites = false

    var writeFailureMessage: String? {
        guard let first = writeFailures.keys.sorted().first, let failure = writeFailures[first] else { return nil }
        let subject = writeFailures.count == 1 ? "《\(String((records[first]?.title ?? "本曲").prefix(24)))》的曲库记录"
            : "\(writeFailures.count) 条曲库记录"
        let reason = switch failure {
        case .tooLarge: "单条记录超过 4 MB。"
        case .encoding: "记录格式异常。"
        case .storage: "请检查存储空间和写入权限。"
        }
        return "\(subject)未写入磁盘，退出后可能丢失。\(reason)"
    }

    func retryFailedWrites() {
        guard !retryingWrites else { return }
        let snapshots = writeFailures.keys.compactMap { deletingKeys[$0] == nil ? records[$0] : nil }
        guard !snapshots.isEmpty else { return }
        retryingWrites = true
        persist(snapshots, retry: true)
    }

    init(directory: URL? = nil) {
        disk = LyricLibraryDisk(folder: directory ?? URL.applicationSupportDirectory.appending(path: "LumiBar/LyricLibrary"))
    }

    func load(refresh: Bool = false) async {
        if let loadTask {
            await loadTask.value
            return
        }
        guard !loaded || refresh else { return }
        loading = true
        let previousKeys = Set(records.keys)
        let load = Task {
            let saved = await disk.readAll()
            for entry in saved where deletingKeys[entry.id] == nil && !erasedDuringLoad.contains(entry.id) {
                if let current = records[entry.id] {
                    records[entry.id] = (current.written ?? current.updated) >= (entry.written ?? entry.updated)
                        ? current.retainingTimeline(from: entry) : entry.retainingTimeline(from: current)
                } else if !previousKeys.contains(entry.id) {
                    records[entry.id] = entry
                }
            }
            refreshGroups()
            loaded = true
            loading = false
            erasedDuringLoad.removeAll()
            loadTask = nil
        }
        loadTask = load
        await load.value
    }

    func record(track: Track, lines: [Lyric], source: MusicModel.LyricSource?, translation: MusicModel.LyricSource?,
                candidateID: String?, locked: Bool, decisions: [RankedLyric]?, manuallySelectedSource: Bool = false,
                edited: Bool = false, replacingGroup: Bool = false) {
        guard track.duration.isFinite else { return }
        let old = records[track.key]
        // Retain the last usable local timeline when a source is temporarily unreachable.
        if lines.isEmpty, var old, !old.lines.isEmpty {
            if track.webDurationVerified, old.webDurationVerified != true {
                old.webDurationVerified = true
                save(old)
            }
            return
        }
        var entry = LyricLibraryEntry(track: track)
        entry.source = source
        entry.translationSource = translation ?? (lines.contains { $0.translation != nil } ? source : nil)
        entry.selectionID = candidateID
        entry.locked = locked
        entry.manuallySelectedSource = manuallySelectedSource ? true : nil
        entry.edited = edited ? true : nil
        entry.instrumental = old?.instrumental ?? entries[id(for: track)]?.instrumental
        entry.lines = lines
        entry.decisions = decisions?.map(LyricLibraryEntry.Decision.init) ?? old?.decisions ?? []
        entry.cover = (pendingCover?.key == entry.id ? pendingCover?.data : nil) ?? old?.cover
        if replacingGroup {
            let aliases = keys(for: entry.id).filter { $0 != entry.id }.compactMap { records[$0] }.map { record in
                var replacement = record.displayingLyrics(from: entry, alongside: [record])
                replacement.decisions = entry.decisions
                return replacement
            }
            save([entry] + aliases)
        } else {
            save(entry)
        }
    }

    func storeCover(_ data: Data, for key: String) async {
        guard let cover = await Self.thumbnail(data), !Task.isCancelled, deletingKeys[key] == nil else { return }
        if var entry = records[key] {
            guard entry.cover != cover else { return }
            entry.cover = cover
            save(entry)
        } else {
            pendingCover = (key, cover)
        }
    }

    func recordDecisions(_ decisions: [RankedLyric], for basis: LyricLibraryEntry) {
        // A search is not a selection. Check the live group too, in case another
        // lookup supplied lyrics while this one was still in flight.
        let current = entries[id(for: basis.id)] ?? basis
        guard current.lines.isEmpty, current.selectionID == nil, !current.isInstrumental else { return }
        guard !decisions.isEmpty || records[basis.id] == nil else { return }
        var entry = records[basis.id] ?? basis
        entry.decisions = decisions.map(LyricLibraryEntry.Decision.init)
        save(entry)
    }

    func unlock(_ id: String) {
        for key in keys(for: id) {
            guard var entry = records[key], entry.locked || entry.manuallySelectedSource == true else { continue }
            entry.locked = false
            entry.manuallySelectedSource = nil
            save(entry)
        }
    }

    func setInstrumental(_ instrumental: Bool, for songs: [LyricLibraryEntry], persist: Bool) {
        var seen = Set<String>()
        let updates = songs.flatMap { song in
            keys(for: song.id).compactMap { key -> LyricLibraryEntry? in
                guard seen.insert(key).inserted else { return nil }
                guard var entry = records[key] ?? (key == song.id ? song : nil) else { return nil }
                entry.instrumental = instrumental
                return entry
            }
        }
        if persist {
            save(updates)
        } else {
            apply(updates)
        }
    }

    func populatePreview(_ items: [LyricLibraryEntry]) {
        records = Dictionary(uniqueKeysWithValues: items.map { ($0.id, $0) })
        refreshGroups()
    }

    func id(for key: String) -> String { groupIDs[key] ?? key }

    func id(for track: Track) -> String {
        if let id = groupIDs[track.key] { return id }
        let entry = LyricLibraryEntry(track: track)
        let candidates = Set((bucketKeys[entry.identity] ?? []).compactMap { groupIDs[$0] })
        var matches = candidates.compactMap { entries[$0] }.filter { group in
            group.canAbsorbUnverifiedWebRecord(entry) ||
                (memberKeys[group.id] ?? []).allSatisfy { records[$0]?.canGroup(with: entry) == true }
        }
        if entry.duration > 0 {
            let known = matches.filter { $0.duration > 0 }
            if !known.isEmpty { matches = known }
        }
        return matches.count == 1 ? matches[0].id : track.key
    }

    func keys(for key: String) -> [String] { memberKeys[id(for: key)] ?? [key] }

    func verifiedLyricArtist(for track: Track) -> String? {
        guard track.artist.contains(/[\p{Han}\p{Hiragana}\p{Katakana}\p{Hangul}]/) else { return nil }
        let title = LyricRecording.identity(track.title)
        let album = LyricRecording.identity(track.album)
        var credits: [String: String] = [:]
        let keys = bucketKeys.filter { $0.key.title == title && $0.key.album == album }.values.joined()
        for key in keys {
            guard let entry = records[key] else { continue }
            let metadata = LyricRecording(id: entry.id, title: entry.title, artist: entry.artist,
                                          album: entry.album, duration: entry.duration)
            let decisions = entry.decisions.compactMap { decision -> LyricRecording? in
                guard decision.points != nil, let duration = decision.duration,
                      !decision.reasons.contains(where: { $0.hasPrefix(LyricMatchScore.conflictPrefix) }) else { return nil }
                return LyricRecording(id: decision.id, title: decision.recordingTitle ?? entry.title, artist: decision.artist,
                                      album: decision.album, duration: duration)
            }
            for recording in [metadata] + decisions {
                if let credit = recording.verifiedLatinCredit(for: track) {
                    let key = LyricRecording.identity(credit)
                    credits[key] = min(credits[key] ?? credit, credit)
                }
            }
        }
        return credits.count == 1 ? credits.values.first : nil
    }

    func erase(keys: [String], localFiles: [URL], onCommit: @escaping @MainActor () -> Void = {}) async throws {
        let erase = PendingLyricErase(keys: Set(keys), onCommit: onCommit)
        let date = Date.now
        for key in erase.keys { deletingKeys[key, default: 0] += 1 }
        pendingErases.append(erase)
        defer { completePendingErases() }
        let write = enqueueWrite { [disk] in
            do {
                try await disk.erase(keys: keys, localFiles: localFiles, at: date)
                erase.succeeded.withLock { $0 = true }
            } catch {
                erase.succeeded.withLock { $0 = false }
                throw error
            }
        }
        try await write.value.get()
    }

    fileprivate func completePendingErases() {
        // Commit each completed disk deletion once, including when the quit loop cannot resume Task continuations.
        var completed: [(PendingLyricErase, Bool)] = []
        pendingErases.removeAll { erase in
            guard let succeeded = erase.succeeded.withLock({ $0 }) else { return false }
            completed.append((erase, succeeded))
            return true
        }
        for (erase, succeeded) in completed {
            for key in erase.keys {
                let remaining = deletingKeys[key, default: 1] - 1
                deletingKeys[key] = remaining > 0 ? remaining : nil
            }
            guard succeeded else { continue }
            if loadTask != nil { erasedDuringLoad.formUnion(erase.keys) }
            for key in erase.keys {
                records.removeValue(forKey: key)
                writeFailures.removeValue(forKey: key)
            }
            if let pendingCover, erase.keys.contains(pendingCover.key) { self.pendingCover = nil }
            refreshGroups()
            erase.onCommit()
        }
    }

    func writeLocalLyrics<Value: Sendable>(
        _ operation: @escaping @Sendable () async throws -> Value,
        completion: @escaping @MainActor (Result<Value, any Error>) -> Void
    ) {
        let result = Mutex<Result<Value, any Error>?>(nil)
        pendingLocalWrites.append {
            guard let finished = result.withLock({ $0 }) else { return nil }
            return { completion(finished) }
        }
        let write = enqueueWrite {
            do {
                let value = try await operation()
                result.withLock { $0 = .success(value) }
            } catch {
                result.withLock { $0 = .failure(error) }
            }
        }
        Task { [weak self] in
            _ = await write.value
            self?.completePendingFileOperations()
        }
    }

    fileprivate func completePendingFileOperations() {
        // Install successful file writes on the main actor even while AppKit runs its quit loop.
        var completions: [() -> Void] = []
        pendingLocalWrites.removeAll { resolve in
            guard let completion = resolve() else { return false }
            completions.append(completion)
            return true
        }
        for completion in completions { completion() }
        completePendingErases()
    }

    func flushPendingWrites() async {
        repeat {
            if let pendingWrite { _ = await pendingWrite.value }
            completePendingFileOperations()
        } while hasPendingWrites
    }

    private var hasPendingDiskWrites: Bool { diskWrites.wait(timeout: .now()) == .timedOut }
    var hasPendingWrites: Bool { hasPendingDiskWrites || !pendingErases.isEmpty || !pendingLocalWrites.isEmpty }

    func finishPendingWrites(for app: NSApplication) {
        LyricLibraryTermination(library: self, app: app).start()
    }

    private func refreshGroups() {
        bucketKeys.removeAll(keepingCapacity: true)
        for entry in records.values { bucketKeys[entry.identity, default: []].insert(entry.id) }
        rebuild(bucketKeys.keys, replacingAll: true)
    }

    private func apply(_ updates: [LyricLibraryEntry]) {
        guard !updates.isEmpty else { return }
        var changed = Set<Identity>()
        var moved = false
        for entry in updates {
            let identity = entry.identity
            if let old = records.updateValue(entry, forKey: entry.id), old.identity != identity {
                // A stable player ID acquired different metadata. Reindex both sides safely.
                moved = true
            }
            bucketKeys[identity, default: []].insert(entry.id)
            changed.insert(identity)
        }
        if moved { refreshGroups() }
        else { rebuild(changed, replacingAll: false) }
    }

    private func rebuild(_ identities: some Sequence<Identity>, replacingAll: Bool) {
        var entries: [String: LyricLibraryEntry] = [:]
        var memberKeys: [String: [String]] = [:]
        var groupIDs: [String: String] = [:]
        for identity in identities {
            let bucket = (bucketKeys[identity] ?? []).compactMap { records[$0] }
            var groups: [[LyricLibraryEntry]] = []
            for entry in bucket.sorted(by: LyricLibraryEntry.preferredMetadata) {
                // A sparse event must not link otherwise incompatible recordings.
                let matches = groups.indices.filter { index in
                    groups[index].first?.canAbsorbUnverifiedWebRecord(entry) == true ||
                        groups[index].allSatisfy { $0.canGroup(with: entry) }
                }
                if matches.count == 1 { groups[matches[0]].append(entry) }
                else { groups.append([entry]) }
            }
            for group in groups {
                let metadata = group[0]
                let byLyrics = group.sorted(by: LyricLibraryEntry.preferredLyrics)
                entries[metadata.id] = metadata.displayingLyrics(from: byLyrics[0], alongside: byLyrics)
                memberKeys[metadata.id] = [metadata.id] + byLyrics.map(\.id).filter { $0 != metadata.id }
                for entry in group { groupIDs[entry.id] = metadata.id }
            }
        }
        if replacingAll {
            self.entries = entries
            self.memberKeys = memberKeys
            self.groupIDs = groupIDs
            return
        }
        // A new member can change the representative or split a sparse group.
        let obsolete = Set(groupIDs.keys.compactMap { self.groupIDs[$0] }).subtracting(entries.keys)
        for id in obsolete {
            self.entries[id] = nil
            self.memberKeys[id] = nil
        }
        self.entries.merge(entries) { _, new in new }
        self.memberKeys.merge(memberKeys) { _, new in new }
        self.groupIDs.merge(groupIDs) { _, new in new }
    }

    private func save(_ entry: LyricLibraryEntry) { save([entry]) }

    private func save(_ updates: [LyricLibraryEntry]) {
        let now = Date.now
        let snapshots = updates.filter { deletingKeys[$0.id] == nil }.map { update in
            var entry = update
            if entry.qualifiedTiming == nil { entry.qualifiedTiming = entry.hasWordTiming }
            entry.written = now
            if pendingCover?.key == entry.id { pendingCover = nil }
            return entry
        }
        guard !snapshots.isEmpty else { return }
        apply(snapshots)
        persist(snapshots)
    }

    private func persist(_ snapshots: [LyricLibraryEntry], retry: Bool = false) {
        // Keep batch writes independent, and use the same completion drain on quit.
        writeLocalLyrics { [disk] in
            var failures: [String: LibraryWriteFailure] = [:]
            for snapshot in snapshots {
                do { try await disk.save(snapshot) }
                catch { failures[snapshot.id] = error as? LibraryWriteFailure ?? .storage }
            }
            return failures
        } completion: { [weak self] result in
            guard let self else { return }
            if retry { retryingWrites = false }
            guard case .success(let failures) = result else { return }
            for snapshot in snapshots {
                guard let current = records[snapshot.id], current.written == snapshot.written else { continue }
                if writeFailures[snapshot.id] != failures[snapshot.id] {
                    writeFailures[snapshot.id] = failures[snapshot.id]
                }
            }
        }
    }

    @discardableResult
    private func enqueueWrite(_ operation: @escaping @Sendable () async throws -> Void) -> Task<Result<Void, any Error>, Never> {
        let predecessor = hasPendingDiskWrites ? pendingWrite : nil
        diskWrites.enter()
        // The ordered disk queue can finish while AppKit is running its modal quit loop.
        let write = Task.detached(priority: .utility) { [diskWrites] in
            defer { diskWrites.leave() }
            _ = await predecessor?.value
            do {
                try await operation()
                return Result<Void, any Error>.success(())
            } catch {
                return .failure(error)
            }
        }
        pendingWrite = write
        return write
    }

    @concurrent
    private static func thumbnail(_ data: Data) async -> Data? {
        guard let source = CGImageSourceCreateWithData(data as CFData, nil),
              let image = CGImageSourceCreateThumbnailAtIndex(source, 0, [
                kCGImageSourceCreateThumbnailFromImageAlways: true,
                kCGImageSourceCreateThumbnailWithTransform: true,
                kCGImageSourceThumbnailMaxPixelSize: 144,
              ] as CFDictionary) else { return nil }
        let buffer = NSMutableData()
        guard let target = CGImageDestinationCreateWithData(buffer, UTType.jpeg.identifier as CFString, 1, nil) else { return nil }
        CGImageDestinationAddImage(target, image, [kCGImageDestinationLossyCompressionQuality: 0.82] as CFDictionary)
        return CGImageDestinationFinalize(target) ? buffer as Data : nil
    }
}

@MainActor
private final class PendingLyricErase {
    let keys: Set<String>
    let onCommit: @MainActor () -> Void
    nonisolated let succeeded = Mutex<Bool?>(nil)

    init(keys: Set<String>, onCommit: @escaping @MainActor () -> Void) {
        self.keys = keys
        self.onCommit = onCommit
    }
}

@MainActor
private final class LyricLibraryTermination: NSObject {
    private let library: LyricLibrary
    private let app: NSApplication
    private let deadline = ContinuousClock.now + .milliseconds(2500)
    private var timer: Timer?

    init(library: LyricLibrary, app: NSApplication) {
        self.library = library
        self.app = app
    }

    func start() {
        let timer = Timer(timeInterval: 0.05, target: self, selector: #selector(checkForCompletion),
                          userInfo: nil, repeats: true)
        self.timer = timer
        // A quit requested from the main dispatch queue can suspend that queue and the
        // main actor until AppKit receives its reply. This timer also runs in the modal mode.
        RunLoop.main.add(timer, forMode: .modalPanel)
        RunLoop.main.add(timer, forMode: .common)
        Task { @MainActor [weak self, library] in
            await library.flushPendingWrites()
            self?.checkForCompletion()
        }
    }

    @objc private func checkForCompletion() {
        guard let timer else { return }
        library.completePendingFileOperations()
        guard !library.hasPendingWrites || ContinuousClock.now >= deadline else { return }
        timer.invalidate()
        self.timer = nil
        app.reply(toApplicationShouldTerminate: true)
    }
}

private actor LyricLibraryDisk {
    let folder: URL
    private static let byteLimit = 4_194_304
    private var erasedAt: [String: Date] = [:]

    init(folder: URL) { self.folder = folder }

    func readAll() -> [LyricLibraryEntry] {
        let files = (try? FileManager.default.contentsOfDirectory(at: folder, includingPropertiesForKeys: [.fileSizeKey],
                                                                  options: .skipsHiddenFiles)) ?? []
        return files.filter { $0.pathExtension == "json" }.compactMap { file in
            guard var entry = read(file) else { return nil }
            // Classify legacy records once on the disk actor, not on each sidebar redraw.
            if entry.qualifiedTiming == nil { entry.qualifiedTiming = entry.hasWordTiming }
            return entry
        }
    }

    func save(_ entry: LyricLibraryEntry) throws {
        if let cutoff = erasedAt[entry.id], (entry.written ?? entry.updated) <= cutoff { return }
        let path = folder.appending(path: lyricCacheKey(entry.id) + ".json")
        var merged = entry
        if let previous = read(path) {
            if (previous.written ?? previous.updated) > (entry.written ?? entry.updated) { return }
            merged = entry.retainingTimeline(from: previous)
        }
        let data: Data
        do { data = try JSONEncoder().encode(merged) }
        catch { throw LibraryWriteFailure.encoding }
        guard data.count <= Self.byteLimit else { throw LibraryWriteFailure.tooLarge }
        try FileManager.default.createDirectory(at: folder, withIntermediateDirectories: true)
        try data.write(to: path, options: .atomic)
    }

    func erase(keys: [String], localFiles: [URL], at date: Date) throws {
        let manager = FileManager.default
        let cached = keys.map { folder.appending(path: lyricCacheKey($0) + ".json") }
        let files = (cached + localFiles).filter { manager.fileExists(atPath: $0.path) }
        if !files.isEmpty {
            let staging = folder.deletingLastPathComponent().appending(path: ".erase-lyrics-\(UUID().uuidString)")
            try manager.createDirectory(at: staging, withIntermediateDirectories: false)
            var moved: [(source: URL, destination: URL)] = []
            do {
                for (index, file) in files.enumerated() {
                    let destination = staging.appending(path: String(index))
                    try manager.moveItem(at: file, to: destination)
                    moved.append((file, destination))
                }
            } catch {
                for item in moved.reversed() {
                    do { try manager.moveItem(at: item.destination, to: item.source) }
                    catch { NSLog("LumiBar could not restore a staged lyric file: %@", error.localizedDescription) }
                }
                if (try? manager.contentsOfDirectory(atPath: staging.path).isEmpty) == true {
                    try? manager.removeItem(at: staging)
                }
                throw error
            }
            try? manager.removeItem(at: staging)
        }
        for key in keys { erasedAt[key] = date }
    }

    private func read(_ path: URL) -> LyricLibraryEntry? {
        guard let size = try? path.resourceValues(forKeys: [.fileSizeKey]).fileSize, size <= Self.byteLimit,
              let data = try? Data(contentsOf: path) else { return nil }
        return try? JSONDecoder().decode(LyricLibraryEntry.self, from: data)
    }
}
