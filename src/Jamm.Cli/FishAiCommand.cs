using Jamm.Core;
using Jamm.ModMaker;

namespace Jamm.Cli;

/// <summary>Fish AI analysis-only CLI command.</summary>
internal static class FishAiCommand
{
    internal static int Run(string[] args)
    {
        if (args.Length == 0 || args[0] != "analyze") throw new ArgumentException("Use: cgfmm fish-ai analyze <archive.win> --out <directory> [--species A,B] [--dot] [--plan] [--verbose].");
        if (args.Length < 2) throw new ArgumentException("fish-ai analyze needs an archive path.");
        string archive = args[1]; string? output = null; string? speciesArg = null; bool dot = false; bool plan = false;
        for (int i = 2; i < args.Length; i++)
        {
            if (args[i] == "--dot") { dot = true; continue; }
            if (args[i] == "--plan") { plan = true; continue; }
            if (args[i] is "--out" or "--species")
            {
                if (++i >= args.Length || args[i].StartsWith("--", StringComparison.Ordinal)) throw new ArgumentException($"{args[i - 1]} needs a value.");
                if (args[i - 1] == "--out") { if (output is not null) throw new ArgumentException("--out was given twice."); output = args[i]; }
                else { if (speciesArg is not null) throw new ArgumentException("--species was given twice."); speciesArg = args[i]; }
                continue;
            }
            throw new ArgumentException($"Unknown fish-ai option '{args[i]}'.");
        }
        if (output is null) throw new ArgumentException("fish-ai analyze requires --out <directory>.");
        if (!File.Exists(archive)) throw new FileNotFoundException($"Archive '{Path.GetFileName(archive)}' was not found. Pass a readable data.win file.");
        string fullOut = Path.GetFullPath(output); Directory.CreateDirectory(fullOut);
        var filter = speciesArg is null ? null : speciesArg.Split(',', StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries).ToHashSet(StringComparer.Ordinal);
        using var loaded = GameFileLoader.Load(archive);
        FishAiReport report = FishAiAnalysis.Analyze(loaded.Data, new FishAiAnalysisOptions(filter, dot));
        if (plan)
        {
            var rewrite = FishAiRewrites.Apply(loaded.Data, new FishAiRewriteOptions(StateFrequencies: FishAiRewrites.DefaultStateFrequencies));
            var markdown = new System.Text.StringBuilder("# Fish AI rewrite plan\n\n")
                .AppendLine($"Elapsed: {rewrite.Elapsed.TotalMilliseconds:0.###} ms")
                .AppendLine($"Applied entries: {rewrite.AppliedEntries}")
                .AppendLine().AppendLine("## Decisions").AppendLine();
            foreach (string decision in rewrite.Decisions) markdown.Append("- ").AppendLine(decision);
            File.WriteAllText(Path.Combine(fullOut, "fish-ai-plan.md"), markdown.ToString());
        }
        File.WriteAllText(Path.Combine(fullOut, "fish-ai.json"), report.ToJson());
        File.WriteAllText(Path.Combine(fullOut, "fish-ai.md"), report.ToMarkdown());
        if (dot)
        {
            string dotDir = Path.Combine(fullOut, "dot"); Directory.CreateDirectory(dotDir);
            foreach (var item in report.Species) File.WriteAllText(Path.Combine(dotDir, SafeFile(item.Species) + ".dot"), report.ToDot(item.Species));
        }
        Console.WriteLine($"Fish AI analysis: {report.Species.Count} species, {report.EntriesAnalyzed} entries, {report.UnknownEntries} unknown entries. Reports written to '{fullOut}'.");
        return 0;
    }
    private static string SafeFile(string value) => string.Concat(value.Select(c => char.IsLetterOrDigit(c) || c is '-' or '_' ? c : '_'));
}
