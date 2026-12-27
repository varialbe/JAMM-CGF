using Jamm.ModMaker;

namespace Jamm.Core.Tests;

/// <summary>Focused tests for Fish AI state partition refinement.</summary>
public sealed class StateRefinementTests
{
    [Fact] public void ObservableStateValuesAreSingletons() => Assert.Equal(3, StateRefinement.Observable([0, 1, 2]).Count);
    [Fact] public void ObservableDuplicateValuesAreDeduplicated() => Assert.Equal(2, StateRefinement.Observable([0, 0, 1]).Count);
    [Fact] public void IdenticalHandlersGroupStructurally() => AssertBlock([State(0, "h"), State(1, "h")], [0, 1]);
    [Fact] public void DifferentHandlerCodeDoesNotGroup() => Assert.Empty(Refine(State(0, "a"), State(1, "b")));
    [Fact] public void DifferentEffectOrderSplitsStates()
    {
        var a = State(0, "h", [new("rng", "random"), new("rng", "irandom")]);
        var b = State(1, "h", [new("rng", "irandom"), new("rng", "random")]);
        Assert.Empty(Refine(a, b));
    }
    [Fact] public void DifferentQueryTargetSplitsStates() => Assert.Empty(Refine(State(0, "h", [new("query", "Wall")]), State(1, "h", [new("query", "Rock")] )));
    [Fact] public void DifferentEffectKindSplitsStates() => Assert.Empty(Refine(State(0, "h", [new("query", "Wall")]), State(1, "h", [new("write", "x")] )));
    [Fact] public void DifferentGuardTextSplitsSuccessorSignatures() => Assert.Empty(Refine(State(0, "h", successors: [new("x > 0", 2)]), State(1, "h", successors: [new("x >= 0", 2)]), State(2, "z")));
    [Fact] public void DifferentSuccessorBlockSplitsStates() => Assert.Empty(Refine(State(0, "h", successors: [new("", 2)]), State(1, "h", successors: [new("", 3)]), State(2, "z"), State(3, "q")));
    [Fact] public void SameSuccessorBlocksPreserveGrouping() => AssertBlock([State(0, "h", successors: [new("ok", 2)]), State(1, "h", successors: [new("ok", 2)]), State(2, "z")], [0, 1]);
    [Fact] public void RefinementPropagatesDifferenceThroughSeveralEdges()
    {
        var result = Refine(State(0, "h", successors: [new("", 1)]), State(2, "h", successors: [new("", 3)]), State(1, "x"), State(3, "y"));
        Assert.Empty(result);
    }
    [Fact] public void StructuralGroupsAreSortedByState() => Assert.Equal(new[] { 1, 4 }, Refine(State(4, "h"), State(1, "h")).Single());
    [Fact] public void EffectlessSameHandlersGroup() => AssertBlock([State(0, "same"), State(5, "same")], [0, 5]);
    [Fact] public void DifferentRngFunctionSplitsStates() => Assert.Empty(Refine(State(0, "h", [new("rng", "random")]), State(1, "h", [new("rng", "irandom")] )));
    [Fact] public void EmptyInputHasNoGroups() => Assert.Empty(StateRefinement.Structural(Array.Empty<StateRefinementInput>()));

    private static StateRefinementInput State(int id, string handler, IReadOnlyList<StateEffectSignature>? effects = null, IReadOnlyList<StateSuccessorSignature>? successors = null)
        => new(id, handler, effects ?? [], successors ?? []);
    private static IReadOnlyList<IReadOnlyList<int>> Refine(params StateRefinementInput[] inputs) => StateRefinement.Structural(inputs);
    private static void AssertBlock(StateRefinementInput[] input, int[] expected) => Assert.Contains(Refine(input), b => b.SequenceEqual(expected));
}
