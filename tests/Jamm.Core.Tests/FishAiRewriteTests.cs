using Jamm.ModMaker;
using UndertaleModLib;
using UndertaleModLib.Compiler;
using UndertaleModLib.Models;
using Xunit.Abstractions;

namespace Jamm.Core.Tests;

public sealed class FishAiRewriteTests
{
    private readonly ITestOutputHelper output;
    public FishAiRewriteTests(ITestOutputHelper output) => this.output = output;
    [Fact] public void Cheap_terms_move_before_query() { var (t,d)=Run("if (collision_point(x,y,Rock,false,true) && state == 0) state = 1;",F((0,1)),true); Assert.Contains("state == 0 && collision_point",t+" | "+string.Join(" ",d)); Assert.Contains("cheap-first applied",string.Join(" ",d)); }
    [Fact] public void Cheap_call_rejects_reordering() { var (_,d)=Run("if (collision_point(x,y,Rock,false,true) && helper() == 0) state = 1;",F((0,1)),true); Assert.Contains(d,x=>x.Contains("skipped")); }
    [Fact] public void Rng_argument_rejects_reordering() { var (_,d)=Run("if (collision_point(random(2),y,Rock,false,true) && state == 0) state = 1;",F((0,1)),true); Assert.Contains(d,x=>x.Contains("skipped")); }
    [Fact] public void Undefined_variable_rejects_reordering() { var (_,d)=Run("if (collision_point(x,y,Rock,false,true) && unknown_field == 0) state = 1;",F((0,1)),true); Assert.Contains(d,x=>x.Contains("skipped")); }
    [Fact] public void Cheap_order_is_stable() { var (t,_)=Run("if (collision_point(x,y,Rock,false,true) && state == 0 && state == 1) state = 2;",F((0,1)),true); Assert.Contains("state == 0 && state == 1 && collision_point",t); }
    [Fact] public void Redundant_inequality_is_removed() { var (t,d)=Run("if (collision_point(x,y,Rock,false,true) && (state == 0 || state == 1) && state != 12) state = 2;",F((0,1)),true); Assert.DoesNotContain("state != 12",t); Assert.Contains(d,x=>x.Contains("redundant condition removed")); }
    [Fact] public void Relevant_inequality_is_kept() { var (t,_)=Run("if (collision_point(x,y,Rock,false,true) && (state == 0 || state == 1) && state != 1) state = 2;",F((0,1)),true); Assert.Contains("state != 1",t); }
    [Fact] public void Switch_orders_by_frequency() { var (t,d)=Run("switch (state) { case 1: a=1; break; case 0: a=0; break; }",F((0,.9),(1,.1)),false); Assert.True(t.IndexOf("case 0",StringComparison.Ordinal)<t.IndexOf("case 1",StringComparison.Ordinal)); Assert.Contains(d,x=>x.Contains("SW applied")); }
    [Fact] public void Default_state_frequencies_order_listed_states_before_stable_unlisted_states()
    {
        Assert.Equal(new Dictionary<int, double> { [12] = .787, [0] = .132, [2] = .057, [7] = .015, [9] = .0095, [11] = .0005 }, FishAiRewrites.DefaultStateFrequencies);
        var (text, decisions) = Run("switch (state) { case 101: break; case 9: break; case 0: break; case 100: break; case 11: break; case 12: break; case 7: break; case 2: break; }", FishAiRewrites.DefaultStateFrequencies, false);
        var ordered = System.Text.RegularExpressions.Regex.Matches(text, @"\bcase\s+(-?\d+)\s*:").Cast<System.Text.RegularExpressions.Match>().Select(m => int.Parse(m.Groups[1].Value));
        Assert.Equal(new[] { 12, 0, 2, 7, 9, 11, 101, 100 }, ordered);
        Assert.Contains(decisions, x => x.Contains("SW applied"));
    }
    [Fact] public void Switch_fallthrough_skips() { var (_,d)=Run("switch (state) { case 1: a=1; case 0: break; }",F((0,1),(1,.1)),false); Assert.Contains(d,x=>x.Contains("fallthrough")); }
    [Fact] public void Switch_default_skips() { var (_,d)=Run("switch (state) { case 1: break; default: break; }",F((1,1)),false); Assert.Contains(d,x=>x.Contains("default")); }
    [Fact] public void Switch_duplicate_label_skips() { var (_,d)=Run("switch (state) { case 1: break; case 1: break; }",F((1,1)),false); Assert.Contains(d,x=>x.Contains("duplicate")); }
    [Fact] public void Switch_nonconstant_label_skips() { var (_,d)=Run("switch (state) { case state: break; case 1: break; }",F((1,1)),false); Assert.Contains(d,x=>x.Contains("non-constant")); }
    [Fact] public void Switch_ties_retain_order() { var (t,d)=Run("switch (state) { case 1: break; case 0: break; }",F((1,1),(0,1)),false); Assert.True(t.IndexOf("case 1",StringComparison.Ordinal)<t.IndexOf("case 0",StringComparison.Ordinal)); Assert.Contains(d,x=>x.Contains("already optimal")); }
    [Fact] public void Null_frequencies_skip_switch() { var (_,d)=Run("switch (state) { case 1: break; case 0: break; }",null,false); Assert.Contains(d,x=>x.Contains("StateFrequencies is null")); }
    [Fact] public void Rewrite_is_idempotent() { var d=NewData(); var c=Add(d,"if (collision_point(x,y,Rock,false,true) && state == 0) state = 1;"); var opt=new FishAiRewriteOptions(false,true,false); FishAiRewrites.Apply(d,[],opt); var one=ModObjects.Decompile(d,c); FishAiRewrites.Apply(d,[],opt); Assert.Equal(one,ModObjects.Decompile(d,c)); }
    [Fact] public void Rewrite_compiles_and_decompiles() { var (t,_)=Run("if (collision_point(x,y,Rock,false,true) && state == 0) state = 1;",F((0,1)),true); Assert.Contains("state == 0 && collision_point",t); }
    [Fact] public void Non_fish_collision_condition_is_not_rewritten()
    {
        var data = NewData(); var obj = ModObjects.Create(data, "OtherObject", false);
        var code = obj.EventHandlerFor(EventType.Step, (uint)EventSubtypeStep.BeginStep, data);
        var compiler = new CompileGroup(data); compiler.QueueCodeReplace(code, "if (collision_point(x,y,Rock,false,true) && state == 0) state = 1;"); ModObjects.Compile(compiler);
        string before = ModObjects.Decompile(data, code);
        var result = FishAiRewrites.Apply(data, new FishAiRewriteOptions(StateFrequencies: null));
        Assert.Equal(before, ModObjects.Decompile(data, code));
        Assert.DoesNotContain(result.Decisions, x => x.Contains("OtherObject", StringComparison.Ordinal));
    }
    [Fact] public void Optional_all7_and_pub5_archives_report_real_candidates()
    {
        string? all7=Environment.GetEnvironmentVariable("JAMM_FSM_ALL7"), pub5=Environment.GetEnvironmentVariable("JAMM_FSM_PUB5");
        if (string.IsNullOrWhiteSpace(all7) || string.IsNullOrWhiteSpace(pub5) || !File.Exists(all7) || !File.Exists(pub5)) return;
        var freq=F((0,.6),(12,.2),(2,.1),(9,.05),(1,.02),(13,.01));
        foreach (string path in new[]{all7,pub5})
        {
            using var stream=File.OpenRead(path); using var data=UndertaleIO.Read(stream);
            var decisions=FishAiRewrites.Apply(data,[],new(true,true,true,freq));
            foreach (string decision in decisions) output.WriteLine(Path.GetFileName(path)+": "+decision);
            Assert.Contains(decisions,x=>x.Contains("fish_check_trawler",StringComparison.Ordinal));
            Assert.Contains(decisions,x=>x.Contains("Fish_Step_2",StringComparison.Ordinal) && x.Contains("cheap-first applied",StringComparison.Ordinal));
            Assert.Contains(decisions,x=>x.Contains("Fish_Step_2",StringComparison.Ordinal) && x.Contains("SW applied",StringComparison.Ordinal));
            string fish=ModObjects.Decompile(data,data.Code.ByName("gml_Object_Fish_Step_2")!);
            output.WriteLine(Path.GetFileName(path)+" Fish End Step cases: "+string.Join(", ",System.Text.RegularExpressions.Regex.Matches(fish,@"\bcase\s+(-?\d+)\s*:").Cast<System.Text.RegularExpressions.Match>().Select(m=>m.Groups[1].Value)));
            var fishLines=fish.Split('\n');
            for(int i=0;i<fishLines.Length;i++) if(fishLines[i].Contains("collision_point",StringComparison.Ordinal)) output.WriteLine(Path.GetFileName(path)+" CaveRockBig: "+string.Join(" ",fishLines.Skip(Math.Max(0,i-1)).Take(4).Select(x=>x.Trim())));
            foreach (string line in fishLines.Where(x=>x.Contains("fish_check_trawler();",StringComparison.Ordinal))) output.WriteLine(Path.GetFileName(path)+" trawler: "+line.Trim());
        }
    }

    private static IReadOnlyDictionary<int,double> F(params (int,double)[] xs) => xs.ToDictionary(x=>x.Item1,x=>x.Item2);
    private static (string,IReadOnlyList<string>) Run(string s,IReadOnlyDictionary<int,double>? f,bool cheap) { var d=NewData(); var helper=UndertaleCode.CreateEmptyEntry(d,"gml_Script_helper"); var hg=new CompileGroup(d); hg.QueueCodeReplace(helper,"return 0;"); ModObjects.Compile(hg); d.Scripts.Add(new UndertaleScript { Name=d.Strings.MakeString("helper"), Code=helper }); var c=Add(d,s); var decisions=FishAiRewrites.Apply(d,[],new(false,cheap,true,f)); return (ModObjects.Decompile(d,c),decisions); }
    private static UndertaleData NewData() { var d=UndertaleData.CreateNew(); d.GeneralInfo.Major=1; d.GeneralInfo.BytecodeVersion=16; _=ModObjects.Create(d,"Rock",false); _=ModObjects.Create(d,"Fish",false); return d; }
    private static UndertaleCode Add(UndertaleData d,string s) { var c=d.GameObjects.ByName("Fish")!.EventHandlerFor(EventType.Step,(uint)EventSubtypeStep.EndStep,d); var g=new CompileGroup(d); g.QueueCodeReplace(c,s); ModObjects.Compile(g); return c; }
}
