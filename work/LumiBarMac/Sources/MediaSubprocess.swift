import Darwin
import Foundation
import Synchronization

enum MediaSubprocess {
    enum Failure: Error {
        case timedOut, cancelled, outputTooLarge, io(Int32)

        var message: String {
            switch self {
            case .timedOut: "播放器未及时响应。"
            case .cancelled: "已取消播放器请求。"
            case .outputTooLarge: "播放器返回的数据过大。"
            case .io(let code): NSError(domain: NSPOSIXErrorDomain, code: Int(code)).localizedDescription
            }
        }
    }

    enum Outcome: Sendable {
        case exited(status: Int32, output: Data)
        case failed(Failure)
    }

    static let maximumOutput = 12_000_000
    private static let workers = DispatchQueue(label: "com.lumibar.macos.media-process", qos: .utility,
                                                attributes: .concurrent)

    private struct Groups {
        var active = Set<pid_t>()
        var shuttingDown = false
    }

    private static let groups = Mutex(Groups())

    static func capture(_ executable: URL, arguments: [String], timeout: TimeInterval, mergeError: Bool = false,
                        limit: Int = maximumOutput) async -> Outcome {
        let deadline = DispatchTime.now() + timeout
        let transfer = Transfer(deadline: deadline)
        let watchdog = DispatchWorkItem { transfer.finish(.failed(.timedOut)) }
        DispatchQueue.global(qos: .userInitiated).asyncAfter(deadline: deadline, execute: watchdog)
        defer { watchdog.cancel() }
        return await withTaskCancellationHandler {
            await withCheckedContinuation { continuation in
                if transfer.observe({ continuation.resume(returning: $0) }) {
                    workers.async {
                        run(executable, arguments: arguments, mergeError: mergeError, output: .capture(limit), transfer: transfer)
                    }
                }
            }
        } onCancel: {
            transfer.finish(.failed(.cancelled))
        }
    }

    static func stream(_ executable: URL, arguments: [String]) -> AsyncStream<Data> {
        AsyncStream { continuation in
            let transfer = Transfer(deadline: nil)
            continuation.onTermination = { [weak transfer] _ in transfer?.finish(.failed(.cancelled)) }
            if transfer.observe({ _ in continuation.finish() }) {
                workers.async {
                    run(executable, arguments: arguments, mergeError: false,
                        output: .stream { continuation.yield($0) }, transfer: transfer)
                }
            }
        }
    }

    // No group can be registered after this point, including a launch racing application termination.
    static func terminateAll() {
        groups.withLock { groups in
            groups.shuttingDown = true
            for group in groups.active { _ = Darwin.kill(-group, SIGKILL) }
        }
    }

    private enum Output {
        case capture(Int)
        case stream((Data) -> Void)
    }

    private final class Transfer: Sendable {
        private struct State {
            var result: Outcome?
            var observer: (@Sendable (Outcome) -> Void)?
            var wakeWriter: Int32?
        }

        private let state = Mutex(State())
        private let deadline: DispatchTime?

        init(deadline: DispatchTime?) { self.deadline = deadline }

        func observe(_ observer: @escaping @Sendable (Outcome) -> Void) -> Bool {
            let result = state.withLock { state -> Outcome? in
                if let result = state.result { return result }
                state.observer = observer
                return nil
            }
            if let result { observer(result); return false }
            return true
        }

        var isPending: Bool { state.withLock { $0.result == nil } }

        func attachWakeWriter(_ fd: Int32) -> Bool {
            state.withLock { state in
                guard state.result == nil else { return false }
                state.wakeWriter = fd
                return true
            }
        }

        @discardableResult
        func finish(_ proposed: Outcome) -> Bool {
            let result: Outcome = if let deadline, DispatchTime.now() >= deadline { .failed(.timedOut) } else { proposed }
            let observer = state.withLock { state -> (@Sendable (Outcome) -> Void)? in
                guard state.result == nil else { return nil }
                state.result = result
                // Closing this writer interrupts poll without having to close its read descriptor from another thread.
                if let writer = state.wakeWriter { close(writer) }
                state.wakeWriter = nil
                defer { state.observer = nil }
                return state.observer
            }
            observer?(result)
            if case .exited = result { return observer != nil }
            return false
        }
    }

    private static func run(_ executable: URL, arguments: [String], mergeError: Bool, output: Output, transfer: Transfer) {
        guard transfer.isPending else { return }
        do {
            let (wakeReader, wakeWriter) = try openPipe()
            defer { close(wakeReader) }
            guard transfer.attachWakeWriter(wakeWriter) else { close(wakeWriter); return }

            let (reader, writer) = try openPipe()
            var pipeOpen = true
            defer { close(reader) }
            let pid: pid_t
            do {
                pid = try spawn(executable, arguments: arguments, output: writer, mergeError: mergeError, transfer: transfer)
            } catch {
                close(writer)
                throw error
            }
            close(writer)

            var exitedNormally = false
            defer {
                if exitedNormally { reap(pid) }
                else { terminate(pid) }
            }
            let flags = fcntl(reader, F_GETFL)
            guard flags != -1, fcntl(reader, F_SETFL, flags | O_NONBLOCK) != -1 else { throw Failure.io(errno) }
            var bytes = [UInt8](repeating: 0, count: 65_536)
            var captured = Data()
            var descriptors = [pollfd(fd: wakeReader, events: Int16(POLLIN), revents: 0),
                               pollfd(fd: reader, events: Int16(POLLIN), revents: 0)]

            while transfer.isPending {
                // After EOF the command may still be running, for example if it closed stdout before exiting.
                if !pipeOpen, let status = try exitStatus(pid) {
                    exitedNormally = transfer.finish(.exited(status: status, output: captured))
                    return
                }
                let ready = poll(&descriptors, nfds_t(descriptors.count), pipeOpen ? -1 : 15)
                if ready == -1 {
                    if errno == EINTR { continue }
                    throw Failure.io(errno)
                }
                guard transfer.isPending else { return }
                guard descriptors[1].revents != 0 else { continue }

                let count = Darwin.read(reader, &bytes, bytes.count)
                if count == -1 {
                    if errno == EINTR || errno == EAGAIN { continue }
                    throw Failure.io(errno)
                }
                if count == 0 {
                    pipeOpen = false
                    descriptors[1].fd = -1
                    continue
                }
                switch output {
                case .capture(let limit):
                    guard count <= limit - captured.count else { throw Failure.outputTooLarge }
                    captured.append(contentsOf: bytes.prefix(count))
                case .stream(let receive):
                    receive(Data(bytes.prefix(count)))
                }
            }
        } catch let failure as Failure {
            transfer.finish(.failed(failure))
        } catch {
            transfer.finish(.failed(.io(EIO)))
        }
    }

    private static func openPipe() throws(Failure) -> (Int32, Int32) {
        var descriptors = [Int32](repeating: -1, count: 2)
        guard pipe(&descriptors) == 0 else { throw .io(errno) }
        defer { for fd in descriptors { close(fd) } }
        // Ensure pipe ends cannot shadow standard handles in the child's file actions.
        let reader = fcntl(descriptors[0], F_DUPFD_CLOEXEC, 3)
        guard reader != -1 else { throw .io(errno) }
        let writer = fcntl(descriptors[1], F_DUPFD_CLOEXEC, 3)
        guard writer != -1 else {
            let code = errno
            close(reader)
            throw .io(code)
        }
        return (reader, writer)
    }

    private static func spawn(_ executable: URL, arguments: [String], output: Int32, mergeError: Bool,
                              transfer: Transfer) throws(Failure) -> pid_t {
        func check(_ code: Int32) throws(Failure) { if code != 0 { throw .io(code) } }
        var actions: posix_spawn_file_actions_t?
        try check(posix_spawn_file_actions_init(&actions))
        defer { posix_spawn_file_actions_destroy(&actions) }
        var attributes: posix_spawnattr_t?
        try check(posix_spawnattr_init(&attributes))
        defer { posix_spawnattr_destroy(&attributes) }

        try check(posix_spawn_file_actions_addopen(&actions, STDIN_FILENO, "/dev/null", O_RDONLY, 0))
        try check(posix_spawn_file_actions_adddup2(&actions, output, STDOUT_FILENO))
        if mergeError { try check(posix_spawn_file_actions_adddup2(&actions, output, STDERR_FILENO)) }
        else { try check(posix_spawn_file_actions_addopen(&actions, STDERR_FILENO, "/dev/null", O_WRONLY, 0)) }
        var mask = sigset_t()
        sigemptyset(&mask)
        try check(posix_spawnattr_setsigmask(&attributes, &mask))
        sigaddset(&mask, SIGTERM)
        sigaddset(&mask, SIGPIPE)
        try check(posix_spawnattr_setsigdefault(&attributes, &mask))
        try check(posix_spawnattr_setpgroup(&attributes, 0))
        try check(posix_spawnattr_setflags(&attributes, Int16(POSIX_SPAWN_SETPGROUP | POSIX_SPAWN_CLOEXEC_DEFAULT |
                                                              POSIX_SPAWN_SETSIGMASK | POSIX_SPAWN_SETSIGDEF)))
        let path = executable.path
        var argv = ([path] + arguments).map { strdup($0) }
        var environment = ProcessInfo.processInfo.environment.map { strdup("\($0.key)=\($0.value)") }
        defer { for pointer in argv { free(pointer) } }
        defer { for pointer in environment { free(pointer) } }
        guard !argv.contains(where: { $0 == nil }), !environment.contains(where: { $0 == nil }) else { throw .io(ENOMEM) }
        argv.append(nil)
        environment.append(nil)

        var pid: pid_t = 0
        let code: Int32 = groups.withLock { groups in
            guard !groups.shuttingDown, transfer.isPending else { return ECANCELED }
            let result = posix_spawn(&pid, path, &actions, &attributes, &argv, &environment)
            if result == 0 { groups.active.insert(pid) }
            return result
        }
        if code == ECANCELED { throw .cancelled }
        try check(code)
        return pid
    }

    private static func exitStatus(_ pid: pid_t) throws(Failure) -> Int32? {
        var info = siginfo_t()
        if waitid(P_PID, id_t(pid), &info, WEXITED | WNOHANG | WNOWAIT) == -1 {
            if errno == EINTR { return nil }
            throw .io(errno)
        }
        guard info.si_pid == pid else { return nil }
        // Leave the leader unreaped until we either accept the exit or signal its group.
        return info.si_code == CLD_EXITED ? info.si_status : 128 + info.si_status
    }

    private static func terminate(_ pid: pid_t) {
        groups.withLock { groups in
            if groups.active.contains(pid) { _ = Darwin.kill(-pid, SIGTERM) }
        }
        workers.asyncAfter(deadline: .now() + .milliseconds(120)) {
            groups.withLock { groups in
                if groups.active.contains(pid) { _ = Darwin.kill(-pid, SIGKILL) }
            }
            reap(pid)
        }
    }

    private static func reap(_ pid: pid_t) {
        let pending = groups.withLock { groups in
            guard groups.active.contains(pid) else { return false }
            var status: Int32 = 0
            let result = waitpid(pid, &status, WNOHANG)
            if result == 0 || (result == -1 && errno == EINTR) { return true }
            groups.active.remove(pid)
            return false
        }
        if pending { workers.asyncAfter(deadline: .now() + .milliseconds(20)) { reap(pid) } }
    }
}
