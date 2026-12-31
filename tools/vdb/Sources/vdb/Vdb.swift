import ArgumentParser
import Foundation
import Logging
import VdbKit
import VdbMcp

/// The `vdb` command: sends apps to a running Rhodium, and lets an agent use them, over vdb/2.
@main
struct Vdb: ParsableCommand {
    static let configuration = CommandConfiguration(
        commandName: "vdb",
        abstract: "Sends apps to a running Rhodium, and lets an agent use them.",
        discussion: """
            Rhodium listens while its desktop shows, once vdb on has been typed at its prompt. Under QEMU, ./run.sh --vdb \
            forwards its port, \(VdbProtocol.port), to this computer. Run vdb pair first, so that each trusts the other.
            """,
        version: "\(GitVersion.version) (\(VdbProtocol.version))",
        subcommands: [Pair.self, Install.self, Launch.self, Log.self, Mcp.self, Key.self]
    )
}

/// Where Rhodium is, and how much to say.
struct ConnectionOptions: ParsableArguments {
    @Option(help: "The address Rhodium is at.")
    var host = "127.0.0.1"

    @Option(help: "The port it listens on.")
    var port = VdbProtocol.port

    @Flag(name: .shortAndLong, help: "Show what each side says, on standard error.")
    var verbose = false

    var address: String { "\(host.lowercased()):\(port)" }

    func validate() throws {
        guard (1...65_535).contains(port) else {
            throw ValidationError("--port is from 1 to 65535.")
        }
        guard !host.isEmpty, !host.contains(where: \.isWhitespace) else {
            throw ValidationError("--host is a name or an address.")
        }
    }
}

/// How long to show what apps print.
struct LogOptions: ParsableArguments {
    @Flag(help: "Then print what apps print, until Ctrl+C.")
    var log = false

    @Option(name: .customLong("for"), help: ArgumentHelp("Stop after this many seconds.", valueName: "seconds"))
    var seconds: Double?

    func validate() throws {
        if let seconds, !(seconds > 0) {
            throw ValidationError("--for takes a number of seconds above 0.")
        }
    }

    var isWanted: Bool { log || seconds != nil }
}

struct Pair: ParsableCommand {
    static let configuration = CommandConfiguration(
        abstract: "Pairs this computer with Rhodium, by comparing a code.",
        discussion: "Rhodium forgets the computers it trusts when it restarts, so it has to be done again then.")

    @OptionGroup var connection: ConnectionOptions

    func run() throws {
        try Session.reporting {
            Session.startLog(connection)
            let client = try Session.open(connection)
            defer { client.bye() }
            let key = try client.pair { code in
                Session.status("Rhodium is asking whether to trust this computer.")
                Session.status("This computer's code is \(code.prefix(3)) \(code.suffix(3)).")
                FileHandle.standardError.write(Data("Is it the one Rhodium shows? [y/N] ".utf8))
                let answer = readLine()?.trimmingCharacters(in: .whitespaces).lowercased()
                guard answer == "y" || answer == "yes" else { return false }
                Session.status("Press Trust on Rhodium, if you haven't.")
                return true
            }
            try VdbFiles.standard().pair(with: key, at: connection.address)
            Session.status("Paired.")
        }
    }
}

struct Install: ParsableCommand {
    static let configuration = CommandConfiguration(
        abstract: "Sends an app to Rhodium, in place of any copy there.")

    @Argument(help: "The app's folder, such as Dice.app.", completion: .directory)
    var app: String

    @Flag(help: "Then open it.")
    var launch = false

    @OptionGroup var log: LogOptions
    @OptionGroup var connection: ConnectionOptions

    func run() throws {
        try Session.reporting {
            let bundle = try VdbBundle.read(from: URL(fileURLWithPath: app))
            try Session.connected(connection) { client in
                try client.install(bundle)
                Session.status("Installed \(bundle.name).")

                // Asked for first, so what it prints as it opens is there too.
                if log.isWanted { try client.log() }
                if launch {
                    try client.launch(bundle.name)
                    Session.status("Opened \(bundle.name).")
                }
                if log.isWanted { try client.follow(for: log.seconds) }
            }
        }
    }
}

struct Launch: ParsableCommand {
    static let configuration = CommandConfiguration(
        abstract: "Opens an app that's on Rhodium, or brings it forward.")

    @Argument(help: "The app's folder name, such as Dice.app.")
    var app: String

    @OptionGroup var log: LogOptions
    @OptionGroup var connection: ConnectionOptions

    func run() throws {
        try Session.reporting {
            try Session.connected(connection) { client in
                if log.isWanted { try client.log() }
                try client.launch(app)
                Session.status("Opened \(app).")
                if log.isWanted { try client.follow(for: log.seconds) }
            }
        }
    }
}

struct Log: ParsableCommand {
    static let configuration = CommandConfiguration(abstract: "Prints what apps print, until Ctrl+C.")

    @Option(name: .customLong("for"), help: ArgumentHelp("Stop after this many seconds.", valueName: "seconds"))
    var seconds: Double?

    @Flag(help: "Put the app each line is from in front of it.")
    var names = false

    @OptionGroup var connection: ConnectionOptions

    func validate() throws {
        if let seconds, !(seconds > 0) {
            throw ValidationError("--for takes a number of seconds above 0.")
        }
    }

    func run() throws {
        try Session.reporting {
            try Session.connected(connection) { client in
                if names { try client.listen() } else { try client.log() }
                try client.follow(for: seconds)
            }
        }
    }
}

struct Mcp: ParsableCommand {
    static let configuration = CommandConfiguration(
        abstract: "Lets an agent use Rhodium, as a Model Context Protocol server.",
        discussion: """
            An agent runs this itself, and talks to it over standard input and output. It connects to Rhodium when the agent asks \
            for something, and lets go after a few seconds, since Rhodium has room for two. Run vdb pair first.
            """)

    @OptionGroup var connection: ConnectionOptions

    func run() throws {
        Session.startLog(connection)
        #if !os(Windows)
        if isatty(FileHandle.standardInput.fileDescriptor) == 1 {
            Session.status("This is for an agent to run. It's waiting for one's messages, until Ctrl+D.")
        }
        #endif

        // Read apart from the work, so that an agent can call something off part way.
        let input = McpInput()
        Thread.detachNewThread {
            while let line = readLine() { input.add(line) }
            input.end()
        }
        let tools = RhodiumTools { [connection] in
            // What apps print isn't asked for, and standard output is the agent's.
            try Session.trusted(connection) { _, _ in }
        }
        McpServer(version: "\(GitVersion.version)", tools: tools).run(input) {
            FileHandle.standardOutput.write(Data(($0 + "\n").utf8))
        }
    }
}

struct Key: ParsableCommand {
    static let configuration = CommandConfiguration(
        abstract: "Prints this computer's public key, making one the first time.",
        discussion: """
            A kernel built with the key in developer.local trusts this computer from the start, with vdb on and its desktop \
            open. --build writes that file. Never release a kernel built with one.
            """)

    @Flag(help: "Add it to developer.local, in the Rhodium repository this is run from.")
    var build = false

    func run() throws {
        try Session.reporting {
            let key = try VdbFiles.standard().keyPair().publicKey
            print(key)
            guard build else { return }
            let here = URL(fileURLWithPath: FileManager.default.currentDirectoryPath, isDirectory: true)
            guard let repository = VdbDeveloperFile.repository(from: here) else {
                throw VdbError.file("This isn't in Rhodium's repository, so there's nowhere to put \(VdbDeveloperFile.name).")
            }
            let (file, isNew) = try VdbDeveloperFile.add(key, in: repository)
            Session.status(isNew ? "Added it to \(file.path)." : "It's already in \(file.path).")
            Session.status("Kernels built there trust this computer, so don't release one.")
        }
    }
}

/// What the commands share: opening a connection, ending it, and saying what went wrong.
enum Session {
    /// Runs something with a Rhodium that trusts this computer.
    static func connected(_ options: ConnectionOptions, _ body: (VdbClient) throws -> Void) throws {
        startLog(options)
        let client = try trusted(options, output: print)
        defer { client.bye() }
        try body(client)
    }

    /// Connects to a Rhodium that trusts this computer.
    static func trusted(_ options: ConnectionOptions, output: @escaping (String, String?) -> Void) throws -> VdbClient {
        let client = try open(options, output: output)
        try client.connect(knownKey: VdbFiles.standard().pairedKey(at: options.address))
        return client
    }

    /// Sends what each side says to standard error, if it was asked for. It can only be done once.
    static func startLog(_ options: ConnectionOptions) {
        LoggingSystem.bootstrap { label in
            var handler = StreamLogHandler.standardError(label: label)
            handler.logLevel = options.verbose ? .debug : .warning
            return handler
        }
    }

    // Written straight away, so each line shows as the app prints it.
    private static func print(_ line: String, from app: String?) {
        FileHandle.standardOutput.write(Data(((app.map { "\($0): " } ?? "") + line + "\n").utf8))
    }

    static func open(_ options: ConnectionOptions, output: @escaping (String, String?) -> Void = { _, _ in }) throws -> VdbClient {
        let log = Logger(label: "vdb")
        return VdbClient(
            transport: try TCPConnection(host: options.host, port: options.port),
            own: try VdbFiles.standard().keyPair(),
            output: output,
            trace: { log.debug("\($0)") })
    }

    /// Says what went wrong on standard error, and exits with 1.
    static func reporting(_ body: () throws -> Void) throws {
        do {
            try body()
        } catch let error as VdbError {
            status("vdb: \(error)")
            throw ExitCode.failure
        }
    }

    /// Says something on standard error, which leaves standard output to what apps print.
    static func status(_ text: String) {
        FileHandle.standardError.write(Data((text + "\n").utf8))
    }
}
