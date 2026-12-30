using System.CommandLine;
using System.CommandLine.Invocation;
using Rhodium.Airo.Projects;
using Rhodium.Airo.Testing;
using Rhodium.Desktop.Shells;
using Rhodium.Shell;

namespace Rhodium.Airo;

/// <summary>
/// airo's command line. It never asks anything. What it made, or how each test went, is on the output, a line each, and
/// everything else is on the error output.
/// </summary>
public static class AiroCommand
{
    private static readonly SystemVersion Version = new(
        $"{ThisAssembly.Git.SemVer.Major}.{ThisAssembly.Git.SemVer.Minor}.{ThisAssembly.Git.SemVer.Patch}",
        ThisAssembly.Git.Commit,
        ThisAssembly.Git.IsDirty);

    /// <returns>0 when it did what was asked and every test passed, or 1.</returns>
    public static int Run(string[] args, TextWriter output, TextWriter error)
    {
        ArgumentNullException.ThrowIfNull(args);
        ArgumentNullException.ThrowIfNull(output);
        ArgumentNullException.ThrowIfNull(error);

        RootCommand root = new("Builds and tests apps for Rhodium.") { BuildCommand(), TestCommand() };
        var parsed = root.Parse(args);

        // The help would go to the output, where only what airo made belongs.
        if (parsed.Action is ParseErrorAction mistake)
            mistake.ShowHelp = false;
        return parsed.Invoke(new InvocationConfiguration { Output = output, Error = error });
    }

    private static Command BuildCommand()
    {
        Argument<string> project = new("project") { Description = "The app's .rproj folder." };
        Option<string> folder = new("--output", "-o")
        {
            Description = "The folder to put the .app in. It's made if it isn't there.",
            Required = true,
            HelpName = "folder",
        };
        Option<bool> replace = new("--replace") { Description = "Replace an .app that's there already." };
        Command command = new("build", "Build a project into an .app, and check that Rhodium can read it.") { project, folder, replace };
        command.SetAction(parsed => Try(parsed, (output, error) =>
        {
            var app = AppProject.Open(parsed.GetRequiredValue(project)).Build(parsed.GetRequiredValue(folder), parsed.GetValue(replace));
            foreach (var skipped in app.IgnoredAttributes)
                error.WriteLine($"airo: Info.xml, line {skipped.Line}: <{skipped.Element}> has no {skipped.Attribute}, so it was skipped.");
            output.WriteLine(app.Path);
            return 0;
        }));
        return command;
    }

    private static Command TestCommand()
    {
        Argument<string> project = new("project") { Description = "The app's .rproj folder." };
        Option<ShellKind> shell = new("--shell") { Description = "How the desktop is arranged: dock, or taskbar. It's dock unless you say.", HelpName = "name" };
        shell.AcceptOnlyFromAmong("dock", "taskbar");
        Command command = new("test", "Run a project's tests against its app.") { project, shell };
        command.SetAction(parsed => Try(parsed, (output, error) =>
        {
            var opened = AppProject.Open(parsed.GetRequiredValue(project));
            ProjectTests tests = new(opened, Version, new ErrorOutput(error)) { Shell = parsed.GetValue(shell) };
            if (tests.Files.Count == 0)
                throw new ProjectException($"{Path.GetFileName(opened.Root)} has no tests. They're .lua files in its Tests folder.");

            var (passed, failed) = (0, 0);
            foreach (var result in tests.Run())
            {
                output.WriteLine(result);
                if (result.HasPassed)
                    passed++;
                else
                    failed++;
            }

            output.WriteLine($"{passed} passed, {failed} failed");
            return failed == 0 ? 0 : 1;
        }));
        return command;
    }

    private static int Try(ParseResult parsed, Func<TextWriter, TextWriter, int> run)
    {
        var (output, error) = (parsed.InvocationConfiguration.Output, parsed.InvocationConfiguration.Error);
        try
        {
            return run(output, error);
        }
        catch (Exception exception) when (exception is ProjectException or IOException or UnauthorizedAccessException)
        {
            error.WriteLine($"airo: {exception.Message}");
            return 1;
        }
    }

    private sealed class ErrorOutput(TextWriter error) : IShellOutput
    {
        public void WriteLine(string text) => error.WriteLine(text);

        public void Clear()
        {
        }
    }
}
