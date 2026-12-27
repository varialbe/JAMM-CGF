using System.Globalization;
using System.Text;
using Jamm.Core.Merging;

namespace Jamm.Core.Building;

/// <summary>
/// Finds plain numbers that a mod uses as references to its own added assets, e.g. <c>recipe_result[i] = 655</c>.
/// The type of a variable is proven by its uses across all scripts of the same mod; any contradicting use keeps
/// its numbers unchanged. Numeric ranges alone are never treated as proof.
/// </summary>
internal sealed class AssetTypeInference
{
    private sealed record Literal(string Entry, GmlReferences.Token Token, int Value);
    // One variable, array, script argument or local. Contradicting nodes prove nothing about the nodes linked to them.
    private sealed class Node
    {
        internal readonly HashSet<string> Families = new(StringComparer.Ordinal);
        internal readonly List<Literal> Literals = [];
        internal readonly HashSet<string> Links = new(StringComparer.Ordinal);
        internal string? Contradiction;
        internal HashSet<string>? Shared;
        internal bool TooLarge;
    }

    private static readonly HashSet<string> Neutral = new(StringComparer.Ordinal)
    { "all", "noone", "self", "other", "global", "true", "false", "undefined", "id", "var", "if", "else", "while", "for", "with", "return",
      "switch", "case", "default", "break", "continue", "exit", "do", "until", "repeat", "not", "and", "or", "xor", "div", "mod" };
    // Built-in variables that hold an asset of a fixed family.
    private static readonly Dictionary<string, string> Members = new(StringComparer.Ordinal)
    { ["object_index"] = "objects", ["sprite_index"] = "sprites", ["mask_index"] = "sprites", ["path_index"] = "paths" };
    private static readonly Dictionary<string, string> Returns = new(StringComparer.Ordinal)
    { ["object_get_sprite"] = "sprites", ["object_get_mask"] = "sprites", ["object_get_parent"] = "objects" };
    private static readonly HashSet<string> Arithmetic = new(StringComparer.Ordinal)
    { "+", "-", "*", "/", "%", "div", "mod", "+=", "-=", "*=", "/=" };

    private readonly IReadOnlyDictionary<string, string[]> baseTables, modTables;
    private readonly Dictionary<string, string> assets;
    private readonly HashSet<string> scripts;
    private readonly Dictionary<string, Node> nodes = new(StringComparer.Ordinal);
    private readonly Dictionary<string, List<(GmlReferences.Token Token, string Value)>> edits = new(StringComparer.Ordinal);

    /// <summary>Numbers with incomplete or contradicting evidence. They were left unchanged.</summary>
    internal IReadOnlyList<string> Warnings { get; }

    internal AssetTypeInference(IReadOnlyDictionary<string, string> code, IReadOnlyDictionary<string, string[]> baseTables,
        IReadOnlyDictionary<string, string[]> modTables, IReadOnlySet<string> editable, string modName)
    {
        this.baseTables = baseTables;
        this.modTables = modTables;
        assets = modTables.SelectMany(t => t.Value.Select(n => (Name: n, Family: t.Key)))
            .GroupBy(x => x.Name, StringComparer.Ordinal).Where(g => g.Select(x => x.Family).Distinct().Count() == 1)
            .ToDictionary(g => g.Key, g => g.First().Family, StringComparer.Ordinal);
        scripts = modTables.GetValueOrDefault("scripts", []).ToHashSet(StringComparer.Ordinal);
        foreach (var (entry, text) in code.OrderBy(c => c.Key, StringComparer.Ordinal)) Scan(entry, text);

        foreach (var node in nodes.Values.Where(n => n.Contradiction is null && n.Shared is null)) Connect(node);

        List<string> warnings = [];
        foreach (var node in nodes.OrderBy(n => n.Key, StringComparer.Ordinal).Select(n => n.Value))
        {
            var families = node.Shared ?? node.Families.Concat(node.Links.SelectMany(l => nodes[l].Shared ?? [])).ToHashSet(StringComparer.Ordinal);
            var added = node.Literals.Where(l => editable.Contains(l.Entry) && families.Any(f => IsAdded(f, l.Value))).ToArray();
            if (added.Length == 0) continue;
            string family = families.Order(StringComparer.Ordinal).First();
            string? reason = node.Contradiction ?? (families.Count > 1 ? $"it is used as {string.Join(" and ", families.Order(StringComparer.Ordinal))}"
                : node.TooLarge ? $"it also holds numbers outside the {family} table" : null);
            foreach (var literal in added)
            {
                if (reason is null)
                {
                    if (!edits.TryGetValue(literal.Entry, out var list)) edits[literal.Entry] = list = [];
                    list.Add((literal.Token, AssetSymbols.LiteralSymbol(family, modTables[family][literal.Value])));
                }
                else
                {
                    string meant = string.Join(" or ", families.Where(f => IsAdded(f, literal.Value)).Order(StringComparer.Ordinal)
                        .Select(f => $"{f}/{modTables[f][literal.Value]}"));
                    warnings.Add($"[CGF-ASSETID-001] {modName}: number {literal.Value} in code '{literal.Entry}', line {literal.Token.Line} may mean {meant}, but {reason}. "
                        + "It was left unchanged and can point to a different asset after merging. The mod author should use the asset name instead.");
                }
            }
        }
        Warnings = warnings;
    }

    /// <summary>Replaces the proven numbers of one entry; the text must be the one passed to the constructor.</summary>
    internal string Apply(string entry, string text)
    {
        if (!edits.TryGetValue(entry, out var list)) return text;
        StringBuilder result = new(text);
        foreach (var (token, value) in list.DistinctBy(e => e.Token.Start).OrderByDescending(e => e.Token.Start))
            result.Remove(token.Start, token.Length).Insert(token.Start, value);
        return result.ToString();
    }

    private bool IsAdded(string family, int index) =>
        index >= baseTables.GetValueOrDefault(family, []).Length && index < modTables.GetValueOrDefault(family, []).Length;

    private void Scan(string entry, string text)
    {
        var t = GmlReferences.Tokens(text);
        string script = entry.StartsWith("gml_Script_", StringComparison.Ordinal) ? entry[11..] : entry;
        var locals = Locals(t);

        for (int i = 0; i < t.Count; i++)
        {
            if (t[i].Kind != 'i' || i > 0 && t[i - 1].Value == ".") continue;
            if (i + 1 < t.Count && t[i + 1].Value == "(")
            {
                if (t[i].Value == "switch") Switch(i);
                else Call(i);
                continue;
            }
            if (Variable(i, out int end) is not { } node) continue;
            string before = i > 0 ? t[i - 1].Value : "", after = end < t.Count ? t[end].Value : "";
            // Counting through all asset numbers in a loop (x++) is still a use as an asset number.
            bool counted = after is "+" or "-" && end + 1 < t.Count && t[end + 1].Value == after || before is "+" or "-" && i > 1 && t[i - 2].Value == before;
            if (!counted && (Arithmetic.Contains(before) || Arithmetic.Contains(after))) Contradict(node, Where("is also used in arithmetic", i));
            if (after is "=" or "==" or "!=") Bind(node, end + 1);
        }

        string Where(string what, int at) => $"the same variable {what} in code '{entry}', line {t[at].Line}";

        // A complete operand: number, string, asset, variable or call result.
        void Bind(string node, int start)
        {
            while (start < t.Count && t[start].Value == "(") start++;
            if (start >= t.Count) return;
            bool negative = t[start].Value == "-";
            if (negative) start++;
            if (start >= t.Count) return;
            if (t[start].Kind == 'n')
            {
                if (!Ends(start + 1)) return;
                if (negative) return; // -1, -4 and similar sentinels are no assets.
                if (int.TryParse(t[start].Value, NumberStyles.None, CultureInfo.InvariantCulture, out int value))
                    Of(node).Literals.Add(new(entry, t[start], value));
                else Contradict(node, Where("also holds other kinds of numbers", start));
                return;
            }
            if (negative) { Contradict(node, Where("is also used in arithmetic", start)); return; }
            if (t[start].Kind == 's') { Contradict(node, Where("also holds text", start)); return; }
            if (t[start].Kind != 'i') return;
            if (Asset(t[start].Value) is { } family) { if (Ends(start + 1)) Of(node).Families.Add(family); return; }
            if (start + 1 < t.Count && t[start + 1].Value == "(")
            {
                if (Returns.TryGetValue(t[start].Value, out string? returned) && Close(start + 1) is var close && Ends(close + 1)) Of(node).Families.Add(returned);
                return;
            }
            if (Variable(start, out int end) is { } source && Ends(end)) Link(node, source);
        }

        void Call(int at)
        {
            string function = t[at].Value;
            var arguments = Arguments(at + 1);
            string[] values = arguments.Select(a => string.Concat(t.Skip(a.Start).Take(a.End - a.Start).Select(x => x.Value))).ToArray();
            var typed = BuiltinAssetArguments.ForCall(function, values).ToList();
            for (int a = 0; a < arguments.Count; a++)
                if (CgfAssetTypes.ArgumentFamily(function, a) is { } configured) typed.Add((a, configured));
            foreach (var (argument, family) in typed.Distinct())
                if (argument < arguments.Count && Variable(arguments[argument].Start, out int end) is { } node && end == arguments[argument].End)
                    Of(node).Families.Add(family);
            if (!scripts.Contains(function)) return;
            // The numbers passed to a script have the type of its argument variables.
            for (int a = 0; a < arguments.Count; a++)
                Bind(Argument(function, a.ToString(CultureInfo.InvariantCulture)), arguments[a].Start);
        }

        void Switch(int at)
        {
            int close = Close(at + 1);
            if (Variable(at + 2, out int end) is not { } node || end != close || close + 1 >= t.Count || t[close + 1].Value != "{") return;
            int depth = 0;
            for (int i = close + 1; i < t.Count; i++)
            {
                if (t[i].Value == "{") depth++;
                else if (t[i].Value == "}" && --depth == 0) return;
                else if (depth == 1 && t[i].Kind == 'i' && t[i].Value == "case") Bind(node, i + 1);
            }
        }

        // Reads a.b[c].d; its identity is the last member name, or the local name within this entry.
        string? Variable(int start, out int end)
        {
            end = start;
            if (start >= t.Count || t[start].Kind != 'i' || Asset(t[start].Value) is not null && (start + 1 >= t.Count || t[start + 1].Value != ".")) return null;
            string last = t[start].Value, first = last;
            string? argument = null;
            end = start + 1;
            while (end < t.Count)
            {
                if (t[end].Value == "[")
                {
                    int close = Close(end);
                    if (first == "argument" && end == start + 1) argument = string.Concat(t.Skip(end + 1).Take(close - end - 1).Select(x => x.Value));
                    end = close + 1;
                }
                else if (t[end].Value == "." && end + 1 < t.Count && t[end + 1].Kind == 'i') { last = t[end + 1].Value; end += 2; }
                else break;
            }
            if (end < t.Count && t[end].Value == "(" || Neutral.Contains(last)) return null;
            string node;
            if (argument is not null) node = Argument(script, argument);
            else if (last == first && first.StartsWith("argument", StringComparison.Ordinal) && first.Length > 8 && first[8..].All(char.IsAsciiDigit)) node = Argument(script, first[8..]);
            else node = last == first && locals.Contains(first) ? $"local:{entry}:{first}" : "member:" + last;
            if (Members.TryGetValue(last, out string? family)) Of(node).Families.Add(family);
            return node;
        }

        bool Ends(int index) => index >= t.Count || t[index].Kind != 'p' || t[index].Value is ";" or ")" or "," or "}" or "]" or ":" or "&" or "|" or "^" or "?";

        int Close(int open)
        {
            int depth = 0;
            for (int i = open; i < t.Count; i++)
            {
                if (t[i].Kind != 'p') continue;
                if (t[i].Value is "(" or "[" or "{") depth++;
                else if (t[i].Value is ")" or "]" or "}" && --depth == 0) return i;
            }
            return t.Count;
        }

        List<(int Start, int End)> Arguments(int open)
        {
            List<(int Start, int End)> result = [];
            int close = Close(open), first = open + 1;
            for (int i = open + 1; i < close; i++)
            {
                if (t[i].Kind != 'p') continue;
                if (t[i].Value is "(" or "[" or "{") i = Close(i);
                else if (t[i].Value == ",") { result.Add((first, i)); first = i + 1; }
            }
            if (first < close) result.Add((first, close));
            return result;
        }
    }

    private static string Argument(string script, string index) => $"argument:{script}:{index}";

    private string? Asset(string token) => AssetSymbols.Parse(token, out string family, out _) ? family : assets.GetValueOrDefault(token);

    private static HashSet<string> Locals(List<GmlReferences.Token> t)
    {
        HashSet<string> result = new(StringComparer.Ordinal);
        for (int i = 0; i < t.Count; i++)
        {
            if (t[i].Kind != 'i' || t[i].Value != "var") continue;
            int depth = 0;
            for (int j = i + 1; j < t.Count && (depth > 0 || t[j].Value is not (";" or "}")); j++)
            {
                if (depth == 0 && t[j].Kind == 'i' && (j == i + 1 || t[j - 1].Value == ",")) result.Add(t[j].Value);
                if (t[j].Kind != 'p') continue;
                if (t[j].Value is "(" or "[") depth++;
                else if (t[j].Value is ")" or "]") depth--;
            }
        }
        return result;
    }

    private void Contradict(string node, string reason) => Of(node).Contradiction ??= reason;

    private Node Of(string name)
    {
        if (!nodes.TryGetValue(name, out var node)) nodes[name] = node = new();
        return node;
    }

    private void Link(string a, string b)
    {
        if (a == b) return;
        Of(a).Links.Add(b); Of(b).Links.Add(a);
    }

    // Everything reachable without passing a contradicting node shares one set of asset families.
    private void Connect(Node start)
    {
        HashSet<string> shared = new(StringComparer.Ordinal);
        List<Node> members = [];
        Stack<Node> open = new([start]);
        start.Shared = shared;
        while (open.TryPop(out var node))
        {
            members.Add(node);
            shared.UnionWith(node.Families);
            foreach (var next in node.Links.Select(l => nodes[l]).Where(n => n.Contradiction is null && n.Shared is null)) { next.Shared = shared; open.Push(next); }
        }
        if (shared.Count != 1) return;
        int size = modTables[shared.Single()].Length;
        bool tooLarge = members.Any(m => m.Literals.Any(l => l.Value >= size));
        foreach (var member in members) member.TooLarge = tooLarge;
    }
}
