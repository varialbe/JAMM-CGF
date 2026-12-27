using Jamm.ModMaker;

namespace Jamm.Core.Tests;

/// <summary>Checks report rendering stability.</summary>
public sealed class FishAiReportTests
{
    [Fact]
    public void JsonMarkdownAndDotAreDeterministic()
    {
        FishSpeciesReport species = new("TestFish", "Other", false, "fixture", ["TestFish"], new Dictionary<string, string>(),
            [new(0, "Other:10")], [0], [], [], [], [], [], [], [[0]], [[0]]);
        var report = new FishAiReport("fixture", 0, 0, [species], []);
        Assert.Equal(report.ToJson(), report.ToJson());
        Assert.Equal(report.ToMarkdown(), report.ToMarkdown());
        Assert.Equal(report.ToDot("TestFish"), report.ToDot("TestFish"));
    }

    [Fact]
    public void ArchiveSummaryIsRenderedInMarkdownAndJson()
    {
        var summary = new FishAiArchiveSummary(2, 0, ["unknown writes make all arms reachable"], ["collision_point → Wall: 2 species"], new Dictionary<string, int> { ["CP"] = 3 });
        var report = new FishAiReport("fixture", 0, 0, [], [], ArchiveSummary: summary);
        Assert.Contains("Species with structurally similar state groups: 2", report.ToMarkdown());
        Assert.Contains("collision_point", report.ToMarkdown());
        Assert.Contains("\"SpeciesWithStructuralGroups\": 2", report.ToJson());
    }

    [Fact]
    public void SummaryRenderingIsStableAcrossEquivalentReports()
    {
        FishAiArchiveSummary Make() => new(1, 0, ["note"], ["query → Wall: 1 species"], new SortedDictionary<string, int> { ["CP"] = 1 });
        var a = new FishAiReport("fixture", 0, 0, [], [], ArchiveSummary: Make());
        var b = new FishAiReport("fixture", 0, 0, [], [], ArchiveSummary: Make());
        Assert.Equal(a.ToJson(), b.ToJson());
        Assert.Equal(a.ToMarkdown(), b.ToMarkdown());
    }

    [Fact] public void DotQuotesStateIds() => Assert.Contains("\"s-1\" [label=\"1\"]", DotWithState(1, "plain"));
    [Fact] public void DotEscapesQuotesInGuardLabels() => Assert.Contains("a \\\"b\\\"", DotWithState(1, "a \"b\""));
    [Fact] public void DotTruncatesLongGuardLabels()
    {
        string dot = DotWithState(1, new string('x', 120));
        Assert.Contains(new string('x', 77) + "...", dot);
        Assert.DoesNotContain(new string('x', 80), dot);
    }
    [Fact] public void DotQuotesUnknownNodeId() => Assert.Contains("\"unknown\" [label=", DotWithState(null, "unknown"));
    [Fact] public void RecommendationExamplesRenderEntryNames()
    {
        var summary = new FishAiArchiveSummary(0, 0, [], [], new Dictionary<string, int> { ["CP"] = 1 },
            new Dictionary<string, IReadOnlyList<string>> { ["CP"] = ["gml_Script_query"] });
        Assert.Contains("CP examples: gml_Script_query", new FishAiReport("fixture", 0, 0, [], [], ArchiveSummary: summary).ToMarkdown());
    }

    private static string DotWithState(int? state, string guard)
    {
        var species = new FishSpeciesReport("Fish \"A\"", "Other", false, "test", ["Fish"], new Dictionary<string, string>(),
            state.HasValue ? [new(state.Value, "handler")] : [], [], [], [new(null, state, guard, "entry", FishTransitionPhase.Dispatch)], [], [], [], [], [], [], InitialState: "unset");
        return new FishAiReport("fixture", 0, 0, [species], []).ToDot(species.Species);
    }
}
