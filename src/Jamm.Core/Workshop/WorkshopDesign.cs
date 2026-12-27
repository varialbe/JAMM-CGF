using System.Text.Json;
using System.Text.Json.Nodes;
using System.Text.RegularExpressions;

namespace Jamm.Core.Workshop;

/// <summary>A rule that moves a fish from one state to another.</summary>
public sealed class WorkshopRule
{
    /// <summary>Key of the condition.</summary>
    public string When { get; set; } = "";
    /// <summary>The number the condition compares with.</summary>
    public double N { get; set; }
    /// <summary>Index of the next state.</summary>
    public int To { get; set; }
}

/// <summary>One state of a fish with its place on the board.</summary>
public sealed class WorkshopState
{
    /// <summary>Key of what the fish does.</summary>
    public string Act { get; set; } = "";
    /// <summary>normal, glow or hide.</summary>
    public string Light { get; set; } = "normal";
    /// <summary>Horizontal place on the board.</summary>
    public double X { get; set; }
    /// <summary>Vertical place on the board.</summary>
    public double Y { get; set; }
    /// <summary>Rules in the order they are checked.</summary>
    public List<WorkshopRule> Rules { get; set; } = [];
}

/// <summary>What the player has built. Saved as design.json, on the website as well as in the app.</summary>
public sealed partial class WorkshopDesign
{
    /// <summary>Most states a fish may have.</summary>
    public const int MaxStates = 8;
    /// <summary>Most rules a state may have.</summary>
    public const int MaxRules = 5;
    /// <summary>fish, boat, rod or hat.</summary>
    public string Kind { get; set; } = "";
    /// <summary>Display name.</summary>
    public string Name { get; set; } = "";
    /// <summary>Description shown in the game.</summary>
    public string Text { get; set; } = "";
    /// <summary>Chosen option of every part.</summary>
    public Dictionary<string, string> Parts { get; set; } = [];
    /// <summary>First color as #rrggbb.</summary>
    public string A { get; set; } = "";
    /// <summary>Second color as #rrggbb.</summary>
    public string B { get; set; } = "";
    /// <summary>The player's own picture as a PNG data URL.</summary>
    public string? Picture { get; set; }
    /// <summary>Chosen values by stat key.</summary>
    public JsonObject Stats { get; set; } = [];
    /// <summary>States of a fish.</summary>
    public List<WorkshopState>? Brain { get; set; }

    /// <summary>Makes the first example of a kind.</summary>
    public static WorkshopDesign Fresh(string kind)
    {
        var k = WorkshopCatalog.Current.Kinds[kind];
        var design = new WorkshopDesign { Kind = kind, Name = k.Start.Name, Text = k.Start.Text, Parts = new(k.Start.Parts), A = k.Start.A, B = k.Start.B };
        foreach (var stat in k.Stats) design.Stats[stat.Key] = JsonNode.Parse(stat.Def.GetRawText());
        if (kind == "fish") design.UseBrain("shy");
        return design;
    }

    /// <summary>Reads a saved design. Returns null when it is damaged or made by a newer version.</summary>
    public static WorkshopDesign? Parse(string json)
    {
        try { return JsonSerializer.Deserialize<WorkshopDesign>(json, WorkshopCatalog.Json) is { } design && design.IsValid() ? design : null; }
        catch (Exception ex) when (ex is JsonException or NotSupportedException or InvalidOperationException or FormatException) { return null; }
    }
    /// <summary>Writes the design as JSON.</summary>
    public string ToJson() => JsonSerializer.Serialize(this, WorkshopCatalog.Json);
    /// <summary>Replaces the behavior with a ready-made one.</summary>
    public void UseBrain(string name) => Brain = JsonSerializer.Deserialize<List<WorkshopState>>(JsonSerializer.Serialize(WorkshopCatalog.Current.Brains[name].States, WorkshopCatalog.Json), WorkshopCatalog.Json);
    /// <summary>Reads a number.</summary>
    public double Number(string key) => Stats[key]!.GetValue<JsonElement>().GetDouble();
    /// <summary>Reads a chosen option.</summary>
    public string Pick(string key) => Stats[key]!.GetValue<JsonElement>().GetString()!;
    /// <summary>Reads a switch.</summary>
    public bool Flag(string key) => Stats[key]!.GetValue<JsonElement>().GetBoolean();
    /// <summary>Changes a value.</summary>
    public void Set(string key, object value) => Stats[key] = JsonNode.Parse(JsonSerializer.Serialize(value));
    /// <summary>Whether a rule depends on the time of day. Such fish must stay out at night.</summary>
    [System.Text.Json.Serialization.JsonIgnore] public bool NeedsNight => Brain?.Any(s => s.Rules.Any(r => r.When is "night" or "day")) == true;

    /// <summary>Checks every value against the parts of this version.</summary>
    public bool IsValid()
    {
        var c = WorkshopCatalog.Current;
        if (Name is null || Text is null || Parts is null || Stats is null || !c.Kinds.TryGetValue(Kind ?? "", out var k)) return false;
        if (!Color().IsMatch(A ?? "") || !Color().IsMatch(B ?? "") || Picture is not null && !Picture.StartsWith("data:image/png;base64,", StringComparison.Ordinal)) return false;
        if (!k.Parts.All(p => Parts.TryGetValue(p.Key, out string? option) && option is not null && p.Value.Options.ContainsKey(option))) return false;
        foreach (var stat in k.Stats)
        {
            if (Stats[stat.Key] is not JsonValue node || !node.TryGetValue(out JsonElement v)) return false;
            bool fits = stat.Type switch
            {
                "pick" => v.ValueKind == JsonValueKind.String && stat.Options!.ContainsKey(v.GetString()!),
                "switch" => v.ValueKind is JsonValueKind.True or JsonValueKind.False,
                "steps" => v.ValueKind == JsonValueKind.Number && stat.Values!.Contains(v.GetDouble()),
                _ => v.ValueKind == JsonValueKind.Number && v.GetDouble() >= stat.Min && v.GetDouble() <= stat.Max
            };
            if (!fits) return false;
        }
        if (Kind != "fish") return true;
        return Brain is { Count: >= 1 and <= MaxStates } brain && brain.All(s => c.Acts.ContainsKey(s.Act) && c.Lights.ContainsKey(s.Light) && Math.Abs(s.X) <= 1e5 && Math.Abs(s.Y) <= 1e5 && s.Rules.Count <= MaxRules
            && s.Rules.All(r => c.Whens.TryGetValue(r.When, out var w) && (w.Min is null || r.N >= w.Min && r.N <= w.Max) && r.To >= 0 && r.To < brain.Count));
    }
    [GeneratedRegex("^#[0-9a-fA-F]{6}$")] private static partial Regex Color();
}
