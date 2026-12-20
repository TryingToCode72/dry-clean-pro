using System.Diagnostics;

namespace DryCleanPro;

/// <summary>Timings for finding slow spots: set BESTCLEAN_PROFILE=1 and they go to perf.log in the data folder.</summary>
public static class Perf
{
    static readonly bool On = Environment.GetEnvironmentVariable("BESTCLEAN_PROFILE") == "1";

    public static void Log(string what, Stopwatch clock) => Note($"{what} {clock.Elapsed.TotalMilliseconds:0.0} ms");

    public static void Note(string text)
    {
        if (!On) return;
        try { File.AppendAllText(Path.Combine(App.DataFolder, "perf.log"), $"{DateTime.Now:HH:mm:ss.fff} {text}\n"); }
        catch { }
    }
}
