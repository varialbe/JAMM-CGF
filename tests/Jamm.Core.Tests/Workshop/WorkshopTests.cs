using System.Text.Json;
using System.Text.Json.Nodes;
using Jamm.Core.Workshop;

namespace Jamm.Core.Tests.Workshop;

public sealed class WorkshopTests
{
    private static JsonArray Golden() => JsonNode.Parse(File.ReadAllText(Path.Combine(AppContext.BaseDirectory, "Workshop", "golden.json")))!.AsArray();

    [Fact]
    public void AppAndWebsiteMakeTheSameFiles()
    {
        var all = Golden();
        Assert.True(all.Count >= 15);
        foreach (var entry in all)
        {
            var design = WorkshopDesign.Parse(entry!["design"]!.ToJsonString());
            Assert.NotNull(design);
            var art = entry["art"]!; var origin = art["origin"]?.AsArray();
            var files = WorkshopMod.Files(design, new((int?)art["frames"] ?? 1, (int?)origin?[0] ?? 0, (int?)origin?[1] ?? 0));
            var expected = entry["files"]!.AsObject();
            Assert.Equal(expected.Select(f => f.Key).Order(), files.Keys.Order());
            foreach (var (path, content) in expected)
                if (path.EndsWith(".json", StringComparison.Ordinal))
                {
                    var actual = JsonNode.Parse(files[path])!.AsObject(); var wanted = JsonNode.Parse((string)content!)!.AsObject();
                    if (path == "design.json") { actual.Remove("picture"); wanted.Remove("picture"); }
                    Assert.Equal(Plain(wanted), Plain(actual));
                }
                else Assert.Equal((string)content!, files[path]);
        }
    }
    // Same order and same numbers, whatever way they are written.
    private static string Plain(JsonNode? node) => node switch
    {
        JsonObject o => "{" + string.Join(",", o.OrderBy(p => p.Key, StringComparer.Ordinal).Select(p => p.Key + ":" + Plain(p.Value))) + "}",
        JsonArray a => "[" + string.Join(",", a.Select(Plain)) + "]",
        JsonValue v when v.GetValueKind() == JsonValueKind.Number => double.Parse(v.ToJsonString(), System.Globalization.CultureInfo.InvariantCulture).ToString("R", System.Globalization.CultureInfo.InvariantCulture),
        null => "null",
        _ => node.GetValueKind() == JsonValueKind.String ? "\"" + node.GetValue<string>() + "\"" : node.ToJsonString()
    };

    [Fact]
    public void EveryKindStartsValidAndSurvivesSaving()
    {
        foreach (string kind in WorkshopCatalog.Current.Kinds.Keys)
        {
            var design = WorkshopDesign.Fresh(kind);
            Assert.True(design.IsValid());
            Assert.Equal(design.ToJson(), WorkshopDesign.Parse(design.ToJson())!.ToJson());
        }
    }

    [Fact]
    public void DamagedDesignsAreRefused()
    {
        Assert.Null(WorkshopDesign.Parse("nope"));
        Assert.Null(WorkshopDesign.Parse("{}"));
        Assert.Null(WorkshopDesign.Parse("null"));
        var fish = WorkshopDesign.Fresh("fish");
        fish.Set("speed", 99); Assert.False(fish.IsValid());
        fish = WorkshopDesign.Fresh("fish"); fish.Brain![0].Rules[0].To = 7; Assert.False(fish.IsValid());
        fish = WorkshopDesign.Fresh("fish"); fish.Parts["body"] = "whale"; Assert.False(fish.IsValid());
        var boat = WorkshopDesign.Fresh("boat"); boat.A = "red"; Assert.False(boat.IsValid());
        boat = WorkshopDesign.Fresh("boat"); boat.Stats.Remove("room"); Assert.False(boat.IsValid());
    }
}
