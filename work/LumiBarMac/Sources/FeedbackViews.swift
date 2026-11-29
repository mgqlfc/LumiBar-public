import SwiftUI

struct InlineNoticeBanner: View {
    enum Kind {
        case info, warning, error

        var symbol: String {
            switch self {
            case .info: "info.circle.fill"
            case .warning: "exclamationmark.triangle.fill"
            case .error: "exclamationmark.circle.fill"
            }
        }

        var color: Color {
            switch self {
            case .info: .blue
            case .warning: .orange
            case .error: .red
            }
        }

        var label: String {
            switch self {
            case .info: "提示"
            case .warning: "注意"
            case .error: "错误"
            }
        }
    }

    let kind: Kind
    let message: String
    var actionTitle: String? = nil
    var action: (() -> Void)? = nil

    var body: some View {
        HStack(alignment: .center, spacing: 8) {
            HStack(alignment: .firstTextBaseline, spacing: 7) {
                Image(systemName: kind.symbol)
                    .foregroundStyle(kind.color)
                    .accessibilityHidden(true)
                Text(message)
                    .foregroundStyle(.primary)
                    .fixedSize(horizontal: false, vertical: true)
                    .accessibilityLabel("\(kind.label)：\(message)")
            }
            .frame(maxWidth: .infinity, alignment: .leading)
            if let actionTitle, let action {
                Button(actionTitle, action: action)
                    .buttonStyle(.glass)
                    .controlSize(.small)
                    .fixedSize()
            }
        }
        .font(.system(size: 11))
        .padding(.horizontal, 9).padding(.vertical, 7)
        .background(kind.color.opacity(0.10), in: .rect(cornerRadius: 8))
    }
}

enum LyricOperationFeedback: Equatable, Sendable {
    case success(String), info(String), warning(String), error(String)

    var message: String {
        switch self {
        case let .success(message), let .info(message), let .warning(message), let .error(message): message
        }
    }
}

struct LibrarySuccessToast: View {
    let message: String

    var body: some View {
        Label(message, systemImage: "checkmark.circle.fill")
            .font(.system(size: 12, weight: .medium))
            .fixedSize(horizontal: false, vertical: true)
            .padding(.horizontal, 12).padding(.vertical, 8)
            .frame(maxWidth: 380, alignment: .trailing)
            .glassEffect(.regular, in: .rect(cornerRadius: 12))
            .fixedSize(horizontal: true, vertical: false)
            .accessibilityLabel(message)
            .onAppear { AccessibilityNotification.Announcement(message).post() }
    }
}
