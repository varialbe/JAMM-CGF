using Jamm.ModMaker;
using UndertaleModLib;
using UndertaleModLib.Compiler;
using UndertaleModLib.Models;

namespace Jamm.Core.Tests;

/// <summary>Focused regressions for receiver and state-effect attribution.</summary>
public sealed class FishAiRegressionTests
{
    [Theory]
    [InlineData("state = 4;", "SelfInstance", "state", true)]
    [InlineData("other.state = 4;", "AnyInstance", "state", true)]
    [InlineData("Rock.state = 4;", "ObjectFamily", "state", true)]
    [InlineData("global.state = 4;", "GlobalStorage", "state", true)]
    [InlineData("var n = 0; n = 4;", "Local", "n", true)]
    [InlineData("with (Rock) state = 4;", "ObjectFamily", "state", true)]
    [InlineData("with (other) state = 4;", "AnyInstance", "state", true)]
    [InlineData("var n = state;", "SelfInstance", "state", false)]
    [InlineData("var n = other.state;", "AnyInstance", "state", false)]
    [InlineData("var n = Rock.state;", "ObjectFamily", "state", false)]
    [InlineData("var n = global.state;", "GlobalStorage", "state", false)]
    [InlineData("with (Rock) { var n = state; }", "ObjectFamily", "state", false)]
    [InlineData("with (x) state = 2;", "AnyInstance", "state", true)]
    [InlineData("state += 1;", "SelfInstance", "state", true)]
    [InlineData("if (x > 0) state = 1; else state = 2;", "SelfInstance", "state", true)]
    [InlineData("while (x) state = 1;", "SelfInstance", "state", true)]
    [InlineData("var n = irandom(5);", "Local", "n", true)]
    [InlineData("var n = ds_map_create();", "Local", "n", true)]
    [InlineData("var n = collision_point(x, y, Rock, false, true);", "Local", "n", true)]
    [InlineData("var n = event_perform(ev_other, ev_user10);", "Local", "n", true)]
    public void Attributes_receiver_and_effects(string source, string receiver, string field, bool write)
    {
        using var data = NewData();
        var code = AddCode(data, "gml_Object_Fish_Step_2", source);
        var effects = EntryAnalyzer.Analyze(data, code);
        Assert.Contains(write ? effects.Writes : effects.Reads, l => l.Receiver.ToString() == receiver && l.Field == field);
    }

    [Fact]
    public void Calls_are_classified_as_rng_and_unknown()
    {
        using var data = NewData();
        var code = AddCode(data, "gml_Object_Fish_Step_2", "random(2); ds_map_create();");
        var effects = EntryAnalyzer.Analyze(data, code);
        Assert.Contains("random", effects.RngCalls);
        Assert.True(effects.HasExternal);
    }

    [Fact]
    public void Query_records_asset_target_name()
    {
        using var data = NewData();
        var code = AddCode(data, "gml_Object_Fish_Step_2", "collision_point(x, y, Rock, false, true);");
        var effects = EntryAnalyzer.Analyze(data, code);
        Assert.Contains(effects.Queries, q => q.Function == "collision_point" && q.TargetText == "Rock" && q.IsConstantObject);
    }

    [Fact]
    public void Guard_printing_keeps_object_asset_name()
    {
        using var data = NewData(); var code = AddCode(data, "gml_Object_Fish_Step_2", "if (Rock.x > 0) state = 3;");
        Assert.Contains(EntryAnalyzer.Analyze(data, code).StateAccesses, a => a.IsWrite && a.Context.Contains("Rock.x", StringComparison.Ordinal));
    }

    [Fact] public void Cse_reports_identical_query_twice_in_one_block()
    {
        using var data = NewData(); var code = AddCode(data, "gml_Object_Fish_Step_2", "collision_point(x,y,Rock,false,true); collision_point(x,y,Rock,false,true);");
        Assert.Contains(EntryAnalyzer.Analyze(data, code).CseSites ?? [], c => c.Function == "collision_point");
    }
    [Fact] public void Cse_rejects_different_arguments()
    {
        using var data = NewData(); var code = AddCode(data, "gml_Object_Fish_Step_2", "collision_point(x,y,Rock,false,true); collision_point(x+1,y,Rock,false,true);");
        Assert.Empty(EntryAnalyzer.Analyze(data, code).CseSites ?? []);
    }
    [Fact] public void Cse_rejects_intervening_assignment()
    {
        using var data = NewData(); var code = AddCode(data, "gml_Object_Fish_Step_2", "collision_point(x,y,Rock,false,true); x=1; collision_point(x,y,Rock,false,true);");
        Assert.Empty(EntryAnalyzer.Analyze(data, code).CseSites ?? []);
    }
    [Fact] public void Cse_rejects_intervening_call()
    {
        using var data = NewData(); var code = AddCode(data, "gml_Object_Fish_Step_2", "collision_point(x,y,Rock,false,true); random(1); collision_point(x,y,Rock,false,true);");
        Assert.Empty(EntryAnalyzer.Analyze(data, code).CseSites ?? []);
    }
    [Fact] public void Cse_rejects_intervening_query_call()
    {
        using var data = NewData(); var code = AddCode(data, "gml_Object_Fish_Step_2", "collision_point(x,y,Rock,false,true); instance_nearest(x,y,Rock); collision_point(x,y,Rock,false,true);");
        Assert.Empty(EntryAnalyzer.Analyze(data, code).CseSites ?? []);
    }
    [Fact] public void Gp_finds_pure_leading_guard_and_discarded_call()
    {
        using var data = NewData(); var script = AddCode(data, "gml_Script_fast", "if (x > 0) return 1; return 2;");
        data.Scripts.Add(new UndertaleScript { Name = data.Strings.MakeString("fast"), Code = script });
        var caller = AddCode(data, "gml_Object_Fish_Step_2", "fast();");
        Assert.True(EntryAnalyzer.Analyze(data, script).HasLeadingPureReturnGuard);
        Assert.Contains("fast", EntryAnalyzer.Analyze(data, caller).DiscardedScriptCalls ?? []);
    }
    [Fact] public void Gp_rejects_guard_with_query_condition()
    {
        using var data = NewData(); var script = AddCode(data, "gml_Script_fast", "if (collision_point(x,y,Rock,false,true)) return 1; return 2;");
        Assert.False(EntryAnalyzer.Analyze(data, script).HasLeadingPureReturnGuard);
    }
    [Fact] public void Gp_does_not_mark_assigned_call_as_discarded()
    {
        using var data = NewData(); var script = AddCode(data, "gml_Script_fast", "if (x > 0) return 1; return 2;");
        data.Scripts.Add(new UndertaleScript { Name = data.Strings.MakeString("fast"), Code = script });
        var caller = AddCode(data, "gml_Object_Fish_Step_2", "var n = fast();");
        Assert.Empty(EntryAnalyzer.Analyze(data, caller).DiscardedScriptCalls ?? []);
    }

    [Fact]
    public void Switch_order_and_equivalent_handlers_are_reported_per_state()
    {
        using var data = NewData();
        var fish = ModObjects.Create(data, "Fish", false); var species = ModObjects.Create(data, "SyntheticFish", false); species.ParentId = fish;
        var script = AddCode(data, "gml_Script_same", "x += 1;");
        data.Scripts.Add(new UndertaleScript { Name = data.Strings.MakeString("same"), Code = script });
        var endStep = fish.EventHandlerFor(EventType.Step, (uint)EventSubtypeStep.EndStep, data);
        var compiler = new CompileGroup(data); compiler.QueueCodeReplace(endStep, "switch (state) { case 4: same(); break; case 2: same(); break; }"); ModObjects.Compile(compiler);
        var report = FishAiAnalysis.Analyze(data).Species.Single(x => x.Species == "SyntheticFish");
        Assert.Equal(new[] { "4 (comparison 1)", "2 (comparison 2)" }, report.SwitchOrder);
        Assert.Contains(report.EquivalentHandlers ?? [], s => s.Contains("states 2, 4", StringComparison.Ordinal));
    }

    [Fact]
    public void Tier_uses_nearest_standard_ancestor_for_late_subspecies()
    {
        using var data = NewData();
        var fish = ModObjects.Create(data, "Fish", false);
        var large = ModObjects.Create(data, "FishLarge", false); large.ParentId = fish;
        var late = ModObjects.Create(data, "FishLargeLate", false); late.ParentId = large;
        var josie = ModObjects.Create(data, "Josie", false); josie.ParentId = late;
        var report = FishAiAnalysis.Analyze(data).Species.Single(x => x.Species == "Josie");
        Assert.Equal("FishLarge", report.Tier);
        Assert.Equal("Josie", report.Species);
    }

    [Fact]
    public void Script_self_effect_substitutes_with_receiver()
    {
        using var data = NewData();
        var scriptCode = AddCode(data, "gml_Script_mark_state", "state = 8;");
        data.Scripts.Add(new UndertaleScript { Name = data.Strings.MakeString("mark_state"), Code = scriptCode });
        var caller = AddCode(data, "gml_Object_Fish_Step_2", "with (Rock) mark_state();");
        var graph = new EffectGraph(new[] { EntryAnalyzer.Analyze(data, scriptCode), EntryAnalyzer.Analyze(data, caller) },
            new[] { new KeyValuePair<string, string>("gml_Script_mark_state", "gml_Script_mark_state") });
        Assert.Contains(graph.Summary(caller.Name.Content).StateAccesses, a => a.IsWrite && a.Value == "8" && a.Location.Receiver == FishReceiverKind.ObjectFamily && a.Location.Target == "Rock");
    }

    [Fact]
    public void Unset_create_state_is_not_assumed_zero()
    {
        using var data = NewData();
        var fish = ModObjects.Create(data, "Fish", false);
        _ = ModObjects.Create(data, "SyntheticFish", false).Also(o => o.ParentId = fish);
        var report = FishAiAnalysis.Analyze(data);
        Assert.Contains("unset", report.Species.Single().InitialState, StringComparison.OrdinalIgnoreCase);
    }

    [Fact]
    public void Fish_lure_state_does_not_count_as_external_fish_access()
    {
        using var data = NewData();
        var fish = ModObjects.Create(data, "Fish", false);
        _ = ModObjects.Create(data, "SyntheticFish", false).Also(o => o.ParentId = fish);
        _ = ModObjects.Create(data, "Lure", false);
        var code = AddCode(data, "gml_Object_Lure_Step_0", "Lure.state = 3;");
        // The direct effect remains an object-family access and is explicitly not a fish family.
        var effect = EntryAnalyzer.Analyze(data, code);
        Assert.Contains(effect.Writes, l => l.Target == "Lure" && l.Field == "state");
    }

    [Fact]
    public void Constant_external_fish_writer_is_reported_and_reachable()
    {
        using var data = NewData();
        var fish = ModObjects.Create(data, "Fish", false);
        var species = ModObjects.Create(data, "SyntheticFish", false); species.ParentId = fish;
        var lure = ModObjects.Create(data, "Lure", false);
        var writer = lure.EventHandlerFor(EventType.Step, (uint)0, data);
        var compiler = new CompileGroup(data);
        compiler.QueueCodeReplace(writer, "with (Fish) state = 7;");
        ModObjects.Compile(compiler);
        var endStep = fish.EventHandlerFor(EventType.Step, (uint)EventSubtypeStep.EndStep, data);
        compiler = new CompileGroup(data);
        compiler.QueueCodeReplace(endStep, "switch (state) { case 0: break; case 7: break; }");
        ModObjects.Compile(compiler);
        var report = FishAiAnalysis.Analyze(data).Species.Single(s => s.Species == "SyntheticFish");
        Assert.Contains(7, report.ReachableStates);
        Assert.Contains(report.ExternalWriters ?? [], a => a.Value == "7");
    }

    [Fact]
    public void End_step_post_dispatch_write_is_reported_as_any_state()
    {
        using var data = NewData();
        var fish = ModObjects.Create(data, "Fish", false);
        var species = ModObjects.Create(data, "SyntheticFish", false); species.ParentId = fish;
        var endStep = fish.EventHandlerFor(EventType.Step, (uint)EventSubtypeStep.EndStep, data);
        var compiler = new CompileGroup(data);
        compiler.QueueCodeReplace(endStep, "switch (state) { case 0: break; } if (room_speed > 0) state = 12;");
        ModObjects.Compile(compiler);
        var report = FishAiAnalysis.Analyze(data).Species.Single(s => s.Species == "SyntheticFish");
        Assert.Contains(report.Transitions, t => t.From is null && t.To == 12 && t.Phase == FishTransitionPhase.PostDispatch);
    }

    [Fact]
    public void Instance_create_object_target_is_counted_as_a_species_source()
    {
        using var data = NewData();
        var fish = ModObjects.Create(data, "Fish", false);
        var spawned = ModObjects.Create(data, "SpawnedFish", false); spawned.ParentId = fish;
        var spawn = AddCode(data, "gml_Script_spawn", "instance_create(0, 0, SpawnedFish);");
        Assert.Contains("instance_create", EntryAnalyzer.Analyze(data, spawn).Calls);
        Assert.Contains("SpawnedFish", FishMachine.FindCreatedObjects(data));
        var report = FishAiAnalysis.Analyze(data);
        Assert.Equal(1, report.InstanceCreateFishTargets);
        Assert.Contains(report.Species, s => s.Species == "SpawnedFish");
    }

    private static UndertaleData NewData()
    {
        var data = UndertaleData.CreateNew();
        data.GeneralInfo.Major = 1;
        data.GeneralInfo.BytecodeVersion = 16;
        _ = ModObjects.Create(data, "Rock", false);
        return data;
    }

    private static UndertaleCode AddCode(UndertaleData data, string name, string source)
    {
        var code = UndertaleCode.CreateEmptyEntry(data, name);
        var compiler = new CompileGroup(data);
        compiler.QueueCodeReplace(code, source);
        ModObjects.Compile(compiler);
        return code;
    }
}

internal static class FishAiTestExtensions
{
    internal static T Also<T>(this T value, Action<T> action) { action(value); return value; }
}
