using Jamm.Core.Building;
using Jamm.Core.Patching;
using UndertaleModLib;
using UndertaleModLib.Compiler;
using UndertaleModLib.Models;

namespace Jamm.Core.Tests;

public sealed class AssetTypeInferenceTests
{
    private static readonly Dictionary<string, string[]> Base = new(StringComparer.Ordinal)
    { ["objects"] = ["obj_a", "obj_b"], ["sprites"] = ["spr_a", "spr_b"], ["scripts"] = [] };
    private static readonly Dictionary<string, string[]> Mod = new(StringComparer.Ordinal)
    { ["objects"] = ["obj_a", "obj_b", "Charm", "Wood"], ["sprites"] = ["spr_a", "spr_b", "spr_charm"], ["scripts"] = ["give_item"] };

    private static (Dictionary<string, string> Code, IReadOnlyList<string> Warnings) Run(params (string Entry, string Text)[] code)
    {
        var texts = code.ToDictionary(c => c.Entry, c => c.Text, StringComparer.Ordinal);
        var inference = new AssetTypeInference(texts, Base, Mod, texts.Keys.ToHashSet(StringComparer.Ordinal), "Test mod");
        return (texts.ToDictionary(t => t.Key, t => inference.Apply(t.Key, t.Value)), inference.Warnings);
    }

    private static string Object(string name) => AssetSymbols.LiteralSymbol("objects", name);

    [Fact]
    public void ProvesArraysAcrossScriptsThroughLocalsAndMembers()
    {
        var (code, warnings) = Run(("create", "result[0] = 2; cost[0] = 3; result[1] = -1;"),
            ("draw", "var spr = object_get_sprite(data.result[k]); draw_text(x, y, data.cost[k]);"));
        Assert.Equal($"result[0] = {Object("Charm")}; cost[0] = 3; result[1] = -1;", code["create"]);
        Assert.Empty(warnings);
    }

    [Fact]
    public void ProvesScriptArgumentsComparisonsAndSwitchCases()
    {
        var (code, _) = Run(("gml_Script_give_item", "var item = argument1; if (item == 3) { count += 1; } switch (item) { case 2: a = 1; break; } if (object_exists(item)) { b = 1; }"),
            ("press", "give_item(2, 3, 1);"));
        Assert.Contains($"item == {Object("Wood")}", code["gml_Script_give_item"]);
        Assert.Contains($"case {Object("Charm")}:", code["gml_Script_give_item"]);
        Assert.Equal($"give_item(2, {Object("Wood")}, 1);", code["press"]);
    }

    [Theory]
    [InlineData("thing = 2; object_exists(thing); total = thing * 2;")]
    [InlineData("thing = 2; object_exists(thing); sprite_exists(thing);")]
    [InlineData("thing = 2; object_exists(thing); thing = 900;")]
    [InlineData("thing = 2; object_exists(thing); thing = \"text\";")]
    public void ContradictingUsesKeepTheNumberAndWarn(string text)
    {
        var (code, warnings) = Run(("create", text));
        Assert.Equal(text, code["create"]);
        Assert.Contains("CGF-ASSETID-001", Assert.Single(warnings));
    }

    [Fact]
    public void ContradictingArgumentOnlyBlocksItself()
    {
        var (code, warnings) = Run(("gml_Script_give_item", "if (argument0 == 0) { tier = argument1 - 2; } var item = argument1; if (object_exists(item)) { slot[0] = item; }"),
            ("press", "give_item(1, 3);"), ("start", "slot[0] = 3; for (var o = 0; o < 9; o++) { if (object_exists(o) && o != 2) { n = 1; } }"));
        Assert.Equal("give_item(1, 3);", code["press"]);
        Assert.StartsWith($"slot[0] = {Object("Wood")};", code["start"]);
        Assert.Contains($"o != {Object("Charm")}", code["start"]);
        Assert.Contains("number 3 in code 'press'", Assert.Single(warnings));
    }

    [Fact]
    public void UnrelatedNumbersAndLocalsOfOtherScriptsAreIgnored()
    {
        var (code, warnings) = Run(("a", "var value = 2; price = 2; x = 3;"), ("b", "var value = other_id; object_exists(value);"));
        Assert.Equal("var value = 2; price = 2; x = 3;", code["a"]);
        Assert.Empty(warnings);
    }

    [Fact]
    public void SevenModsKeepTheirOwnObjectsInEveryLoadOrder()
    {
        using var temp = new TemporaryDirectory();
        string basePath = temp.PathFor("base.win");
        Write(basePath, d => Add(d, -1));
        using var original = GameFileLoader.Load(basePath);
        var inputs = Enumerable.Range(0, 7).Select(m =>
        {
            string path = temp.PathFor($"mod{m}.win");
            Write(path, d => Add(d, m));
            using var mod = GameFileLoader.Load(path);
            return new BuildInput(PatchBuilder.Create(original, mod, $"Mod {m}"), path);
        }).ToArray();
        foreach (int[] order in new[] { new[] { 0, 1, 2, 3, 4, 5, 6 }, [6, 3, 0, 5, 2, 4, 1], [4, 5, 6, 0, 1, 2, 3] })
        {
            string output = temp.PathFor($"merged{order[0]}.win");
            // Mod 3 is the overhaul: its objects come first although it is not first in the load order.
            ArchiveBuilder.Build(basePath, order.Select(m => inputs[m] with { IsBase = m == 3 }).ToArray(), output);
            using var merged = GameFileLoader.Load(output);
            var names = merged.Data.GameObjects.Select(o => o.Name.Content).ToArray();
            int vanilla = original.Data.GameObjects.Count;
            Assert.Equal(["Pad3", "Charm3"], names[vanilla..(vanilla + 2)]);
            for (int m = 0; m < 7; m++)
            {
                var code = merged.Data.Code.Single(c => c.Name.Content == $"recipes{m}");
                var numbers = code.Instructions.Select(i => i.Kind == UndertaleInstruction.Opcode.PushI ? (int)i.ValueShort : -1).ToArray();
                Assert.Contains(Array.IndexOf(names, $"Charm{m}"), numbers);
                Assert.Contains(5000 + m, numbers);
            }
        }

        static void Add(UndertaleData d, int m)
        {
            if (m < 0) return;
            d.GameObjects.Add(new() { Name = d.Strings.MakeString($"Pad{m}") });
            d.GameObjects.Add(new() { Name = d.Strings.MakeString($"Charm{m}") });
            var recipes = UndertaleCode.CreateEmptyEntry(d, $"recipes{m}");
            var draw = UndertaleCode.CreateEmptyEntry(d, $"draw{m}");
            var compiler = new CompileGroup(d);
            compiler.QueueCodeReplace(recipes, $"result{m}[0] = {d.GameObjects.Count - 1}; cost{m}[0] = {5000 + m};");
            compiler.QueueCodeReplace(draw, $"sprite_index = object_get_sprite(result{m}[0]);");
            Assert.True(compiler.Compile().Successful);
        }
    }

    [Fact]
    public void JammObjectsComeAfterOtherModsInEveryLoadOrder()
    {
        using var temp = new TemporaryDirectory();
        string basePath = temp.PathFor("base.win"), jammPath = temp.PathFor("jamm.win"), modPath = temp.PathFor("mod.win"), output = temp.PathFor("merged.win");
        Write(basePath, _ => { });
        Write(jammPath, d => d.GameObjects.Add(new() { Name = d.Strings.MakeString("obj_jamm_example") }));
        Write(modPath, d => d.GameObjects.Add(new() { Name = d.Strings.MakeString("Charm") }));
        using var original = GameFileLoader.Load(basePath);
        using var jamm = GameFileLoader.Load(jammPath);
        using var mod = GameFileLoader.Load(modPath);
        ArchiveBuilder.Build(basePath, [new(PatchBuilder.Create(original, jamm, "JAMM"), jammPath), new(PatchBuilder.Create(original, mod, "Mod"), modPath)], output);
        using var merged = GameFileLoader.Load(output);
        Assert.Equal(["fish", "Charm", "obj_jamm_example"], merged.Data.GameObjects.Select(o => o.Name.Content));
    }

    [Fact]
    public void UnusedDuplicateCodeGetsItsOwnNameButTwoUsedEntriesDoNot()
    {
        using var temp = new TemporaryDirectory();
        string path = temp.PathFor("dup.win");
        Write(path, d =>
        {
            var used = UndertaleCode.CreateEmptyEntry(d, "twice"); UndertaleCode.CreateEmptyEntry(d, "other").Name = used.Name;
            d.Scripts.Add(new() { Name = d.Strings.MakeString("caller"), Code = used });
            var a = UndertaleCode.CreateEmptyEntry(d, "both"); var b = UndertaleCode.CreateEmptyEntry(d, "both2"); b.Name = a.Name;
            d.Scripts.Add(new() { Name = d.Strings.MakeString("s1"), Code = a }); d.Scripts.Add(new() { Name = d.Strings.MakeString("s2"), Code = b });
        });
        using var file = GameFileLoader.Load(path);
        Assert.Equal("twice", file.Data.Scripts.Single(s => s.Name.Content == "caller").Code.Name.Content);
        Assert.Contains(file.Data.Code, c => c.Name.Content == "twice__unused1");
        Assert.Equal(2, file.Data.Code.Count(c => c.Name.Content == "both"));
        Assert.Contains(file.Warnings, w => w.Contains("twice__unused1", StringComparison.Ordinal));
    }

    private static void Write(string path, Action<UndertaleData> edit)
    {
        using var data = UndertaleData.CreateNew();
        data.GeneralInfo.Major = 1; data.GeneralInfo.Build = 1773;
        data.GameObjects.Add(new() { Name = data.Strings.MakeString("fish") });
        var code = UndertaleCode.CreateEmptyEntry(data, "test_code");
        var compiler = new CompileGroup(data); compiler.QueueCodeReplace(code, "x = 1;");
        Assert.True(compiler.Compile().Successful);
        edit(data);
        using var stream = File.Create(path); UndertaleIO.Write(stream, data);
    }

    private sealed class TemporaryDirectory : IDisposable
    {
        private readonly string directory = Path.Combine(Path.GetTempPath(), "cgfmm-tests-" + Guid.NewGuid().ToString("N"));
        internal TemporaryDirectory() => Directory.CreateDirectory(directory);
        internal string PathFor(string name) => Path.Combine(directory, name);
        public void Dispose() => Directory.Delete(directory, true);
    }
}
