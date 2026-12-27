using System.Text;
using System.Text.RegularExpressions;
using System.Diagnostics;
using UndertaleModLib;
using UndertaleModLib.Compiler;
using UndertaleModLib.Models;

namespace Jamm.ModMaker;

/// <summary>Options for conservative, behavior-preserving Fish AI source rewrites.</summary>
public sealed record FishAiRewriteOptions(bool GuardPromotion = true, bool CheapFirstConditions = true,
    bool SwitchOrder = true, IReadOnlyDictionary<int, double>? StateFrequencies = null);

/// <summary>Summary of Fish AI rewrites applied to a single in-memory archive.</summary>
public sealed record FishAiRewriteResult(IReadOnlyList<string> Decisions, int AppliedEntries, TimeSpan Elapsed);

/// <summary>Applies locally provable Fish AI rewrites and returns one decision per candidate.</summary>
public static class FishAiRewrites
{
    /// <summary>Benchmark-derived state frequencies from all7 dock and pub5 deepwater fish-state measurements, averaged.</summary>
    public static IReadOnlyDictionary<int, double> DefaultStateFrequencies { get; } = new Dictionary<int, double>
    {
        [12] = 0.787,
        [0] = 0.132,
        [2] = 0.057,
        [7] = 0.015,
        [9] = 0.0095,
        [11] = 0.0005
    };

    private static readonly Regex CallLine = new(@"(?m)^(?<i>[ \t]*)(?<name>[A-Za-z_][A-Za-z0-9_]*)\(\s*\)\s*;\s*$", RegexOptions.Compiled);
    private static readonly Regex Query = new(@"(?is)\b(?:collision_point|collision_line|collision_rectangle|collision_circle|instance_nearest|instance_furthest|instance_place|place_meeting)\s*\(", RegexOptions.Compiled);
    private static readonly Regex StateSet = new(@"^\s*\(?\s*state\s*==\s*(-?\d+)\s*\)?(?:\s*\|\|\s*\(?\s*state\s*==\s*(-?\d+)\s*\)?)*\s*$", RegexOptions.Compiled);

    /// <summary>Applies eligible rewrites and returns decisions, applied entry count, and elapsed time.</summary>
    public static FishAiRewriteResult Apply(UndertaleData data, FishAiRewriteOptions options) => ApplyCore(data, null, options);

    /// <summary>Rewrites eligible source entries. Unsupported archives and failed candidates are left unchanged.</summary>
    public static IReadOnlyList<string> Apply(UndertaleData data, List<UndertaleCode>? edits, FishAiRewriteOptions options) => ApplyCore(data, edits, options).Decisions;

    private static FishAiRewriteResult ApplyCore(UndertaleData data, List<UndertaleCode>? edits, FishAiRewriteOptions options)
    {
        ArgumentNullException.ThrowIfNull(data); ArgumentNullException.ThrowIfNull(options);
        var timer = Stopwatch.StartNew();
        var decisions = new List<string>();
        FishAiRewriteResult Finish(int applied = 0)
        {
            timer.Stop();
            return new FishAiRewriteResult(decisions, applied, timer.Elapsed);
        }
        if (data.GeneralInfo.Major != 1 || data.GeneralInfo.BytecodeVersion != 16)
        {
            decisions.Add("[CGF-PERF-AI] all candidates skipped: requires GameMaker 1 bytecode 16");
            return Finish();
        }
        var eligible = FishCodeEntries(data);
        var scripts = data.Code.Where(c => c.ParentEntry is null && c.Name.Content.StartsWith("gml_Script_", StringComparison.Ordinal))
            .ToDictionary(c => c.Name.Content["gml_Script_".Length..], StringComparer.Ordinal);
        var queue = new Queue<UndertaleCode>(eligible);
        var selected = new HashSet<UndertaleCode>(eligible);
        while (queue.TryDequeue(out var code))
        {
            string source;
            try { source = ModObjects.Decompile(data, code); }
            catch { continue; }
            foreach (Match call in Regex.Matches(source, @"\b([A-Za-z_]\w*)\s*\("))
                if (scripts.TryGetValue(call.Groups[1].Value, out var script) && selected.Add(script)) queue.Enqueue(script);
        }
        var sources = new Dictionary<UndertaleCode, string>();
        foreach (var code in selected)
        {
            string source;
            try { source = ModObjects.Decompile(data, code); }
            catch (Exception ex) { decisions.Add($"[CGF-PERF-AI] {code.Name.Content}: skipped (decompile failed: {ex.Message})"); continue; }
            sources[code] = source;
        }
        var replacements = new Dictionary<UndertaleCode, string>();
        foreach (var (code, original) in sources)
        {
            string text = original;
            if (options.CheapFirstConditions)
            {
                string candidate = RewriteCheapConditions(text, out var messages);
                decisions.AddRange(messages.Select(m => $"[CGF-PERF-AI] {code.Name.Content}: {m}"));
                text = candidate;
            }
            if (options.SwitchOrder)
            {
                if (options.StateFrequencies is null)
                    decisions.Add($"[CGF-PERF-AI] {code.Name.Content}: SW skipped (StateFrequencies is null)");
                else
                {
                    string candidate = RewriteSwitches(text, options.StateFrequencies, out var messages);
                    decisions.AddRange(messages.Select(m => $"[CGF-PERF-AI] {code.Name.Content}: {m}"));
                    text = candidate;
                }
            }
            if (text != original) replacements[code] = text;
        }
        if (options.GuardPromotion) ApplyGuardPromotion(data, sources, replacements, decisions);
        if (replacements.Count == 0) return Finish();
        try
        {
            var compiler = new CompileGroup(data);
            foreach (var (code, text) in replacements) compiler.QueueCodeReplace(code, text);
            var result = compiler.Compile();
            if (!result.Successful)
            {
                foreach (var code in replacements.Keys) decisions.Add($"[CGF-PERF-AI] {code.Name.Content}: skipped (compile failed; candidate entry unchanged)");
                return Finish();
            }
            edits?.AddRange(replacements.Keys);
            foreach (var code in replacements.Keys) decisions.Add($"[CGF-PERF-AI] {code.Name.Content}: applied and recompiled");
            return Finish(replacements.Count);
        }
        catch (Exception ex)
        {
            foreach (var code in replacements.Keys) decisions.Add($"[CGF-PERF-AI] {code.Name.Content}: skipped (compile failed: {ex.Message})");
        }
        return Finish();
    }

    private static HashSet<UndertaleCode> FishCodeEntries(UndertaleData data)
    {
        var fish = data.GameObjects.ByName("Fish");
        if (fish is null) return [];
        bool IsFishOrChild(UndertaleGameObject candidate)
        {
            for (var current = candidate; current is not null; current = current.ParentId)
                if (current == fish) return true;
            return false;
        }
        return data.GameObjects.Where(IsFishOrChild)
            .SelectMany(obj => obj.Events.SelectMany(type => type).SelectMany(ev => ev.Actions))
            .Select(action => action.CodeId)
            .Where(code => code is not null && code.ParentEntry is null)
            .Cast<UndertaleCode>()
            .ToHashSet();
    }

    private static string RewriteCheapConditions(string source, out List<string> decisions)
    {
        decisions = [];
        var sb = new StringBuilder(); int pos = 0;
        foreach (Match m in Regex.Matches(source, @"\bif\s*\("))
        {
            int open = source.IndexOf('(', m.Index); int close = Matching(source, open, '(', ')');
            if (close < 0 || close < pos) continue;
            string condition = source[(open + 1)..close];
            var parts = SplitTop(condition, "&&");
            if (parts.Count < 2) continue;
            int qi = parts.FindIndex(p => Query.IsMatch(p));
            if (qi < 0) continue;
            string query = parts[qi];
            if (!PureQuery(query) || !QueryArgsSafe(query)) { decisions.Add("cheap-first skipped (query is not proven pure and total)"); continue; }
            var cheapBefore = parts.Take(qi).ToArray();
            var cheapAfter = parts.Skip(qi + 1).Where(IsCheap).ToArray();
            if (cheapBefore.Any(p => !IsCheap(p)) || cheapAfter.Length == 0)
            { decisions.Add("cheap-first skipped (an operand is not proven cheap, pure, and total)"); continue; }
            // Reordering a conjunct across another conjunct requires the moved operands and query to be total.
            var ordered = cheapBefore.Concat(cheapAfter).Append(query).Concat(parts.Skip(qi + 1).Where(p => !IsCheap(p))).ToList();
            bool removed = false;
            for (int i = 0; i < ordered.Count; i++)
            {
                var match = Regex.Match(ordered[i], @"^\s*state\s*!=\s*(-?\d+)\s*$");
                if (!match.Success || i == 0) continue;
                string earlier = string.Join(" || ", ordered.Take(i));
                if (Regex.IsMatch(earlier, @"\bstate\s*==\s*" + Regex.Escape(match.Groups[1].Value) + @"\b")) continue;
                string statePredicate = earlier.Trim();
                while (statePredicate.StartsWith('(') && statePredicate.EndsWith(')')) statePredicate = statePredicate[1..^1].Trim();
                if (StateSet.IsMatch(statePredicate)) { ordered.RemoveAt(i); removed = true; break; }
            }
            string rewritten = string.Join(" && ", ordered);
            if (rewritten == condition) continue;
            sb.Append(source, pos, open + 1 - pos).Append(rewritten); pos = close;
            decisions.Add("cheap-first applied (cheap pure terms precede expensive query)" + (removed ? "; redundant condition removed" : ""));
        }
        if (pos == 0) return source;
        sb.Append(source, pos, source.Length - pos); return sb.ToString();
    }

    private static bool IsCheap(string raw)
    {
        string s = raw.Trim();
        if (s.Length == 0 || Regex.IsMatch(s, @"\b(?:random|irandom|script_execute|event_perform|with)\b", RegexOptions.IgnoreCase)) return false;
        if (Regex.IsMatch(s, @"\b[A-Za-z_]\w*\s*\(") && Regex.IsMatch(s, @"\b(?!abs|min|max|sign)\w+\s*\(", RegexOptions.IgnoreCase)) return false;
        if (Regex.IsMatch(s, @"\b(?:other|global)\s*\.|\b[A-Za-z_]\w*\s*\.")) return false;
        var allowed = new HashSet<string>(StringComparer.OrdinalIgnoreCase)
        { "x", "y", "state", "id", "object_index", "image_index", "image_xscale", "image_yscale", "image_angle", "speed", "direction", "hspeed", "vspeed", "true", "false", "abs", "min", "max", "sign" };
        return Regex.Matches(s, @"\b[A-Za-z_]\w*\b").Cast<Match>().All(m => allowed.Contains(m.Value));
    }
    private static bool PureQuery(string s) => Query.IsMatch(s) && QueryArgsSafe(s);
    private static bool QueryArgsSafe(string s)
    {
        var allowed = new HashSet<string>(StringComparer.OrdinalIgnoreCase)
        { "collision_point", "collision_line", "collision_rectangle", "collision_circle", "instance_nearest", "instance_furthest", "instance_place", "place_meeting", "lengthdir_x", "lengthdir_y", "point_direction", "abs", "min", "max", "sign", "floor", "ceil", "round", "sqrt", "power", "sin", "cos", "tan" };
        return Regex.Matches(s, @"\b([A-Za-z_]\w*)\s*\(").Cast<Match>().All(m => allowed.Contains(m.Groups[1].Value));
    }

    private static string RewriteSwitches(string source, IReadOnlyDictionary<int, double> frequencies, out List<string> decisions)
    {
        decisions = []; var result = new StringBuilder(); int cursor = 0;
        foreach (Match m in Regex.Matches(source, @"\bswitch\s*\("))
        {
            int par = source.IndexOf('(', m.Index), parEnd = Matching(source, par, '(', ')');
            if (parEnd < 0 || !Regex.IsMatch(source[(par + 1)..parEnd].Trim(), @"^state$", RegexOptions.IgnoreCase)) continue;
            int brace = source.IndexOf('{', parEnd); int end = brace < 0 ? -1 : Matching(source, brace, '{', '}');
            if (end < 0) continue;
            string body = source[(brace + 1)..end];
            var labels = Regex.Matches(body, @"(?m)\bcase\s+([^:\r\n]+):");
            if (Regex.IsMatch(body, @"\bdefault\s*:", RegexOptions.IgnoreCase)) { decisions.Add("SW skipped (default label)"); continue; }
            if (labels.Count < 2) continue;
            var blocks = new List<(int state, int order, string text)>(); bool valid = true;
            for (int i = 0; i < labels.Count; i++)
            {
                var lm = labels[i]; if (!int.TryParse(lm.Groups[1].Value.Trim(), out int state)) { valid = false; break; }
                int start = lm.Index, contents = lm.Index + lm.Length;
                int next = i + 1 < labels.Count ? labels[i + 1].Index : body.Length;
                string block = body[start..next];
                if (!Regex.IsMatch(block, @"\bbreak\s*;\s*$", RegexOptions.Singleline)) { valid = false; break; }
                if (blocks.Any(b => b.state == state)) { valid = false; break; }
                blocks.Add((state, i, block));
            }
            if (!valid) { decisions.Add("SW skipped (non-constant, duplicate, grouped, or fallthrough case)"); continue; }
            var sorted = blocks.OrderByDescending(b => frequencies.GetValueOrDefault(b.state)).ThenBy(b => b.order).ToArray();
            if (sorted.Select(b => b.order).SequenceEqual(blocks.Select(b => b.order))) { decisions.Add("SW skipped (frequency order already optimal)"); continue; }
            result.Append(source, cursor, brace + 1 - cursor).Append(string.Concat(sorted.Select(b => b.text))); cursor = end;
            decisions.Add("SW applied (case order " + string.Join(", ", sorted.Select(b => b.state)) + ")");
        }
        if (cursor == 0) return source;
        result.Append(source, cursor, source.Length - cursor); return result.ToString();
    }

    private static void ApplyGuardPromotion(UndertaleData data, Dictionary<UndertaleCode, string> sources,
        Dictionary<UndertaleCode, string> replacements, List<string> decisions)
    {
        // Restrict promotion to direct, argument-free script calls and simple leading guards.
        foreach (var script in sources.Where(p => p.Key.Name.Content.StartsWith("gml_Script_", StringComparison.Ordinal)))
        {
            string name = script.Key.Name.Content["gml_Script_".Length..];
            var guards = Regex.Matches(script.Value, @"(?m)^\s*if\s*\(([^\r\n]+)\)\s*(?:\{\s*(?:return\s+[^;]+;|exit\s*;)\s*\}|return\s+[^;]+;|exit\s*;)");
            if (guards.Count == 0) continue;
            var safe = new List<string>();
            int priorEnd = 0;
            foreach (Match guard in guards)
            {
                if (!string.IsNullOrWhiteSpace(script.Value[priorEnd..guard.Index])) break;
                string c = guard.Groups[1].Value.Trim();
                if (!GuardPure(c)) break;
                if (Regex.IsMatch(c, @"\b[A-Za-z_]\w*\s*\.")) break;
                safe.Add(c);
                priorEnd = guard.Index + guard.Length;
            }
            if (safe.Count == 0) continue;
            foreach (var caller in sources.ToArray())
            {
                if (caller.Key == script.Key) continue;
                string current = replacements.GetValueOrDefault(caller.Key, caller.Value);
                var matches = CallLine.Matches(current).Cast<Match>().Where(m => m.Groups["name"].Value == name).OrderByDescending(m => m.Index).ToArray();
                if (matches.Length == 0) continue;
                if (Regex.IsMatch(current, @"\bwith\s*\(|\bscript_execute\s*\(", RegexOptions.IgnoreCase)) continue;
                var callGuards = safe.TakeWhile(g => GuardReadsDefined(data, caller.Key, g)).ToArray();
                if (callGuards.Length == 0)
                {
                    decisions.Add($"[CGF-PERF-AI] {caller.Key.Name.Content}:{name}: GP skipped (guard reads are not proven defined in caller Create chain)");
                    continue;
                }
                foreach (var m in matches)
                {
                    int at = m.Index; string prefix = current[..at];
                    if (Regex.IsMatch(prefix, @"if\s*\(!\(.+\)\)\s*\{\s*$", RegexOptions.Singleline)) continue;
                    if (Regex.IsMatch(prefix, @"\b(?:=|return)\s*$")) { decisions.Add($"[CGF-PERF-AI] {caller.Key.Name.Content}:{name}: GP skipped (result used)"); continue; }
                    string line = m.Value; string indent = m.Groups["i"].Value;
                    var wrap = new StringBuilder();
                    foreach (string guard in callGuards) wrap.Append(indent).Append("if (!(").Append(guard).Append("))\n").Append(indent).Append("{\n");
                    wrap.Append(indent).Append(new string(' ', 4 * callGuards.Length)).Append(name).Append("();\n");
                    for (int i = callGuards.Length - 1; i >= 0; i--) wrap.Append(indent).Append(new string(' ', 4 * i)).Append("}\n");
                    current = current[..at] + wrap + current[(at + line.Length)..];
                    decisions.Add($"[CGF-PERF-AI] {caller.Key.Name.Content}:{name}: GP applied ({callGuards.Length} guards promoted at call site)");
                }
                if (current != replacements.GetValueOrDefault(caller.Key, caller.Value)) replacements[caller.Key] = current;
            }
        }
    }

    private static bool GuardPure(string s) => !Regex.IsMatch(s, @"\b(?:random|irandom|script_execute|event_perform|with)\s*\(|=(?!=)|\+\+|--", RegexOptions.IgnoreCase)
        && (!Regex.IsMatch(s, @"\b[A-Za-z_]\w*\s*\(") || Regex.IsMatch(s, @"\b(?:instance_exists|abs|min|max|sign)\s*\(", RegexOptions.IgnoreCase));
    private static bool GuardReadsDefined(UndertaleData data, UndertaleCode caller, string guard)
    {
        string stripped = Regex.Replace(guard, @"\binstance_exists\s*\(\s*[A-Za-z_]\w*\s*\)", "", RegexOptions.IgnoreCase);
        var builtins = new HashSet<string>(StringComparer.OrdinalIgnoreCase)
        { "x", "y", "id", "object_index", "image_index", "image_xscale", "image_yscale", "image_angle", "speed", "direction", "hspeed", "vspeed", "instance_exists", "abs", "min", "max", "sign", "true", "false" };
        var names = Regex.Matches(stripped, @"\b[A-Za-z_]\w*\b").Cast<Match>().Select(m => m.Value).Where(n => !builtins.Contains(n)).Distinct(StringComparer.OrdinalIgnoreCase).ToArray();
        if (names.Length == 0) return true;
        if (!caller.Name.Content.StartsWith("gml_Object_", StringComparison.Ordinal)) return false;
        string? objectName = data.GameObjects.Select(o => o.Name.Content).Where(n => caller.Name.Content.StartsWith("gml_Object_" + n + "_", StringComparison.Ordinal)).OrderByDescending(n => n.Length).FirstOrDefault();
        var obj = objectName is null ? null : data.GameObjects.ByName(objectName);
        if (obj is null) return false;
        bool IsChild(UndertaleGameObject candidate)
        {
            for (var current = candidate; current is not null; current = current.ParentId) if (current == obj) return true;
            return false;
        }
        bool ExecutesCaller(UndertaleGameObject candidate)
        {
            if (!IsChild(candidate)) return false;
            for (var current = candidate; current is not null; current = current.ParentId)
            {
                var handler = current.Events[(int)EventType.Step].FirstOrDefault(e => e.EventSubtype == (uint)EventSubtypeStep.EndStep)?.Actions.FirstOrDefault(a => a.CodeId is not null)?.CodeId;
                if (handler is not null) return handler.Name.Content == caller.Name.Content;
            }
            return false;
        }
        var contexts = obj.Name.Content.Equals("Fish", StringComparison.Ordinal)
            ? data.GameObjects.Where(ExecutesCaller).ToArray() : [obj];
        foreach (var context in contexts)
        {
            var assigned = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
            var visited = new HashSet<string>(StringComparer.Ordinal);
            for (var current = context; current is not null; current = current.ParentId)
            {
                var create = current.Events[(int)EventType.Create].FirstOrDefault(e => e.EventSubtype == 0)?.Actions.FirstOrDefault(a => a.CodeId is not null)?.CodeId;
                if (create is not null) CollectCreateAssignments(data, create, assigned, visited);
            }
            if (!names.All(assigned.Contains)) return false;
        }
        return true;
    }
    private static void CollectCreateAssignments(UndertaleData data, UndertaleCode code, HashSet<string> assigned, HashSet<string> visited)
    {
        if (!visited.Add(code.Name.Content)) return;
        string source;
        try { source = ModObjects.Decompile(data, code); } catch { return; }
        foreach (Match m in Regex.Matches(source, @"(?m)(?:\bvar\s+)?([A-Za-z_]\w*)\s*=(?!=)")) assigned.Add(m.Groups[1].Value);
        foreach (Match call in Regex.Matches(source, @"\b([A-Za-z_]\w*)\s*\("))
        {
            var script = data.Scripts.ByName(call.Groups[1].Value)?.Code;
            if (script is not null) CollectCreateAssignments(data, script, assigned, visited);
        }
    }
    private static List<string> SplitTop(string s, string op)
    {
        var result = new List<string>(); int depth = 0, start = 0;
        for (int i = 0; i < s.Length; i++) { if (s[i] is '(' or '[' or '{') depth++; else if (s[i] is ')' or ']' or '}') depth--; else if (depth == 0 && s.AsSpan(i).StartsWith(op, StringComparison.Ordinal)) { result.Add(s[start..i].Trim()); start = i + op.Length; i += op.Length - 1; } }
        result.Add(s[start..].Trim()); return result;
    }
    private static int Matching(string s, int start, char open, char close)
    {
        int d = 0; char quote = '\0'; bool escape = false;
        for (int i = start; i < s.Length; i++) { char c = s[i]; if (quote != '\0') { if (escape) escape = false; else if (c == '\\') escape = true; else if (c == quote) quote = '\0'; continue; } if (c is '\'' or '"') { quote = c; continue; } if (c == open) d++; else if (c == close && --d == 0) return i; }
        return -1;
    }
}
