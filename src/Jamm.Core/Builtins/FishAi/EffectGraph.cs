namespace Jamm.ModMaker;

/// <summary>Resolves direct script calls into conservative transitive entry summaries.</summary>
internal sealed class EffectGraph
{
    private readonly Dictionary<string, EntryEffects> summaries;
    private readonly Dictionary<string, string> scripts;
    internal IReadOnlyCollection<EntryEffects> Entries => summaries.Values;

    internal EffectGraph(IEnumerable<EntryEffects> entries, IEnumerable<KeyValuePair<string, string>> scriptEntries)
    {
        summaries = entries.ToDictionary(e => e.Entry, StringComparer.Ordinal);
        scripts = scriptEntries.ToDictionary(p => p.Key, p => p.Value, StringComparer.Ordinal);
    }

    internal EntryEffects Summary(string entry) => Summary(entry, null, null);

    internal EntryEffects Summary(string entry, FishReceiverKind? selfReceiver, string? selfTarget)
    {
        if (!summaries.TryGetValue(entry, out var direct))
            return new(entry, [], [], [], [], [], [], false, true, [new("FSM001", entry, "Entry summary is unavailable.")]);
        var reads = direct.Reads.ToHashSet(); var writes = direct.Writes.ToHashSet();
        var calls = new HashSet<string>(direct.Calls, StringComparer.Ordinal);
        var queries = direct.Queries.ToList(); var states = direct.StateAccesses.ToList(); var rng = direct.RngCalls.ToList();
        var diagnostics = direct.Diagnostics.ToList(); var external = direct.HasExternal; var unknown = direct.HasUnknown;
        var cseSites = (direct.CseSites ?? []).ToList();
        var queue = new Queue<string>(direct.Calls);
        var visited = new HashSet<string>(StringComparer.Ordinal);
        while (queue.TryDequeue(out string? call))
        {
            string key = call.StartsWith("gml_Script_", StringComparison.Ordinal) ? call : "gml_Script_" + call;
            if (!visited.Add(key)) continue;
            if (!scripts.TryGetValue(key, out string? target) || !summaries.TryGetValue(target, out var child)) continue;
            var site = direct.ScriptCallSites?.FirstOrDefault(s => s.Function == call);
            Location Map(Location location) => site is not null && location.Receiver == FishReceiverKind.SelfInstance
                ? location with { Receiver = site.Receiver, Target = site.Target } : location;
            reads.UnionWith(child.Reads.Select(Map)); writes.UnionWith(child.Writes.Select(Map)); queries.AddRange(child.Queries);
            cseSites.AddRange(child.CseSites ?? []);
            states.AddRange(child.StateAccesses.Select(a => a with { Location = Map(a.Location) })); rng.AddRange(child.RngCalls); diagnostics.AddRange(child.Diagnostics);
            external |= child.HasExternal; unknown |= child.HasUnknown;
            foreach (string nested in child.Calls) if (calls.Add(nested)) queue.Enqueue(nested);
        }
        Location Substitute(Location location) => selfReceiver is not null && location.Receiver == FishReceiverKind.SelfInstance
            ? location with { Receiver = selfReceiver.Value, Target = selfTarget } : location;
        var mappedReads = reads.Select(Substitute).OrderBy(x => x.Field, StringComparer.Ordinal).ToArray();
        var mappedWrites = writes.Select(Substitute).OrderBy(x => x.Field, StringComparer.Ordinal).ToArray();
        var mappedStates = states.Select(s => s with { Location = Substitute(s.Location) }).ToArray();
        return direct with { Reads = mappedReads, Writes = mappedWrites,
            Queries = queries, StateAccesses = mappedStates, RngCalls = rng, HasExternal = external, HasUnknown = unknown, Diagnostics = diagnostics.Distinct().ToArray(),
            CseSites = cseSites };
    }
}
