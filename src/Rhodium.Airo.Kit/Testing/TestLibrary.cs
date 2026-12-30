using Cosmos.Executable.Lua;
using Rhodium.Airo.Simulation;
using Rhodium.Desktop.Automation;
using Rhodium.Interface.Documents;
using Rhodium.Scripting;
using Rhodium.Shell;

namespace Rhodium.Airo.Testing;

/// <summary>The Lua that tests are written with: the <c>test</c> table, and the <c>app</c> each case is given.</summary>
/// <remarks>Errors are raised from the line of the test that made the call, since that's the line to look at.</remarks>
internal static class TestLibrary
{
    private const string CasesGlobal = "__airo_cases";
    private const string WrapGlobal = "__airo_wrap";

    private const string Prelude = $$"""
        local cases = {}
        {{CasesGlobal}} = cases

        local function show(value)
          return type(value) == "string" and string.format("%q", value) or tostring(value)
        end

        test = {}

        function test.case(name, run)
          if type(name) ~= "string" or name == "" or type(run) ~= "function" then
            error('test.case needs a name and a function, such as test.case("Opens", function(app) ... end)', 2)
          end
          cases[#cases + 1] = { name = name, run = run }
        end

        function test.expect(value, message)
          if not value then
            error(message or ("expected something true, got " .. show(value)), 2)
          end
        end

        function test.equal(actual, expected, message)
          if actual ~= expected then
            local said = "expected " .. show(expected) .. ", got " .. show(actual)
            error(message and (message .. ": " .. said) or said, 2)
          end
        end

        function {{WrapGlobal}}(functions)
          local app = {}
          for name, run in pairs(functions) do
            app[name] = function(self, ...)
              if self ~= app then
                error("use app:" .. name .. "(...), with a colon", 2)
              end
              local results = table.pack(pcall(run, ...))
              if not results[1] then
                error(results[2], 2)
              end
              return table.unpack(results, 2, results.n)
            end
          end
          return app
        end
        """;

    /// <summary>Adds the <c>test</c> table, before a test file runs.</summary>
    public static void Open(LuaInterpreter lua) => lua.DoString(Prelude, "=airo");

    /// <summary>Takes the cases a file declared, in order. Each function is kept in Lua's registry.</summary>
    public static IReadOnlyList<(string Name, int Function)> TakeCases(ILuaState lua)
    {
        List<(string, int)> cases = [];
        lua.GetGlobal(CasesGlobal);
        while (lua.RawGetI(-1, cases.Count + 1) == LuaType.LUA_TTABLE)
        {
            lua.GetField(-1, "name");
            var name = LuaText.Decode(lua.ToString(-1));
            lua.Pop(1);
            lua.GetField(-1, "run");
            cases.Add((name, lua.L_Ref(LuaDef.LUA_REGISTRYINDEX)));
            lua.Pop(1);
        }

        lua.Pop(2);
        return cases;
    }

    /// <summary>Pushes the <c>app</c> that a case is given.</summary>
    public static void PushApp(ILuaState lua, SimulatedSystem system)
    {
        AppUser user = new(system);
        lua.GetGlobal(WrapGlobal);
        lua.NewTable();

        Does("press", state => user.Press(Text(state, 1)));
        Does("key", state => user.PressKey(Text(state, 1)));
        Does("type", state => user.Type(Text(state, 1)));
        Does("fill", state => user.Fill(Text(state, 1), Text(state, 2)));
        Does("choose", state => user.Choose(Text(state, 1), Text(state, 2), opens: false));
        Does("open", state => user.Choose(Text(state, 1), Text(state, 2), opens: true));
        Does("slide", state => user.Slide(Text(state, 1), state.L_CheckNumber(2)));
        Does("click", state => user.ClickAt(Text(state, 1), Whole(state, 2), Whole(state, 3)));
        Does("desktop", _ => user.GoToDesktop());
        Does("wait", _ => user.Wait());
        Tells("has", state => user.Has(Text(state, 1)));
        Tells("checked", state => user.IsChecked(Text(state, 1)));
        Tells("disabled", state => user.IsDisabled(Text(state, 1)));
        Add("text", state => PushText(state, user.Text(Text(state, 1))));
        Add("output", state => PushText(state, user.Output(Text(state, 1))));
        Add("items", state => PushLines(state, user.Items(Text(state, 1))));
        Add("chosen", state =>
        {
            if (user.Chosen(Text(state, 1)) is { } chosen)
                return PushText(state, chosen);
            state.PushNil();
            return 1;
        });
        Add("value", state =>
        {
            state.PushNumber(user.Value(Text(state, 1)));
            return 1;
        });
        Add("title", state => PushText(state, user.Title));
        Add("windows", state =>
        {
            state.PushInteger(system.WindowCount);
            return 1;
        });
        Add("notifications", state => PushLines(state, system.Notifications));
        Add("printed", state => PushLines(state, system.Printed));
        Add("command", state => PushLines(state, system.Run(Text(state, 1))));
        Does("write", state =>
        {
            var path = HostPath(state, system);
            Directory.CreateDirectory(Path.GetDirectoryName(path)!);
            File.WriteAllText(path, Text(state, 2));
        });
        Add("read", state =>
        {
            var path = HostPath(state, system);
            if (File.Exists(path))
                return PushText(state, File.ReadAllText(path));
            state.PushNil();
            return 1;
        });
        lua.Call(1, 1);

        void Does(string name, Action<ILuaState> run) => Add(name, state =>
        {
            run(state);
            return 0;
        });

        void Tells(string name, Func<ILuaState, bool> ask) => Add(name, state =>
        {
            state.PushBoolean(ask(state));
            return 1;
        });

        void Add(string name, Func<ILuaState, int> run)
        {
            lua.PushCSharpFunction(state =>
            {
                string problem;
                try
                {
                    return run(state);
                }
                catch (Exception exception) when (exception is WindowUseException or ArgumentException or IOException or UnauthorizedAccessException)
                {
                    problem = exception.Message;
                }

                state.PushString(LuaText.Encode($"app:{name}: {problem}"));
                return state.Error();
            });
            lua.SetField(-2, name);
        }
    }

    private static string Text(ILuaState lua, int argument) => LuaText.Decode(lua.L_CheckString(argument));

    private static int Whole(ILuaState lua, int argument)
    {
        var number = lua.L_CheckNumber(argument);
        return Math.Abs(number) <= InterfaceReader.LargestNumber && number == Math.Floor(number)
            ? (int)number
            : throw new WindowUseException($"{number} isn't a whole number of pixels");
    }

    private static string HostPath(ILuaState lua, SimulatedSystem system)
    {
        var path = Text(lua, 1);
        return ShellPaths.IsFull(path)
            ? system.HostPath(path)
            : throw new WindowUseException($"\"{path}\" isn't a full path, such as /mnt/user/notes.txt");
    }

    private static int PushText(ILuaState lua, string text)
    {
        lua.PushString(LuaText.Encode(text));
        return 1;
    }

    private static int PushLines(ILuaState lua, IReadOnlyList<string> lines)
    {
        lua.NewTable();
        for (var index = 0; index < lines.Count; index++)
        {
            lua.PushString(LuaText.Encode(lines[index]));
            lua.RawSetI(-2, index + 1);
        }

        return 1;
    }
}
