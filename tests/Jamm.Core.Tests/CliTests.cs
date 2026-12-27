using System.Text.Json;
using System.Text.Json.Serialization;
using Jamm.Cli;
using Jamm.Core;
using Jamm.ModMaker;
using UndertaleModLib;
using UndertaleModLib.Compiler;
using UndertaleModLib.Models;

namespace Jamm.Core.Tests;

/// <summary>CLI exit semantics, path-free reports and output safeguards.</summary>
public class CliTests
{
    [Fact]
    public void OnlyInspectReturnsTwoForYycAndErrorsReturnOne()
    {
        var file = YycFile();
        Assert.Equal(2, CommandExitCodes.ForFiles([file], inspecting: true));
        Assert.Equal(0, CommandExitCodes.ForFiles([file]));
        Assert.Equal(1, CommandExitCodes.ForFiles([file, file with { Error = "could not read missing.win" }]));
    }

    [Fact]
    public void YycReportsAndJsonHaveNoPercentageVerdictOrSourcePaths()
    {
        var file = YycFile();
        var comparison = AssetComparer.Compare(file, file);
        var result = new Phase0Result([file], [comparison]);
        string report = TextReport.Markdown(result);
        string table = TextReport.Comparison(comparison);
        Assert.Contains("NOT COMPARABLE: data.win is YYC (no bytecode)", table);
        Assert.DoesNotContain("%", table);
        Assert.DoesNotContain("unchanged", table);
        Assert.DoesNotContain("| code |", report[report.IndexOf("## Comparison with original", StringComparison.Ordinal)..]);
        Assert.DoesNotContain("/private/", report + TextReport.Summary(result, "/private/reports/phase0.md"));
        var options = new JsonSerializerOptions();
        options.Converters.Add(new JsonStringEnumConverter());
        string json = JsonSerializer.Serialize(result, options);
        Assert.DoesNotContain("/private/", json);
        Assert.Contains("\"OriginalCodeUnchangedPercent\":null", json);
        Assert.DoesNotContain("Diagnostic", json);
    }

    [Fact]
    public void NewWinOutputRequiresOptInAndCannotReplaceInputsOrExistingFiles()
    {
        string directory = Path.Combine(Path.GetTempPath(), $"jamm-output-{Guid.NewGuid():N}");
        Directory.CreateDirectory(directory);
        try
        {
            string input = Path.Combine(directory, "input.win");
            string output = Path.Combine(directory, "merged.win");
            File.WriteAllText(input, "synthetic input");
            Assert.Throws<ArgumentException>(() => OutputFile.Validate(output, [input]));
            OutputFile.Validate(output, [input], allowNewWin: true);
            Assert.Throws<ArgumentException>(() => OutputFile.Validate(input, [input], allowNewWin: true));
            File.WriteAllText(output, "existing");
            Assert.Throws<ArgumentException>(() => OutputFile.Validate(output, [input], allowNewWin: true));
            Assert.Equal("synthetic input", File.ReadAllText(input));
        }
        finally { Directory.Delete(directory, recursive: true); }
    }

    [Fact]
    public void OutputValidationResolvesFileAndDirectorySymlinks()
    {
        if (OperatingSystem.IsWindows()) return; // Symlink creation may require privileges on Windows.
        string directory = Path.Combine(Path.GetTempPath(), $"jamm-links-{Guid.NewGuid():N}");
        Directory.CreateDirectory(directory);
        try
        {
            string input = Path.Combine(directory, "input.dat");
            File.WriteAllText(input, "synthetic input");
            string link = Path.Combine(directory, "report.md");
            File.CreateSymbolicLink(link, input);
            Assert.Throws<ArgumentException>(() => OutputFile.Validate(link, [input], allowNewWin: true));
            Assert.Throws<ArgumentException>(() => OutputFile.Validate(link, [input]));
            string alias = Path.Combine(directory, "alias");
            Directory.CreateSymbolicLink(alias, directory);
            Assert.Throws<ArgumentException>(() => OutputFile.Validate(Path.Combine(alias, "input.dat"), [input], allowNewWin: true));
            File.Delete(alias);
        }
        finally { Directory.Delete(directory, recursive: true); }
    }

    [Fact]
    public void FishAiCliWritesJsonMarkdownAndDotToTemporaryDirectory()
    {
        string directory = Path.Combine(Path.GetTempPath(), $"jamm-fish-ai-{Guid.NewGuid():N}");
        Directory.CreateDirectory(directory);
        try
        {
            string archive = Path.Combine(directory, "synthetic.win");
            string output = Path.Combine(directory, "reports");
            using (var data = UndertaleData.CreateNew())
            {
                data.GeneralInfo.Major = 1; data.GeneralInfo.BytecodeVersion = 16;
                var fish = ModObjects.Create(data, "Fish", false);
                var species = ModObjects.Create(data, "SyntheticFish", false); species.ParentId = fish;
                var step = fish.EventHandlerFor(EventType.Step, (uint)EventSubtypeStep.EndStep, data);
                var compiler = new CompileGroup(data); compiler.QueueCodeReplace(step, "switch (state) { case 0: break; }"); ModObjects.Compile(compiler);
                using var stream = File.Create(archive); UndertaleIO.Write(stream, data);
            }
            var root = new DirectoryInfo(AppContext.BaseDirectory);
            while (root is not null && !File.Exists(Path.Combine(root.FullName, "src/Jamm.Cli/Jamm.Cli.csproj"))) root = root.Parent;
            Assert.NotNull(root);
            string cli = Path.Combine(root!.FullName, "src/Jamm.Cli/bin/Release/net10.0/cgfmm.dll");
            using var process = System.Diagnostics.Process.Start(new System.Diagnostics.ProcessStartInfo("dotnet")
            {
                ArgumentList = { cli, "fish-ai", "analyze", archive, "--out", output, "--dot", "--plan" },
                RedirectStandardOutput = true, RedirectStandardError = true, UseShellExecute = false
            })!;
            process.WaitForExit(30000);
            string stdout = process.StandardOutput.ReadToEnd(); string stderr = process.StandardError.ReadToEnd();
            Assert.True(process.ExitCode == 0, $"CLI failed ({process.ExitCode}). {stdout} {stderr}");
            Assert.True(File.Exists(Path.Combine(output, "fish-ai.json")));
            Assert.True(File.Exists(Path.Combine(output, "fish-ai.md")));
            Assert.True(File.Exists(Path.Combine(output, "fish-ai-plan.md")));
            Assert.Contains("Elapsed:", File.ReadAllText(Path.Combine(output, "fish-ai-plan.md")));
            Assert.NotEmpty(Directory.GetFiles(Path.Combine(output, "dot"), "*.dot"));
        }
        finally { Directory.Delete(directory, recursive: true); }
    }

    private static FileAnalysis YycFile() => new("data.win",
        new("data.win", 0, "hash", "game", "game", "2.0.0.0", "2023.6.0.0", "Post2022_0", 17, 0, true, true,
            new Dictionary<AssetKind, int> { [AssetKind.Code] = 0 }), [], null,
        new Dictionary<AssetKind, IReadOnlyList<AssetFingerprint>>(), "private diagnostic at /private/input/data.win");
}
