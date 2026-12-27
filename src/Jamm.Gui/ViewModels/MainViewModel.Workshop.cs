using Jamm.Core.Management;

namespace Jamm.Gui.ViewModels;

public sealed partial class MainViewModel
{
    /// <summary>Folder for designs and packages made in the Create tab.</summary>
    public string WorkshopFolder => Path.Combine(store.Root, "workshop");

    /// <summary>Writes a package from the Create tab, builds it and enables it in the selected profile. Returns a message when that did not work.</summary>
    public async Task<string?> AddWorkshopModAsync(string id, Action<string> write)
    {
        string folder = Path.Combine(WorkshopFolder, id); string? problem = "Choose your game first. JAMM then adds the mod.";
        await AfterSetupAsync(() => RunAsync("Adding your mod", async (token, progress) =>
        {
            problem = "The mod was not added.";
            try
            {
                await Task.Run(() =>
                {
                    write(folder);
                    var library = new ModLibrary(store); var known = library.Metadata().FirstOrDefault(m => m.PackageId == id && m.SourceFolder is { } f && Path.GetFullPath(f) == Path.GetFullPath(folder));
                    var mod = (known is null ? library.Add(folder, progress: progress.Report, cancellationToken: token) : library.Rebuild(known.Id, progress: progress.Report, cancellationToken: token)).Mod;
                    var profiles = new ProfileLibrary(store); string? profile = SelectedProfile ?? profiles.List().FirstOrDefault()?.Name;
                    if (profile is null) { profile = "default"; profiles.CreateEmpty(profile); }
                    if (SelectedProfile is null) profiles.Use(profile);
                    var p = profiles.Get(profile); if (!p.EnabledMods.Contains(mod.Id)) profiles.Update(profile, p.Mods.Contains(mod.Id) ? p.Mods : [.. p.Mods, mod.Id], p.DisabledMods.Where(d => d != mod.Id), progress.Report);
                }, token);
                problem = null;
            }
            catch (Exception ex) when (ex is not OperationCanceledException) { problem = "Could not add your mod: " + ex.Message; ReportError(problem); }
            await ReloadAsync(); if (problem is null) Message("Your mod is ready. Press Play to apply your mods and start the game.");
        }));
        return problem;
    }
}
