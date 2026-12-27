using Jamm.ModMaker;
using UndertaleModLib;
using UndertaleModLib.Compiler;
using UndertaleModLib.Models;

namespace Jamm.Core.Tests;

/// <summary>Checks state dispatch extraction from synthetic fish events.</summary>
public sealed class FishMachineTests
{
    [Fact]
    public void ExtractsDispatchAndPreservesMissingCase()
    {
        using var data = UndertaleData.CreateNew();
        data.GeneralInfo.Major = 1; data.GeneralInfo.BytecodeVersion = 16;
        var fish = ModObjects.Create(data, "Fish", false);
        var species = ModObjects.Create(data, "SyntheticFish", false); species.ParentId = fish;
        var endStep = fish.EventHandlerFor(EventType.Step, (uint)EventSubtypeStep.EndStep, data);
        var idle = UndertaleCode.CreateEmptyEntry(data, "gml_Script_fish_idle");
        data.Scripts.Add(new UndertaleScript { Name = data.Strings.MakeString("fish_idle"), Code = idle });
        var compiler = new CompileGroup(data);
        compiler.QueueCodeReplace(endStep, "switch (state) { case 0: event_perform(ev_other, ev_user0); break; case 2: fish_idle(); break; }");
        ModObjects.Compile(compiler);
        var report = FishAiAnalysis.Analyze(data, new FishAiAnalysisOptions(new HashSet<string>(StringComparer.Ordinal) { "SyntheticFish" }));
        Assert.Contains(report.Species.Single().Dispatch, a => a.State == 0);
        Assert.DoesNotContain(report.Species.Single().Dispatch, a => a.State == 1);
    }
}
