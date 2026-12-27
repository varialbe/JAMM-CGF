using Jamm.ModMaker;
using UndertaleModLib;
using UndertaleModLib.Compiler;
using UndertaleModLib.Models;

namespace Jamm.Core.Tests;

/// <summary>Checks conservative Fish AI effect detection.</summary>
public sealed class FishAiEffectsTests
{
    [Fact]
    public void DetectsRngQueriesAndUnknownCalls()
    {
        using var data = UndertaleData.CreateNew();
        data.GeneralInfo.Major = 1; data.GeneralInfo.BytecodeVersion = 16;
        var fish = ModObjects.Create(data, "Fish", false);
        var species = ModObjects.Create(data, "SyntheticFish", false); species.ParentId = fish;
        _ = ModObjects.Create(data, "Rock", false);
        var step = species.EventHandlerFor(EventType.Step, (uint)EventSubtypeStep.EndStep, data);
        var compiler = new CompileGroup(data);
        compiler.QueueCodeReplace(step, "var n = irandom(5); var f = instance_nearest(x, y, Rock); state = 3;");
        ModObjects.Compile(compiler);
        var report = FishAiAnalysis.Analyze(data);
        Assert.Contains(report.Species.Single().Queries, q => q.Function == "instance_nearest" && q.TargetText.Contains("Rock", StringComparison.Ordinal));
        Assert.Contains(report.Species.Single().RngCalls, name => name == "irandom");
    }
}
