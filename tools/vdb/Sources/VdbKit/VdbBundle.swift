import Foundation

/// An app read from disk, ready to send: its folder's name and its files, by their paths inside it.
///
/// It's held to the limits Rhodium has, so one that can't be sent is refused before connecting. Rhodium still checks it.
public struct VdbBundle: Equatable, Sendable {
    /// One file, by its path inside the app, such as `Contents/Lua/main.lua`.
    public struct File: Equatable, Sendable {
        public let path: String
        public let contents: Data

        public init(path: String, contents: Data) {
            self.path = path
            self.contents = contents
        }
    }

    /// The folder's name, such as `Dice.app`.
    public let name: String

    /// Its files, sorted by path.
    public let files: [File]

    /// Makes one from its parts, checking them.
    public init(name: String, files: [File]) throws {
        try Self.check(name: name, files: files)
        self.name = name
        self.files = files.sorted { $0.path < $1.path }
    }

    /// Reads an app's folder. A symbolic link is refused, since it could lead outside.
    public static func read(from folder: URL) throws -> VdbBundle {
        let root = folder.standardizedFileURL
        let manager = FileManager.default
        var isDirectory: ObjCBool = false
        guard manager.fileExists(atPath: root.path, isDirectory: &isDirectory), isDirectory.boolValue else {
            throw VdbError.invalidApp("There's no app at \(folder.path).")
        }
        if let problem = problemWithApp(root.lastPathComponent) {
            throw VdbError.invalidApp(problem)
        }
        guard let paths = manager.enumerator(atPath: root.path) else {
            throw VdbError.invalidApp("\(folder.path) couldn't be read.")
        }

        var files: [File] = []
        var total = 0
        for case let found as String in paths {
            #if os(Windows)
            let path = found.replacingOccurrences(of: "\\", with: "/")
            #else
            let path = found
            #endif
            // Finder leaves these anywhere it has been.
            if path == ".DS_Store" || path.hasSuffix("/.DS_Store") { continue }

            let url = root.appendingPathComponent(path)
            do {
                let attributes = try manager.attributesOfItem(atPath: url.path)
                let type = attributes[.type] as? FileAttributeType
                if type == .typeSymbolicLink {
                    throw VdbError.invalidApp("\(path) is a symbolic link, which vdb doesn't send.")
                }
                guard type == .typeRegular else { continue }

                // Checked before it's read, so the wrong folder can't fill the memory.
                total += (attributes[.size] as? NSNumber)?.intValue ?? 0
                if total > VdbProtocol.mostBytes || files.count == VdbProtocol.mostFiles {
                    throw tooLarge
                }
                files.append(File(path: path, contents: try Data(contentsOf: url)))
            } catch let error as VdbError {
                throw error
            } catch {
                throw VdbError.invalidApp("\(path) couldn't be read: \(error.localizedDescription)")
            }
        }
        return try VdbBundle(name: root.lastPathComponent, files: files)
    }

    private static let tooLarge = VdbError.invalidApp(
        "An app has at most \(VdbProtocol.mostFiles) files, and \(VdbProtocol.mostBytes / (1024 * 1024)) MiB.")

    private static func check(name: String, files: [File]) throws {
        if let problem = problemWithApp(name) {
            throw VdbError.invalidApp(problem)
        }
        guard files.count <= VdbProtocol.mostFiles,
              files.reduce(0, { $0 + $1.contents.count }) <= VdbProtocol.mostBytes
        else { throw tooLarge }

        var seen = Set<String>()
        for file in files {
            if let problem = problemWithPath(file.path) {
                throw VdbError.invalidApp(problem)
            }
            guard seen.insert(file.path.lowercased()).inserted else {
                throw VdbError.invalidApp("\(file.path) is in the app twice, with different capitals.")
            }
        }
    }

    /// Why a name can't be an app's folder, or `nil`.
    static func problemWithApp(_ name: String) -> String? {
        if name.lowercased().hasSuffix(".rproj") {
            return "\(name) is a project. airo build makes the app from it."
        }
        guard name.lowercased().hasSuffix(".app"), name.count > 4 else {
            return "\(name) isn't an app's folder, such as Dice.app."
        }
        guard name.utf16.count <= VdbProtocol.mostPath, !name.hasPrefix("."), !name.contains("/"), !hasBadCharacter(name) else {
            return "\(name) isn't a name an app can have on Rhodium."
        }
        return nil
    }

    /// Why a path can't be one inside an app, or `nil`.
    static func problemWithPath(_ path: String) -> String? {
        let parts = path.split(separator: "/", omittingEmptySubsequences: false)
        guard path.utf16.count <= VdbProtocol.mostPath, !hasBadCharacter(path),
              !parts.contains(where: { $0.isEmpty || $0 == "." || $0 == ".." })
        else { return "\(path) isn't a path an app can have on Rhodium." }
        return nil
    }

    private static func hasBadCharacter(_ text: String) -> Bool {
        text.unicodeScalars.contains { scalar in
            scalar.properties.generalCategory == .control || "\\:*?\"<>|\u{FFFD}".unicodeScalars.contains(scalar)
        }
    }
}
