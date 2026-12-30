import Foundation
import VdbKit

/// A connection the tools use.
public protocol RhodiumConnection: AnyObject {
    func ask(_ command: String, _ argument: String, text: String?) throws -> [UInt8]
    func install(_ app: VdbBundle) throws
    func launch(_ app: String) throws
    func check() throws
    func bye()
}

extension VdbClient: RhodiumConnection {}

/// The tools that use a running Rhodium. It's connected to when one needs it, and let go of soon after, since Rhodium has one
/// connection at a time and someone may want it.
public final class RhodiumTools: McpTools {
    private static let mostSteps = 100

    private let connect: () throws -> RhodiumConnection
    private var connection: RhodiumConnection?

    /// - Parameter connect: Makes a connection that's ready to use.
    public init(connect: @escaping () throws -> RhodiumConnection) {
        self.connect = connect
    }

    public let instructions = """
        Rhodium is an operating system that's running, usually in QEMU. These tools use the apps on its desktop. Read a window with \
        snapshot before using it with act, which takes the names the snapshot gives. If Rhodium doesn't trust this computer, ask \
        the person to run vdb pair: they have to compare a code. They may be using the desktop too, so windows can change between \
        calls.
        """

    // MARK: - What there is

    private static let window: JSON = [
        "type": "string", "pattern": "^(front|[0-9]+)$", "default": "front",
        "description": "The window's number, from windows, or front for the one in front.",
    ]

    private static func input(_ properties: [String: JSON], required: [JSON] = []) -> JSON {
        var schema: [String: JSON] = ["type": "object", "additionalProperties": false]
        if !properties.isEmpty { schema["properties"] = .object(properties) }
        if !required.isEmpty { schema["required"] = .array(required) }
        return .object(schema)
    }

    public let tools: [McpTool] = [
        McpTool(
            name: "windows", title: "List windows",
            description: "Lists the windows apps have open, the front one first, with each one's number.",
            input: input([:]), isReadOnly: true),
        McpTool(
            name: "snapshot", title: "Read a window",
            description: """
                Reads a window: each control's kind, name, text, and state, what's in its lists, and its menus. Control names are the \
                ones act takes. It doesn't bring the window forward.
                """,
            input: input(["window": window]), isReadOnly: true),
        McpTool(
            name: "act", title: "Use a window",
            description: """
                Uses a window's controls by name, a step at a time, then reads the window that's in front afterwards. It stops at the first \
                step that can't be done, and says which were. The window is brought to the front first. Steps: press a button, a checkbox, or \
                a menu item; fill a field or an area with text, in place of what's there; type text wherever the keyboard is; choose an item \
                in a list, a grid, a popup, swatches, or tabs; open (double-click) one in a list or a grid; slide a slider to a value; click a point \
                in a region, from its top left corner. An alert's buttons go by what they say, and its field is called field.
                """,
            input: input(
                [
                    "window": window,
                    "steps": [
                        "type": "array", "minItems": 1, "maxItems": .integer(mostSteps),
                        "items": input(
                            [
                                "do": ["type": "string", "enum": ["press", "fill", "type", "choose", "open", "slide", "click"]],
                                "name": ["type": "string", "description": "The control's name. Every step needs one but type."],
                                "text": ["type": "string", "description": "What to fill or type. In type, a line break is Enter."],
                                "item": ["type": "string", "description": "What the item to choose or open says, or its name."],
                                "value": ["type": "number", "description": "Where to slide to."],
                                "x": ["type": "integer", "minimum": 0, "description": "How far across the region to click."],
                                "y": ["type": "integer", "minimum": 0, "description": "How far down the region to click."],
                            ], required: ["do"]),
                    ],
                ], required: ["steps"]),
            isReadOnly: false, isDestructive: true),
        McpTool(
            name: "key", title: "Press keys",
            description: """
                Presses keys in a window, one after another, then reads the window that's in front afterwards. A key is a character, such as 7, \
                or Enter, Escape, Tab, Space, Backspace, Delete, Left, Right, Up, Down, Home, End, PageUp, or PageDown, with Ctrl+, Shift+, or \
                Alt+ before it when they're held, such as Ctrl+S.
                """,
            input: input(
                [
                    "window": window,
                    "keys": ["type": "array", "minItems": 1, "maxItems": .integer(mostSteps), "items": ["type": "string"]],
                ], required: ["keys"]),
            isReadOnly: false, isDestructive: true),
        McpTool(
            name: "screenshot", title: "See a window",
            description: """
                Takes a picture of a window, even one that's behind another or minimized. Use snapshot to find what a window says or has in it, \
                and this for how it looks.
                """,
            input: input([
                "window": [
                    "type": "string", "pattern": "^(front|screen|[0-9]+)$", "default": "front",
                    "description": "The window's number, from windows, front for the one in front, or screen for the whole screen.",
                ],
            ]), isReadOnly: true),
        McpTool(
            name: "install", title: "Install an app",
            description: """
                Sends an app's folder from this computer to Rhodium, in place of any copy that's there, which is closed first if it's open. \
                It's gone when Rhodium restarts.
                """,
            input: input(
                [
                    "path": ["type": "string", "description": "The app's folder on this computer, such as /tmp/Dice.app."],
                    "launch": ["type": "boolean", "default": false, "description": "Whether to open it afterwards."],
                ], required: ["path"]),
            isReadOnly: false, isDestructive: true),
        McpTool(
            name: "launch", title: "Open an app",
            description: "Opens an app that's on Rhodium, or brings it forward.",
            input: input(
                ["app": ["type": "string", "description": "The app's folder name, such as Calculator.app."]], required: ["app"]),
            isReadOnly: false),
        McpTool(
            name: "output", title: "Read what apps printed",
            description: "Gives the latest lines apps have printed since the desktop opened, including their errors.",
            input: input([:]), isReadOnly: true),
        McpTool(
            name: "notifications", title: "Read notifications",
            description: "Gives the notifications apps have sent, as the desktop keeps them.",
            input: input([:]), isReadOnly: true),
    ]

    // MARK: - Doing it

    /// What was asked for doesn't make sense, and Rhodium wasn't asked.
    private struct BadInput: Error {
        var reason: String
    }

    public func call(_ tool: String, _ arguments: [String: JSON], isCancelled: () -> Bool) -> McpResult {
        do {
            switch tool {
            case "windows":
                let list = try read("windows")
                return McpResult(said: list.isEmpty ? "No app has a window open." : "The windows that are open:", fromApps: list.nonEmpty)
            case "snapshot":
                return McpResult(said: "What's in the window:", fromApps: try read("snapshot", try window(arguments)))
            case "act":
                let steps = try (arguments["steps"]?.array ?? []).enumerated().map { try Step($1, number: $0 + 1) }
                return try run(steps, in: try window(arguments), isCancelled: isCancelled)
            case "key":
                let steps = try (arguments["keys"]?.array ?? []).map {
                    guard let key = $0.string else { throw BadInput(reason: "keys are strings, such as Enter.") }
                    return Step(says: "press \(key)", messages: [("key", key, nil)])
                }
                return try run(steps, in: try window(arguments), isCancelled: isCancelled)
            case "screenshot":
                let which = try window(arguments, orScreen: true)
                let picture = try Picture(qoi: try use { try $0.ask("picture", which, text: nil) })
                let what = which == "screen" ? "The whole screen" : "The window"
                return McpResult(said: "\(what), \(picture.width) by \(picture.height):", picture: picture.png())
            case "install":
                return try install(arguments)
            case "launch":
                guard let app = arguments["app"]?.string else { throw BadInput(reason: "launch needs an app, such as Calculator.app.") }
                try use { try $0.launch(app) }
                return McpResult(said: "Opened \(app).")
            case "output":
                let lines = try read("printed")
                return McpResult(said: lines.isEmpty ? "No app has printed anything." : "What apps printed, the oldest first:", fromApps: lines.nonEmpty)
            case "notifications":
                let said = try read("notifications")
                return McpResult(said: said.isEmpty ? "There are no notifications." : "The notifications:", fromApps: said.nonEmpty)
            default:
                throw BadInput(reason: "there's no tool called \(tool).")
            }
        } catch {
            return Self.failure("That wasn't done.", error)
        }
    }

    public func rest() {
        connection?.bye()
        connection = nil
    }

    private func install(_ arguments: [String: JSON]) throws -> McpResult {
        guard let path = arguments["path"]?.string, !path.isEmpty else {
            throw BadInput(reason: "install needs the path of an app's folder, such as /tmp/Dice.app.")
        }
        let app = try VdbBundle.read(from: URL(fileURLWithPath: path))
        try use { try $0.install(app) }
        guard arguments["launch"] == true else { return McpResult(said: "Installed \(app.name).") }
        do {
            try use { try $0.launch(app.name) }
        } catch {
            return Self.failure("Installed \(app.name), but it didn't open.", error)
        }
        return McpResult(said: "Installed \(app.name), and opened it.")
    }

    /// Something to do to a window. A long text takes more than one message.
    private struct Step {
        var says: String

        // Each command, what goes after the window's number, and what's typed.
        var messages: [(command: String, argument: String, text: String?)]

        init(says: String, messages: [(command: String, argument: String, text: String?)]) {
            (self.says, self.messages) = (says, messages)
        }

        init(_ json: JSON, number: Int) throws {
            func needed<Value>(_ member: String, _ value: (JSON) -> Value?) throws -> Value {
                guard let found = json[member].flatMap(value) else {
                    throw BadInput(reason: "step \(number), \(json["do"]?.string ?? "which has no do"), needs \(member).")
                }
                return found
            }
            let action = try needed("do", \.string)
            let name = action == "type" ? "" : try needed("name", \.string)
            says = name.isEmpty ? action : "\(action) \(name)"
            switch action {
            case "press":
                messages = [(action, name, nil)]
            case "fill", "type":
                messages = Self.parts(of: try needed("text", \.string)).enumerated().map { index, part in
                    (action == "fill" && index > 0 ? "append" : action, name, part)
                }
            case "choose", "open":
                messages = [(action, name, try needed("item", \.string))]
            case "slide":
                let value = try needed("value", \.number)
                messages = [(action, "\(Int(exactly: value).map(String.init) ?? "\(value)") \(name)", nil)]
            case "click":
                messages = [(action, "\(try needed("x", \.integer)) \(try needed("y", \.integer)) \(name)", nil)]
            default:
                throw BadInput(reason: "step \(number) can't \(action). It's press, fill, type, choose, open, slide, or click.")
            }
        }

        private static func parts(of text: String) -> [String] {
            var parts = [""]
            var room = VdbProtocol.mostTyped
            for scalar in text.replacingOccurrences(of: "\r\n", with: "\n").unicodeScalars {
                let size = UTF16.width(scalar)
                if size > room {
                    parts.append("")
                    room = VdbProtocol.mostTyped
                }
                parts[parts.count - 1].unicodeScalars.append(scalar)
                room -= size
            }
            return parts
        }
    }

    // Everything is checked before the first of them is done.
    private func run(_ steps: [Step], in window: String, isCancelled: () -> Bool) throws -> McpResult {
        guard (1...Self.mostSteps).contains(steps.count) else {
            throw BadInput(reason: "it takes from 1 to \(Self.mostSteps) steps or keys.")
        }
        for (index, step) in steps.enumerated() {
            let count = "\(index) of \(steps.count) steps"
            for (part, message) in step.messages.enumerated() {
                if isCancelled() { return McpResult(said: "Stopped after \(count).", isError: true) }
                do {
                    let argument = message.argument.isEmpty ? window : "\(window) \(message.argument)"
                    _ = try use { try $0.ask(message.command, argument, text: message.text) }
                } catch {
                    var said = "Did \(count), and stopped at step \(index + 1), \(step.says)."
                    if part > 0 { said += " Some of its text was typed." }
                    if Self.endsConnection(error) { said += " Whether that step was done isn't known." }
                    return Self.failure(said, error)
                }
            }
        }

        let done = steps.count == 1 ? "Done." : "Did all \(steps.count) steps."
        do {
            return McpResult(said: "\(done) What's in front now:", fromApps: try read("snapshot", "front"))
        } catch VdbError.refused {
            return McpResult(said: "\(done) No app has a window open now.")
        }
    }

    private func window(_ arguments: [String: JSON], orScreen: Bool = false) throws -> String {
        let given = arguments["window"] ?? "front"
        let which = given.string ?? given.integer.map(String.init) ?? ""
        let isNumber = !which.isEmpty && which.utf8.allSatisfy { (UInt8(ascii: "0")...UInt8(ascii: "9")).contains($0) }
        guard which == "front" || isNumber || (orScreen && which == "screen") else {
            throw BadInput(reason: "window is a number from windows, or front\(orScreen ? ", or screen" : "").")
        }
        return which
    }

    private func read(_ command: String, _ argument: String = "") throws -> String {
        String(decoding: try use { try $0.ask(command, argument, text: nil) }, as: UTF8.self)
    }

    private func use<Value>(_ body: (RhodiumConnection) throws -> Value) throws -> Value {
        // Rhodium may have restarted, or its desktop closed, since the last call.
        if let old = connection, (try? old.check()) == nil { connection = nil }
        let current = try connection ?? connect()
        connection = current
        do {
            return try body(current)
        } catch {
            if Self.endsConnection(error) { connection = nil }
            throw error
        }
    }

    private static func endsConnection(_ error: any Error) -> Bool {
        switch error as? VdbError {
        case .refused, .invalidApp, .file, .tooOld, nil: false
        default: true
        }
    }

    // Rhodium's reasons can name a window or a control, which are an app's words.
    private static func failure(_ said: String, _ error: any Error) -> McpResult {
        switch error {
        case VdbError.refused(let reason): McpResult(said: "\(said) Rhodium's reason:", fromApps: reason, isError: true)
        case let bad as BadInput: McpResult(said: "\(said) The reason: \(bad.reason)", isError: true)
        default: McpResult(said: "\(said) \(error)", isError: true)
        }
    }
}

private extension String {
    var nonEmpty: String? { isEmpty ? nil : self }
}
