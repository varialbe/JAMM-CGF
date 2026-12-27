using Avalonia.Controls;
using Avalonia.Headless;
using Avalonia.Headless.XUnit;
using Avalonia.Threading;
using Avalonia.VisualTree;
using Jamm.Gui.ViewModels;

namespace Jamm.Gui.Tests;

public sealed class BuildProgressTests
{
    [Fact]
    public void OneBarCoversTheWholeBuildAndNeverMovesBack()
    {
        var bar = new BuildProgress(2, 0); double last = 0;
        void step(double now, string message, string text, double low, double high)
        { bar.Report(message, now); double p = bar.Percent(now); Assert.Equal(text, bar.Text); Assert.InRange(p, Math.Max(low, last), high); last = p; }
        step(0, "Preparing installation", "Checking your mods", 0, 0);
        step(1, "Loading data.win (44,572,166 bytes)", "Checking your mods", 1, 4);
        step(2, "Decompiling base 900/1800", "Reading the game and your mods", 6, 10);
        step(3, "Decompiling base 1800/1800", "Reading the game and your mods", 11, 12);
        step(3.1, "Decompiling mod 1 1/1800: a", "Reading the game and your mods", 11, 12);
        step(4, "Decompiling mod 2 1800/1800: a", "Reading the game and your mods", 15, 23);
        step(5, "Reading texture pages 55/110", "Reading textures", 28, 32);
        step(6, "Packing texture pages 1/50", "Packing textures", 37, 39);
        step(9, "Packing texture pages 50/50", "Packing textures", 69, 71);
        step(9, "Packing texture pages 49/50", "Packing textures", 69, 71);
        step(9, "Reading texture pages 110/110", "Packing textures", 69, 71);
        step(11, "Verifying x.tmp: reload", "Verifying the game file", 84, 86);
        step(500, "INFO strings/x: 1/2", "Verifying the game file", 90, 92);
        step(501, BuildProgress.Installing, "Installing", 91, 92);
        step(9000, "x", "Installing", 98, 100);
        Assert.True(bar.ReachedInstall); Assert.Equal(5, bar.Measured[4], 3);
    }

    [Fact]
    public void EarlierTimesDecideHowMuchOfTheBarAStepTakes()
    {
        double[] slow = [1, 1, 1, 1, 92, 1, 1, 1, 1, 0];
        var bar = new BuildProgress(1, 0, slow); bar.Report("Packing texture pages 25/50", 5);
        Assert.InRange(bar.Percent(5), 46, 50);
        Assert.Equal(new BuildProgress(1, 0).Measured, new BuildProgress(1, 0, [1, 2]).Measured);
    }

    [AvaloniaFact]
    public async Task PlayersSeeTheStepAndThePercentage()
    {
        using var files = new TestFiles(); var vm = new MainViewModel(files.Store, gameSearch: (_, _) => []); await vm.InitializeAsync();
        var window = new MainWindow(false) { DataContext = vm }; window.Show(); Dispatcher.UIThread.RunJobs();
        var finish = new TaskCompletionSource();
        var operation = vm.RunAsync("Preparing play", (_, progress) => vm.WithBuildProgressAsync(async () => { progress.Report("Packing texture pages 20/50"); await finish.Task; }));
        Dispatcher.UIThread.RunJobs(); await Task.Delay(250); Dispatcher.UIThread.RunJobs(); window.UpdateLayout();
        Assert.False(vm.AdvancedMode); Assert.False(vm.OperationIndeterminate); Assert.InRange(vm.OperationProgress, 45, 55);
        var texts = window.GetVisualDescendants().OfType<TextBlock>().Where(t => t.IsEffectivelyVisible).Select(t => t.Text).ToArray();
        Assert.Contains("Packing textures", texts); Assert.Contains(vm.OperationPercent, texts); Assert.EndsWith("%", vm.OperationPercent);
        AvaloniaHeadlessPlatform.ForceRenderTimerTick(2);
        if (Environment.GetEnvironmentVariable("JAMM_SCREENSHOTS") is { Length: > 0 } folder) { using var picture = window.CaptureRenderedFrame()!; picture.Save(Path.Combine(folder, "progress.png")); }
        finish.SetResult(); await operation; Assert.False(vm.IsBuilding); Assert.Equal("", vm.OperationPercent);
        window.Close(); vm.Browse.Dispose();
    }
}
