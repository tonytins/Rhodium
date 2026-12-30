/// Why vdb couldn't do what it was asked.
public enum VdbError: Error, Equatable, CustomStringConvertible {
    /// The app can't be sent as it is. Nothing was sent.
    case invalidApp(String)

    /// Rhodium didn't do something, and said why. The connection goes on.
    case refused(String)

    /// Rhodium ended the connection, and said why.
    case closed(String)

    /// Rhodium doesn't trust this computer.
    case unpaired

    /// Whatever answered isn't the Rhodium this computer paired with.
    case stranger

    /// The person here said the codes don't match.
    case codesDiffer

    /// What arrived wasn't from the other side of this conversation, or was changed on the way.
    case tampered

    /// Rhodium said something vdb doesn't understand.
    case unexpected(String)

    /// Rhodium can't do something that this vdb knows of.
    case tooOld(String)

    /// The connection couldn't be made, or broke.
    case connection(String)

    /// Something took the connection, but nothing answered.
    case silent

    /// Rhodium said nothing for too long.
    case timedOut(String)

    /// One of vdb's own files couldn't be read or written.
    case file(String)

    public var description: String {
        switch self {
        case .invalidApp(let reason), .connection(let reason), .file(let reason): return reason
        case .refused(let reason): return "Rhodium refused: \(reason)."
        case .closed(let reason): return "Rhodium closed the connection: \(reason)."
        case .unpaired: return "Rhodium doesn't trust this computer. Run vdb pair."
        case .stranger:
            return "This isn't the Rhodium this computer paired with, or it has restarted since. Run vdb pair."
        case .codesDiffer: return "Not paired. If the codes were different, something may be in between."
        case .tampered: return "What arrived couldn't be opened, so the connection was ended."
        case .unexpected(let line): return "Rhodium said something vdb doesn't understand: \(line)"
        case .tooOld(let command): return "This Rhodium is older than vdb, and doesn't know \(command)."
        case .silent: return "Rhodium didn't answer. It listens while its desktop shows and vdb is on there."
        case .timedOut(let what): return "Rhodium didn't answer \(what) in time."
        }
    }
}
