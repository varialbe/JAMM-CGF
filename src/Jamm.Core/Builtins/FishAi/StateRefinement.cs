namespace Jamm.ModMaker;

/// <summary>One ordered observable effect in a dispatch handler.</summary>
internal sealed record StateEffectSignature(string Kind, string Detail);

/// <summary>One guarded edge used by structural state refinement.</summary>
internal sealed record StateSuccessorSignature(string Guard, int Successor);

/// <summary>Inputs needed to compare two dispatch states without changing the machine.</summary>
internal sealed record StateRefinementInput(int State, string HandlerIdentity,
    IReadOnlyList<StateEffectSignature> Effects, IReadOnlyList<StateSuccessorSignature> Successors);

/// <summary>Computes reachability and diagnostic state partitions.</summary>
internal static class StateRefinement
{
    internal static IReadOnlyList<int> Reachable(IEnumerable<int> initial, IEnumerable<Transition> transitions, IEnumerable<int> dispatch)
    {
        var edges = transitions.Where(t => t.From.HasValue && t.To.HasValue).GroupBy(t => t.From!.Value)
            .ToDictionary(g => g.Key, g => g.Select(t => t.To!.Value).Distinct().ToArray());
        var seen = initial.ToHashSet();
        var queue = new Queue<int>(seen);
        while (queue.TryDequeue(out int current))
            if (edges.TryGetValue(current, out var next)) foreach (int state in next) if (seen.Add(state)) queue.Enqueue(state);
        return seen.Order().ToArray();
    }

    /// <summary>State values remain distinct because the value itself is observable.</summary>
    internal static IReadOnlyList<IReadOnlyList<int>> Observable(IEnumerable<int> states) => states.Distinct().Order().Select(s => (IReadOnlyList<int>)new[] { s }).ToArray();

    internal static IReadOnlyList<IReadOnlyList<int>> Structural(IEnumerable<DispatchArm> arms)
        => Structural(arms, a => a.Handler);

    internal static IReadOnlyList<IReadOnlyList<int>> Structural(IEnumerable<DispatchArm> arms, Func<DispatchArm, string> signature)
        => arms.GroupBy(signature, StringComparer.Ordinal).Where(g => g.Count() > 1).OrderBy(g => g.Key, StringComparer.Ordinal)
            .Select(g => (IReadOnlyList<int>)g.Select(a => a.State).Order().ToArray()).ToArray();

    /// <summary>
    /// Iteratively refines Moore partitions by guarded successor blocks. Fish dispatch tables
    /// have at most about twenty states, so this simple stable iteration is clearer than Hopcroft's
    /// worklist implementation and is inexpensive at this scale.
    /// </summary>
    internal static IReadOnlyList<IReadOnlyList<int>> Structural(IEnumerable<StateRefinementInput> inputs)
    {
        var states = inputs.OrderBy(s => s.State).ToArray();
        if (states.Length == 0) return [];
        var blocks = AssignBlocks(states, s => s.HandlerIdentity + "\u001f" + string.Join("\u001e", s.Effects.Select(e => e.Kind + "\u001d" + e.Detail)));
        while (true)
        {
            var next = AssignBlocks(states, s =>
            {
                string baseKey = s.HandlerIdentity + "\u001f" + string.Join("\u001e", s.Effects.Select(e => e.Kind + "\u001d" + e.Detail));
                string edges = string.Join("\u001e", s.Successors.Select(e => e.Guard + "\u001d" +
                    (blocks.TryGetValue(e.Successor, out int block) ? block.ToString(System.Globalization.CultureInfo.InvariantCulture) : "missing"))
                    .Order(StringComparer.Ordinal));
                return baseKey + "\u001c" + edges;
            });
            bool samePartition = states.All(a => states.All(b =>
                (blocks[a.State] == blocks[b.State]) == (next[a.State] == next[b.State])));
            if (samePartition) break;
            blocks = next;
        }
        return states.GroupBy(s => blocks[s.State]).Where(g => g.Count() > 1).OrderBy(g => g.Min(s => s.State))
            .Select(g => (IReadOnlyList<int>)g.Select(s => s.State).Order().ToArray()).ToArray();
    }

    private static Dictionary<int, int> AssignBlocks(IEnumerable<StateRefinementInput> states, Func<StateRefinementInput, string> key)
    {
        var keys = states.Select(s => (s.State, Key: key(s))).ToArray();
        var ids = keys.Select(x => x.Key).Distinct(StringComparer.Ordinal).Order(StringComparer.Ordinal)
            .Select((value, index) => (value, index)).ToDictionary(x => x.value, x => x.index, StringComparer.Ordinal);
        return keys.ToDictionary(x => x.State, x => ids[x.Key]);
    }
}
