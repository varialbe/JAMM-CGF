using System.Text.RegularExpressions;
using Jamm.Core.Merging;
using Jamm.Core.Patching;
using Jamm.ModMaker;
using UndertaleModLib;

namespace Jamm.Core.Building;

internal static class HarborRuntime
{
    internal const string Controller = "jmk_harbor_town_object_harbor";
    private const string Script = "jmk_harbor_town_script_";
    private const string ResearchScript = Script + "research";
    private static readonly Regex WeatherSpawnAnchor = new(
        @"fish\.base_lunge_mod\s*=\s*1(?:\.0+)?\s*;",
        RegexOptions.CultureInvariant);
    private static readonly Regex OceanSpawnAnchor = new(
        @"swimmer\.jmk_endless_ocean_fish\s*=\s*(?:true|1(?:\.0+)?)\s*;",
        RegexOptions.CultureInvariant);

    internal static void Apply(UndertaleData data, IReadOnlyDictionary<string, CodeText> baseline,
        Dictionary<string, string> recompile, Dictionary<string, string> generated, List<string> decisions)
    {
        if (data.GameObjects.ByName(Controller) is null) return;

        // Load [JAMM_Harbor] after the legacy INI fallback and before Rod_Other_10, boat/lure
        // fish_appraise(), and Analytics_Other_11 run during SaveManager_Other_13.
        const string load = "gml_Object_SaveManager_Other_13";
        string loadBody = Get(load);
        const string loadBranch = "if (sf > 0 || lf > 0)";
        int branchAt = loadBody.IndexOf(loadBranch, StringComparison.Ordinal);
        if (branchAt >= 0 && loadBody.IndexOf(loadBranch, branchAt + loadBranch.Length, StringComparison.Ordinal) < 0)
        {
            Put(load, loadBody.Insert(branchAt, $"with ({Controller}) {Script}save(false);\n"));
        }
        else
        {
            int close = loadBody.LastIndexOf("ini_close();", StringComparison.Ordinal);
            if (close < 0) throw Missing(load);
            Put(load, loadBody.Insert(close, $"with ({Controller}) {Script}save(false);\n"));
        }

        const string saveAnchor = "ini_close();\n    ini_open(\"meta.ini\");";
        foreach (int slotEvent in new[] { 14, 15 })
        {
            string name = $"gml_Object_SaveManager_Other_{slotEvent}";
            Replace(name, saveAnchor, $"with ({Controller}) {Script}save(true);\n    " + saveAnchor);
        }

        const string wallet = "gml_Object_Wallet_Draw_0";
        const string vanillaFormat = "number_to_dollar_string(min(floor(dollars), 999999999))";
        if (Get(wallet).Contains(vanillaFormat, StringComparison.Ordinal))
            Replace(wallet, vanillaFormat, Script + "format(dollars)");
        else
            decisions.Add($"WARNING: Harbor Town could not link '{wallet}'; the wallet display keeps its existing formatter.");

        // The rod's mouse and gamepad events share these two handlers.
        foreach (int rodEvent in new[] { 15, 16 })
        {
            string name = $"gml_Object_Rod_Other_{rodEvent}";
            Put(name, $"if (instance_exists({Controller}) && {Controller}.harbor_menu) exit;\n" + Get(name));
        }

        if (data.GameObjects.ByName(ConsoleMod.ObjectName) is not null)
        {
            const string console = "gml_Object_obj_jamm_console_Step_1";
            const string help = "ds_list_add(jamm_console_log, \"  help        : list commands\");";
            Replace(console, help, help + "\n    ds_list_add(jamm_console_log, \"  harbor      : list or set harbor levels and give money\");");
            const string clear = "else if (jamm_cmd == \"clear\")";
            Replace(console, clear, $$"""
                else if (jamm_cmd == "harbor" || string_pos("harbor ", jamm_cmd) == 1)
                {
                    ds_list_add(jamm_console_log, {{Script}}command(string_delete(jamm_cmd, 1, 7)));
                }
                {{clear}}
                """);
        }
        decisions.Add("Harbor Town: linked dock interaction, the wallet display, and main and backup save slots.");

        string Get(string name) => recompile.GetValueOrDefault(name) ?? baseline.GetValueOrDefault(name)?.Text ?? throw Missing(name);

        void Replace(string name, string anchor, string replacement)
        {
            string body = Get(name);
            int at = body.IndexOf(anchor, StringComparison.Ordinal);
            if (at < 0 || body.IndexOf(anchor, at + anchor.Length, StringComparison.Ordinal) >= 0)
                throw Missing(name);
            Put(name, body.Remove(at, anchor.Length).Insert(at, replacement));
        }

        void Put(string name, string source) => generated[name] = recompile[name] = source;
    }

    /// <summary>
    /// Applies Research Station bonuses where vanilla computes the underlying values.
    /// Runs after <see cref="ValueGuard"/> so the sell bonus applies after the profile's fish value cap.
    /// </summary>
    internal static void ApplyResearch(UndertaleData data, IReadOnlyDictionary<string, CodeText> baseline,
        Dictionary<string, string> recompile, Dictionary<string, string> generated)
    {
        if (data.GameObjects.ByName(Controller) is null) return;

        // Bite bonus: runs at the end of Rod_Other_10 so hat/rod/upgrade recomputes stay intact
        // and level 0 performs no fish loop at all.
        const string rodRefresh = "gml_Object_Rod_Other_10";
        Put(rodRefresh, Get(rodRefresh) + $$"""

            if (instance_exists({{Controller}}) && {{Controller}}.harbor_ready)
            {
                var jmk_harbor_bite = {{ResearchScript}}({{Controller}}.harbor_level[3], 1);
                if (jmk_harbor_bite > 0)
                {
                    with (Fish)
                    {
                        if (variable_instance_exists(id, "base_lunge_mod"))
                            base_lunge_mod *= (1 + jmk_harbor_bite);
                    }
                }
            }
            """);

        // Sale bonus: runs at the end of fish_appraise (after ValueGuard's cap) so respawns
        // and reloads always recompute cleanly; level 0 leaves value untouched.
        const string appraise = "gml_Script_fish_appraise";
        Put(appraise, Get(appraise) + $$"""

            if (instance_exists({{Controller}}) && {{Controller}}.harbor_ready)
            {
                var jmk_harbor_sell = {{ResearchScript}}({{Controller}}.harbor_level[3], 0);
                if (jmk_harbor_sell > 0)
                    value = min(110000000, round(value * (1 + jmk_harbor_sell)));
            }
            """);

        // Lure luck: re-sync against the current Lure.lunge_scale after Analytics_Other_11
        // so ABGroup[1] setting lunge_scale = 0.8 is preserved without compounding.
        const string analytics = "gml_Object_Analytics_Other_11";
        Put(analytics, Get(analytics) + $$"""

            if (instance_exists(Lure) && instance_exists({{Controller}}) && {{Controller}}.harbor_ready)
            {
                var jmk_harbor_luck = {{ResearchScript}}({{Controller}}.harbor_level[3], 2);
                with (Lure)
                {
                    var jmk_harbor_has_luck = variable_instance_exists(id, "harbor_applied_lunge_scale")
                        && variable_instance_exists(id, "harbor_base_lunge_scale");
                    var jmk_harbor_luck_active = jmk_harbor_has_luck && harbor_applied_lunge_scale != harbor_base_lunge_scale;
                    if (jmk_harbor_luck > 0 || jmk_harbor_luck_active)
                    {
                        var jmk_harbor_raw_lunge = (jmk_harbor_has_luck && lunge_scale == harbor_applied_lunge_scale)
                            ? harbor_base_lunge_scale
                            : lunge_scale;
                        var jmk_harbor_next_lunge = jmk_harbor_luck > 0 ? jmk_harbor_raw_lunge * (1 + jmk_harbor_luck) : jmk_harbor_raw_lunge;
                        harbor_base_lunge_scale = jmk_harbor_raw_lunge;
                        harbor_applied_lunge_scale = jmk_harbor_next_lunge;
                        if (lunge_scale != jmk_harbor_next_lunge) lunge_scale = jmk_harbor_next_lunge;
                    }
                }
            }
            """);

        // Keep dynamically spawned Weather Pack and Endless Ocean fish in sync with the bite bonus.
        // Match both source and decompiled boolean/number forms so re-decompiled archives still link.
        PatchOptionalSpawn("gml_Script_jamm_weather_population", WeatherSpawnAnchor, BiteSnippet("fish"));
        PatchOptionalSpawn("gml_Script_jmk_endless_ocean_load", OceanSpawnAnchor, BiteSnippet("swimmer"), insertBefore: true);

        string Get(string name) => recompile.GetValueOrDefault(name) ?? baseline.GetValueOrDefault(name)?.Text ?? throw Missing(name);
        void Put(string name, string source) => generated[name] = recompile[name] = source;

        void PatchOptionalSpawn(string name, Regex anchor, string snippet, bool insertBefore = false)
        {
            string? body = recompile.GetValueOrDefault(name) ?? baseline.GetValueOrDefault(name)?.Text;
            if (body is null) return;
            MatchCollection matches = anchor.Matches(body);
            if (matches.Count != 1)
                throw Missing(name, matches.Count == 0
                    ? "the expected fish spawn anchor was not found"
                    : $"expected 1 fish spawn anchor, found {matches.Count}");
            Match match = matches[0];
            int insertAt = insertBefore ? match.Index : match.Index + match.Length;
            Put(name, body.Insert(insertAt, snippet));
        }

        static string BiteSnippet(string target) => $$"""

            if (instance_exists({{Controller}}) && {{Controller}}.harbor_ready)
            {
                var jmk_harbor_bite = {{ResearchScript}}({{Controller}}.harbor_level[3], 1);
                if (jmk_harbor_bite > 0)
                {
                    if (variable_instance_exists({{target}}, "base_lunge_mod"))
                        {{target}}.base_lunge_mod *= (1 + jmk_harbor_bite);
                }
            }
            """;
    }

    private static InvalidDataException Missing(string name, string? detail = null) =>
        new(detail is null
            ? $"Harbor Town could not link '{name}'. Build with the August 16 legacy data.win and disable mods that replace this event."
            : $"Harbor Town could not link '{name}': {detail}. Build with the August 16 legacy data.win and disable mods that replace this script.");
}
