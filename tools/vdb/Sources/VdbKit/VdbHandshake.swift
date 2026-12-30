import Crypto
import Foundation

/// What both sides work out from what they said before anything was sealed: the conversation's keys, and, when pairing,
/// the code to compare. docs/vdb/protocol.md has both written out.
struct VdbHandshake {
    /// How long each side's number for a pairing is, in bytes.
    static let numberSize = 32

    let computer: String
    let computerOnce: String
    let rhodium: String
    let rhodiumOnce: String

    private var keys: String { "\(computer) \(computerOnce) \(rhodium) \(rhodiumOnce)" }

    /// What Rhodium has to have sent before its number.
    func commitment(to rhodiumNumber: String) -> String {
        Hex.encode(Self.digest("vdb/2 commitment \(keys) \(rhodiumNumber)"))
    }

    /// The six digits to compare.
    func code(computerNumber: String, rhodiumNumber: String) -> String {
        let digest = Self.digest("vdb/2 code \(keys) \(computerNumber) \(rhodiumNumber)")
        let number = digest.prefix(8).reduce(UInt64(0)) { $0 << 8 | UInt64($1) } % 1_000_000
        let digits = String(number)
        return String(repeating: "0", count: 6 - digits.count) + digits
    }

    /// Makes the computer's side of the sealed conversation, or `nil` when one of Rhodium's keys can't be used.
    func open(own: VdbKeyPair, once: VdbKeyPair, transcript: String) -> VdbChannel? {
        guard let first = once.agree(with: rhodiumOnce),
              let second = own.agree(with: rhodiumOnce),
              let third = once.agree(with: rhodium)
        else { return nil }
        return VdbChannel(secrets: first + second + third, salt: Self.digest(transcript), isComputer: true)
    }

    static func digest(_ text: String) -> [UInt8] { Array(SHA256.hash(data: Data(text.utf8))) }
}
