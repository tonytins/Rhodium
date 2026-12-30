import Foundation

/// The server's side of the [Model Context Protocol](https://modelcontextprotocol.io), for tools alone.
///
/// The protocol stopped having a session in its 2026-07-28 version: every request says which version it's in. Clients that still begin
/// with `initialize` are answered too, in the versions before that.
public final class McpServer {
    static let version = "2026-07-28"

    /// The versions with a session, the newest first.
    static let earlierVersions = ["2025-11-25", "2025-06-18"]

    private static let versionKey = "io.modelcontextprotocol/protocolVersion"

    // How long a client can keep the list of tools, in milliseconds. It only changes with vdb.
    private static let listLasts: JSON = 3_600_000

    private let about: JSON
    private let tools: McpTools

    /// - Parameter version: Which build of vdb this is.
    public init(version: String, tools: McpTools) {
        about = ["name": "vdb", "title": "Rhodium", "version": .string(version)]
        self.tools = tools
    }

    private struct Problem: Error {
        var code: Int
        var message: String
        var data: JSON?
    }

    /// Answers messages until there are no more.
    ///
    /// - Parameters:
    ///   - restAfter: How many seconds with nothing to do before the tools let go of what they hold.
    ///   - send: Given each answer, on one line without its line break.
    public func run(_ input: McpInput, restAfter: Double = 10, send: (String) -> Void) {
        var isResting = true
        while true {
            switch input.next(timeout: isResting ? nil : restAfter) {
            case .nothing:
                tools.rest()
                isResting = true
            case .ended:
                tools.rest()
                return
            case .message(let message):
                isResting = false
                let id = message["id"]
                if let answer = answer(to: message, isCancelled: { input.isCancelled(id) }), !input.isCancelled(id) {
                    send(answer.text)
                }
            }
        }
    }

    /// Answers one message, or gives `nil` for one that doesn't take an answer.
    func answer(to message: JSON, isCancelled: () -> Bool = { false }) -> JSON? {
        var id: JSON = .null
        do {
            guard message != .null else { throw Problem(code: -32700, message: "That isn't JSON.") }
            let given = message["id"]
            switch given {
            case .string(let text)?: id = .string(text)
            case .integer(let number)?: id = .integer(number)
            case nil: break
            default: throw Problem(code: -32600, message: "An id is a string or a whole number.")
            }
            guard message["jsonrpc"] == "2.0", let method = message["method"]?.string else {
                throw Problem(code: -32600, message: "That isn't a JSON-RPC 2.0 request.")
            }
            guard given != nil else { return nil }
            var result = try self.result(of: method, message["params"], isCancelled: isCancelled)
            result["resultType"] = "complete"
            return ["jsonrpc": "2.0", "id": id, "result": .object(result)]
        } catch {
            let problem = error as? Problem ?? Problem(code: -32603, message: "\(error)")
            var details: [String: JSON] = ["code": .integer(problem.code), "message": .string(problem.message)]
            details["data"] = problem.data
            return ["jsonrpc": "2.0", "id": id, "error": .object(details)]
        }
    }

    private func result(of method: String, _ params: JSON?, isCancelled: () -> Bool) throws -> [String: JSON] {
        // Whoever began with initialize has settled on a version already, and doesn't say.
        if let asked = params?["_meta"]?[Self.versionKey], asked.string != Self.version {
            throw Problem(
                code: -32022, message: "Unsupported protocol version",
                data: ["supported": [.string(Self.version)], "requested": asked])
        }

        switch method {
        case "server/discover":
            return [
                "supportedVersions": [.string(Self.version)],
                "capabilities": ["tools": [:]],
                "instructions": .string(tools.instructions),
                "ttlMs": Self.listLasts,
                "cacheScope": "public",
                "_meta": ["io.modelcontextprotocol/serverInfo": about],
            ]
        case "initialize":
            let asked = params?["protocolVersion"]?.string ?? ""
            return [
                "protocolVersion": .string(Self.earlierVersions.contains(asked) ? asked : Self.earlierVersions[0]),
                "capabilities": ["tools": [:]],
                "serverInfo": about,
                "instructions": .string(tools.instructions),
            ]
        case "ping":
            return [:]
        case "tools/list":
            return ["tools": .array(tools.tools.map(\.json)), "ttlMs": Self.listLasts, "cacheScope": "public"]
        case "tools/call":
            guard let name = params?["name"]?.string else { throw Problem(code: -32602, message: "tools/call needs a tool's name.") }
            guard tools.tools.contains(where: { $0.name == name }) else {
                throw Problem(code: -32602, message: "There's no tool called \(name).")
            }
            guard let arguments = (params?["arguments"] ?? [:]).object else {
                throw Problem(code: -32602, message: "A tool's arguments are an object.")
            }
            return tools.call(name, arguments, isCancelled: isCancelled).json.object ?? [:]
        default:
            throw Problem(code: -32601, message: "vdb doesn't know \(method).")
        }
    }
}

/// The messages a client has sent that haven't been answered. One thread adds what it reads, so that a request can be cancelled while
/// another thread is part way through it.
public final class McpInput: @unchecked Sendable {
    enum Next: Equatable {
        case message(JSON)
        case nothing
        case ended
    }

    // Guards everything below it.
    private let condition = NSCondition()
    private var waiting: [JSON] = []
    private var current: JSON?
    private var cancelled: Set<JSON> = []
    private var hasEnded = false

    public init() {}

    /// Adds a line that was read. One that isn't JSON is kept as null, to be answered in its turn.
    public func add(_ line: String) {
        guard !line.allSatisfy(\.isWhitespace) else { return }
        let message = JSON(parsing: line) ?? .null
        condition.withLock {
            if message["method"] == "notifications/cancelled" {
                // One that has been answered already has nothing to stop.
                if let id = message["params"]?["requestId"], id == current || waiting.contains(where: { $0["id"] == id }) {
                    cancelled.insert(id)
                }
                return
            }
            waiting.append(message)
            condition.signal()
        }
    }

    /// Says that there won't be any more.
    public func end() {
        condition.withLock {
            hasEnded = true
            condition.signal()
        }
    }

    /// Takes the next message, which finishes the one before.
    ///
    /// - Parameter timeout: How many seconds to wait for one, or `nil` for as long as it takes.
    func next(timeout: Double?) -> Next {
        condition.withLock {
            if let done = current { cancelled.remove(done) }
            current = nil
            let end = Date().addingTimeInterval(timeout ?? 0)
            while true {
                while !waiting.isEmpty {
                    let message = waiting.removeFirst()
                    let id = message["id"]
                    if let id, cancelled.remove(id) != nil { continue }
                    current = id
                    return .message(message)
                }
                if hasEnded { return .ended }
                if timeout == nil {
                    condition.wait()
                } else if !condition.wait(until: end) {
                    return .nothing
                }
            }
        }
    }

    func isCancelled(_ id: JSON?) -> Bool {
        guard let id else { return false }
        return condition.withLock { cancelled.contains(id) }
    }
}
