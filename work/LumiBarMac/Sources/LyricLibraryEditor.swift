import AppKit
import SwiftUI

private enum LyricEditClock {
    static func parse(_ input: String) -> Double? {
        let fields = input.trimmingCharacters(in: .whitespaces).split(separator: ":", omittingEmptySubsequences: false)
        guard fields.count == 2, let minutes = Int(fields[0]), (0...1440).contains(minutes),
              let seconds = Double(fields[1]), (0..<60).contains(seconds) else { return nil }
        let value = Double(minutes) * 60 + seconds
        return value <= 86_400 ? (value * 1_000).rounded() / 1_000 : nil
    }

    static func format(_ time: Double) -> String {
        guard time.isFinite, (0...86_400).contains(time) else { return "00:00.000" }
        let milliseconds = Int((time * 1_000).rounded())
        return String(format: "%02d:%02d.%03d", milliseconds / 60_000, milliseconds / 1_000 % 60, milliseconds % 1_000)
    }
}

struct LyricWordEdit: Identifiable {
    enum Validation: Error {
        case text, start, end

        var message: String {
            switch self {
            case .text: "请输入这一段的歌词文本。"
            case .start: "开始时间无效，请填写分:秒.毫秒。"
            case .end: "结束时间无效，须晚于开始时间。"
            }
        }
    }

    let id = UUID()
    var text: String
    var start: String?
    var end: String?
    private let previous: Lyric.Word?

    init(_ word: Lyric.Word) {
        previous = word
        text = word.text
    }

    init(text: String, start: String) {
        previous = nil
        self.text = text
        self.start = start
        end = ""
    }

    private func previousStart(shift: Double) -> Double? {
        previous.map { max(0, $0.time + shift) }
    }

    func startClock(shift: Double) -> String {
        start ?? previousStart(shift: shift).map(LyricEditClock.format) ?? ""
    }

    func endClock(shift: Double) -> String {
        end ?? previous.flatMap { word in
            previousStart(shift: shift).map { LyricEditClock.format($0 + word.duration) }
        } ?? ""
    }

    func validatedWord(shift: Double) throws(Validation) -> Lyric.Word {
        let inheritedStart = previousStart(shift: shift)
        let unchangedStart = start == nil || start == inheritedStart.map(LyricEditClock.format)
        let inheritedEnd = previous.flatMap { word in inheritedStart.map { $0 + word.duration } }
        let unchangedEnd = end == nil || end == inheritedEnd.map(LyricEditClock.format)
        let startTime = unchangedStart ? inheritedStart : start.flatMap(LyricEditClock.parse)
        let endTime = unchangedEnd ? inheritedEnd : end.flatMap(LyricEditClock.parse)
        guard !text.isEmpty else { throw .text }
        guard let startTime, (0...86_400).contains(startTime) else { throw .start }
        guard let endTime, (startTime...86_400).contains(endTime),
              endTime > startTime || (unchangedStart && unchangedEnd && previous?.duration == 0) else { throw .end }
        let duration = if unchangedStart && unchangedEnd, let previous { previous.duration }
                       else { endTime - startTime }
        return Lyric.Word(time: startTime, duration: duration, text: text)
    }
}

struct LyricEditRow: Identifiable {
    enum Validation: Error {
        case lineTime, original, emptyWords, word(Int, LyricWordEdit.Validation), wordOrdering(Int)

        var message: String {
            switch self {
            case .lineTime: "时间无效，请填写分:秒.毫秒。"
            case .original: "请输入歌词原文。"
            case .emptyWords: "请添加逐字时间，或切换为逐行。"
            case let .word(index, error): "第 \(index + 1) 段：\(error.message)"
            case .wordOrdering(let index): "第 \(index + 1) 段的开始时间不能早于上一段。"
            }
        }
    }

    let id = UUID()
    var clock: String
    var original: String
    var translation: String
    var words: [LyricWordEdit]
    private(set) var wordTiming: Bool
    private let previous: Lyric?

    init(_ lyric: Lyric? = nil, at time: Double = 0) {
        previous = lyric
        clock = LyricEditClock.format(lyric?.time ?? time)
        original = lyric?.text ?? ""
        translation = lyric?.translation ?? ""
        words = lyric?.words.map(LyricWordEdit.init) ?? []
        wordTiming = !words.isEmpty
    }

    var time: Double? {
        if let previous, clock == LyricEditClock.format(previous.time) { return previous.time }
        return LyricEditClock.parse(clock)
    }

    var shift: Double {
        guard let time, let previous else { return 0 }
        return time - previous.time
    }

    var wordText: String {
        let text = words.map(\.text)
        if let previous, text == previous.words.map(\.text) { return previous.text }
        return text.joined()
    }

    mutating func switchTiming() {
        if wordTiming {
            if !words.isEmpty { original = wordText }
        } else if words.isEmpty || wordText != original {
            words = [LyricWordEdit(text: original, start: clock)]
        }
        wordTiming.toggle()
    }

    @discardableResult
    mutating func appendWord() -> UUID {
        let start = words.last.map { $0.endClock(shift: shift) }
        let word = LyricWordEdit(text: "", start: start.flatMap { $0.isEmpty ? nil : $0 } ?? clock)
        words.append(word)
        return word.id
    }

    func matchesDraft(_ baseline: Self) -> Bool {
        guard id == baseline.id, clock == baseline.clock, translation == baseline.translation,
              wordTiming == baseline.wordTiming else { return false }
        guard wordTiming else { return original == baseline.original }
        guard words.count == baseline.words.count else { return false }
        let currentShift = shift
        let baselineShift = baseline.shift
        return zip(words, baseline.words).allSatisfy { current, initial in
            current.id == initial.id && current.text == initial.text &&
                current.startClock(shift: currentShift) == initial.startClock(shift: baselineShift) &&
                current.endClock(shift: currentShift) == initial.endClock(shift: baselineShift)
        }
    }

    func validatedLyric() throws(Validation) -> Lyric {
        guard let time, (0...86_400).contains(time) else { throw .lineTime }
        let translated = translation.trimmingCharacters(in: .whitespacesAndNewlines)
        let savedTranslation = if let previous, translation == (previous.translation ?? "") {
            previous.translation
        } else {
            translated.isEmpty ? nil : translated
        }
        if !wordTiming {
            let text = original.trimmingCharacters(in: .whitespacesAndNewlines)
            guard !text.isEmpty else { throw .original }
            let savedText = previous?.text == original ? original : text
            return Lyric(time: time, text: savedText, translation: savedTranslation)
        }
        guard !words.isEmpty else { throw .emptyWords }
        var parsed: [Lyric.Word] = []
        for (index, word) in words.enumerated() {
            do { parsed.append(try word.validatedWord(shift: shift)) }
            catch { throw .word(index, error) }
        }
        let hasTimeEdits = parsed.map(\.time) != previous?.words.map { max(0, $0.time + shift) }
        if hasTimeEdits {
            for index in parsed.indices.dropFirst() where parsed[index].time < parsed[index - 1].time {
                throw .wordOrdering(index)
            }
        }
        let texts = parsed.map(\.text)
        let text = if let previous, texts == previous.words.map(\.text) { previous.text }
                   else { texts.joined() }
        guard !text.trimmingCharacters(in: .whitespacesAndNewlines).isEmpty else { throw .original }
        return Lyric(time: time, text: text, translation: savedTranslation, words: parsed)
    }
}

@MainActor @Observable
final class LyricEditSession {
    private enum Undo {
        case inserted(UUID)
        case removed(LyricEditRow, Int)
        case sampled(UUID, String)
    }

    let entry: LyricLibraryEntry
    var rows: [LyricEditRow]
    var isSaving = false
    private let initialRows: [LyricEditRow]
    private var history: [Undo] = []

    init(_ entry: LyricLibraryEntry) {
        self.entry = entry
        let rows = entry.lines.isEmpty ? [LyricEditRow()] : entry.lines.map { LyricEditRow($0) }
        self.initialRows = rows
        self.rows = rows
    }

    var isDirty: Bool {
        rows.count != initialRows.count || !zip(rows, initialRows).allSatisfy { $0.matchesDraft($1) }
    }

    var canUndo: Bool { !history.isEmpty }

    @discardableResult
    func insert(after id: UUID? = nil) -> UUID? {
        let index: Int
        if let id {
            guard let previous = rows.firstIndex(where: { $0.id == id }) else { return nil }
            index = previous + 1
        } else { index = rows.count }
        let previous = index > 0 ? rows[index - 1].time : nil
        let next = index < rows.count ? rows[index].time : nil
        let time: Double
        if let previous, let next, next > previous { time = previous + (next - previous) / 2 }
        else if let previous { time = min(86_400, previous + 2) }
        else if let next { time = max(0, next - 2) }
        else { time = 0 }
        let row = LyricEditRow(at: time)
        rows.insert(row, at: index)
        push(.inserted(row.id))
        return row.id
    }

    func remove(_ id: UUID) {
        guard let index = rows.firstIndex(where: { $0.id == id }) else { return }
        push(.removed(rows.remove(at: index), index))
    }

    func sample(_ time: Double, at id: UUID) {
        guard time.isFinite, let index = rows.firstIndex(where: { $0.id == id }) else { return }
        let next = LyricEditClock.format(min(86_400, max(0, time)))
        guard next != rows[index].clock else { return }
        push(.sampled(id, rows[index].clock))
        rows[index].clock = next
    }

    private(set) var undoGeneration = 0

    func undo() {
        guard let action = history.popLast() else { return }
        undoGeneration &+= 1
        switch action {
        case let .inserted(id): rows.removeAll { $0.id == id }
        case let .removed(row, index): rows.insert(row, at: min(index, rows.count))
        case let .sampled(id, clock):
            if let index = rows.firstIndex(where: { $0.id == id }) { rows[index].clock = clock }
        }
    }

    private func push(_ action: Undo) {
        if history.count >= 50 { history.removeFirst() }
        history.append(action)
    }
}

@MainActor @Observable
final class LyricLibraryEditing {
    struct LocationRequest: Equatable {
        let id = UUID()
        let songID: String
    }

    var session: LyricEditSession?
    private(set) var locationRequest: LocationRequest?
    @ObservationIgnored weak var window: NSWindow?
    @ObservationIgnored var focusLibrarySearch: (() -> Bool)?
    @ObservationIgnored var refreshLibrary: (() -> Bool)?
    @ObservationIgnored var handleLibraryNavigationKey: ((UInt16) -> Bool)?
    @ObservationIgnored private var confirmingDiscard = false
    @ObservationIgnored private var afterSave: (() -> Void)?

    func finishSave(for session: LyricEditSession, succeeded: Bool) {
        session.isSaving = false
        let next = afterSave
        afterSave = nil
        guard succeeded, self.session === session else { return }
        self.session = nil
        next?()
    }

    func cancel() {
        guard session?.isSaving != true else { return }
        confirmDiscard { [weak self] in self?.session = nil }
    }

    func locateSong(_ id: String) {
        selectSong(id) { [weak self] in
            self?.locationRequest = LocationRequest(songID: id)
        }
    }

    func selectSong(_ id: String, then select: @escaping @MainActor () -> Void) {
        guard session?.entry.id != id else { select(); return }
        if session?.isSaving == true { afterSave = select; return }
        confirmDiscard { [weak self] in
            self?.session = nil
            select()
        }
    }

    func windowShouldClose() -> Bool {
        if session?.isSaving == true {
            afterSave = { [weak self] in self?.window?.performClose(nil) }
            return false
        }
        guard session?.isDirty == true else { return true }
        confirmDiscard { [weak self] in
            self?.session = nil
            self?.window?.performClose(nil)
        }
        return false
    }

    private func confirmDiscard(onDiscard: @escaping @MainActor () -> Void) {
        guard let session, session.isDirty else {
            onDiscard()
            return
        }
        guard !confirmingDiscard, let window, window.attachedSheet == nil else { return }
        confirmingDiscard = true
        let alert = NSAlert()
        alert.alertStyle = .warning
        alert.messageText = "歌词改动尚未保存"
        alert.informativeText = "继续编辑，或放弃《\(session.entry.title)》的未保存更改。"
        alert.addButton(withTitle: "继续编辑").keyEquivalent = "\u{1b}"
        let discard = alert.addButton(withTitle: "放弃更改")
        discard.keyEquivalent = ""
        discard.hasDestructiveAction = true
        alert.beginSheetModal(for: window) { [weak self, weak session] response in
            Task { @MainActor in
                guard let self else { return }
                self.confirmingDiscard = false
                guard let session, self.session === session, response == .alertSecondButtonReturn else { return }
                onDiscard()
            }
        }
    }
}

struct LyricLibraryEditor: View {
    private enum Field: Hashable {
        case lineTime(UUID), original(UUID), translation(UUID), wordStart(UUID), wordEnd(UUID), wordText(UUID)

        var wordID: UUID? {
            switch self {
            case let .wordStart(id), let .wordEnd(id), let .wordText(id): id
            case .lineTime, .original, .translation: nil
            }
        }
    }

    private struct Issue {
        let id = UUID()
        let message: String
        var rowID: UUID?
        var field: Field?
        var expandsWords = false
    }

    @Bindable var session: LyricEditSession
    let track: Track?
    let playbackPosition: () -> Double?
    let save: ([Lyric], @escaping (Bool) -> Void) -> Void
    let cancel: () -> Void
    @ViewState private var expanded: UUID?
    @ViewState private var issue: Issue?
    @ViewState private var pendingWordIssue: UUID?
    @ViewState private var mountedWords: Set<UUID> = []
    @FocusState private var focusedField: Field?
    private let numberWidth: CGFloat = 24
    private let timingWidth: CGFloat = 113
    private let operationsWidth: CGFloat = 133

    var body: some View {
        let rowNumbers = Dictionary(uniqueKeysWithValues: session.rows.enumerated().map { ($0.element.id, $0.offset + 1) })
        ScrollViewReader { reader in
            VStack(alignment: .leading, spacing: 9) {
                HStack(spacing: 8) {
                    Text("编辑歌词").font(.headline)
                    Text("共 \(session.rows.count) 行").font(.caption).foregroundStyle(.secondary)
                    if let track { editorClock(track) }
                    Spacer(minLength: 4)
                    Button("撤销", systemImage: "arrow.uturn.backward", action: session.undo)
                        .disabled(!session.canUndo).help("撤销插行、删行或采点（⌘Z）")
                    Button("取消", action: cancel).keyboardShortcut(.cancelAction)
                    Button("保存") { commit(reader) }.keyboardShortcut(.defaultAction).buttonStyle(.glassProminent)
                        .disabled(!session.isDirty)
                }.buttonStyle(.glass).controlSize(.small)
                if let issue {
                    Label(issue.message, systemImage: "exclamationmark.circle.fill")
                        .font(.caption).foregroundStyle(.red)
                        .fixedSize(horizontal: false, vertical: true)
                        .accessibilityLabel("保存失败，\(issue.message)")
                }
                editorHeadings
                Divider().opacity(0.46)
                ScrollView {
                    LazyVStack(alignment: .leading, spacing: 8) {
                        ForEach($session.rows) { $row in
                            lineEditor($row, number: rowNumbers[row.id] ?? 1, reader: reader).id(row.id)
                        }
                        Button("在末尾添加一行", systemImage: "plus") { insert(after: nil, reader: reader) }
                            .buttonStyle(.glass).controlSize(.small).padding(.top, 2)
                    }
                    .padding(1).padding(.trailing, 7)
                    .nativeOverlayScrollIndicator()
                }
                .modifier(SettingsFormTopFade())
                .scrollBounceBehavior(.basedOnSize)
            }
        }
        .padding(.horizontal, 20).padding(.vertical, 10)
        .frame(maxWidth: .infinity, maxHeight: .infinity, alignment: .topLeading)
        .disabled(session.isSaving)
        .onExitCommand(perform: cancel)
        .onChange(of: session.undoGeneration) {
            focusedField = nil
            issue = nil
            pendingWordIssue = nil
        }
    }

    private var editorHeadings: some View {
        HStack(spacing: 7) {
            Text("#").frame(width: numberWidth, alignment: .trailing)
            Text("时间（分:秒.毫秒）").frame(width: timingWidth, alignment: .leading)
            Text("原文 / 译文").frame(maxWidth: .infinity, alignment: .leading)
            Text("逐字与操作").frame(width: operationsWidth, alignment: .trailing)
        }
        .font(.caption2.weight(.medium)).foregroundStyle(.secondary).padding(.horizontal, 8)
        .accessibilityHidden(true)
    }

    private func editorClock(_ track: Track) -> some View {
        TimelineView(.animation(minimumInterval: 0.09, paused: !track.playing)) { context in
            Label(LyricEditClock.format(track.position(at: context.date)), systemImage: track.playing ? "play.fill" : "pause.fill")
                .font(.caption.monospacedDigit()).foregroundStyle(Color.accentColor)
                .padding(.horizontal, 7).frame(height: 21)
                .background(Color.accentColor.opacity(0.10), in: Capsule())
                .accessibilityLabel("当前播放时间 \(LyricEditClock.format(track.position(at: context.date)))")
        }
    }

    private func insert(after id: UUID?, reader: ScrollViewProxy) {
        guard let rowID = session.insert(after: id) else { return }
        focusedField = nil
        issue = nil
        Task { @MainActor in
            reader.scrollTo(rowID, anchor: .center)
            focusedField = .original(rowID)
        }
    }

    private func lineEditor(_ row: Binding<LyricEditRow>, number: Int, reader: ScrollViewProxy) -> some View {
        let line = row.wrappedValue
        let opened = expanded == line.id
        return VStack(alignment: .leading, spacing: 7) {
            HStack(alignment: .top, spacing: 7) {
                Text("\(number)").font(.caption2.monospacedDigit()).foregroundStyle(.secondary)
                    .frame(width: numberWidth, alignment: .trailing).padding(.top, 6)
                    .accessibilityLabel("第 \(number) 行")
                HStack(spacing: 2) {
                    clockField("行时间", text: row.clock, field: .lineTime(line.id))
                    if track != nil {
                        Button {
                            guard let time = playbackPosition() else { return }
                            focusedField = nil
                            session.sample(time, at: line.id)
                        } label: {
                            Image(systemName: "stopwatch").font(.caption)
                                .foregroundStyle(Color.accentColor).frame(width: 21, height: 23)
                                .contentShape(Rectangle())
                        }.buttonStyle(LibraryHoverStyle(radius: 7))
                            .help("填入当前播放时间").accessibilityLabel("填入第 \(number) 行时间")
                    }
                }.frame(width: timingWidth, alignment: .leading)
                VStack(alignment: .leading, spacing: 4) {
                    if line.wordTiming {
                        Text(line.wordText.isEmpty ? "逐字原文" : line.wordText)
                            .lineLimit(opened ? 3 : 1)
                            .frame(maxWidth: .infinity, alignment: .leading)
                            .modifier(LibraryEditorField())
                            .accessibilityLabel("原文").accessibilityValue(line.wordText)
                    } else {
                        TextField("原文", text: row.original, axis: .vertical).lineLimit(1...3)
                            .modifier(LibraryEditorField(invalid: issue?.field == .original(line.id), focused: focusedField == .original(line.id)))
                            .focused($focusedField, equals: .original(line.id))
                            .onChange(of: line.original) { clearIssue(for: .original(line.id)) }
                    }
                    HStack(spacing: 4) {
                        Text("译").font(.system(size: 9, weight: .medium)).foregroundStyle(.secondary)
                            .padding(.horizontal, 3).padding(.vertical, 2)
                            .background(.primary.opacity(0.06), in: .rect(cornerRadius: 3))
                            .accessibilityHidden(true)
                        TextField("译文", text: row.translation, axis: .vertical)
                            .font(.caption).foregroundStyle(.secondary).lineLimit(1...3)
                            .textFieldStyle(.plain)
                            .focused($focusedField, equals: .translation(line.id))
                    }.modifier(LibraryEditorField(focused: focusedField == .translation(line.id)))
                }
                HStack(spacing: 2) {
                    if line.wordTiming {
                        Button { expanded = opened ? nil : line.id } label: {
                            HStack(spacing: 4) {
                                Text("逐字 \(line.words.count)").monospacedDigit()
                                Image(systemName: opened ? "chevron.up" : "chevron.down")
                                    .font(.system(size: 8, weight: .semibold))
                            }
                            .font(.caption)
                            .fixedSize()
                        }
                        .buttonStyle(.glass).lineLimit(1).layoutPriority(1)
                        .accessibilityLabel(opened ? "收起逐字编辑" : "展开逐字编辑")
                        .accessibilityValue("\(line.words.count) 段")
                    } else {
                        Button("改为逐字") {
                            row.wrappedValue.switchTiming()
                            expanded = line.id
                            if issue?.rowID == line.id { issue = nil }
                        }.buttonStyle(.glass).lineLimit(1).layoutPriority(1)
                    }
                    Button { insert(after: line.id, reader: reader) } label: { LibraryFlatIcon(symbol: "plus") }
                        .buttonStyle(LibraryHoverStyle(radius: 13)).help("在下方插入一行")
                        .accessibilityLabel("在第 \(number) 行下方插入一行")
                    Button {
                        focusedField = nil
                        session.remove(line.id)
                        if opened { expanded = nil }
                        issue = nil
                    } label: { LibraryFlatIcon(symbol: "minus") }
                        .buttonStyle(LibraryHoverStyle(radius: 13)).help("移除这一行")
                        .accessibilityLabel("移除第 \(number) 行")
                }.frame(width: operationsWidth, alignment: .trailing)
            }
            if opened && line.wordTiming {
                VStack(alignment: .leading, spacing: 6) {
                    HStack(spacing: 8) {
                        Text("开始").frame(width: 88, alignment: .leading)
                        Text("结束").frame(width: 88, alignment: .leading)
                        Text("词或字（空格会保留）")
                    }.font(.caption).foregroundStyle(.secondary)
                    ForEach(row.words) { word in
                        let wordID = word.wrappedValue.id
                        wordEditor(word, shift: line.shift) {
                            row.wrappedValue.words.removeAll { $0.id == wordID }
                            if issue?.rowID == line.id { issue = nil }
                        }.id(wordID)
                            .onAppear {
                                mountedWords.insert(wordID)
                                if let issue, issue.field?.wordID == wordID {
                                    revealWord(issue, reader: reader)
                                }
                            }
                            .onDisappear { mountedWords.remove(wordID) }
                    }
                    HStack {
                        Button("添加一段", systemImage: "plus") {
                            focusedField = .wordText(row.wrappedValue.appendWord())
                            if issue?.rowID == line.id { issue = nil }
                        }
                        Spacer()
                        Button("改为逐行") {
                            row.wrappedValue.switchTiming()
                            expanded = nil
                            if issue?.rowID == line.id { issue = nil }
                        }
                    }.buttonStyle(.glass)
                }
                .padding(10)
                .background(.primary.opacity(0.04), in: RoundedRectangle(cornerRadius: 11))
            }
        }
        .padding(.horizontal, 8).padding(.vertical, 7)
        .background(.primary.opacity(0.027), in: .rect(cornerRadius: 9))
        .overlay { RoundedRectangle(cornerRadius: 9).strokeBorder(.primary.opacity(0.065), lineWidth: 0.5).allowsHitTesting(false) }
        .controlSize(.small)
    }

    private func wordEditor(_ word: Binding<LyricWordEdit>, shift: Double, remove: @escaping () -> Void) -> some View {
        let id = word.wrappedValue.id
        return HStack(spacing: 8) {
            clockField("开始时间", text: Binding(
                get: { word.wrappedValue.startClock(shift: shift) }, set: { word.wrappedValue.start = $0 }),
                       field: .wordStart(id))
            clockField("结束时间", text: Binding(
                get: { word.wrappedValue.endClock(shift: shift) }, set: { word.wrappedValue.end = $0 }),
                       field: .wordEnd(id))
            TextField("词或字", text: word.text)
                .modifier(LibraryEditorField(invalid: issue?.field == .wordText(id), focused: focusedField == .wordText(id)))
                .focused($focusedField, equals: .wordText(id))
                .onChange(of: word.wrappedValue.text) { clearIssue(for: .wordText(id)) }
            Button(action: remove) {
                Image(systemName: "minus").frame(width: 16, height: 16)
            }.buttonStyle(.glass).accessibilityLabel("移除这一段")
        }
    }

    private func clockField(_ label: String, text: Binding<String>, field: Field) -> some View {
        TextField(label, text: text).font(.body.monospacedDigit())
            .modifier(LibraryEditorField(invalid: issue?.field == field, focused: focusedField == field))
            .focused($focusedField, equals: field)
            .onChange(of: text.wrappedValue) { clearIssue(for: field) }
            .frame(width: 88)
    }

    private func clearIssue(for field: Field) {
        if issue?.field == field { issue = nil }
    }

    private func commit(_ reader: ScrollViewProxy) {
        guard !session.isSaving else { return }
        let rows = session.rows
        guard !rows.isEmpty else {
            issue = Issue(message: "至少保留一行歌词。")
            return
        }
        var completed: [Lyric] = []
        var seenTimes: Set<Double> = []
        for (index, row) in rows.enumerated() {
            do {
                let lyric = try row.validatedLyric()
                guard seenTimes.insert(lyric.time).inserted else {
                    showIssue(Issue(message: "第 \(index + 1) 行与另一行的时间重复。",
                                    rowID: row.id, field: .lineTime(row.id)), reader: reader)
                    return
                }
                completed.append(lyric)
            } catch {
                showIssue(makeIssue(error, row: row, index: index), reader: reader)
                return
            }
        }
        let ordered = completed.sorted { $0.time < $1.time }
        guard Lyric.hasSyncedVocals(in: ordered, for: session.entry.track, acceptsManualText: true) else {
            let row = rows[0]
            let startWord = completed[0].words.firstIndex { !$0.text.trimmingCharacters(in: .whitespacesAndNewlines).isEmpty }
            let field = startWord.map { Field.wordStart(row.words[$0].id) } ?? .lineTime(row.id)
            showIssue(Issue(message: "至少需要一行位于歌曲时长内的同步歌词。",
                            rowID: row.id, field: field, expandsWords: startWord != nil), reader: reader)
            return
        }
        focusedField = nil
        issue = nil
        pendingWordIssue = nil
        session.isSaving = true
        save(ordered) { succeeded in
            if !succeeded { issue = Issue(message: "无法写入歌词，请检查文件大小或磁盘空间。") }
        }
    }

    private func makeIssue(_ error: LyricEditRow.Validation, row: LyricEditRow, index: Int) -> Issue {
        let field: Field?
        switch error {
        case .lineTime: field = .lineTime(row.id)
        case .original: field = row.wordTiming ? row.words.first.map { .wordText($0.id) } : .original(row.id)
        case .emptyWords: field = nil
        case let .word(index, error):
            let wordID = row.words[index].id
            field = switch error {
            case .text: .wordText(wordID)
            case .start: .wordStart(wordID)
            case .end: .wordEnd(wordID)
            }
        case let .wordOrdering(index): field = .wordStart(row.words[index].id)
        }
        return Issue(message: "第 \(index + 1) 行：\(error.message)", rowID: row.id, field: field,
                     expandsWords: field?.wordID != nil || field == nil)
    }

    private func showIssue(_ issue: Issue, reader: ScrollViewProxy) {
        self.issue = issue
        guard let rowID = issue.rowID else { return }
        let wordID = issue.field?.wordID
        pendingWordIssue = wordID == nil ? nil : issue.id
        if issue.expandsWords { expanded = rowID }
        Task { @MainActor in
            guard self.issue?.id == issue.id else { return }
            if wordID != nil, pendingWordIssue != issue.id { return }
            reader.scrollTo(rowID, anchor: .top)
            if let wordID {
                if mountedWords.contains(wordID) { revealWord(issue, reader: reader) }
            } else {
                focusedField = issue.field
            }
        }
    }

    private func revealWord(_ issue: Issue, reader: ScrollViewProxy) {
        guard let wordID = issue.field?.wordID else { return }
        Task { @MainActor in
            guard self.issue?.id == issue.id, pendingWordIssue == issue.id, mountedWords.contains(wordID) else { return }
            reader.scrollTo(wordID, anchor: .center)
            focusedField = issue.field
            pendingWordIssue = nil
        }
    }
}

private struct LibraryEditorField: ViewModifier {
    var invalid = false
    var focused = false

    func body(content: Content) -> some View {
        let shape = RoundedRectangle(cornerRadius: 6)
        content.textFieldStyle(.plain).padding(.horizontal, 6).padding(.vertical, 4)
            .background(.primary.opacity(focused ? 0.075 : 0.042), in: shape)
            .overlay {
                if invalid || focused {
                    shape.strokeBorder(invalid ? Color.red.opacity(0.8) : Color.accentColor.opacity(0.82), lineWidth: 1)
                        .allowsHitTesting(false)
                }
            }
    }
}
