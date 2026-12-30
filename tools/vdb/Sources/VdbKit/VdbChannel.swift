import Crypto
import Foundation

/// The sealed part of a connection. Each message is its length, in two bytes, and ChaCha20-Poly1305 over what it says.
/// Each direction has a key of its own, and counts its messages for the nonce, which is never sent.
struct VdbChannel {
    /// How many bytes a message's length takes.
    static let lengthSize = 2

    private static let tagSize = 16

    /// The most bytes a sealed message can be, without its length.
    static let mostSealed = VdbProtocol.mostMessage + tagSize

    private let sendKey: SymmetricKey
    private let receiveKey: SymmetricKey
    private var sent: UInt64 = 0
    private var received: UInt64 = 0

    /// - Parameters:
    ///   - secrets: What the exchanges of keys gave.
    ///   - salt: The hash of everything said before.
    ///   - isComputer: Whether this is the computer's side, rather than Rhodium's, which tests play.
    init(secrets: [UInt8], salt: [UInt8], isComputer: Bool) {
        func key(_ label: String) -> SymmetricKey {
            HKDF<SHA256>.deriveKey(
                inputKeyMaterial: SymmetricKey(data: secrets), salt: salt, info: Data(label.utf8), outputByteCount: 32)
        }
        let toRhodium = key("vdb/2 to rhodium")
        let toComputer = key("vdb/2 to computer")
        sendKey = isComputer ? toRhodium : toComputer
        receiveKey = isComputer ? toComputer : toRhodium
    }

    /// Seals the next message this side sends, with its length in front.
    mutating func seal(_ message: [UInt8]) throws -> [UInt8] {
        precondition(message.count <= VdbProtocol.mostMessage, "A message is too long to send.")
        let box = try ChaChaPoly.seal(message, using: sendKey, nonce: try Self.nonce(sent))
        sent += 1
        let length = box.ciphertext.count + box.tag.count
        return [UInt8(length & 0xff), UInt8(length >> 8)] + box.ciphertext + box.tag
    }

    /// Opens the next message the other side sent, without its length, or gives `nil` when it isn't that. End the
    /// connection then.
    mutating func open(_ sealedBytes: [UInt8]) -> [UInt8]? {
        guard sealedBytes.count >= Self.tagSize, sealedBytes.count <= Self.mostSealed,
              let nonce = try? Self.nonce(received),
              let box = try? ChaChaPoly.SealedBox(
                nonce: nonce, ciphertext: sealedBytes.dropLast(Self.tagSize), tag: sealedBytes.suffix(Self.tagSize)),
              let message = try? ChaChaPoly.open(box, using: receiveKey)
        else { return nil }
        received += 1
        return Array(message)
    }

    private static func nonce(_ count: UInt64) throws -> ChaChaPoly.Nonce {
        try ChaChaPoly.Nonce(data: [0, 0, 0, 0] + (0..<8).map { UInt8(truncatingIfNeeded: count >> (8 * UInt64($0))) })
    }
}
