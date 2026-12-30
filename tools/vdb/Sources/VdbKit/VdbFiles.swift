import Foundation

/// What vdb keeps between runs: this computer's key pair, and the key of each Rhodium it has paired with.
public struct VdbFiles: Sendable {
    /// The folder they're in.
    public let folder: URL

    public init(folder: URL) {
        self.folder = folder
    }

    /// `vdb` in the configuration folder, which is `%APPDATA%` on Windows, and `$XDG_CONFIG_HOME`, or `~/.config`,
    /// elsewhere.
    public static func standard(environment: [String: String] = ProcessInfo.processInfo.environment) -> VdbFiles {
        let home = FileManager.default.homeDirectoryForCurrentUser
        #if os(Windows)
        let named = environment["APPDATA"]
        let usual = home.appendingPathComponent("AppData/Roaming", isDirectory: true)
        #else
        let named = environment["XDG_CONFIG_HOME"]
        let usual = home.appendingPathComponent(".config", isDirectory: true)
        #endif
        let base = named.flatMap { $0.isEmpty ? nil : URL(fileURLWithPath: $0, isDirectory: true) } ?? usual
        return VdbFiles(folder: base.appendingPathComponent("vdb", isDirectory: true))
    }

    /// Where the private key is.
    public var keyFile: URL { folder.appendingPathComponent("key") }

    /// Where the keys of the Rhodiums it has paired with are: an address and a key to a line.
    public var pairedFile: URL { folder.appendingPathComponent("paired") }

    /// This computer's key pair, which is made the first time.
    public func keyPair() throws -> VdbKeyPair {
        if let text = try read(keyFile) {
            guard let pair = VdbKeyPair(hex: text.trimmingCharacters(in: .whitespacesAndNewlines)) else {
                throw VdbError.file("\(keyFile.path) doesn't hold a key. Delete it, and vdb makes a new one, which has to be paired again.")
            }
            return pair
        }
        let pair = VdbKeyPair()
        try write(pair.hex + "\n", to: keyFile)
        return pair
    }

    /// The key of the Rhodium that was paired with at an address, or `nil`.
    public func pairedKey(at address: String) throws -> String? {
        try pairedLines().last { $0.address == address }?.key
    }

    /// Keeps the key of the Rhodium at an address, in place of the one before.
    public func pair(with key: String, at address: String) throws {
        let others = try pairedLines().filter { $0.address != address }
        let lines = others.map { "\($0.address) \($0.key)\n" } + ["\(address) \(key)\n"]
        try write(lines.joined(), to: pairedFile)
    }

    private func pairedLines() throws -> [(address: String, key: String)] {
        (try read(pairedFile) ?? "").split(separator: "\n").compactMap { line in
            let words = line.split(separator: " ")
            return words.count == 2 ? (String(words[0]), String(words[1])) : nil
        }
    }

    private func read(_ file: URL) throws -> String? {
        guard FileManager.default.fileExists(atPath: file.path) else { return nil }
        do {
            return try String(contentsOf: file, encoding: .utf8)
        } catch {
            throw VdbError.file("\(file.path) couldn't be read: \(error.localizedDescription)")
        }
    }

    // Made anew with nobody else able to read it, then moved into place, so there's never half a file, or a moment when
    // it's open to others.
    private func write(_ text: String, to file: URL) throws {
        let manager = FileManager.default
        let new = folder.appendingPathComponent(".\(file.lastPathComponent).\(UUID().uuidString)")
        do {
            try manager.createDirectory(at: folder, withIntermediateDirectories: true)
            guard manager.createFile(atPath: new.path, contents: Data(text.utf8), attributes: [.posixPermissions: 0o600]) else {
                throw VdbError.file("\(file.path) couldn't be written.")
            }
            if manager.fileExists(atPath: file.path) {
                try manager.removeItem(at: file)
            }
            try manager.moveItem(at: new, to: file)
        } catch let error as VdbError {
            throw error
        } catch {
            try? manager.removeItem(at: new)
            throw VdbError.file("\(file.path) couldn't be written: \(error.localizedDescription)")
        }
    }
}

/// `developer.local`, which a kernel is built with to trust this computer from the start.
public enum VdbDeveloperFile {
    public static let name = "developer.local"

    /// Rhodium's repository, looking from a folder up, or `nil`.
    public static func repository(from folder: URL) -> URL? {
        var folder = folder.standardizedFileURL
        while true {
            if FileManager.default.fileExists(atPath: folder.appendingPathComponent("src/Rhodium.Kernel").path) {
                return folder
            }
            let parent = folder.deletingLastPathComponent().standardizedFileURL
            guard parent.path != folder.path, folder.path != "/" else { return nil }
            folder = parent
        }
    }

    /// Adds a public key to a repository's file, making it if there isn't one, and leaving any others there.
    ///
    /// - Returns: The file, and whether the key was new to it.
    public static func add(_ key: String, in repository: URL) throws -> (file: URL, isNew: Bool) {
        let file = repository.appendingPathComponent(name)
        do {
            var text = "# The computers a kernel built here trusts, by their public keys. Git ignores this file.\n"
            if FileManager.default.fileExists(atPath: file.path) {
                text = try String(contentsOf: file, encoding: .utf8)
                if text.split(whereSeparator: \.isNewline).contains(where: { $0.trimmingCharacters(in: .whitespaces) == key }) {
                    return (file, false)
                }
                if !text.isEmpty, !text.hasSuffix("\n") { text += "\n" }
            }
            try (text + key + "\n").write(to: file, atomically: true, encoding: .utf8)
        } catch {
            throw VdbError.file("\(file.path) couldn't be written: \(error.localizedDescription)")
        }
        return (file, true)
    }
}
