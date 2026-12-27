using UndertaleModLib;

namespace Jamm.ModMaker;

/// <summary>Read-only Fish AI analysis entry point.</summary>
public static class FishAiAnalysis
{
    /// <summary>Analyzes fish state machines and their effects without changing <paramref name="data"/>.</summary>
    public static FishAiReport Analyze(UndertaleData data, FishAiAnalysisOptions? options = null, CancellationToken ct = default)
    {
        ArgumentNullException.ThrowIfNull(data);
        var direct = new List<EntryEffects>();
        foreach (var code in data.Code.OrderBy(c => c.Name.Content, StringComparer.Ordinal))
        {
            ct.ThrowIfCancellationRequested();
            if (code.ParentEntry is not null) continue;
            direct.Add(EntryAnalyzer.Analyze(data, code));
        }
        var scripts = data.Scripts.Select(s => new KeyValuePair<string, string>(s.Code.Name.Content, s.Code.Name.Content));
        var graph = new EffectGraph(direct, scripts);
        var species = FishMachine.Analyze(data, graph, options?.Species);
        int unknown = direct.Count(e => e.HasUnknown);
        var fishRoot = data.GameObjects.ByName("Fish");
        bool IsFish(UndertaleModLib.Models.UndertaleGameObject o)
        {
            for (var current = o; current is not null; current = current.ParentId) if (current == fishRoot) return true;
            return false;
        }
        var roomPlaced = data.Rooms.SelectMany(r => r.GameObjects).Where(i => i.ObjectDefinition is not null && IsFish(i.ObjectDefinition)).Select(i => i.ObjectDefinition!.Name.Content).Distinct(StringComparer.Ordinal).Count();
        var createTargets = FishMachine.FindCreatedObjects(data).Count(n => data.GameObjects.ByName(n) is { } o && IsFish(o));
        UndertaleModLib.Models.UndertaleGameObject[] fishObjects = fishRoot is null ? [] : data.GameObjects.Where(IsFish).ToArray();
        var leaves = fishObjects.Count(o => !fishObjects.Any(child => child.ParentId == o));
        var topQueries = species.SelectMany(s => s.Queries.Select(q => (s.Species, q.Function, q.TargetText)))
            .GroupBy(q => (q.Function, q.TargetText)).Select(g => (g.Key.Function, g.Key.TargetText, Species: g.Select(x => x.Species).Distinct(StringComparer.Ordinal).Count()))
            .OrderByDescending(x => x.Species).ThenBy(x => x.Function, StringComparer.Ordinal).ThenBy(x => x.TargetText, StringComparer.Ordinal).Take(20)
            .Select(x => $"{x.Function} → {x.TargetText}: {x.Species} species").ToArray();
        var archiveRecs = species.SelectMany(s => s.RecommendationDetails ?? []).DistinctBy(r => (r.Rule, r.Entry, r.Function, r.Target)).ToArray();
        var recCounts = archiveRecs.GroupBy(r => r.Rule).OrderBy(g => g.Key, StringComparer.Ordinal)
            .ToDictionary(g => g.Key, g => g.Count(), StringComparer.Ordinal);
        var recExamples = archiveRecs.GroupBy(r => r.Rule).OrderBy(g => g.Key, StringComparer.Ordinal)
            .ToDictionary(g => g.Key, g => (IReadOnlyList<string>)g.Select(r => r.Entry).Distinct(StringComparer.Ordinal).Take(5).ToArray(), StringComparer.Ordinal);
        foreach (string rule in new[] { "CSE", "GP", "SW", "SLEEP" })
        {
            recCounts.TryAdd(rule, 0);
            recExamples.TryAdd(rule, []);
        }
        var summary = new FishAiArchiveSummary(species.Count(s => s.StructuralPartitions.Count > 0), species.Sum(s => s.DeadDispatchStates.Count),
            ["Dead dispatch arms account for known initial states and indexed external writers; unknown external writers conservatively make all dispatch states reachable."], topQueries, recCounts, recExamples, archiveRecs);
        return new FishAiReport($"GMS {data.GeneralInfo.Major}.{data.GeneralInfo.Minor}.{data.GeneralInfo.Release}.{data.GeneralInfo.Build}, bytecode {data.GeneralInfo.BytecodeVersion}",
            direct.Count, unknown, species, direct.SelectMany(e => e.Diagnostics).Distinct().ToArray(), roomPlaced, createTargets, leaves, summary);
    }
}
