using Rhodium.Bundles;
using Rhodium.Scripting;

namespace Rhodium.Tests.Bundles;

public sealed class BundleTests : IDisposable
{
    private readonly string root = Path.Combine(Path.GetTempPath(), $"rhodium-bundle-{Guid.NewGuid():N}");

    public BundleTests() => Directory.CreateDirectory(root);

    public void Dispose() => Directory.Delete(root, recursive: true);

    [Fact]
    public void ReadsAnApp()
    {
        var path = App("Notes.app", """
            <?xml version="1.0" encoding="UTF-8"?>
            <App version="1">
              <Info identifier="dev.tonytins.notes" name="Notes" version="1.0" needs="files shell"
                    icon="Contents/Resources/AppIcon.png" description="Short notes, kept in notes.txt."/>
            </App>
            """);

        var bundle = Bundle.Read(path);

        Assert.Equal(path, bundle.Path);
        Assert.Equal("dev.tonytins.notes", bundle.Identifier);
        Assert.Equal("Notes", bundle.Name);
        Assert.Equal("1.0", bundle.Version);
        Assert.Equal("Short notes, kept in notes.txt.", bundle.Description);
        Assert.Equal(ScriptScopes.Files | ScriptScopes.Shell, bundle.Needs);
        Assert.Equal($"{path}/Contents/Lua/main.lua", bundle.Main);
        Assert.Equal($"{path}/Contents/Resources/AppIcon.png", bundle.Icon);
        Assert.Empty(bundle.IgnoredAttributes);
    }

    [Fact]
    public void TakesAMainScriptFromInfo()
    {
        var path = App("Tool.app", "<App><Info identifier='dev.example.tool' name='Tool' main='Contents/Lua/start.lua'/></App>",
            main: "Contents/Lua/start.lua");

        var bundle = Bundle.Read(path);

        Assert.Equal($"{path}/Contents/Lua/start.lua", bundle.Main);
        Assert.Equal(ScriptScopes.None, bundle.Needs);
        Assert.Null(bundle.Version);
        Assert.Null(bundle.Description);
        Assert.Null(bundle.Icon);
    }

    [Theory]
    [InlineData("desktop='true'", true)]
    [InlineData("desktop='false'", false)]
    [InlineData("", false)]
    public void SaysWhetherItHasADesktop(string attribute, bool expected)
    {
        var bundle = Bundle.Read(App("Home.app", $"<App><Info identifier='dev.example.home' name='Home' {attribute}/></App>"));

        Assert.Equal(expected, bundle.HasDesktop);
        Assert.Empty(bundle.IgnoredAttributes);
    }

    [Theory]
    [InlineData("panel='true'", true)]
    [InlineData("panel='false'", false)]
    [InlineData("", false)]
    public void SaysWhetherItsOnlyAPanel(string attribute, bool expected)
    {
        var bundle = Bundle.Read(App("Bar.app", $"<App><Info identifier='dev.example.bar' name='Bar' {attribute}/></App>"));

        Assert.Equal(expected, bundle.HasPanel);
        Assert.Empty(bundle.IgnoredAttributes);
    }

    [Fact]
    public void ListsAttributesItSkipped()
    {
        var path = App("Typo.app", "<App><Info identifier='dev.example.typo' name='Typo' nedds='files'/></App>");

        var ignored = Assert.Single(Bundle.Read(path).IgnoredAttributes);

        Assert.Equal(new IgnoredAttribute("Info", "nedds", 1), ignored);
    }

    [Theory]
    [InlineData("<Widget><Info identifier='a.b' name='X'/></Widget>", "must be <App>, not <Widget>")]
    [InlineData("<App version='2'><Info identifier='a.b' name='X'/></App>", "format version 2")]
    [InlineData("<App version='one'><Info identifier='a.b' name='X'/></App>", "isn't a format version")]
    [InlineData("<App requires='teleport'><Info identifier='a.b' name='X'/></App>", "requires \"teleport\"")]
    [InlineData("<App><Info identifier='a.b' name='X'/><Dock/></App>", "<Dock> isn't something")]
    [InlineData("<App><Info identifier='a.b' name='X'/><Info identifier='a.b' name='X'/></App>", "more than one <Info>")]
    [InlineData("<App/>", "has no <Info>")]
    [InlineData("<App><Info name='X'/></App>", "needs identifier")]
    [InlineData("<App><Info identifier='a.b'/></App>", "needs name")]
    [InlineData("<App><Info identifier='notes' name='X'/></App>", "isn't a reverse-DNS identifier")]
    [InlineData("<App><Info identifier='dev..notes' name='X'/></App>", "isn't a reverse-DNS identifier")]
    [InlineData("<App><Info identifier='dev.no tes' name='X'/></App>", "isn't a reverse-DNS identifier")]
    [InlineData("<App><Info identifier='a.b' name='X' needs='teleporter'/></App>", "needs: \"teleporter\"")]
    [InlineData("<App><Info identifier='a.b' name='X' main='../escape.lua'/></App>", "must be a path inside the bundle")]
    [InlineData("<App><Info identifier='a.b' name='X' icon='/etc/icon.png'/></App>", "must be a path inside the bundle")]
    [InlineData("<App><Info identifier='a.b' name='X' main='Contents/Lua/missing.lua'/></App>", "has no Contents/Lua/missing.lua to run")]
    [InlineData("<App><Info", "line 1")]
    public void RefusesWhatItCantReadWithTheReason(string info, string message)
    {
        var path = App("Bad.app", info);

        var exception = Assert.Throws<BundleException>(() => Bundle.Read(path));

        Assert.Contains(message, exception.Message);
        Assert.StartsWith("Bad.app", exception.Message);
    }

    [Fact]
    public void RefusesAnInfoItMayNotRead()
    {
        Assert.SkipWhen(OperatingSystem.IsWindows(), "Windows has no Unix file modes.");
        Assert.SkipWhen(Environment.UserName == "root", "root may read anything.");
        var path = App("Locked.app", "<App><Info identifier='a.b' name='X'/></App>");
        var info = Path.Combine(path, "Contents", "Info.xml");
        if (!OperatingSystem.IsWindows())
            File.SetUnixFileMode(info, UnixFileMode.None);

        Assert.Contains("couldn't be read", Assert.Throws<BundleException>(() => Bundle.Read(path)).Message);
    }

    [Fact]
    public void RefusesAFolderThatIsntABundle()
    {
        Directory.CreateDirectory(Path.Combine(root, "Plain.app"));

        Assert.Contains("has no Contents/Info.xml",
            Assert.Throws<BundleException>(() => Bundle.Read(Path.Combine(root, "Plain.app"))).Message);
        Assert.Contains("There's no bundle",
            Assert.Throws<BundleException>(() => Bundle.Read(Path.Combine(root, "Missing.app"))).Message);
    }

    [Theory]
    [InlineData("<App><Info identifier='dev.example.a' name='A' main='Contents/Lua/other.lua'/></App>", "main", 1)]
    [InlineData("<App>\n<Info identifier='a' name='A'/></App>", "identifier", 2)]
    [InlineData("<App>\n<Info identifier='dev.example.a'/></App>", "name", 2)]
    [InlineData("<App>\n\n<Info", null, 3)]
    public void One_thats_only_text_is_refused_with_where_and_why(string info, string? attribute, int line)
    {
        var exception = Assert.Throws<BundleException>(() => Bundle.Parse(info, "A.app", path => path == Bundle.DefaultMain));
        Assert.Equal((attribute, line), (exception.Attribute, exception.Line));
        Assert.DoesNotContain("A.app", exception.Reason, StringComparison.Ordinal);
    }

    [Fact]
    public void One_thats_only_text_reads_as_it_would_on_the_disk() =>
        Assert.Equal("dev.example.a", Bundle.Parse("<App><Info identifier='dev.example.a' name='A'/></App>", "A.app", _ => true).Identifier);

    private string App(string name, string info, string main = Bundle.DefaultMain)
    {
        var path = Write(name, info);
        var script = Path.Combine(path, main);
        Directory.CreateDirectory(Path.GetDirectoryName(script)!);
        File.WriteAllText(script, "print('hi')");
        return path;
    }

    private string Write(string name, string info)
    {
        var path = Path.Combine(root, name);
        Directory.CreateDirectory(Path.Combine(path, "Contents"));
        File.WriteAllText(Path.Combine(path, "Contents", "Info.xml"), info);
        return path;
    }
}
