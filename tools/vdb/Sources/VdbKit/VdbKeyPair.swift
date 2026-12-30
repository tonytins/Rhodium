import Crypto

/// An X25519 key pair.
public struct VdbKeyPair: Sendable {
    private let privateKey: Curve25519.KeyAgreement.PrivateKey

    /// The public half, in lowercase hexadecimal, as it's sent and kept.
    public let publicKey: String

    /// Makes a new pair.
    public init() {
        self.init(privateKey: Curve25519.KeyAgreement.PrivateKey())
    }

    /// The pair a private key belongs to, or `nil` when it isn't 32 bytes in hexadecimal.
    public init?(hex: String) {
        guard let bytes = Hex.decode(hex), let key = try? Curve25519.KeyAgreement.PrivateKey(rawRepresentation: bytes) else {
            return nil
        }
        self.init(privateKey: key)
    }

    private init(privateKey: Curve25519.KeyAgreement.PrivateKey) {
        self.privateKey = privateKey
        publicKey = Hex.encode(privateKey.publicKey.rawRepresentation)
    }

    /// The private half, for the file it's kept in.
    var hex: String { Hex.encode(privateKey.rawRepresentation) }

    /// Whether a text could be a public key.
    public static func isPublicKey(_ text: String) -> Bool { Hex.decode(text)?.count == 32 }

    /// The secret shared with another key's owner, or `nil` for a key that would give it away.
    func agree(with publicKey: String) -> [UInt8]? {
        guard let bytes = Hex.decode(publicKey),
              let key = try? Curve25519.KeyAgreement.PublicKey(rawRepresentation: bytes),
              let secret = try? privateKey.sharedSecretFromKeyAgreement(with: key)
        else { return nil }
        let shared = secret.withUnsafeBytes { Array($0) }
        return shared.contains { $0 != 0 } ? shared : nil
    }
}
