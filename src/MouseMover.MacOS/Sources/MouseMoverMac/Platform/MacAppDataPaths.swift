import Foundation

enum MacAppDataPaths {
    static var applicationSupportDirectory: URL {
        let base = FileManager.default.urls(for: .applicationSupportDirectory, in: .userDomainMask).first
            ?? FileManager.default.homeDirectoryForCurrentUser.appendingPathComponent("Library/Application Support", isDirectory: true)
        return base.appendingPathComponent("MouseMover", isDirectory: true)
    }

    static var settingsFileURL: URL {
        applicationSupportDirectory.appendingPathComponent("settings.json")
    }

    static var updatesDirectory: URL {
        applicationSupportDirectory.appendingPathComponent("updates", isDirectory: true)
    }

    static var logsDirectory: URL {
        let base = FileManager.default.urls(for: .libraryDirectory, in: .userDomainMask).first
            ?? FileManager.default.homeDirectoryForCurrentUser.appendingPathComponent("Library", isDirectory: true)
        return base.appendingPathComponent("Logs/MouseMover", isDirectory: true)
    }

    static var logFileURL: URL {
        logsDirectory.appendingPathComponent("mousemover.log")
    }
}

/// Privacy-safe, size-capped rolling log writer. Logs lifecycle events and errors only —
/// never keystrokes, cursor coordinates, window titles, filenames, or user content.
final class RollingFileLogger {
    private static let maxBytes: UInt64 = 512 * 1024 // 512 KB

    private let fileURL: URL
    private let queue = DispatchQueue(label: "com.mousemover.logger", qos: .utility)
    private let formatter: ISO8601DateFormatter = {
        let fmt = ISO8601DateFormatter()
        fmt.formatOptions = [.withInternetDateTime]
        return fmt
    }()

    init(fileURL: URL = MacAppDataPaths.logFileURL) {
        self.fileURL = fileURL
    }

    func info(_ message: String) {
        append(level: "INFO", message: message)
    }

    func warn(_ message: String) {
        append(level: "WARN", message: message)
    }

    func error(_ message: String) {
        append(level: "ERROR", message: message)
    }

    private func append(level: String, message: String) {
        let line = "[\(formatter.string(from: Date()))] [\(level)] \(message)\n"
        queue.async { [fileURL] in
            let fm = FileManager.default
            let dir = fileURL.deletingLastPathComponent()
            try? fm.createDirectory(at: dir, withIntermediateDirectories: true)

            if let attrs = try? fm.attributesOfItem(atPath: fileURL.path),
               let size = attrs[.size] as? UInt64,
               size > Self.maxBytes {
                let archiveURL = dir.appendingPathComponent("mousemover.prev.log")
                try? fm.removeItem(at: archiveURL)
                try? fm.moveItem(at: fileURL, to: archiveURL)
            }

            guard let data = line.data(using: .utf8) else { return }
            if fm.fileExists(atPath: fileURL.path),
               let handle = try? FileHandle(forWritingTo: fileURL) {
                defer { try? handle.close() }
                _ = try? handle.seekToEnd()
                try? handle.write(contentsOf: data)
            } else {
                try? data.write(to: fileURL, options: [.atomic])
            }
        }
    }
}
