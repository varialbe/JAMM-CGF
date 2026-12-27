using System.Text.Json;
using System.Text.Json.Serialization;

namespace Jamm.Core.Workshop;

/// <summary>One drawing step: a filled or outlined path that shows when all conditions match the chosen parts.</summary>
/// <param name="If">Part names and the options they need. Null always shows.</param>
/// <param name="D">SVG path data.</param>
/// <param name="F">Fill color, or "a"/"b" for the player's colors.</param>
/// <param name="S">Outline color, or "a"/"b".</param>
/// <param name="W">Outline width.</param>
/// <param name="C">Index of the clip path.</param>
/// <param name="T">X position of a tail joint that moves while swimming.</param>
public sealed record WorkshopLayer(Dictionary<string, string>? If, string D, string? F, string? S, float W, int? C, float? T);
/// <summary>A choice of looks, such as the hull of a boat.</summary>
public sealed record WorkshopPart(string Label, Dictionary<string, string> Options);
/// <summary>A value the player can set.</summary>
public sealed record WorkshopStat(string Key, string Label, string Type, double Min, double Max, double Step, double[]? Values, Dictionary<string, string>? Options, JsonElement Def, string? Unit);
/// <summary>The first example of a kind.</summary>
public sealed record WorkshopStart(string Name, string Text, Dictionary<string, string> Parts, string A, string B);
/// <summary>Drawing layers with their clip paths.</summary>
public record WorkshopArtwork(float[] Box, WorkshopLayer[] Layers, string[] Clips);
/// <summary>Everything that can be built of one kind: fish, boat, rod or hat.</summary>
public sealed record WorkshopKind(string Label, float[] Box, WorkshopLayer[] Layers, string[] Clips, float[] Pic, int[]? Anchor, int[]? Card, Dictionary<string, int[]>? Deck,
    Dictionary<string, WorkshopPart> Parts, string A, string B, WorkshopStat[] Stats, WorkshopStart Start) : WorkshopArtwork(Box, Layers, Clips);
/// <summary>Something a fish can do in a state.</summary>
public sealed record WorkshopAct(string Label, string Icon, string Hue, double Pace, bool Lure, string Gml);
/// <summary>A reason to change the state.</summary>
public sealed record WorkshopWhen(string Label, double? Min, double? Max, double? Step, double? Def, string? Unit, string Gml, bool Ticks);
/// <summary>A ready-made behavior.</summary>
public sealed record WorkshopBrain(string Label, WorkshopState[] States);
/// <summary>Where fish live.</summary>
public sealed record WorkshopHome(int[] X, int[] Y);

/// <summary>All parts, sliders and fish states. The website reads the same file.</summary>
public sealed record WorkshopCatalog(string[] Colors, Dictionary<string, WorkshopKind> Kinds, WorkshopArtwork Cat, Dictionary<string, int[]> Sizes, Dictionary<string, WorkshopHome> Homes,
    Dictionary<string, WorkshopAct> Acts, Dictionary<string, string> Lights, Dictionary<string, WorkshopWhen> Whens, Dictionary<string, WorkshopBrain> Brains)
{
    internal static readonly JsonSerializerOptions Json = new() { PropertyNamingPolicy = JsonNamingPolicy.CamelCase, DefaultIgnoreCondition = JsonIgnoreCondition.WhenWritingNull };
    private static readonly Lazy<WorkshopCatalog> Loaded = new(() =>
    {
        using var stream = typeof(WorkshopCatalog).Assembly.GetManifestResourceStream("Jamm.Workshop.json") ?? throw new InvalidDataException("The workshop parts are missing from this build.");
        return JsonSerializer.Deserialize<WorkshopCatalog>(stream, Json)!;
    });
    /// <summary>The parts that ship with this version.</summary>
    public static WorkshopCatalog Current => Loaded.Value;
}
