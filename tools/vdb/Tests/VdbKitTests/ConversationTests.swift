import Foundation
import Testing
@testable import VdbKit

/// Plays back the conversations in docs/vdb/conversations, which Rhodium's own tests play from the other side. The keys and
/// numbers in them are fixed, so every byte has to match, though the two share no code.
struct ConversationTests {
    @Test func pairing() throws {
        let recording = try Recording(named: "pair")
        let client = try recording.client()

        var code: String?
        let key = try client.pair { shown in
            code = shown
            return true
        }
        client.bye()

        #expect(code == recording.facts["code"])
        #expect(key == VdbKeyPair(hex: recording.facts["rhodium"] ?? "")?.publicKey)
        #expect(recording.isFinished)
    }

    @Test func installing() throws {
        let recording = try Recording(named: "install")
        var printed: [String] = []
        let client = try recording.client { text, app in printed.append((app.map { "\($0): " } ?? "") + text) }
        let info = "<App version=\"1\"><Info identifier=\"dev.example.dice\" name=\"Dice\"/></App>\n"

        try client.connect(knownKey: VdbKeyPair(hex: recording.facts["rhodium"] ?? "")?.publicKey)
        try client.log()
        try client.install(VdbBundle(name: "Dice.app", files: [
            .init(path: "Contents/Lua/main.lua", contents: Data("print(\"six\")\n".utf8)),
            .init(path: "Contents/Info.xml", contents: Data(info.utf8)),
        ]))
        try client.launch("Dice.app")
        #expect(throws: VdbError.refused("\"Cards\" isn't an app's folder, such as Dice.app")) {
            try client.launch("Cards")
        }
        client.bye()

        #expect(printed == ["six"])
        #expect(recording.isFinished)
    }

    // The windows take more than one message, and an app prints a line in the middle of them.
    @Test(arguments: [false, true])
    func using(aByteAtATime: Bool) throws {
        let recording = try Recording(named: "use")
        recording.isTrickling = aByteAtATime
        var printed: [String] = []
        let client = try recording.client { text, app in printed.append((app.map { "\($0): " } ?? "") + text) }

        try client.connect(knownKey: VdbKeyPair(hex: recording.facts["rhodium"] ?? "")?.publicKey)
        #expect(client.features == ["install", "launch", "log", "listen", "windows", "fill"])
        try client.listen()
        let windows = String(decoding: try client.ask("windows"), as: UTF8.self)
        #expect(windows == (1...900).map { "window \($0) \"Café \($0)\"\n" }.joined())
        #expect(printed == ["dev.example.dice: six", "Dice closed"])

        // Neither of these is sent.
        #expect(throws: VdbError.tooOld("dance")) { try client.ask("dance") }
        #expect(throws: VdbError.self) { try client.ask("fill", "1 who\nAda") }

        #expect(try client.ask("fill", "1 who", text: "Ada\nLovelace").isEmpty)
        #expect(throws: VdbError.refused("there's nothing called \"whom\" in Dice")) {
            try client.ask("fill", "1 whom", text: "Ada")
        }
        client.bye()
        #expect(recording.isFinished)
    }

    @Test func everythingWorksAByteAtATime() throws {
        let recording = try Recording(named: "pair")
        recording.isTrickling = true
        _ = try recording.client().pair { _ in true }
    }

    @Test func aStrangerIsRefusedUnlessItIsOnThisComputer() throws {
        let other = VdbKeyPair().publicKey
        for known in [nil, other] {
            #expect(throws: VdbError.stranger) {
                try Recording(named: "install").client().connect(knownKey: known)
            }
            let local = try Recording(named: "install")
            local.isLocal = true
            try local.client().connect(knownKey: known)
        }
    }

    // Everything Rhodium says, with one bit of it changed, in each place it could be.
    @Test func anythingChangedOnTheWayIsNoticed() throws {
        let count = try Recording(named: "pair").answers
        for index in 0..<count {
            let recording = try Recording(named: "pair")
            recording.spoiled = index
            recording.isLenient = true
            #expect(throws: VdbError.self, "answer \(index)") {
                _ = try recording.client().pair { $0 == recording.facts["code"] }
            }
        }
    }

    @Test func sayingTheCodesDifferEndsIt() throws {
        let recording = try Recording(named: "pair")
        recording.isLenient = true
        #expect(throws: VdbError.codesDiffer) { _ = try recording.client().pair { _ in false } }
    }

    @Test(arguments: [
        ("unpaired\n", VdbError.unpaired),
        ("error closing Rhodium speaks vdb/3\n", .closed("Rhodium speaks vdb/3")),
        ("hello vdb/2\n", .unexpected("hello vdb/2")),
        ("SSH-2.0-OpenSSH_9.9\n", .unexpected("SSH-2.0-OpenSSH_9.9")),
        (String(repeating: "x", count: 600), .unexpected("a line that doesn't end")),
    ])
    func whatIsNotAHelloSaysWhy(answer: String, error: VdbError) {
        let client = VdbClient(transport: OneAnswer(answer), own: VdbKeyPair())
        #expect(throws: error) { try client.connect(knownKey: nil) }
    }

    @Test func silenceEndsWithATimeout() {
        let client = VdbClient(transport: OneAnswer(nil), own: VdbKeyPair())
        client.helloTimeout = 0.01
        #expect(throws: VdbError.silent) { try client.connect(knownKey: nil) }
    }

    // A key like this gives the same secret whatever the other one is.
    @Test func aKeyThatGivesAwayTheSecretIsRefused() {
        let zero = String(repeating: "0", count: 64)
        let transport = OneAnswer("hello vdb/2 \(zero) \(zero)\n")
        #expect(throws: VdbError.tampered) {
            try VdbClient(transport: transport, own: VdbKeyPair()).connect(knownKey: zero)
        }
    }
}

/// Says one thing, whatever it's told.
private final class OneAnswer: ByteTransport {
    let isLocal = false
    private var answer: [UInt8]?

    init(_ answer: String?) { self.answer = answer.map { Array($0.utf8) } }

    func send(_ bytes: [UInt8]) {}

    func receive(timeout: Double) -> [UInt8]? {
        defer { answer = nil }
        return answer
    }
}

/// Rhodium's side of a recorded conversation.
private final class Recording: ByteTransport {
    private enum Line {
        case sent([UInt8])
        case heard([UInt8])
    }

    private(set) var facts: [String: String] = [:]
    private var lines: [Line] = []
    private var arrived: [[UInt8]] = []
    private var given = 0

    var isLocal = false

    /// Whether to hand over one byte at a time.
    var isTrickling = false

    /// Which answer has a bit changed, counting from 0.
    var spoiled: Int?

    /// Whether what vdb says can differ from the recording, for a test that sends it off course.
    var isLenient = false

    init(named name: String) throws {
        let folder = URL(fileURLWithPath: #filePath).appendingPathComponent("../../../../../docs/vdb/conversations").standardizedFileURL
        for line in try String(contentsOf: folder.appendingPathComponent("\(name).txt"), encoding: .utf8).split(separator: "\n") {
            let words = line.split(separator: " ")
            switch words[0] {
            case "#", "!": continue
            case "=": facts[String(words[1])] = String(words[2])
            case ">": lines.append(.sent(Array((line.dropFirst(2) + "\n").utf8)))
            case "<": lines.append(.heard(Array((line.dropFirst(2) + "\n").utf8)))
            case ">>": lines.append(.sent(try #require(Hex.decode(String(words[1])))))
            case "<<": lines.append(.heard(try #require(Hex.decode(String(words[1])))))
            default: Issue.record("\(name) has a line that isn't one: \(line)")
            }
        }
    }

    var isFinished: Bool { lines.isEmpty }

    var answers: Int { lines.filter { if case .heard = $0 { true } else { false } }.count }

    func client(output: @escaping (String, String?) -> Void = { _, _ in }) throws -> VdbClient {
        let number = facts["computer-number"] ?? ""
        return VdbClient(
            transport: self,
            own: try #require(VdbKeyPair(hex: facts["computer"] ?? "")),
            once: try #require(VdbKeyPair(hex: facts["computer-once"] ?? "")),
            number: { number },
            output: output)
    }

    func send(_ bytes: [UInt8]) throws {
        // What Rhodium said meanwhile is on its way, whether or not vdb has looked.
        while case .heard = lines.first { arrive() }
        guard case .sent(let expected) = lines.first else {
            if isLenient { return }
            throw VdbError.connection("vdb spoke out of turn.")
        }
        lines.removeFirst()
        if !isLenient { #expect(bytes == expected) }
    }

    func receive(timeout: Double) throws -> [UInt8]? {
        if arrived.isEmpty { arrive() }
        return arrived.isEmpty ? nil : arrived.removeFirst()
    }

    private func arrive() {
        guard case .heard(var bytes) = lines.first else { return }
        lines.removeFirst()
        if spoiled == given { bytes[bytes.count - 2] ^= 1 }
        given += 1
        arrived += isTrickling ? bytes.map { [$0] } : [bytes]
    }
}
