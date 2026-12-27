using System.Globalization;
using System.Text.RegularExpressions;

namespace Jamm.Gui.ViewModels;

/// <summary>Turns the messages of a whole build into one bar that never moves back. Every step
/// takes as much of the bar as it took time on this computer; counted steps follow their count.</summary>
public sealed partial class BuildProgress
{
    private static readonly (string Text, double Seconds, string[] Starts)[] Steps =
    [
        ("Checking your mods", 2.4, []),
        ("Reading the game and your mods", 6.6, ["Resolving asset references in ", "Decompiling base ", "Decompiling mod "]),
        ("Putting the code together", .4, ["Compiling "]),
        ("Reading textures", 5.4, ["Repacking ", "Reading texture pages "]),
        ("Packing textures", 13, ["Packing texture pages "]),
        ("Checking the result", 2, ["Checking merged code"]),
        ("Finishing the build", 4, ["Semantic reference verification passed"]),
        ("Saving the game file", .3, ["Writing temporary "]),
        ("Verifying the game file", 2.3, ["Verifying ", "Decompiling ."]),
        ("Installing", 3.4, [Installing]),
    ];
    /// <summary>Message that starts the last step.</summary>
    public const string Installing = "Installing the merged game";

    private readonly double[] seconds;
    private readonly Dictionary<string, (double Done, double Total)> counts = [];
    private readonly int sources;
    private int step;
    private double started, shown;

    /// <summary>Starts at zero. Earlier step times make the bar fit this computer.</summary>
    public BuildProgress(int mods, double now, IReadOnlyList<double>? earlier = null)
    {
        sources = mods + 1; started = now;
        seconds = Steps.Select((s, i) => earlier?.Count == Steps.Length && earlier[i] is > 0 and < 3600 ? earlier[i] : s.Seconds).ToArray();
        Measured = [.. seconds];
    }

    /// <summary>Seconds per step, with the steps of this build already filled in.</summary>
    public double[] Measured { get; }
    /// <summary>What is happening now, in plain words.</summary>
    public string Text => Steps[step].Text;
    /// <summary>Whether the build came as far as installing.</summary>
    public bool ReachedInstall => step == Steps.Length - 1;

    /// <summary>Reads one message. Unknown messages and messages of earlier steps change nothing.</summary>
    public void Report(string message, double now)
    {
        int next = Array.FindIndex(Steps, s => s.Starts.Any(start => message.StartsWith(start, StringComparison.Ordinal)));
        if (next < step) return;
        if (next > step) { Measured[step] = Math.Max(.05, now - started); step = next; started = now; counts.Clear(); }
        var count = Count().Match(message);
        if (!count.Success) return;
        double done = double.Parse(count.Groups[2].Value, CultureInfo.InvariantCulture), total = double.Parse(count.Groups[3].Value, CultureInfo.InvariantCulture);
        // Parallel workers can report out of order.
        if (total > 0) counts[count.Groups[1].Value] = (Math.Max(done, counts.GetValueOrDefault(count.Groups[1].Value).Done), total);
    }

    /// <summary>Percent of the whole build, from 0 to 100.</summary>
    public double Percent(double now)
    {
        double part;
        if (counts.Count > 0)
        {
            double done = counts.Values.Sum(c => c.Done), total = counts.Values.Sum(c => c.Total);
            // The game and each mod are read one after another, so the later ones are still missing.
            if (step == 1) total *= Math.Max(1, sources / (double)counts.Count);
            part = Math.Min(1, done / total);
        }
        else
        {
            // Without a count the usual time decides. A slower run comes closer to the end but never reaches it.
            double time = Math.Max(0, now - started) / seconds[step];
            part = time < .8 ? time : 1 - .2 * Math.Exp((.8 - time) / .2);
        }
        return shown = Math.Max(shown, 100 * (seconds.Take(step).Sum() + part * seconds[step]) / seconds.Sum());
    }

    [GeneratedRegex(@"^(.*?)(\d+)/(\d+)(?::|$)")]
    private static partial Regex Count();
}
