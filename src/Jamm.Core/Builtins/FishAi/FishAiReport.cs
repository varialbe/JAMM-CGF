using System.Text;
using System.Text.Encodings.Web;
using System.Text.Json;

namespace Jamm.ModMaker;

/// <summary>Pure deterministic renderers for Fish AI reports.</summary>
internal static class FishAiReportRenderer
{
    internal static string Json(FishAiReport report) => System.Text.Json.JsonSerializer.Serialize(report,
        new JsonSerializerOptions { WriteIndented = true, Encoder = JavaScriptEncoder.UnsafeRelaxedJsonEscaping }) + "\n";

    internal static string Markdown(FishAiReport report)
    {
        var b = new StringBuilder();
        b.AppendLine("# Fish AI analysis").AppendLine().AppendLine($"Entries analyzed: {report.EntriesAnalyzed}; unknown entries: {report.UnknownEntries}.")
            .AppendLine($"Species sources: {report.RoomPlacedFishObjects} room-placed objects, {report.InstanceCreateFishTargets} instance_create targets, {report.LeafFishObjects} leaf objects.");
        if (report.ArchiveSummary is { } summary)
        {
            b.AppendLine().AppendLine("## Archive summary").AppendLine()
                .AppendLine($"Species with structurally similar state groups: {summary.SpeciesWithStructuralGroups}; proven dead dispatch arms: {summary.ProvenDeadArms}.")
                .AppendLine("Dead-arm reachability is conservative: unknown external writers make every dispatch state reachable.")
                .AppendLine("### Top query sites by species");
            foreach (string query in summary.TopQuerySites) b.AppendLine($"- {query}");
            b.AppendLine().AppendLine("### Mechanical recommendations");
            foreach (var item in summary.RecommendationCounts) b.AppendLine($"- {item.Key}: {item.Value}");
            if (summary.RecommendationExamples is not null)
                foreach (var (rule, examples) in summary.RecommendationExamples.OrderBy(x => x.Key, StringComparer.Ordinal))
                    b.AppendLine($"- {rule} examples: {string.Join(", ", examples)}");
            if (summary.Recommendations is { Count: > 0 })
            {
                b.AppendLine().AppendLine("### Archive-wide deduplicated recommendations");
                foreach (var recommendation in summary.Recommendations)
                    b.AppendLine($"- [{recommendation.Rule}] `{recommendation.Entry}` / {recommendation.Function} → {recommendation.Target}: {recommendation.Evidence}");
            }
        }
        var common = report.Species.SelectMany(s => s.Transitions.DistinctBy(Key).Select(t => (s.Species, Transition: t)))
            .GroupBy(x => Key(x.Transition)).Where(g => g.Select(x => x.Species).Distinct(StringComparer.Ordinal).Count() > 1)
            .OrderBy(g => g.Key, StringComparer.Ordinal).ToDictionary(g => g.Key, g => g.First().Transition, StringComparer.Ordinal);
        var sharedAccesses = report.Species.SelectMany(s => (s.ExternalReaders ?? []).Concat(s.ExternalWriters ?? []).DistinctBy(AccessKey)
                .Select(a => (s.Species, Access: a)))
            .GroupBy(x => AccessKey(x.Access)).Where(g => g.Select(x => x.Species).Distinct(StringComparer.Ordinal).Count() > 1)
            .OrderBy(g => g.Key, StringComparer.Ordinal).ToDictionary(g => g.Key, g => g.First().Access, StringComparer.Ordinal);
        var sharedDiagnostics = report.Species.SelectMany(s => s.Diagnostics.DistinctBy(DiagnosticKey).Select(d => (s.Species, Diagnostic: d)))
            .GroupBy(x => DiagnosticKey(x.Diagnostic)).Where(g => g.Select(x => x.Species).Distinct(StringComparer.Ordinal).Count() > 1)
            .OrderBy(g => g.Key, StringComparer.Ordinal).ToDictionary(g => g.Key, g => g.First().Diagnostic, StringComparer.Ordinal);
        if (common.Count > 0)
        {
            b.AppendLine().AppendLine("## Common Fish transitions").AppendLine();
            foreach (var t in common.Values) AppendTransition(b, t);
        }
        if (sharedAccesses.Count > 0)
        {
            b.AppendLine().AppendLine("## Common external state accesses").AppendLine();
            foreach (var a in sharedAccesses.Values) AppendAccess(b, a);
        }
        if (sharedDiagnostics.Count > 0)
        {
            b.AppendLine().AppendLine("## Common diagnostics").AppendLine();
            foreach (var d in sharedDiagnostics.Values) AppendDiagnostic(b, d);
        }
        foreach (var s in report.Species)
        {
            b.AppendLine().AppendLine($"## {s.Species}").AppendLine().AppendLine($"Tier: {s.Tier}; Fish Sleep: {(s.FishSleepEligible ? "eligible" : "not eligible")} ({s.FishSleepReason}).")
                .AppendLine($"Inheritance: {string.Join(" → ", s.InheritanceChain)}.").AppendLine($"Initial: {s.InitialState}.").AppendLine().AppendLine("### Dispatch").AppendLine();
            foreach (var arm in s.Dispatch) b.AppendLine($"- State {arm.State}: `{arm.Handler}`");
            b.AppendLine().AppendLine($"Reachable: {string.Join(", ", s.ReachableStates)}. Dead dispatch arms: {string.Join(", ", s.DeadDispatchStates)}.")
                .AppendLine().AppendLine("### Transitions").AppendLine();
            foreach (var t in s.Transitions.Where(t => !common.ContainsKey(Key(t)))) AppendTransition(b, t);
            if (s.Transitions.Any(t => common.ContainsKey(Key(t)))) b.AppendLine("- Common Fish transitions apply.");
            b.AppendLine().AppendLine($"External state readers: {s.ExternalReaderCount}; writers: {s.ExternalWriterCount} (up to 20 shown).");
            foreach (var a in (s.ExternalReaders ?? []).Concat(s.ExternalWriters ?? []).Where(a => !sharedAccesses.ContainsKey(AccessKey(a)))) AppendAccess(b, a);
            if ((s.ExternalReaders ?? []).Concat(s.ExternalWriters ?? []).Any(a => sharedAccesses.ContainsKey(AccessKey(a)))) b.AppendLine("- Common external state accesses apply.");
            b.AppendLine().AppendLine($"Queries: {s.Queries.Count}; RNG calls: {string.Join(", ", s.RngCalls)}.").AppendLine().AppendLine("### Recommendations").AppendLine();
            if (s.Recommendations.Count == 0) b.AppendLine("- No mechanically derived recommendations.");
            else
            {
                foreach (string rec in s.Recommendations) b.AppendLine($"- {rec}");
                if (s.SwitchOrder is { Count: > 0 }) b.AppendLine($"- [SW] dispatch case order: {string.Join(" → ", s.SwitchOrder)}");
                if (s.EquivalentHandlers is { Count: > 0 }) b.AppendLine($"- [EQH] equivalent handlers: {string.Join("; ", s.EquivalentHandlers)}");
            }
            var localDiagnostics = s.Diagnostics.Where(d => !sharedDiagnostics.ContainsKey(DiagnosticKey(d))).ToArray();
            if (localDiagnostics.Length > 0 || s.Diagnostics.Any(d => sharedDiagnostics.ContainsKey(DiagnosticKey(d))))
            {
                b.AppendLine().AppendLine("### Diagnostics").AppendLine();
                if (s.Diagnostics.Any(d => sharedDiagnostics.ContainsKey(DiagnosticKey(d)))) b.AppendLine("- Common diagnostics apply.");
                foreach (var d in localDiagnostics) AppendDiagnostic(b, d);
            }
        }
        return b.ToString();
    }

    private static string Key(Transition t) => $"{t.From}|{t.To}|{t.Entry}|{t.Guard}|{t.Phase}|{t.IsExternal}";
    private static string AccessKey(StateAccess a) => $"{a.Entry}|{a.Location.Receiver}|{a.Location.Target}|{a.IsWrite}|{a.Value}|{a.Context}";
    private static string DiagnosticKey(FishAiDiagnostic d) => $"{d.Code}|{d.Entry}|{d.Message}";
    private static void AppendAccess(StringBuilder b, StateAccess a) => b.AppendLine($"- {(a.IsWrite ? "Write " + (a.Value ?? "?") : "Read")} state ({a.Location.Receiver}) in `{a.Entry}`");
    private static void AppendDiagnostic(StringBuilder b, FishAiDiagnostic d) => b.AppendLine($"- `{d.Code}` {d.Entry}: {d.Message}");
    private static void AppendTransition(StringBuilder b, Transition t) => b.AppendLine($"- {t.From?.ToString() ?? "AnyState"} → {t.To?.ToString() ?? "?"} ({t.Phase}, `{t.Entry}`) {t.Guard}");

    internal static string Dot(FishSpeciesReport species)
    {
        var b = new StringBuilder("digraph fish_ai {\n  rankdir=LR;\n");
        foreach (int state in species.Dispatch.Select(x => x.State).Concat(species.Transitions.Where(t => t.To.HasValue).Select(t => t.To!.Value)).Distinct().Order())
            b.Append("  \"s-").Append(state).Append("\" [label=\"").Append(state).AppendLine("\"];");
        foreach (var t in species.Transitions)
        {
            string from = t.From is int f ? "\"s-" + f + "\"" : "\"unknown\""; string to = t.To is int n ? "\"s-" + n + "\"" : "\"unknown\"";
            if (t.From is null) b.AppendLine("  \"unknown\" [label=\"Unknown / AnyState\",shape=diamond];");
            string label = (t.Guard + " " + t.Phase).Trim();
            if (label.Length > 80) label = label[..77] + "...";
            b.Append("  ").Append(from).Append(" -> ").Append(to).Append(" [style=").Append(t.IsExternal ? "dashed" : "solid").Append(",label=\"").Append(Escape(label)).AppendLine("\"];");
        }
        return b.AppendLine("}").ToString();
    }
    private static string Escape(string value) => value.Replace("\\", "\\\\", StringComparison.Ordinal).Replace("\"", "\\\"", StringComparison.Ordinal).Replace("\n", " ", StringComparison.Ordinal);
}
