import Foundation
import Testing
@testable import VdbKit

/// What vdb reads from disk to send, and what it keeps there.
final class FileTests {
    private let folder = FileManager.default.temporaryDirectory.appendingPathComponent("vdb-\(UUID().uuidString)")

    init() throws {
        try FileManager.default.createDirectory(at: folder, withIntermediateDirectories: true)
    }

    deinit {
        try? FileManager.default.removeItem(at: folder)
    }

    private func write(_ text: String, _ path: String) throws {
        let file = folder.appendingPathComponent(path)
        try FileManager.default.createDirectory(at: file.deletingLastPathComponent(), withIntermediateDirectories: true)
        try Data(text.utf8).write(to: file)
    }

    // MARK: - Apps

    @Test func anAppIsReadWithItsPathsInOrder() throws {
        try write("b", "Dice.app/Contents/Lua/main.lua")
        try write("a", "Dice.app/Contents/Info.xml")
        try write("", "Dice.app/Contents/Resources/Café.txt")
        try write("junk", "Dice.app/Contents/.DS_Store")
        let app = try VdbBundle.read(from: folder.appendingPathComponent("Dice.app/"))
        #expect(app.name == "Dice.app")
        #expect(app.files.map(\.path) == ["Contents/Info.xml", "Contents/Lua/main.lua", "Contents/Resources/Café.txt"])
        #expect(app.files[0].contents == Data("a".utf8))
    }

    @Test func aLinkIsRefused() throws {
        try write("a", "Dice.app/Contents/Info.xml")
        try write("secret", "outside.txt")
        try FileManager.default.createSymbolicLink(
            at: folder.appendingPathComponent("Dice.app/link"), withDestinationURL: folder.appendingPathComponent("outside.txt"))
        #expect(throws: VdbError.invalidApp("link is a symbolic link, which vdb doesn't send.")) {
            try VdbBundle.read(from: self.folder.appendingPathComponent("Dice.app"))
        }
    }

    @Test func aFolderThatIsNotAnAppIsNeverRead() throws {
        try write("a", "Dice/Contents/Info.xml")
        #expect(throws: VdbError.invalidApp("Dice isn't an app's folder, such as Dice.app.")) {
            try VdbBundle.read(from: self.folder.appendingPathComponent("Dice"))
        }
        try write("a", "Dice.rproj/App/Info.xml")
        #expect(throws: VdbError.invalidApp("Dice.rproj is a project. airo build makes the app from it.")) {
            try VdbBundle.read(from: self.folder.appendingPathComponent("Dice.rproj"))
        }
        #expect(throws: VdbError.self) { try VdbBundle.read(from: self.folder.appendingPathComponent("None.app")) }
    }

    @Test(arguments: ["/a", "a//b", "../a", "a/..", "a\\b", "a:b", "a\nb", "", String(repeating: "a", count: 256)])
    func aPathRhodiumWouldRefuseIsRefusedHere(path: String) {
        #expect(throws: VdbError.self) { try VdbBundle(name: "Dice.app", files: [.init(path: path, contents: Data())]) }
    }

    @Test func tooMuchIsRefused() {
        let many = (0...VdbProtocol.mostFiles).map { VdbBundle.File(path: "\($0)", contents: Data()) }
        #expect(throws: VdbError.self) { try VdbBundle(name: "Dice.app", files: many) }
        let large = [VdbBundle.File(path: "a", contents: Data(count: VdbProtocol.mostBytes + 1))]
        #expect(throws: VdbError.self) { try VdbBundle(name: "Dice.app", files: large) }
        let twice = ["a", "A"].map { VdbBundle.File(path: $0, contents: Data()) }
        #expect(throws: VdbError.self) { try VdbBundle(name: "Dice.app", files: twice) }
    }

    // MARK: - Keys

    @Test func theKeyIsMadeOnceAndIsPrivate() throws {
        let files = VdbFiles(folder: folder.appendingPathComponent("config/vdb"))
        let key = try files.keyPair().publicKey
        #expect(VdbKeyPair.isPublicKey(key))
        #expect(try files.keyPair().publicKey == key)
        #if !os(Windows)
        let mode = try FileManager.default.attributesOfItem(atPath: files.keyFile.path)[.posixPermissions] as? NSNumber
        #expect(mode?.intValue == 0o600)
        #endif
    }

    @Test func aDamagedKeyIsNotReplaced() throws {
        let files = VdbFiles(folder: folder)
        try write("nonsense", "key")
        #expect(throws: VdbError.self) { try files.keyPair() }
        #expect(try String(contentsOf: files.keyFile, encoding: .utf8) == "nonsense")
    }

    @Test func eachAddressHasItsOwnRhodium() throws {
        let files = VdbFiles(folder: folder)
        #expect(try files.pairedKey(at: "127.0.0.1:28455") == nil)
        try files.pair(with: "aa", at: "127.0.0.1:28455")
        try files.pair(with: "bb", at: "rhodium.local:28455")
        try files.pair(with: "cc", at: "127.0.0.1:28455")
        #expect(try files.pairedKey(at: "127.0.0.1:28455") == "cc")
        #expect(try files.pairedKey(at: "rhodium.local:28455") == "bb")
    }

    // MARK: - developer.local

    @Test func aBuildsFileKeepsTheKeysItHas() throws {
        try write("", "src/Rhodium.Kernel/a.cs")
        try write("", "docs/deep/b.md")
        let deep = folder.appendingPathComponent("docs/deep")
        let repository = try #require(VdbDeveloperFile.repository(from: deep))
        #expect(repository.path == folder.standardizedFileURL.path)

        #expect(try VdbDeveloperFile.add("aa", in: repository).isNew)
        #expect(try VdbDeveloperFile.add("bb", in: repository).isNew)
        #expect(try !VdbDeveloperFile.add("aa", in: repository).isNew)
        let text = try String(contentsOf: folder.appendingPathComponent("developer.local"), encoding: .utf8)
        #expect(text.split(separator: "\n").dropFirst() == ["aa", "bb"])
    }

    @Test func anywhereElseHasNoRepository() {
        #expect(VdbDeveloperFile.repository(from: folder) == nil)
    }
}
