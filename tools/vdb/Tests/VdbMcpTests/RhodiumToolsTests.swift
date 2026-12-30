import Foundation
import Testing
@testable import VdbKit
@testable import VdbMcp

struct RhodiumToolsTests {
    private let rhodium = FakeRhodium()
    private let tools: RhodiumTools

    init() {
        let rhodium = rhodium
        tools = RhodiumTools {
            rhodium.connections += 1
            if let problem = rhodium.connectProblem { throw problem }
            return rhodium
        }
    }

    private func call(_ tool: String, _ arguments: JSON = [:], isCancelled: () -> Bool = { false }) -> McpResult {
        tools.call(tool, arguments.object!, isCancelled: isCancelled)
    }

    @Test func readingGivesWhatRhodiumSaid() {
        rhodium.answers["windows"] = "window 3 \"Dice\"\n"
        #expect(call("windows").fromApps == "window 3 \"Dice\"\n")
        #expect(call("output") == McpResult(said: "No app has printed anything."))
        _ = call("snapshot")
        _ = call("snapshot", ["window": "3"])
        _ = call("snapshot", ["window": 4])
        #expect(rhodium.asked == ["windows", "printed", "snapshot front", "snapshot 3", "snapshot 4"])
        #expect(rhodium.connections == 1)
    }

    @Test func eachStepIsSentAndThenTheWindowIsRead() {
        rhodium.answers["snapshot"] = "window 3 \"Dice\", in front\n"
        let result = call("act", ["window": "3", "steps": [
            ["do": "press", "name": "Start Over"], ["do": "fill", "name": "who", "text": "Ada"], ["do": "type", "text": "x\r\ny"],
            ["do": "choose", "name": "games", "item": "First one"], ["do": "open", "name": "games", "item": "b"],
            ["do": "slide", "name": "odds", "value": 3], ["do": "slide", "name": "odds", "value": .number(0.5)],
            ["do": "click", "name": "board", "x": 4, "y": 5],
        ]])
        #expect(rhodium.asked == [
            "press 3 Start Over", "fill 3 who|Ada", "type 3|x\ny", "choose 3 games|First one", "open 3 games|b",
            "slide 3 3 odds", "slide 3 0.5 odds", "click 3 4 5 board", "snapshot front",
        ])
        #expect(result == McpResult(said: "Did all 8 steps. What's in front now:", fromApps: "window 3 \"Dice\", in front\n"))
        #expect(!call("key", ["keys": ["1", "Ctrl+S"]]).isError)
        #expect(rhodium.asked[9...] == ["key front 1", "key front Ctrl+S", "snapshot front"])
    }

    @Test func itStopsAtTheFirstStepThatCannotBeDone() {
        rhodium.problems["press 3 no"] = .refused("\"no\" is disabled")
        let steps: JSON = ["window": "3", "steps": [["do": "press", "name": "a"], ["do": "press", "name": "no"], ["do": "press", "name": "b"]]]
        #expect(call("act", steps) == McpResult(
            said: "Did 1 of 3 steps, and stopped at step 2, press no. Rhodium's reason:", fromApps: "\"no\" is disabled", isError: true))
        #expect(rhodium.asked == ["press 3 a", "press 3 no"])

        rhodium.problems["press 3 no"] = .connection("It broke.")
        #expect(call("act", steps).said.hasSuffix("press no. Whether that step was done isn't known. It broke."))
        _ = call("windows")
        #expect(rhodium.connections == 2)
    }

    @Test(arguments: [
        ("act", [:]), ("act", ["steps": []]), ("act", ["steps": [["do": "dance", "name": "x"]]]), ("act", ["steps": [["do": "press"]]]),
        ("act", ["steps": [["do": "press", "name": "a"], ["do": "slide", "name": "x", "value": "lots"]]]), ("act", ["steps": ["press"]]),
        ("key", ["keys": [7]]), ("key", [:]), ("snapshot", ["window": "3 x"]), ("snapshot", ["window": ""]), ("snapshot", ["window": "screen"]),
        ("snapshot", ["window": .null]), ("install", [:]), ("install", ["path": "/nowhere/Dice.app"]), ("launch", [:]),
    ] as [(String, JSON)])
    func whatMakesNoSenseIsNeverSent(tool: String, arguments: JSON) {
        let result = call(tool, arguments)
        #expect(result.isError)
        #expect(result.said.hasPrefix("That wasn't done. "))
        #expect(rhodium.asked.isEmpty)
        #expect(rhodium.connections == 0)
    }

    @Test func aLongTextIsTypedInParts() {
        let text = String(repeating: "a", count: 199) + "🎲" + String(repeating: "b", count: 250)
        _ = call("act", ["steps": [["do": "fill", "name": "who", "text": .string(text)], ["do": "type", "text": .string(text)]]])
        let typed = rhodium.asked.dropLast().map { $0.split(separator: "|", maxSplits: 1).map(String.init) }
        #expect(typed.map { $0[0] } == ["fill front who", "append front who", "append front who", "type front", "type front", "type front"])
        #expect(typed[..<3].map { $0[1] }.joined() == text)
        #expect(typed.allSatisfy { $0[1].utf16.count <= 200 })

        rhodium.problems["append front who"] = .refused("\"who\" has one line")
        #expect(call("act", ["steps": [["do": "fill", "name": "who", "text": .string(text)]]]).said.contains("Some of its text was typed."))
    }

    @Test func fillingWithNothingEmptiesIt() {
        _ = call("act", ["steps": [["do": "fill", "name": "who", "text": ""]]])
        #expect(rhodium.asked.first == "fill front who|")
    }

    @Test func aLastWindowThatClosesIsNotAFailure() {
        rhodium.problems["snapshot front"] = .refused("no app has a window open")
        #expect(call("key", ["keys": ["Ctrl+w"]]) == McpResult(said: "Done. No app has a window open now."))
    }

    @Test func itStopsBetweenStepsWhenCalledOff() {
        let result = call("act", ["steps": [["do": "press", "name": "a"], ["do": "press", "name": "b"]]], isCancelled: { !rhodium.asked.isEmpty })
        #expect(result.said == "Stopped after 1 of 2 steps.")
        #expect(rhodium.asked == ["press front a"])
    }

    @Test func aPictureComesAsAPNG() {
        rhodium.body = Array("qoif".utf8) + [0, 0, 0, 2, 0, 0, 0, 1, 3, 0, 0xfe, 1, 2, 3, 0xc0, 0, 0, 0, 0, 0, 0, 0, 1]
        let result = call("screenshot", ["window": "screen"])
        #expect(result.said == "The whole screen, 2 by 1:")
        #expect(result.picture == Picture(width: 2, height: 1, pixels: [1, 2, 3, 1, 2, 3]).png())
        #expect(rhodium.asked == ["picture screen"])
    }

    @Test func anAppIsSentAndOpened() throws {
        let folder = FileManager.default.temporaryDirectory.appendingPathComponent("vdb-\(UUID().uuidString)/Dice.app/Contents")
        try FileManager.default.createDirectory(at: folder, withIntermediateDirectories: true)
        defer { try? FileManager.default.removeItem(at: folder.deletingLastPathComponent().deletingLastPathComponent()) }
        try Data("<App/>".utf8).write(to: folder.appendingPathComponent("Info.xml"))
        let path = JSON.string(folder.deletingLastPathComponent().path)

        #expect(call("install", ["path": path, "launch": true]).said == "Installed Dice.app, and opened it.")
        #expect(rhodium.asked == ["install Dice.app", "launch Dice.app"])
        rhodium.problems["launch Dice.app"] = .refused("it needs a window")
        let result = call("install", ["path": path, "launch": true])
        #expect(result == McpResult(said: "Installed Dice.app, but it didn't open. Rhodium's reason:", fromApps: "it needs a window", isError: true))
    }

    @Test func theConnectionIsMadeAgainWhenItIsNeeded() {
        _ = call("windows")
        tools.rest()
        #expect(rhodium.byes == 1)
        tools.rest()
        #expect(rhodium.byes == 1)
        _ = call("windows")
        rhodium.checkProblem = .closed("the desktop closed")
        #expect(!call("windows").isError)
        #expect(rhodium.connections == 3)

        // A refusal doesn't end it.
        rhodium.checkProblem = nil
        rhodium.problems["snapshot 9"] = .refused("there's no window 9")
        _ = call("snapshot", ["window": "9"])
        _ = call("windows")
        #expect(rhodium.connections == 3)
    }

    @Test func aRhodiumThatCannotBeUsedSaysWhy() {
        rhodium.connectProblem = .unpaired
        #expect(call("windows") == McpResult(
            said: "That wasn't done. Rhodium doesn't trust this computer. Run vdb pair.", isError: true))
    }
}

/// Keeps what it's asked, as `command argument|text`.
private final class FakeRhodium: RhodiumConnection {
    var connections = 0
    var connectProblem: VdbError?
    var checkProblem: VdbError?
    var problems: [String: VdbError] = [:]
    var answers: [String: String] = [:]
    var body: [UInt8] = []
    private(set) var asked: [String] = []
    private(set) var byes = 0

    func ask(_ command: String, _ argument: String, text: String?) throws -> [UInt8] {
        let words = argument.isEmpty ? command : "\(command) \(argument)"
        asked.append(words + (text.map { "|\($0)" } ?? ""))
        if let problem = problems[words] { throw problem }
        return command == "picture" ? body : Array((answers[command] ?? "").utf8)
    }

    func install(_ app: VdbBundle) throws { _ = try ask("install", app.name, text: nil) }
    func launch(_ app: String) throws { _ = try ask("launch", app, text: nil) }
    func check() throws { if let checkProblem { throw checkProblem } }
    func bye() { byes += 1 }
}
