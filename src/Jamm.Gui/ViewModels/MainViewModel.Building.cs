using System.Diagnostics;
using System.Text.Json;

namespace Jamm.Gui.ViewModels;

public sealed partial class MainViewModel
{
    private BuildProgress? build;

    /// <summary>True while one bar covers the whole way to the finished game.</summary>
    public bool IsBuilding => build is not null;
    /// <summary>Whether the current step is written above the bar.</summary>
    public bool ShowStep => IsBuilding || AdvancedMode;
    /// <summary>Progress of the whole build, for example "62%".</summary>
    public string OperationPercent => IsBuilding ? $"{Math.Floor(OperationProgress):0}%" : "";

    private static double Now => Stopwatch.GetTimestamp() / (double)Stopwatch.Frequency;

    internal async Task WithBuildProgressAsync(Func<Task> work)
    {
        string file = Path.Combine(store.Root, "build-times.json");
        double[]? earlier = null;
        try { if (File.Exists(file)) earlier = JsonSerializer.Deserialize<double[]>(File.ReadAllText(file)); }
        catch (Exception ex) when (ex is IOException or JsonException or UnauthorizedAccessException) { }
        var current = build = new BuildProgress(Order.Count(m => m.Enabled), Now, earlier);
        ShowBuild(); _ = MoveAsync(current);
        try
        {
            await work();
            if (!current.ReachedInstall) return;
            try { File.WriteAllText(file, JsonSerializer.Serialize(current.Measured)); }
            catch (Exception ex) when (ex is IOException or UnauthorizedAccessException) { }
        }
        finally { build = null; ShowBuild(); }
    }

    // Steps without a count still move with the time they usually take.
    private async Task MoveAsync(BuildProgress current)
    {
        while (build == current) { ShowBuild(); await Task.Delay(100); }
    }

    private void ShowBuild()
    {
        if (build is { } current) { OperationIndeterminate = false; OperationProgress = current.Percent(Now); OperationStep = current.Text; }
        OnPropertyChanged(nameof(IsBuilding)); OnPropertyChanged(nameof(ShowStep)); OnPropertyChanged(nameof(OperationPercent));
    }
}
