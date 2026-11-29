import AudioToolbox
import CoreAudio
import Dispatch

@MainActor
final class SystemOutputVolume {
    private struct Property {
        let object: AudioObjectID
        var address: AudioObjectPropertyAddress
    }

    private static let system = AudioObjectID(kAudioObjectSystemObject)
    private static let outputAddress = AudioObjectPropertyAddress(
        mSelector: kAudioHardwarePropertyDefaultOutputDevice,
        mScope: kAudioObjectPropertyScopeGlobal, mElement: kAudioObjectPropertyElementMain
    )

    private(set) var level: Double?
    private(set) var muted = false
    var onChange: (() -> Void)?
    private var preview = false
    private var listener: AudioObjectPropertyListenerBlock?
    private var registered: [Property] = []
    private var device = AudioDeviceID(kAudioObjectUnknown)
    private var control: Property?

    func start(preview: Bool) {
        stop()
        self.preview = preview
        if preview {
            update(level: 0.5, muted: false)
            return
        }
        let listener: AudioObjectPropertyListenerBlock = { [weak self] _, _ in
            Task { @MainActor [weak self] in self?.refresh() }
        }
        self.listener = listener
        observe(Property(object: Self.system, address: Self.outputAddress))
        refresh()
    }

    func stop() {
        unobserve(from: registered.startIndex)
        listener = nil
        device = AudioDeviceID(kAudioObjectUnknown)
        control = nil
    }

    func setLevel(_ value: Double) {
        guard value.isFinite else { return }
        let value = min(1, max(0, value))
        if preview {
            update(level: value, muted: value == 0)
            return
        }
        guard let control else { return }
        var address = control.address
        var scalar = Float32(value)
        let size = UInt32(MemoryLayout.size(ofValue: scalar))
        if AudioObjectSetPropertyData(control.object, &address, 0, nil, size, &scalar) == noErr,
           value > 0, muted {
            var muteAddress = Self.outputProperty(kAudioDevicePropertyMute)
            var off: UInt32 = 0
            _ = AudioObjectSetPropertyData(control.object, &muteAddress, 0, nil,
                                           UInt32(MemoryLayout.size(ofValue: off)), &off)
        }
        refresh()
    }

    private func refresh() {
        guard listener != nil else { return }
        var route = AudioDeviceID(kAudioObjectUnknown)
        _ = Self.read(Property(object: Self.system, address: Self.outputAddress), into: &route)
        if route != device {
            unobserve(from: registered.first?.object == Self.system ? 1 : 0)
            device = route
            control = Self.volumeControl(for: route)
            if let control { observe(control) }
            if route != kAudioObjectUnknown {
                observe(Property(object: route, address: Self.outputProperty(kAudioDevicePropertyMute)))
            }
        }
        var scalar: Float32 = 0
        let next = control.flatMap { Self.read($0, into: &scalar) && scalar.isFinite
            ? min(1, max(0, Double(scalar))) : nil }
        var mute: UInt32 = 0
        if route != kAudioObjectUnknown {
            _ = Self.read(Property(object: route, address: Self.outputProperty(kAudioDevicePropertyMute)), into: &mute)
        }
        update(level: next, muted: mute != 0 || next == 0)
    }

    private func update(level: Double?, muted: Bool) {
        guard self.level != level || self.muted != muted else { return }
        self.level = level
        self.muted = muted
        onChange?()
    }

    private func observe(_ property: Property) {
        guard let listener else { return }
        var address = property.address
        if AudioObjectHasProperty(property.object, &address),
           AudioObjectAddPropertyListenerBlock(property.object, &address, .main, listener) == noErr {
            registered.append(property)
        }
    }

    private func unobserve(from index: Int) {
        guard let listener else { return }
        for property in registered[index...] {
            var address = property.address
            AudioObjectRemovePropertyListenerBlock(property.object, &address, .main, listener)
        }
        registered.removeSubrange(index...)
    }

    private static func read<T>(_ property: Property, into value: inout T) -> Bool {
        var address = property.address
        var size = UInt32(MemoryLayout<T>.size)
        return withUnsafeMutablePointer(to: &value) {
            AudioObjectGetPropertyData(property.object, &address, 0, nil, &size, $0) == noErr
        }
    }

    private static func outputProperty(_ selector: AudioObjectPropertySelector) -> AudioObjectPropertyAddress {
        AudioObjectPropertyAddress(mSelector: selector, mScope: kAudioDevicePropertyScopeOutput,
                                   mElement: kAudioObjectPropertyElementMain)
    }

    private static func volumeControl(for device: AudioDeviceID) -> Property? {
        guard device != kAudioObjectUnknown else { return nil }
        for selector in [kAudioHardwareServiceDeviceProperty_VirtualMainVolume, kAudioDevicePropertyVolumeScalar] {
            var address = outputProperty(selector)
            var writable = DarwinBoolean(false)
            if AudioObjectHasProperty(device, &address),
               AudioObjectIsPropertySettable(device, &address, &writable) == noErr, writable.boolValue {
                return Property(object: device, address: address)
            }
        }
        return nil
    }
}
