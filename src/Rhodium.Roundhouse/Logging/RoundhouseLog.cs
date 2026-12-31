using NLog;
using NLog.Config;
using NLog.Targets;

namespace Rhodium.Roundhouse.Logging;

/// <summary>
/// Roundhouse's log: a file for each day in the person's own application data, kept for a week. It has what was opened, what couldn't be
/// saved, and every error nothing caught.
/// </summary>
public static class RoundhouseLog
{
    /// <summary>How long a day's log file is kept.</summary>
    public static readonly TimeSpan KeptFor = TimeSpan.FromDays(7);

    /// <summary>What every line looks like: the time, the level, who wrote it, the message, and an error's whole account.</summary>
    private const string Layout = "${date:format=yyyy-MM-dd HH\\:mm\\:ss} ${level:uppercase=true:padding=-5} ${logger}: ${message}${onexception:${newline}${exception:format=tostring}}";

    /// <summary>The folder Roundhouse keeps its log in: its own, in the person's local application data.</summary>
    public static string DefaultFolder =>
        Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData), "Rhodium", "Roundhouse", "logs");

    /// <summary>A logger named for what writes to it, such as <c>Roundhouse</c> or <c>Rhodium</c>.</summary>
    public static Logger For(string name) => LogManager.GetLogger(name);

    /// <summary>
    /// Starts the log, and clears the files older than <see cref="KeptFor"/>. Roundhouse works without one, so a folder that can't be written
    /// is said on the error output, and nothing is kept.
    /// </summary>
    public static void Configure(string folder)
    {
        try
        {
            Directory.CreateDirectory(folder);
            RemoveOld(folder, DateTime.Now - KeptFor);
        }
        catch (Exception exception) when (exception is IOException or UnauthorizedAccessException)
        {
            Console.Error.WriteLine($"The log can't be kept in {folder}: {exception.Message}");
            return;
        }

        LoggingConfiguration configuration = new();
        configuration.AddRule(LogLevel.Info, LogLevel.Fatal, new FileTarget("file")
        {
            FileName = Path.Combine(folder, "roundhouse-${shortdate}.log"),
            Layout = Layout,
            KeepFileOpen = true,
        });
        LogManager.Configuration = configuration;
    }

    /// <summary>Writes out what's been logged, before Roundhouse ends.</summary>
    public static void Flush() => LogManager.Flush(TimeSpan.FromSeconds(2));

    /// <summary>Deletes the log files last written before <paramref name="before"/>.</summary>
    /// <returns>How many it deleted.</returns>
    public static int RemoveOld(string folder, DateTime before)
    {
        ArgumentNullException.ThrowIfNull(folder);
        var removed = 0;
        foreach (var file in Directory.EnumerateFiles(folder, "roundhouse-*.log"))
        {
            if (File.GetLastWriteTime(file) >= before)
                continue;
            try
            {
                File.Delete(file);
                removed++;
            }
            catch (Exception exception) when (exception is IOException or UnauthorizedAccessException)
            {
                // One in use is left for next time.
            }
        }

        return removed;
    }
}
