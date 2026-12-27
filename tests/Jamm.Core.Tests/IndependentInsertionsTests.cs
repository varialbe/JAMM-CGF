using Jamm.Core.Merging;

namespace Jamm.Core.Tests;

public sealed class IndependentInsertionsTests
{
    private static MergeHunk Hunk(params string[] texts) => new(3, 0, "CONFLICT", "list", "",
        texts.Select((t, i) => new MergeVersion($"M{i}", t)).ToArray(), null, [], string.Concat(texts));

    [Fact]
    public void ConsoleInputGuardIsKeptInFrontOfAnotherEdit()
    {
        const string guard = "if (global.open)\n{\n    exit;\n}\njamm_console_guard_marker = 0;\n", vanilla = "volume += 0.25;\nif (volume > 1)\n{\n    volume = 0;\n}\n",
            edited = "if (volume < 0.1)\n{\n    volume = 0;\n}\n";
        foreach (var versions in new[] { new MergeVersion[] { new("Mod", edited), new("Console", guard + vanilla) }, [new("Console", guard + vanilla), new("Mod", edited)] })
        {
            var hunk = Assert.Single(ThreeWayMerge.Merge(vanilla, versions).Hunks, h => h.Status == "CONFLICT");
            Assert.StartsWith(guard + "if (volume < 0.1)\n", IndependentInsertions.WithInputGuard(hunk));
        }
        // Two different edits, or an insertion that is not the guard, still need a decision.
        var three = ThreeWayMerge.Merge(vanilla, [new("A", edited), new("B", edited.Replace("0.1", "0.2")), new("Console", guard + vanilla)]);
        Assert.All(three.Hunks.Where(h => h.Status == "CONFLICT"), h => Assert.Null(IndependentInsertions.WithInputGuard(h)));
        var other = ThreeWayMerge.Merge(vanilla, [new("A", edited), new("B", "exit;\n" + vanilla)]);
        Assert.All(other.Hunks.Where(h => h.Status == "CONFLICT"), h => Assert.Null(IndependentInsertions.WithInputGuard(h)));
    }

    [Fact]
    public void DisjointParticleBlocksAreUnioned()
    {
        var hunk = Hunk("water_drip = part_type_create();\npart_type_shape(water_drip, 3);\n",
            "global.pt_whirl = part_type_create();\npart_type_shape(global.pt_whirl, 6);\n");
        Assert.True(IndependentInsertions.CanUnion(hunk));
    }

    [Fact]
    public void SameVariableOrCrossReadIsNotUnioned()
    {
        Assert.False(IndependentInsertions.CanUnion(Hunk("speed = 1;\n", "speed = 2;\n")));
        Assert.False(IndependentInsertions.CanUnion(Hunk("a = 1;\n", "b = a + 1;\n")));
        Assert.False(IndependentInsertions.CanUnion(Hunk("global.x = 1;\n", "global.x += 1;\n")));
    }

    [Fact]
    public void DifferentGlobalsDoNotCollide()
    {
        Assert.True(IndependentInsertions.CanUnion(Hunk("global.a = 1;\n", "global.b = 2;\n")));
    }
}
