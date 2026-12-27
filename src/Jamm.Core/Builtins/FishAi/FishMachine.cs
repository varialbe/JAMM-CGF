using UndertaleModLib;
using UndertaleModLib.Decompiler;
using UndertaleModLib.Models;
using Underanalyzer.Decompiler;
using Underanalyzer.Decompiler.AST;
using static Underanalyzer.IGMInstruction;

namespace Jamm.ModMaker;

/// <summary>Extracts fish dispatch arms from ASTs and assembles per-species reports.</summary>
internal static class FishMachine
{
    internal static IReadOnlyList<FishSpeciesReport> Analyze(UndertaleData data, EffectGraph graph, IReadOnlySet<string>? filter)
    {
        var root = data.GameObjects.ByName("Fish");
        if (root is null) return [];
        var sleep = FishSleep.AnalyzeEligibility(data).ToDictionary(x => x.ObjectName, StringComparer.Ordinal);
        var instantiated = data.Rooms.SelectMany(r => r.GameObjects).Where(i => i.ObjectDefinition is not null).Select(i => i.ObjectDefinition!.Name.Content).ToHashSet(StringComparer.Ordinal);
        var created = FindCreatedObjects(data);
        var fish = data.GameObjects.Where(o => Descends(o, root)).ToArray();
        var selected = fish.Where(o => o != root)
            .Where(o => instantiated.Contains(o.Name.Content) || created.Contains(o.Name.Content) || !fish.Any(child => child.ParentId == o));
        var result = new List<FishSpeciesReport>();
        foreach (var species in selected.OrderBy(o => o.Name.Content, StringComparer.Ordinal))
        {
            string name = species.Name.Content;
            if (filter is not null && !filter.Contains(name)) continue;
            var chain = Chain(species).ToArray();
            var handlers = new SortedDictionary<string, string>(StringComparer.Ordinal);
            foreach (var key in chain.SelectMany(o => o.Events.SelectMany((events, type) => events.Select(ev => (type, ev.EventSubtype))))
                .Distinct().OrderBy(x => x.type).ThenBy(x => x.EventSubtype))
            {
                string eventKey = EventKey((EventType)key.type, key.EventSubtype);
                if (handlers.ContainsKey(eventKey)) continue;
                var defining = chain.FirstOrDefault(o => HasEvent(o, key.type, key.EventSubtype));
                var code = defining?.Events[key.type].FirstOrDefault(e => e.EventSubtype == key.EventSubtype)?.Actions.FirstOrDefault(a => a.CodeId is not null)?.CodeId;
                if (code is null) continue;
                handlers[eventKey] = code.Name.Content;
            }
            var dispatch = new List<DispatchArm>();
            var sourceOrder = new List<DispatchArm>();
            string? step = handlers.GetValueOrDefault("Step:2");
            if (step is not null)
            {
                foreach (var ancestor in chain)
                {
                    if (!HasEvent(ancestor, (int)EventType.Step, (uint)EventSubtypeStep.EndStep)) continue;
                    var inheritedCode = ancestor.Events[(int)EventType.Step].First(e => e.EventSubtype == (uint)EventSubtypeStep.EndStep).Actions.FirstOrDefault(a => a.CodeId is not null)?.CodeId;
                    if (inheritedCode is null || data.Code.ByName(inheritedCode.Name.Content) is not { } stepCode) continue;
                    var found = ReadDispatch(data, stepCode).ToArray();
                    if (found.Length == 0) continue;
                    foreach (var (state, handler) in found) { dispatch.Add(new(state, handler)); sourceOrder.Add(new(state, handler)); }
                    break;
                }
            }

            var transitions = new List<Transition>();
            foreach (var arm in dispatch)
            {
                string? codeEntry = ResolveHandler(data, handlers, arm.Handler);
                if (codeEntry is null) continue;
                var summary = arm.Handler.StartsWith("Other:", StringComparison.Ordinal)
                    ? EffectiveEventSummary(data, graph, species, EventType.Other, uint.Parse(arm.Handler[6..], System.Globalization.CultureInfo.InvariantCulture))
                    : graph.Summary(codeEntry, FishReceiverKind.ObjectFamily, name);
                foreach (var access in summary.StateAccesses.Where(a => a.IsWrite && a.Location.Field == "state" && a.Location.Receiver is FishReceiverKind.SelfInstance or FishReceiverKind.ObjectFamily))
                    transitions.Add(new(arm.State, int.TryParse(access.Value, out int to) ? to : null, access.Context, access.Entry, FishTransitionPhase.Dispatch));
            }
            foreach (var pair in handlers)
            {
                if (pair.Key == "Step:2" || data.Code.ByName(pair.Value) is not { } code) continue;
                var summary = SummaryForEventKey(data, graph, species, pair.Key, code.Name.Content);
                foreach (var access in summary.StateAccesses.Where(a => a.IsWrite && a.Location.Field == "state"))
                    transitions.Add(new(null, int.TryParse(access.Value, out int to) ? to : null, access.Context, access.Entry, FishTransitionPhase.OtherEventHandler));
            }
            // End Step code surrounding the switch is an AnyState transition source. This
            // includes conditional writes after dispatch and writes reached through scripts.
            if (step is not null && data.Code.ByName(step) is { } effectiveStep)
            {
                var stepEffects = graph.Summary(effectiveStep.Name.Content, FishReceiverKind.ObjectFamily, name);
                foreach (var access in stepEffects.StateAccesses.Where(a => a.IsWrite && a.Location.Field == "state"
                    && a.Entry == effectiveStep.Name.Content && a.Location.Receiver is FishReceiverKind.SelfInstance or FishReceiverKind.ObjectFamily))
                    transitions.Add(new(null, int.TryParse(access.Value, out int to) ? to : null, access.Context, access.Entry, FishTransitionPhase.PostDispatch));
            }
            var createName = handlers.GetValueOrDefault("Create:0");
            var initial = createName is null ? [] : graph.Summary(createName, FishReceiverKind.ObjectFamily, name).StateAccesses.Where(a => a.IsWrite && a.Location.Field == "state").Select(a => int.TryParse(a.Value, out int n) ? (int?)n : null).Where(x => x.HasValue).Select(x => x!.Value).ToArray();
            bool createStateUnset = initial.Length == 0;
            var external = ExternalStateAccesses(data, graph, fish);
            var externalWriters = external.Where(a => a.IsWrite).ToArray();
            var externalReaders = external.Where(a => !a.IsWrite).ToArray();
            foreach (var write in externalWriters.Where(a => a.Value is not null))
                if (int.TryParse(write.Value, out int extState))
                {
                    transitions.Add(new(null, extState, write.Context, write.Entry, FishTransitionPhase.OtherEventHandler, true));
                    initial = initial.Append(extState).Distinct().ToArray();
                }
            if (externalWriters.Any(a => a.Value is null))
                initial = initial.Concat(dispatch.Select(d => d.State)).Distinct().ToArray();
            var observed = dispatch.Select(d => d.State).Concat(transitions.Where(t => t.To.HasValue).Select(t => t.To!.Value)).Distinct().Order().ToArray();
            var reachable = StateRefinement.Reachable(initial, transitions, dispatch.Select(d => d.State));
            var dead = dispatch.Select(d => d.State).Where(s => !reachable.Contains(s)).Order().ToArray();
            var effects = handlers.Select(pair => SummaryForEventKey(data, graph, species, pair.Key, pair.Value)).ToArray();
            transitions = transitions.DistinctBy(t => (t.From, t.To, t.Entry, t.Guard, t.Phase, t.IsExternal)).ToList();
            var queries = effects.SelectMany(e => e.Queries).OrderBy(q => q.Entry, StringComparer.Ordinal).ThenBy(q => q.Function, StringComparer.Ordinal).ToArray();
            var rng = effects.SelectMany(e => e.RngCalls).ToArray();
            var diagnostics = effects.SelectMany(e => e.Diagnostics).Distinct().ToList();
            int externalReaderCount = externalReaders.Length;
            if (externalReaderCount > 0 && observed.Length > 1)
                diagnostics.Add(new("FSM002", name, $"merge rejected: state value is externally observable ({externalReaderCount} external readers, e.g. {externalReaders[0].Entry})."));
            var decision = sleep.GetValueOrDefault(name);
            string[] standardTiers = ["FishSmall", "FishMedium", "FishLarge", "FishHuge"];
            var tier = chain.Select(o => o.Name.Content).FirstOrDefault(n => standardTiers.Contains(n, StringComparer.Ordinal)) ?? "Other";
            var cp = queries.Where(q => q.IsConstantObject && q.Function.StartsWith("collision_", StringComparison.OrdinalIgnoreCase))
                .DistinctBy(q => (q.Entry, q.Function, q.TargetText)).ToArray();
            var recommendationDetails = cp.Select(q => new FishAiRecommendation($"CP:{q.Entry}:{q.Function}:{q.TargetText}", "CP", q.Entry, q.Function, q.TargetText,
                "constant collision target is reachable from a fish dispatch handler")).ToArray();
            string[] recommendations = [];
            var cse = effects.SelectMany(e => e.CseSites ?? []).DistinctBy(c => (c.Entry, c.Function, c.Arguments)).ToArray();
            recommendationDetails = recommendationDetails.Concat(cse.Select(c => new FishAiRecommendation($"CSE:{c.Entry}:{c.Function}:{c.Arguments}", "CSE", c.Entry, c.Function, c.Arguments,
                $"identical query call occurs {c.Occurrences} times in one block without an intervening side-effect boundary"))).ToArray();
            var invokedFunctions = effects.SelectMany(e => e.Calls).ToHashSet(StringComparer.Ordinal);
            foreach (var script in graph.Entries.Where(e => e.HasLeadingPureReturnGuard && e.Entry.StartsWith("gml_Script_", StringComparison.Ordinal)))
            {
                string function = script.Entry["gml_Script_".Length..];
                var callSites = graph.Entries.Where(e => (e.DiscardedScriptCalls ?? []).Contains(function, StringComparer.Ordinal)).Select(e => e.Entry).Order(StringComparer.Ordinal).ToArray();
                if (invokedFunctions.Contains(function) && callSites.Length > 0)
                    recommendationDetails = recommendationDetails.Append(new FishAiRecommendation($"GP:{script.Entry}", "GP", script.Entry, function, "return value",
                        "leading pure guard returns a constant and at least one call site discards the result", callSites)).ToArray();
            }
            if (decision is { Covered: false, Reason: "custom Step event" })
            {
                foreach (var owner in chain)
                {
                    var stepEvent = owner.Events[(int)EventType.Step].FirstOrDefault(e => e.EventSubtype == (uint)EventSubtypeStep.BeginStep || e.EventSubtype == (uint)EventSubtypeStep.Step);
                    var stepCode = stepEvent?.Actions.FirstOrDefault(a => a.CodeId is not null)?.CodeId;
                    if (stepCode is null) continue;
                    var stepSummary = graph.Summary(stepCode.Name.Content, FishReceiverKind.ObjectFamily, name);
                    bool safe = IsSleepSafeSummary(stepSummary, name);
                    if (safe)
                    {
                        recommendationDetails = recommendationDetails.Append(new FishAiRecommendation($"SLEEP:{stepSummary.Entry}", "SLEEP", stepSummary.Entry, "Step", name,
                            "custom Step event has self-only writes and no query, RNG, lifecycle, external, event-dispatch, or unknown effects")).ToArray();
                        break;
                    }
                }
            }
            if (sourceOrder.Count > 1)
                recommendationDetails = recommendationDetails.Append(new FishAiRecommendation($"SW:{step}:{string.Join(',', sourceOrder.Select(a => a.State))}", "SW", step ?? "", "switch", "state",
                    "dispatch cases are tested in the listed source order; comparison index is one based")).ToArray();
            recommendations = recommendationDetails.Where(r => r.Rule != "CP")
                .Select(r => $"[{r.Rule}] {r.Entry}: {r.Evidence}{(r.CallSites is { Count: > 0 } ? " (discarded call sites: " + string.Join(", ", r.CallSites) + ")" : "")}")
                .Prepend(cp.Length == 0 ? "[CP] 0 candidates." : $"[CP] {cp.Length} candidates; top {Math.Min(3, cp.Length)}: " + string.Join("; ", cp.Take(3).Select(q => $"{q.Entry} {q.Function} → {q.TargetText}")))
                .ToArray();
            var equivalentHandlers = sourceOrder.Select(a => (a.State, Entry: ResolveHandler(data, handlers, a.Handler)))
                .Where(x => x.Entry is not null).GroupBy(x => x.Entry!, StringComparer.Ordinal).Where(g => g.Count() > 1)
                .Select(g => $"{g.Key}: states {string.Join(", ", g.Select(x => x.State).Order())}").ToArray();
            var switchOrder = sourceOrder.Select((a, i) => $"{a.State} (comparison {i + 1})").ToArray();
            result.Add(new(name, tier, decision?.Covered ?? false, decision?.Reason ?? "unclassified", chain.Select(o => o.Name.Content).ToArray(), handlers,
                dispatch.OrderBy(d => d.State).ToArray(), reachable, dead, transitions, queries, rng, recommendations, diagnostics,
                StateRefinement.Observable(dispatch.Select(d => d.State)), StructuralPartitions(dispatch, transitions, data, handlers, graph, name),
                createStateUnset
                    ? $"unset (first write: {externalWriters.FirstOrDefault()?.Entry ?? "none found"}; values: {string.Join(", ", initial.Distinct().Order())})"
                    : string.Join(", ", initial.Distinct().Order()),
                externalReaders.Take(20).ToArray(), externalWriters.Take(20).ToArray(), externalReaders.Length, externalWriters.Length,
                recommendationDetails, equivalentHandlers, switchOrder));
        }
        return result;
    }

    internal static bool IsSleepSafeSummary(EntryEffects summary, string species)
        => summary.Writes.All(w => (w.Receiver is FishReceiverKind.SelfInstance or FishReceiverKind.ObjectFamily) && (w.Target is null || w.Target == species))
            && summary.Queries.Count == 0 && summary.RngCalls.Count == 0 && !summary.HasExternal && !summary.HasUnknown
            && !summary.Calls.Any(c => c is "event_perform" or "event_user" or "event_inherited" or "action_inherited");

    internal static HashSet<string> FindCreatedObjects(UndertaleData data)
    {
        var result = new HashSet<string>(StringComparer.Ordinal);
        foreach (var code in data.Code.Where(c => c.ParentEntry is null))
        {
            try
            {
                var context = new DecompileContext(new GlobalDecompileContext(data), code, data.ToolInfo.DecompilerSettings);
                var ast = context.DecompileToAST();
                Walk(ast);
                void Walk(IBaseASTNode n)
                {
                    int targetIndex = n is FunctionCallNode call ? call.FunctionName switch
                    {
                        "instance_create" => 2,
                        "instance_create_depth" => 3,
                        "instance_create_layer" => 3,
                        _ => -1
                    } : -1;
                    if (n is FunctionCallNode f && targetIndex >= 0 && f.Arguments.Count > targetIndex)
                    {
                        string? targetName = ResolveObjectTarget(data, f.Arguments[targetIndex]);
                        if (targetName is null)
                        {
                            var printer = new ASTPrinter(context);
                            f.Arguments[targetIndex].Print(printer);
                            targetName = data.GameObjects.ByName(printer.OutputString.Trim())?.Name.Content;
                        }
                        if (targetName is not null) result.Add(targetName);
                    }
                    foreach (var child in Children(n)) Walk(child);
                }
            }
            catch { }
        }
        return result;
    }

    private static string? ResolveObjectTarget(UndertaleData data, IExpressionNode node)
    {
        if (node is AssetReferenceNode asset && asset.AssetType.ToString() == "Object")
            return data.GameObjects.ElementAtOrDefault(asset.AssetId)?.Name.Content;
        if (node is VariableNode variable && data.GameObjects.ByName(variable.Variable.Name.Content) is { } named)
            return named.Name.Content;
        int? id = node switch { Int16Node x => x.Value, Int32Node x => x.Value, Int64Node x when x.Value is >= 0 and <= int.MaxValue => (int)x.Value, _ => null };
        return id.HasValue ? data.GameObjects.ElementAtOrDefault(id.Value)?.Name.Content : null;
    }

    private static IEnumerable<IBaseASTNode> Children(IBaseASTNode n) => n switch
    {
        BlockNode x => x.Children,
        FunctionCallNode x => x.Arguments,
        AssignNode x => (x.Value is null ? new[] { x.Variable } : new[] { x.Variable, x.Value }),
        IfNode x => new IBaseASTNode[] { x.Condition, x.TrueBlock }.Concat(x.ElseBlock is null ? [] : new[] { x.ElseBlock }),
        WithLoopNode x => new IBaseASTNode[] { x.Target, x.Body },
        SwitchNode x => new IBaseASTNode[] { x.Expression, x.Body },
        SwitchCaseNode x => x.Expression is null ? [] : new[] { x.Expression },
        BinaryNode x => new IBaseASTNode[] { x.Left, x.Right },
        UnaryNode x => new[] { x.Value },
        ConditionalNode x => new IBaseASTNode[] { x.Condition, x.True, x.False },
        ShortCircuitNode x => x.Conditions,
        ForLoopNode x => (x.Initializer is null ? Array.Empty<IBaseASTNode>() : new IBaseASTNode[] { x.Initializer }).Concat(x.Condition is null ? [] : new IBaseASTNode[] { x.Condition }).Concat(x.Incrementor is null ? [] : new IBaseASTNode[] { x.Incrementor }).Append(x.Body),
        WhileLoopNode x => new IBaseASTNode[] { x.Condition, x.Body },
        RepeatLoopNode x => new IBaseASTNode[] { x.TimesToRepeat, x.Body },
        DoUntilLoopNode x => new IBaseASTNode[] { x.Body, x.Condition },
        ReturnNode x => x.Value is null ? [] : new[] { x.Value },
        VariableCallNode x => new IBaseASTNode[] { x.Function }.Concat(x.Instance is null ? [] : new[] { x.Instance }).Concat(x.Arguments),
        VariableNode x => new IBaseASTNode[] { x.Left }.Concat(x.ArrayIndices ?? []),
        _ => []
    };

    private static StateAccess[] ExternalStateAccesses(UndertaleData data, EffectGraph graph, IEnumerable<UndertaleGameObject> fish)
    {
        var fishNames = fish.Select(o => o.Name.Content).ToHashSet(StringComparer.Ordinal);
        var entries = data.GameObjects.SelectMany(o => o.Events.SelectMany(e => e.SelectMany(ev => ev.Actions.Where(a => a.CodeId is not null).Select(a => (Object: o, Code: a.CodeId!.Name.Content)))));
        var result = new List<StateAccess>();
        foreach (var (obj, code) in entries)
        {
            var effects = graph.Summary(code, FishReceiverKind.ObjectFamily, obj.Name.Content);
            foreach (var a in effects.StateAccesses.Where(a => a.Location.Field == "state"))
            {
                bool possibleFish = a.Location.Receiver switch
                {
                    FishReceiverKind.ObjectFamily => a.Location.Target is not null && fishNames.Contains(a.Location.Target),
                    FishReceiverKind.AnyInstance or FishReceiverKind.Other or FishReceiverKind.Instance => true,
                    _ => false
                };
                // A fish's own self/object-family access is part of its internal machine,
                // not an archive-external observer or initializer. Keep cross-instance
                // accesses (other/AnyInstance) from fish handlers in the index.
                if (fishNames.Contains(obj.Name.Content) && a.Location.Receiver == FishReceiverKind.ObjectFamily) possibleFish = false;
                if (possibleFish) result.Add(a);
            }
        }
        return result.Distinct().OrderBy(a => a.Entry, StringComparer.Ordinal).ThenBy(a => a.IsWrite).ToArray();
    }

    private static IEnumerable<(int State, string Handler)> ReadDispatch(UndertaleData data, UndertaleCode code)
    {
        var context = new DecompileContext(new GlobalDecompileContext(data), code, data.ToolInfo.DecompilerSettings);
        BlockNode root = (BlockNode)context.DecompileToAST();
        foreach (var node in root.Children.OfType<SwitchNode>())
        {
            if (node.Expression is not VariableNode v || v.Variable.Name.Content != "state" || v.Left is not InstanceTypeNode it || it.InstanceType != InstanceType.Self) continue;
            SwitchCaseNode? current = null; var statements = new List<IStatementNode>();
            foreach (var child in node.Body.Children)
            {
                if (child is SwitchCaseNode next)
                {
                    if (current?.Expression is not null) yield return (IntValue(current.Expression), Handler(data, statements));
                    current = next; statements.Clear();
                }
                else if (current is not null)
                {
                    if (child is BreakNode) { yield return (current.Expression is null ? int.MinValue : IntValue(current.Expression), Handler(data, statements)); current = null; statements.Clear(); }
                    else statements.Add(child);
                }
            }
            if (current?.Expression is not null) yield return (IntValue(current.Expression), Handler(data, statements));
            yield break;
        }
    }


    private static EntryEffects SummaryForEventKey(UndertaleData data, EffectGraph graph, UndertaleGameObject species, string eventKey, string firstCode)
    {
        if (eventKey.StartsWith("Other:", StringComparison.Ordinal) && uint.TryParse(eventKey[6..], out uint subtype))
            return EffectiveEventSummary(data, graph, species, EventType.Other, subtype);
        return graph.Summary(firstCode, FishReceiverKind.ObjectFamily, species.Name.Content);
    }

    private static EntryEffects EffectiveEventSummary(UndertaleData data, EffectGraph graph, UndertaleGameObject species, EventType type, uint subtype)
    {
        var chain = Chain(species).ToArray();
        var parts = new List<EntryEffects>();
        for (int i = 0; i < chain.Length; i++)
        {
            var owner = chain[i];
            if (!HasEvent(owner, (int)type, subtype)) continue;
            var code = owner.Events[(int)type].First(e => e.EventSubtype == subtype).Actions.FirstOrDefault(a => a.CodeId is not null)?.CodeId;
            if (code is null) continue;
            var summary = graph.Summary(code.Name.Content, FishReceiverKind.ObjectFamily, species.Name.Content);
            parts.Add(summary);
            if (!summary.Calls.Contains("action_inherited", StringComparer.Ordinal) && !summary.Calls.Contains("event_inherited", StringComparer.Ordinal)) break;
        }
        if (parts.Count == 0) return new("<missing event>", [], [], [], [], [], [], false, true, []);
        return new(parts[0].Entry, parts.SelectMany(x => x.Reads).Distinct().ToArray(), parts.SelectMany(x => x.Writes).Distinct().ToArray(),
            parts.SelectMany(x => x.Calls).Distinct(StringComparer.Ordinal).ToArray(), parts.SelectMany(x => x.Queries).ToArray(),
            parts.SelectMany(x => x.StateAccesses).ToArray(), parts.SelectMany(x => x.RngCalls).ToArray(), parts.Any(x => x.HasExternal),
            parts.Any(x => x.HasUnknown), parts.SelectMany(x => x.Diagnostics).Distinct().ToArray());
    }

    private static string StructuralSignature(UndertaleData data, IReadOnlyDictionary<string, string> handlers, EffectGraph graph, string species, DispatchArm arm)
    {
        string? entry = ResolveHandler(data, handlers, arm.Handler);
        if (entry is null) return arm.Handler;
        var effects = graph.Summary(entry, FishReceiverKind.ObjectFamily, species);
        return arm.Handler + "|" + string.Join(",", effects.Queries.Select(q => q.Function + ":" + q.TargetText)) + "|" + string.Join(",", effects.RngCalls);
    }

    private static IReadOnlyList<IReadOnlyList<int>> StructuralPartitions(IReadOnlyList<DispatchArm> dispatch,
        IReadOnlyList<Transition> transitions, UndertaleData data, IReadOnlyDictionary<string, string> handlers,
        EffectGraph graph, string species)
    {
        var inputs = new List<StateRefinementInput>();
        foreach (var arm in dispatch)
        {
            string? entry = ResolveHandler(data, handlers, arm.Handler);
            var effects = entry is null ? null : graph.Summary(entry, FishReceiverKind.ObjectFamily, species);
            var ordered = new List<StateEffectSignature>();
            if (effects is not null)
            {
                ordered.AddRange(effects.Queries.Select(q => new StateEffectSignature("query", q.Function + "(" + q.Arguments + ") -> " + q.TargetText)));
                ordered.AddRange(effects.RngCalls.Select(r => new StateEffectSignature("rng", r)));
                ordered.AddRange(effects.Writes.Select(w => new StateEffectSignature("write", w.Receiver + ":" + w.Target + "." + w.Field)));
                if (effects.HasExternal) ordered.Add(new("external", "external"));
                if (effects.HasUnknown) ordered.Add(new("unknown", "unknown"));
            }
            var successors = transitions.Where(t => t.From == arm.State && t.To.HasValue)
                .Select(t => new StateSuccessorSignature(t.Guard, t.To!.Value)).ToArray();
            // Handler identity is the resolved code entry after inheritance, not the source label.
            inputs.Add(new(arm.State, entry ?? arm.Handler, ordered, successors));
        }
        return StateRefinement.Structural(inputs);
    }

    private static int IntValue(IExpressionNode node) => node switch { Int16Node x => x.Value, Int32Node x => x.Value, Int64Node x when x.Value is >= int.MinValue and <= int.MaxValue => (int)x.Value, _ => int.MinValue };
    private static string Handler(UndertaleData data, IReadOnlyList<IStatementNode> body)
    {
        var statements = body.Where(n => n is not BlockLocalVarDeclNode).ToArray();
        if (statements.Length == 1 && statements[0] is FunctionCallNode call)
        {
            if (call.FunctionName == "event_perform" && call.Arguments.Count > 1 && call.Arguments[1] is MacroValueNode macro && macro.ValueName.StartsWith("ev_user", StringComparison.Ordinal))
                return "Other:" + (10 + ParseSuffix(macro.ValueName));
            if (data.Code.ByName("gml_Script_" + call.FunctionName) is not null) return call.FunctionName;
        }
        return "inline block";
    }
    private static int ParseSuffix(string s) { int i = s.Length - 1; while (i >= 0 && char.IsDigit(s[i])) i--; return int.TryParse(s[(i + 1)..], out int n) ? n : 0; }
    private static string? ResolveHandler(UndertaleData data, IReadOnlyDictionary<string, string> handlers, string handler)
        => handler.StartsWith("Other:", StringComparison.Ordinal) ? handlers.GetValueOrDefault("Other:" + handler[6..]) : data.Code.ByName("gml_Script_" + handler)?.Name.Content ?? data.Code.ByName(handler)?.Name.Content;
    private static IEnumerable<UndertaleGameObject> Chain(UndertaleGameObject obj) { for (var c = obj; c is not null; c = c.ParentId) yield return c; }
    private static bool Descends(UndertaleGameObject obj, UndertaleGameObject root) => Chain(obj).Any(x => x == root);
    private static bool HasEvent(UndertaleGameObject obj, int type, uint subtype) => type < obj.Events.Count && obj.Events[type].Any(e => e.EventSubtype == subtype && e.Actions.Count > 0);
    private static string EventKey(EventType type, uint subtype) => $"{type}:{subtype}";
}
