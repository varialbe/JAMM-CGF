using Jamm.ModMaker;
using UndertaleModLib;
using UndertaleModLib.Models;

namespace Jamm.Core.Tests;

/// <summary>Checks that the harbor-values and ocean-sonar bench scenes validate inputs and compile cleanly.</summary>
public sealed class BenchValueScenesTests
{
    [Fact]
    public void HarborValuesCompilesAndCallsRealEventsAndScripts()
    {
        using var data = CreateSyntheticGame(
            ["SaveManager", "GameModeMenu", "Girl", "Rod", "Lure", "Fish", "Analytics", "UpgradeData", "CatalogData", "GearData", "Fez", "jmk_harbor_town_object_harbor"],
            ["jmk_harbor_town_script_command", "jmk_harbor_town_script_research", "jmk_harbor_town_script_save", "fish_appraise", "fish_respawn", "get_index_for_object", "gear_equip", "gear_destroy"],
            placeObject: "jmk_harbor_town_object_harbor");

        using var output = RunScene(data, "harbor-values");

        string create = ModObjects.Decompile(output, output.Code.ByName("gml_Object_obj_jamm_bench_harbor_values_Create_0")!);
        string step = ModObjects.Decompile(output, output.Code.ByName("gml_Object_obj_jamm_bench_harbor_values_Step_1")!);

        Assert.Contains("jamm_bench_harbor-values.csv", create);
        Assert.Contains("check,expected,actual,ok", create);
        Assert.Contains("jmk_harbor_town_script_command(\"research 0\")", step);
        Assert.Contains("jmk_harbor_town_script_command(\"research 1000\")", step);
        Assert.Contains("jmk_harbor_town_script_research", step);
        Assert.Contains("fish_appraise()", step);
        Assert.Contains("fish_respawn()", step);
        Assert.Contains("100000000", step);
        Assert.Contains("110000000", step);
        Assert.Contains("ABGroup[1] = 1", step);
        Assert.Contains("hv_wait_frames < 60", step);
        Assert.Contains("GearData.n_gear", step);
        Assert.Contains("GearData.gear[gi] ==", step);
        Assert.Contains("hv_fez.gear_id = hv_fez_id", step);
        Assert.Contains("gear_equip()", step);
        Assert.Contains("gear_destroy()", step);
        Assert.Contains("array_height_2d(CatalogData.pop)", step);
        Assert.Contains("ev_user4", step);
        Assert.Contains("ev_user3", step);
        Assert.Contains("show_error(", step);
        Assert.Contains("game_end()", step);
        Assert.Contains("r0_hat_attract_follows", step);
        Assert.Contains("r1000_bite_existing_fish", step);
        Assert.Contains("r1000_hat_change", step);
        Assert.Contains("r1000_no_compound_5x", step);
        Assert.Contains("sale_r1000", step);
        Assert.Contains("sale_respawn_once", step);
        Assert.Contains("sale_cap_100m", step);
        Assert.Contains("lure_abgroup1_r1000", step);
        Assert.Contains("lure_abgroup1_r1000_60f", step);
        Assert.Contains("lure_abgroup1_back_r0", step);
        Assert.Contains("reload_research_level", step);
        Assert.Contains("reload_bite_not_compounded", step);
        Assert.Contains("reload_sale_not_compounded", step);
        Assert.Contains("reload_lure_not_compounded", step);
        Assert.Contains("jamm_weather_owner", step);
        Assert.Contains("jmk_endless_ocean_fish", step);
        Assert.Contains("instance_number(object_index) > 5", step);
        Assert.DoesNotContain("weather_fish_spawn_r1000", step);
        Assert.DoesNotContain("endless_ocean_fish_spawn_r1000", step);
        Assert.Contains(output.Rooms.ByName("NewWorld")!.GameObjects,
            instance => instance.ObjectDefinition?.Name.Content == "obj_jamm_bench_harbor_values");
    }

    [Fact]
    public void HarborValuesWithWeatherAndEndlessOceanFiltersVanillaAndChecksDynamicSpawns()
    {
        using var data = CreateSyntheticGame(
            [
                "SaveManager", "GameModeMenu", "Girl", "Rod", "Lure", "Fish", "Analytics", "UpgradeData",
                "CatalogData", "GearData", "Fez", "jmk_harbor_town_object_harbor",
                "obj_jamm_weather", "obj_jmk_endless_ocean"
            ],
            [
                "jmk_harbor_town_script_command", "jmk_harbor_town_script_research", "jmk_harbor_town_script_save",
                "fish_appraise", "fish_respawn", "get_index_for_object", "gear_equip", "gear_destroy",
                "jamm_weather_population", "jamm_weather_change", "jamm_weather_command",
                "jmk_endless_ocean_load", "jmk_endless_ocean_dispose"
            ],
            placeObject: "jmk_harbor_town_object_harbor");

        using var output = RunScene(data, "harbor-values");
        string step = ModObjects.Decompile(output, output.Code.ByName("gml_Object_obj_jamm_bench_harbor_values_Step_1")!);

        Assert.Contains("jamm_weather_owner", step);
        Assert.Contains("jmk_endless_ocean_fish", step);
        Assert.Contains("weather_vanilla_fish", step);
        Assert.Contains("TRUE_START_Y", step);
        Assert.Contains("stayOutAtNight", step);
        Assert.Contains("jamm_weather_command(", step);
        Assert.Contains("jamm_weather_change(", step);
        Assert.Contains("weather_fish_spawn_r1000", step);
        Assert.Contains("weather_fish_after_rod_r1000", step);
        Assert.Contains("weather_fish_skipped_no_spawn", step);
        Assert.Contains("weather_fish_skipped_no_catalog_map", step);
        Assert.Contains("jmk_endless_ocean_load(", step);
        Assert.Contains("jmk_endless_ocean_dispose(", step);
        Assert.Contains("endless_ocean_fish_spawn_r1000", step);
        Assert.Contains("endless_ocean_fish_after_rod_r1000", step);
        Assert.Contains("endless_ocean_fish_skipped_no_spawn", step);
        Assert.Contains("endless_ocean_fish_skipped_not_ready", step);
    }

    [Fact]
    public void HarborValuesRejectsMissingOrUnplacedHarborTown()
    {
        using var missing = CreateSyntheticGame(
            ["SaveManager", "Girl", "Rod", "Lure", "Fish", "Analytics", "UpgradeData", "CatalogData", "GearData", "Fez"],
            ["fish_appraise", "fish_respawn", "get_index_for_object", "gear_equip", "gear_destroy"],
            placeObject: null);
        Assert.Throws<InvalidDataException>(() => HarborValuesScene.Apply(missing));

        using var unplaced = CreateSyntheticGame(
            ["SaveManager", "Girl", "Rod", "Lure", "Fish", "Analytics", "UpgradeData", "CatalogData", "GearData", "Fez", "jmk_harbor_town_object_harbor"],
            ["jmk_harbor_town_script_command", "jmk_harbor_town_script_research", "jmk_harbor_town_script_save", "fish_appraise", "fish_respawn", "get_index_for_object", "gear_equip", "gear_destroy"],
            placeObject: null);
        Assert.Throws<InvalidDataException>(() => HarborValuesScene.Apply(unplaced));
    }

    [Fact]
    public void OceanSonarCompilesAndCoversSonarRestoreAndMarkerChecks()
    {
        using var data = CreateSyntheticGame(
            ["SaveManager", "GameModeMenu", "Girl", "Camera", "Boat", "Boat7", "Lure", "SonarPanel", "SonarPanelAdvanced", "obj_jmk_endless_ocean"],
            ["jmk_endless_ocean_setup", "jmk_endless_ocean_sonar_view", "jmk_endless_ocean_sonar_clear", "jmk_endless_ocean_inside"],
            placeObject: "obj_jmk_endless_ocean");

        using var output = RunScene(data, "ocean-sonar");

        string create = ModObjects.Decompile(output, output.Code.ByName("gml_Object_obj_jamm_bench_ocean_sonar_Create_0")!);
        string step = ModObjects.Decompile(output, output.Code.ByName("gml_Object_obj_jamm_bench_ocean_sonar_Step_1")!);
        string drawGui = ModObjects.Decompile(output, output.Code.ByName("gml_Object_obj_jamm_bench_ocean_sonar_Draw_75")!);

        Assert.Contains("jamm_bench_ocean-sonar.csv", create);
        Assert.Contains("check,expected,actual,ok", create);
        Assert.Contains("12000", step);
        Assert.Contains("os_wait_frames == 30", step);
        Assert.Contains("4800", step);
        Assert.Contains("1255", step);
        Assert.Contains("3700", step);
        Assert.Contains("6000", step);
        Assert.Contains("jamm_ocean_sonar_12000.png", step);
        Assert.Contains("jamm_ocean_marker_main.png", step);
        Assert.Contains("jamm_ocean_marker_sonar.png", step);
        Assert.Contains("ocean_12000_view_visible", step);
        Assert.Contains("ocean_12000_lure_in_view", step);
        Assert.Contains("west_4800_view_visible", step);
        Assert.Contains("west_4800_view3_y", step);
        Assert.Contains("west_4800_view3_w", step);
        Assert.Contains("west_4800_view3_h", step);
        Assert.Contains("west_6000_view_hidden", step);
        Assert.Contains("marker_depth", step);
        Assert.Contains("marker_main_shot", step);
        Assert.Contains("marker_sonar_shot", step);
        Assert.Contains("screen_save(", drawGui);
        Assert.Contains("show_error(", step);
        Assert.Contains("game_end()", step);
        Assert.Contains(output.Rooms.ByName("NewWorld")!.GameObjects,
            instance => instance.ObjectDefinition?.Name.Content == "obj_jamm_bench_ocean_sonar");
    }

    [Fact]
    public void OceanSonarRejectsMissingOrUnplacedEndlessOcean()
    {
        using var missing = CreateSyntheticGame(
            ["SaveManager", "Girl", "Camera", "Boat", "Boat7", "Lure", "SonarPanel"],
            [],
            placeObject: null);
        Assert.Throws<InvalidDataException>(() => OceanSonarScene.Apply(missing));

        using var unplaced = CreateSyntheticGame(
            ["SaveManager", "Girl", "Camera", "Boat", "Boat7", "Lure", "SonarPanel", "obj_jmk_endless_ocean"],
            ["jmk_endless_ocean_setup", "jmk_endless_ocean_sonar_view", "jmk_endless_ocean_sonar_clear", "jmk_endless_ocean_inside"],
            placeObject: null);
        Assert.Throws<InvalidDataException>(() => OceanSonarScene.Apply(unplaced));
    }

    private static UndertaleData RunScene(UndertaleData input, string scene)
    {
        string tempDir = Path.Combine(Path.GetTempPath(), "jamm-" + scene + "-" + Guid.NewGuid().ToString("N"));
        Directory.CreateDirectory(tempDir);
        try
        {
            string inputPath = Path.Combine(tempDir, "input.win");
            string outputPath = Path.Combine(tempDir, "output.win");
            using (var stream = File.Create(inputPath)) UndertaleIO.Write(stream, input);
            Assert.Equal(0, Jamm.ModMaker.Program.Main(["bench", inputPath, outputPath, "--scene", scene]));
            using var resultStream = File.OpenRead(outputPath);
            return UndertaleIO.Read(resultStream);
        }
        finally
        {
            if (Directory.Exists(tempDir)) Directory.Delete(tempDir, recursive: true);
        }
    }

    private static UndertaleData CreateSyntheticGame(string[] objects, string[] scripts, string? placeObject)
    {
        var data = UndertaleData.CreateNew();
        data.GeneralInfo.Major = 1;
        data.GeneralInfo.BytecodeVersion = 16;
        var room = new UndertaleRoom
        {
            Name = data.Strings.MakeString("NewWorld"),
            Width = 100000,
            Height = 13000,
            Speed = 30
        };
        data.Rooms.Add(room);
        foreach (string name in objects)
        {
            var obj = ModObjects.Create(data, name, persistent: false);
            if (name == placeObject)
                ModObjects.PlaceInstance(data, "NewWorld", obj, first: false);
        }

        foreach (string name in scripts)
        {
            var code = UndertaleCode.CreateEmptyEntry(data, "gml_Script_" + name);
            data.Scripts.Add(new UndertaleScript { Name = data.Strings.MakeString(name), Code = code });
        }
        return data;
    }
}
