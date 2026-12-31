import Foundation

/// Something that carries bytes both ways: a TCP connection, or a test.
public protocol ByteTransport: AnyObject {
    /// Whether the other end is on this computer, where nobody else on the network can be.
    var isLocal: Bool { get }

    func send(_ bytes: [UInt8]) throws

    /// Whatever has arrived, or `nil` when nothing does within `timeout` seconds.
    func receive(timeout: Double) throws -> [UInt8]?
}

/// The computer's side of vdb/2: pairs with Rhodium, sends it apps, opens them, and passes on what they print.
///
/// Lines of output can arrive at any time once they've been asked for. They're handed to `output` wherever they come, and
/// never taken for an answer.
public final class VdbClient {
    /// How long to wait for an answer, in seconds. Only installing takes Rhodium any time.
    public var answerTimeout = 30.0

    /// How long to wait for the lines before the channel opens. Rhodium answers those at once, so silence means it isn't
    /// listening: a virtual machine's forwarded port takes the connection either way.
    public var helloTimeout = 8.0

    private let transport: ByteTransport
    private let own: VdbKeyPair
    private let once: VdbKeyPair
    private let makeNumber: () -> String
    private let output: (String, String?) -> Void
    private let trace: (String) -> Void

    private var waiting: [UInt8] = []
    private var transcript = ""
    private var channel: VdbChannel?

    /// What Rhodium said it can do, once connected.
    public private(set) var features: Set<String> = []

    /// - Parameters:
    ///   - own: This computer's key pair.
    ///   - once: A pair for this conversation alone, which only a test chooses.
    ///   - number: This computer's number for a pairing, which only a test chooses.
    ///   - output: Given each line an app prints, and after `listen`, the identifier of the app it's from.
    ///   - trace: Given each thing that's said, for looking into a problem.
    public init(
        transport: ByteTransport,
        own: VdbKeyPair,
        once: VdbKeyPair = VdbKeyPair(),
        number: @escaping () -> String = VdbClient.randomNumber,
        output: @escaping (String, String?) -> Void = { _, _ in },
        trace: @escaping (String) -> Void = { _ in }
    ) {
        self.transport = transport
        self.own = own
        self.once = once
        self.makeNumber = number
        self.output = output
        self.trace = trace
    }

    /// A new number, from the computer's own generator.
    public static func randomNumber() -> String {
        var generator = SystemRandomNumberGenerator()
        return Hex.encode((0..<VdbHandshake.numberSize).map { _ in UInt8.random(in: 0...255, using: &generator) })
    }

    // MARK: - Beginning

    /// Connects to a Rhodium that trusts this computer.
    ///
    /// - Parameter knownKey: Its public key, from pairing. Without the right one, only a Rhodium on this computer will do,
    ///   since one that was built to trust this computer has no other way to prove which it is.
    public func connect(knownKey: String?) throws {
        let handshake = try hello("connect", words: 4)
        guard handshake.keys.rhodium == knownKey || transport.isLocal else { throw VdbError.stranger }
        try openChannel(handshake.keys)
        try begin()
    }

    /// Pairs with Rhodium.
    ///
    /// - Parameter compare: Shown the code. Gives whether Rhodium shows the same one.
    /// - Returns: Rhodium's public key, to keep, once both sides have agreed.
    public func pair(compare: (String) throws -> Bool) throws -> String {
        let (keys, commitment) = try hello("pair", words: 5)
        let number = makeNumber()
        try sendLine("number \(number)")
        let answer = try line().split(separator: " ").map(String.init)
        guard answer.count == 2, answer[0] == "number" else {
            throw VdbError.unexpected(answer.joined(separator: " "))
        }

        // Rhodium promised this number before it saw ours, so nobody could choose one that makes the codes match.
        guard keys.commitment(to: answer[1]) == commitment else { throw VdbError.tampered }
        try openChannel(keys)
        guard try compare(keys.code(computerNumber: number, rhodiumNumber: answer[1])) else {
            try? say("bye")
            throw VdbError.codesDiffer
        }

        try say("agree")
        do {
            try begin(timeout: VdbProtocol.pairingLimit + 5)
        } catch VdbError.connection {
            throw VdbError.closed("the pairing wasn't finished in time")
        }
        return keys.rhodium
    }

    private func hello(_ how: String, words: Int) throws -> (keys: VdbHandshake, commitment: String) {
        try sendLine("hello \(VdbProtocol.version) \(how) \(own.publicKey) \(once.publicKey)")
        let answer = try line()
        let parts = answer.split(separator: " ").map(String.init)
        guard parts.count == words, parts[0] == "hello", parts[1] == VdbProtocol.version,
              parts[2...].allSatisfy(VdbKeyPair.isPublicKey)
        else { throw VdbError.unexpected(answer) }
        let keys = VdbHandshake(computer: own.publicKey, computerOnce: once.publicKey, rhodium: parts[2], rhodiumOnce: parts[3])
        return (keys, parts.last ?? "")
    }

    private func openChannel(_ keys: VdbHandshake) throws {
        guard let made = keys.open(own: own, once: once, transcript: transcript) else { throw VdbError.tampered }
        channel = made
    }

    // Its first sealed message is what proves it has the private half of its key.
    private func begin(timeout: Double? = nil) throws {
        features = Set(try answer(to: "this computer", timeout: timeout).split(separator: " ").map(String.init))
    }

    // MARK: - Asking for things

    /// Sends an app and installs it, in place of any copy that's there.
    public func install(_ app: VdbBundle) throws {
        try say("install \(app.name)")
        _ = try answer(to: "install")
        do {
            for file in app.files {
                try say("file \(file.contents.count) \(file.path)")
                let prefix = Array("data\n".utf8)
                let most = VdbProtocol.mostMessage - prefix.count
                var rest = file.contents[...]
                while !rest.isEmpty {
                    try seal(prefix + rest.prefix(most))
                    rest = rest.dropFirst(most)
                }
            }
            try say("commit")
        } catch VdbError.connection(let reason) {
            // Rhodium may have said why before it closed.
            _ = try? answer(to: "the app")
            throw VdbError.connection(reason)
        }
        _ = try answer(to: "the app", timeout: answerTimeout * 2)
    }

    /// Opens an app by its folder's name, such as `Dice.app`, or brings it forward.
    public func launch(_ app: String) throws {
        try say("launch \(app)")
        _ = try answer(to: "launch")
    }

    /// Asks for what apps print from now on.
    public func log() throws {
        try say("log")
        _ = try answer(to: "log")
    }

    /// Asks for what apps print from now on, and which app each line is from.
    public func listen() throws {
        guard features.contains("listen") else { throw VdbError.tooOld("listen") }
        try say("listen")
        _ = try answer(to: "listen")
    }

    /// Asks for one of the things Rhodium said it can do, and gives what it answers, which can be nothing.
    ///
    /// - Parameter text: What to type, for the commands that do.
    public func ask(_ command: String, _ argument: String = "", text: String? = nil) throws -> [UInt8] {
        guard features.contains(command) else { throw VdbError.tooOld(command) }
        // A line break would end the command, and start what's typed.
        guard !argument.contains(where: \.isNewline) else { throw VdbError.refused("a name has no line breaks") }
        try say(command + (argument.isEmpty ? "" : " " + argument) + (text.map { "\n" + $0 } ?? ""))
        let answer = try answer(to: command)
        guard !answer.isEmpty else { return [] }
        guard let size = Int(answer), (0...VdbProtocol.mostAnswer).contains(size) else { throw VdbError.unexpected("ok \(answer)") }

        // Rhodium only sends a part when it's asked, so one that's slow to read never holds it up.
        var body: [UInt8] = []
        body.reserveCapacity(size)
        while body.count < size {
            try say("next")
            let part = try bytes(of: command)
            guard !part.isEmpty, body.count + part.count <= size else { throw VdbError.unexpected("more than it said it would") }
            body += part
        }
        return body
    }

    /// Finds out whether the connection has ended since it was last used.
    public func check() throws {
        while let said = try message(timeout: 0) {
            guard try isOutput(Self.text(said)) else { throw VdbError.unexpected(Self.text(said)) }
        }
    }

    /// Passes on what apps print for a time, in seconds, or until the connection ends.
    public func follow(for seconds: Double?) throws {
        let end = seconds.map { Date().addingTimeInterval($0) }
        while true {
            let left = end?.timeIntervalSinceNow ?? .infinity
            guard left > 0 else { return }
            if let said = try message(timeout: min(left, VdbProtocol.silenceLimit / 3)).map(Self.text) {
                guard try !isOutput(said) else { continue }
                throw VdbError.unexpected(said)
            }
            // Nothing to say, which says it's still here.
            try say("")
        }
    }

    /// Says goodbye. It's only polite, so it doesn't matter if it can't be sent.
    public func bye() {
        try? say("bye")
    }

    // MARK: - Saying and hearing

    private func answer(to what: String, timeout: Double? = nil) throws -> String {
        let end = Date().addingTimeInterval(timeout ?? answerTimeout)
        while let said = try message(timeout: end.timeIntervalSinceNow).map(Self.text) {
            if try isOutput(said) { continue }
            if said == "ok" || said.hasPrefix("ok ") { return String(said.dropFirst(3)) }
            if said.hasPrefix("error ") { throw VdbError.refused(String(said.dropFirst(6))) }
            throw VdbError.unexpected(said)
        }
        throw VdbError.timedOut(what)
    }

    // The next part of what an answer gives, as it is.
    private func bytes(of what: String) throws -> [UInt8] {
        let prefix = Array("data\n".utf8)
        let end = Date().addingTimeInterval(answerTimeout)
        while let said = try message(timeout: end.timeIntervalSinceNow) {
            if said.starts(with: prefix) { return Array(said.dropFirst(prefix.count)) }
            guard try isOutput(Self.text(said)) else { throw VdbError.unexpected(Self.text(said)) }
        }
        throw VdbError.timedOut(what)
    }

    private static func text(_ message: [UInt8]) -> String { String(decoding: message, as: UTF8.self) }

    // Also where the end is noticed, since either can come at any time.
    private func isOutput(_ said: String) throws -> Bool {
        try checkForEnd(said)
        if said.hasPrefix("out ") {
            output(String(said.dropFirst(4)), nil)
            return true
        }
        if said.hasPrefix("from ") {
            let parts = said.split(separator: " ", maxSplits: 2, omittingEmptySubsequences: false).map(String.init)
            guard parts.count == 3 else { return false }
            output(parts[2], parts[1])
            return true
        }
        if said.hasPrefix("skipped "), let count = Int(said.dropFirst(8)) {
            output("(\(count) lines came too fast to send.)", nil)
            return true
        }
        return false
    }

    private func checkForEnd(_ said: String) throws {
        if said.hasPrefix("error closing ") { throw VdbError.closed(String(said.dropFirst(14))) }
    }

    private func sendLine(_ line: String) throws {
        trace("> \(line)")
        transcript += line + "\n"
        try transport.send(Array((line + "\n").utf8))
    }

    private func say(_ text: String) throws {
        trace("> \(text)")
        try seal(Array(text.utf8))
    }

    private func seal(_ message: [UInt8]) throws {
        guard let sealed = try channel?.seal(message) else { throw VdbError.connection("There's no connection yet.") }
        try transport.send(sealed)
    }

    private func line() throws -> String {
        let end = Date().addingTimeInterval(helloTimeout)
        while true {
            if let found = waiting.firstIndex(of: UInt8(ascii: "\n")) {
                let line = String(decoding: waiting[..<found], as: UTF8.self)
                waiting.removeSubrange(...found)
                transcript += line + "\n"
                trace("< \(line)")
                try checkForEnd(line)
                if line == "unpaired" { throw VdbError.unpaired }
                return line
            }
            guard waiting.count <= VdbProtocol.mostLine else { throw VdbError.unexpected("a line that doesn't end") }
            guard let bytes = try transport.receive(timeout: end.timeIntervalSinceNow) else { throw VdbError.silent }
            waiting += bytes
        }
    }

    private func message(timeout: Double) throws -> [UInt8]? {
        let end = Date().addingTimeInterval(timeout)
        while true {
            if waiting.count >= VdbChannel.lengthSize {
                let length = Int(waiting[0]) | Int(waiting[1]) << 8
                let whole = VdbChannel.lengthSize + length
                guard length <= VdbChannel.mostSealed else { throw VdbError.tampered }
                if waiting.count >= whole {
                    guard let opened = channel?.open(Array(waiting[VdbChannel.lengthSize..<whole])) else { throw VdbError.tampered }
                    waiting.removeSubrange(..<whole)
                    trace("< \(opened.starts(with: Array("data\n".utf8)) ? "data, \(opened.count - 5) bytes" : Self.text(opened))")
                    return opened
                }
            }
            guard let bytes = try transport.receive(timeout: end.timeIntervalSinceNow) else { return nil }
            waiting += bytes
        }
    }
}
