using System.Text.Json.Serialization;

namespace Jamm.ModMaker;

/// <summary>Conservative receiver category for a variable access.</summary>
[JsonConverter(typeof(JsonStringEnumConverter))]
public enum FishReceiverKind
{
    /// <summary>Local variable.</summary>
    Local,
    /// <summary>Function argument.</summary>
    Argument,
    /// <summary>Current instance.</summary>
    SelfInstance,
    /// <summary>Other instance in a with block.</summary>
    Other,
    /// <summary>Global storage.</summary>
    GlobalStorage,
    /// <summary>Known object family.</summary>
    ObjectFamily,
    /// <summary>Specific instance expression.</summary>
    Instance,
    /// <summary>Unresolved instance receiver.</summary>
    AnyInstance
}

/// <summary>Phases in the common fish End Step execution order.</summary>
[JsonConverter(typeof(JsonStringEnumConverter))]
public enum FishTransitionPhase
{
    /// <summary>Runs before switch dispatch.</summary>
    PreDispatch,
    /// <summary>Runs within one dispatch arm.</summary>
    Dispatch,
    /// <summary>Runs after switch dispatch.</summary>
    PostDispatch,
    /// <summary>Runs in another event.</summary>
    OtherEventHandler
}

/// <summary>One field read or write, including its possible receiver.</summary>
public sealed record Location(FishReceiverKind Receiver, string? Target, string Field, int? ConstantIndex = null);

/// <summary>Stable diagnostic emitted when analysis cannot prove an effect.</summary>
public sealed record FishAiDiagnostic(string Code, string Entry, string Message);

/// <summary>One spatial or instance query found in an entry.</summary>
public sealed record QuerySite(string Entry, string Function, string TargetText, bool IsConstantObject, string Arguments);

/// <summary>One direct or transitive state access.</summary>
public sealed record StateAccess(string Entry, Location Location, bool IsWrite, string Context, string? Value = null);

/// <summary>Resolved script call with the caller receiver context.</summary>
public sealed record ScriptCallSite(string Function, FishReceiverKind Receiver, string? Target);
/// <summary>Repeated query call pair found within one AST block.</summary>
public sealed record CseSite(string Entry, string Function, string Arguments, int Occurrences);

/// <summary>One stable, evidence-backed Fish AI recommendation.</summary>
public sealed record FishAiRecommendation(string Id, string Rule, string Entry, string Function, string Target, string Evidence, IReadOnlyList<string>? CallSites = null);

/// <summary>Summary of direct effects in one code entry.</summary>
public sealed record EntryEffects(
    string Entry,
    IReadOnlyList<Location> Reads,
    IReadOnlyList<Location> Writes,
    IReadOnlyList<string> Calls,
    IReadOnlyList<QuerySite> Queries,
    IReadOnlyList<StateAccess> StateAccesses,
    IReadOnlyList<string> RngCalls,
    bool HasExternal,
    bool HasUnknown,
    IReadOnlyList<FishAiDiagnostic> Diagnostics,
    IReadOnlyList<ScriptCallSite>? ScriptCallSites = null,
    IReadOnlyList<CseSite>? CseSites = null,
    IReadOnlyList<string>? DiscardedScriptCalls = null,
    bool HasLeadingPureReturnGuard = false);

/// <summary>One observed state transition.</summary>
public sealed record Transition(int? From, int? To, string Guard, string Entry, FishTransitionPhase Phase, bool IsExternal = false);

/// <summary>Dispatch arm mapping a numeric state to its handler.</summary>
public sealed record DispatchArm(int State, string Handler);

/// <summary>Analysis result for one concrete fish species.</summary>
public sealed record FishSpeciesReport(
    string Species,
    string Tier,
    bool FishSleepEligible,
    string FishSleepReason,
    IReadOnlyList<string> InheritanceChain,
    IReadOnlyDictionary<string, string> EffectiveHandlers,
    IReadOnlyList<DispatchArm> Dispatch,
    IReadOnlyList<int> ReachableStates,
    IReadOnlyList<int> DeadDispatchStates,
    IReadOnlyList<Transition> Transitions,
    IReadOnlyList<QuerySite> Queries,
    IReadOnlyList<string> RngCalls,
    IReadOnlyList<string> Recommendations,
    IReadOnlyList<FishAiDiagnostic> Diagnostics,
    IReadOnlyList<IReadOnlyList<int>> ObservablePartitions,
    IReadOnlyList<IReadOnlyList<int>> StructuralPartitions,
    string InitialState = "unset",
    IReadOnlyList<StateAccess>? ExternalReaders = null,
    IReadOnlyList<StateAccess>? ExternalWriters = null,
    int ExternalReaderCount = 0,
    int ExternalWriterCount = 0,
    IReadOnlyList<FishAiRecommendation>? RecommendationDetails = null,
    IReadOnlyList<string>? EquivalentHandlers = null,
    IReadOnlyList<string>? SwitchOrder = null);

/// <summary>Options for read-only Fish AI analysis.</summary>
public sealed record FishAiAnalysisOptions(IReadOnlySet<string>? Species = null, bool IncludeDot = false);

/// <summary>Archive-wide aggregates derived from species reports.</summary>
public sealed record FishAiArchiveSummary(int SpeciesWithStructuralGroups, int ProvenDeadArms,
    IReadOnlyList<string> ProvenanceNotes, IReadOnlyList<string> TopQuerySites,
    IReadOnlyDictionary<string, int> RecommendationCounts,
    IReadOnlyDictionary<string, IReadOnlyList<string>>? RecommendationExamples = null,
    IReadOnlyList<FishAiRecommendation>? Recommendations = null);

/// <summary>Deterministic archive-wide Fish AI report with renderers.</summary>
public sealed record FishAiReport(string ArchiveVersion, int EntriesAnalyzed, int UnknownEntries,
    IReadOnlyList<FishSpeciesReport> Species, IReadOnlyList<FishAiDiagnostic> Diagnostics,
    int RoomPlacedFishObjects = 0, int InstanceCreateFishTargets = 0, int LeafFishObjects = 0,
    FishAiArchiveSummary? ArchiveSummary = null)
{
    /// <summary>Returns stable indented JSON for this report.</summary>
    public string ToJson() => FishAiReportRenderer.Json(this);
    /// <summary>Returns stable Markdown for this report.</summary>
    public string ToMarkdown() => FishAiReportRenderer.Markdown(this);
    /// <summary>Returns a Graphviz DOT graph for one species.</summary>
    public string ToDot(string species) => FishAiReportRenderer.Dot(this.Species.Single(s => s.Species == species));
}
