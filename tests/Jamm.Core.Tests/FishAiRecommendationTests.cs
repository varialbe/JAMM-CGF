using Jamm.ModMaker;

namespace Jamm.Core.Tests;

/// <summary>Checks conservative recommendation eligibility predicates.</summary>
public sealed class FishAiRecommendationTests
{
    [Fact]
    public void SleepCandidateAllowsOnlySelfFieldWrites()
    {
        var summary = Effects(writes: [new(FishReceiverKind.SelfInstance, null, "x")]);
        Assert.True(FishMachine.IsSleepSafeSummary(summary, "SyntheticFish"));
    }

    [Fact]
    public void SleepCandidateRejectsOtherFieldWrites()
    {
        var summary = Effects(writes: [new(FishReceiverKind.Other, "Other", "x")]);
        Assert.False(FishMachine.IsSleepSafeSummary(summary, "SyntheticFish"));
    }

    [Fact]
    public void SleepCandidateRejectsQueriesAndRng()
    {
        Assert.False(FishMachine.IsSleepSafeSummary(Effects(queries: [new("entry", "collision_point", "Rock", true, "x,y,Rock")]), "SyntheticFish"));
        Assert.False(FishMachine.IsSleepSafeSummary(Effects(rng: ["random"]), "SyntheticFish"));
    }

    [Fact]
    public void SleepCandidateRejectsLifecycleUnknownAndEventDispatch()
    {
        Assert.False(FishMachine.IsSleepSafeSummary(Effects(external: true), "SyntheticFish"));
        Assert.False(FishMachine.IsSleepSafeSummary(Effects(unknown: true), "SyntheticFish"));
        Assert.False(FishMachine.IsSleepSafeSummary(Effects(calls: ["event_perform"]), "SyntheticFish"));
    }

    private static EntryEffects Effects(IReadOnlyList<Location>? writes = null, IReadOnlyList<QuerySite>? queries = null,
        IReadOnlyList<string>? rng = null, bool external = false, bool unknown = false, IReadOnlyList<string>? calls = null)
        => new("entry", [], writes ?? [], calls ?? [], queries ?? [], [], rng ?? [], external, unknown, []);
}
