using UndertaleModLib;
using UndertaleModLib.Compiler;
using UndertaleModLib.Models;

namespace Jamm.ModMaker;

/// <summary>Captures each Harbor Town building at five levels, closed-menu town and tier views, and menu layout states.</summary>
internal static class HarborScene
{
    private const string Probe = "obj_jamm_bench_harbor";
    private const string Report = "jamm_bench_harbor.csv";
    private const int StageCaptureCount = 20;
    private const int TownCaptureCount = 4;
    private const int TierCaptureCount = 5;
    private const int ExtraMenuCaptureCount = 3;
    private const int TotalCaptureCount = StageCaptureCount + TownCaptureCount + TierCaptureCount + ExtraMenuCaptureCount;

    internal static bool Requested(string[] args)
    {
        int index = Array.IndexOf(args, "--scene");
        return args[0] == "bench" && index >= 3 && args.ElementAtOrDefault(index + 1) == "harbor";
    }

    internal static void Apply(UndertaleData data)
    {
        foreach (string name in new[] { "jmk_harbor_town_object_harbor", "Girl" })
            if (data.GameObjects.ByName(name) is null)
                throw new InvalidDataException($"The harbor scene needs '{name}'. Build and merge the Harbor Town ModKit package first.");
        if (data.Scripts.ByName("jmk_harbor_town_script_command") is null
            || data.Scripts.ByName("jmk_harbor_town_script_title") is null)
            throw new InvalidDataException("The harbor scene needs Harbor Town's command and title scripts. Rebuild the package before running it.");
        var newWorld = data.Rooms.ByName("NewWorld")
            ?? throw new InvalidDataException("The harbor scene needs room 'NewWorld'.");
        var harborObj = data.GameObjects.ByName("jmk_harbor_town_object_harbor")!;
        if (!newWorld.GameObjects.Any(instance => instance.ObjectDefinition == harborObj))
            throw new InvalidDataException(
                "Harbor Town object 'jmk_harbor_town_object_harbor' is not placed in room 'NewWorld'. " +
                "Raw 'modkit build' output only declares the area; run 'cgfmm build' first to place it.");

        // The game leaves NewWorld after the menu is removed; keep the probe alive so it
        // can exercise Harbor Town from the loaded fishing room.
        var probe = ModObjects.Create(data, Probe, persistent: true);
        var compiler = new CompileGroup(data);
        compiler.QueueCodeReplace(probe.EventHandlerFor(EventType.Create, 0u, data), """
            harbor_started = -1;
            harbor_bootstrapped = false;
            harbor_room_requested = false;
            harbor_feature_deadline = current_time + 45000;
            harbor_capture_deadline = -1;
            harbor_diag_next = 0;
            harbor_last_capture = 0;
            harbor_capture_index = 0;
            harbor_rows_written = 0;
            harbor_capture_pending = false;
            harbor_show_menu = true;
            harbor_capture_building = "";
            harbor_capture_level = 0;
            harbor_capture_result = "";
            harbor_capture_filename = "";
            harbor_reward_phase = 0;
            harbor_reward_next = 0;
            harbor_balance_phase = 0;
            harbor_labels[0] = "lighthouse";
            harbor_labels[1] = "aquarium";
            harbor_labels[2] = "statue";
            harbor_labels[3] = "research";
            harbor_levels[0] = 0;
            harbor_levels[1] = 1;
            harbor_levels[2] = 5;
            harbor_levels[3] = 20;
            harbor_levels[4] = 100;
            harbor_town_levels[0] = 1;
            harbor_town_levels[1] = 5;
            harbor_town_levels[2] = 20;
            harbor_town_levels[3] = 100;
            harbor_tier_amounts[0] = 0;
            harbor_tier_amounts[1] = 1000000;
            harbor_tier_amounts[2] = 1000000000;
            harbor_tier_amounts[3] = 1000000000000;
            harbor_tier_amounts[4] = 1000000000000000;
            var output = file_text_open_write("jamm_bench_harbor.csv");
            file_text_write_string(output, "building,level,command_result,screenshot");
            file_text_writeln(output);
            file_text_close(output);
            var diag = file_text_open_write("jamm_bench_harbor_state.csv");
            file_text_write_string(diag, "ms,room,menu,girl,save,harbor");
            file_text_writeln(diag);
            file_text_close(diag);
            """);
        compiler.QueueCodeReplace(probe.EventHandlerFor(EventType.Step, (uint)EventSubtypeStep.BeginStep, data), $$"""
            if (current_time >= harbor_diag_next)
            {
                var diag = file_text_open_append("jamm_bench_harbor_state.csv");
                file_text_write_string(diag, string(current_time) + "," + string(room) + ","
                    + string(instance_exists(GameModeMenu)) + "," + string(instance_exists(Girl)) + ","
                    + string(instance_exists(SaveManager)) + "," + string(instance_exists(jmk_harbor_town_object_harbor)));
                file_text_writeln(diag);
                file_text_close(diag);
                harbor_diag_next = current_time + 2000;
            }
            if (!harbor_bootstrapped)
            {
                if (current_time >= harbor_feature_deadline)
                {
                    show_error("Harbor bench did not reach the NewWorld Harbor feature; no rows were recorded.", true);
                    game_end();
                    exit;
                }
            }
            else if (current_time >= harbor_capture_deadline)
            {
                show_error("Harbor bench exceeded its capture deadline before completing all captures.", true);
                game_end();
                exit;
            }
            if (instance_exists(GameModeMenu))
            {
                with (GameModeMenu) instance_destroy();
                exit;
            }
            if (room != NewWorld)
            {
                if (!harbor_room_requested)
                {
                    harbor_room_requested = true;
                    room_goto(NewWorld);
                }
                exit;
            }
            if (!instance_exists(Girl)) exit;
            var harbor_instance = instance_find(jmk_harbor_town_object_harbor, 0);
            if (!instance_exists(harbor_instance)) exit;
            if (!harbor_bootstrapped)
            {
                with (harbor_instance)
                {
                    harbor_ready = true;
                    harbor_menu = false;
                    harbor_donated = 0;
                    harbor_fish_refresh = 0;
                    harbor_fish_count = 0;
                    for (var i = 0; i < 4; i += 1) harbor_level[i] = 0;
                }
                var harbor_x = harbor_instance.x + 53;
                var harbor_y = harbor_instance.y;
                Girl.x = harbor_x;
                Girl.y = harbor_y;
                if (instance_exists(Camera))
                {
                    Camera.x = harbor_x;
                    Camera.y = harbor_y;
                }
                harbor_bootstrapped = true;
                harbor_capture_deadline = current_time + 120000;
            }
            if (harbor_reward_phase < 5 && current_time >= harbor_reward_next)
            {
                if (harbor_reward_phase == 0) Girl.dollars = 1000000000000000;
                if (harbor_reward_phase == 1)
                {
                    harbor_instance.harbor_donated = 1000000;
                    Girl.dollars -= 1000000;
                }
                if (harbor_reward_phase == 2)
                {
                    harbor_instance.harbor_donated = 1000000000;
                    Girl.dollars -= 999000000;
                }
                if (harbor_reward_phase == 3)
                {
                    harbor_instance.harbor_donated = 1000000000000;
                    Girl.dollars -= 999000000000;
                }
                if (harbor_reward_phase == 4)
                {
                    harbor_instance.harbor_donated = 1000000000000000;
                    Girl.dollars -= 999000000000000;
                }
                harbor_reward_phase += 1;
                harbor_reward_next = current_time + 1000;
            }
            if (harbor_reward_phase < 5) exit;
            if (harbor_started < 0) harbor_started = current_time;
            if (harbor_capture_index >= {{TotalCaptureCount}})
            {
                if (harbor_balance_phase == 0 && current_time >= harbor_reward_next)
                {
                    harbor_instance.harbor_level[3] = 200;
                    Girl.dollars = 1000000000;
                    var research_fn = asset_get_index("jmk_harbor_town_script_research");
                    var result = "sale=" + string_format(100 * script_execute(research_fn, 200, 0), 2, 1)
                        + "% bite=" + string_format(100 * script_execute(research_fn, 200, 1), 2, 1)
                        + "% luck=" + string_format(100 * script_execute(research_fn, 200, 2), 2, 1);
                    var output = file_text_open_append("jamm_bench_harbor.csv");
                    file_text_write_string(output, "balance,1000000000," + string(Girl.dollars) + "," + result);
                    file_text_writeln(output);
                    file_text_close(output);
                    harbor_balance_phase = 1;
                    harbor_reward_next = current_time + 1200;
                }
                else if (harbor_balance_phase == 1 && current_time >= harbor_reward_next)
                {
                    Girl.dollars = 1000000000000;
                    var result = "Wallet=" + string(Girl.dollars) + "; research level 200 remains capped";
                    var output = file_text_open_append("jamm_bench_harbor.csv");
                    file_text_write_string(output, "balance,1000000000000," + string(Girl.dollars) + "," + result);
                    file_text_writeln(output);
                    file_text_close(output);
                    harbor_balance_phase = 2;
                    harbor_reward_next = current_time + 1200;
                }
                else if (harbor_balance_phase == 2 && current_time >= harbor_reward_next)
                {
                    if (harbor_capture_index < {{TotalCaptureCount}} || harbor_rows_written < {{TotalCaptureCount}})
                    {
                        show_error("Harbor bench finished without recording every capture row.", true);
                        exit;
                    }
                    game_end();
                }
                exit;
            }
            var wait_ms = harbor_capture_index < {{StageCaptureCount}} ? 2000 : 1500;
            if (current_time - harbor_last_capture < wait_ms || harbor_capture_pending) exit;

            var building = "";
            var level = 0;
            var result = "";
            var filename = "";
            var title_fn = asset_get_index("jmk_harbor_town_script_title");

            if (harbor_capture_index < {{StageCaptureCount}})
            {
                harbor_show_menu = true;
                var building_index = floor(harbor_capture_index / 5);
                var level_index = harbor_capture_index mod 5;
                building = harbor_labels[building_index];
                level = harbor_levels[level_index];
                harbor_instance.harbor_level[building_index] = level;
                harbor_instance.harbor_fish_refresh = 0;
                harbor_instance.harbor_status = "";
                result = building + " level " + string(level);
                if (building == "research")
                {
                    var research_fn = asset_get_index("jmk_harbor_town_script_research");
                    result += "; sale=" + string_format(100 * script_execute(research_fn, level, 0), 2, 1)
                        + "% bite=" + string_format(100 * script_execute(research_fn, level, 1), 2, 1)
                        + "% luck=" + string_format(100 * script_execute(research_fn, level, 2), 2, 1);
                }
                result += "; title=" + script_execute(title_fn, harbor_instance.harbor_donated);
                filename = "harbor_art_" + building + "_" + string(level) + ".png";
            }
            else if (harbor_capture_index < {{StageCaptureCount + TownCaptureCount}})
            {
                harbor_show_menu = false;
                var town_level = harbor_town_levels[harbor_capture_index - {{StageCaptureCount}}];
                for (var i = 0; i < 4; i += 1) harbor_instance.harbor_level[i] = town_level;
                harbor_instance.harbor_donated = 0;
                harbor_instance.harbor_fish_refresh = 0;
                harbor_instance.harbor_status = "";
                building = "town";
                level = town_level;
                result = "all buildings level " + string(town_level) + "; menu=closed";
                filename = "harbor_town_" + string(town_level) + ".png";
            }
            else if (harbor_capture_index < {{StageCaptureCount + TownCaptureCount + TierCaptureCount}})
            {
                harbor_show_menu = false;
                var tier = harbor_capture_index - {{StageCaptureCount + TownCaptureCount}};
                for (var i = 0; i < 4; i += 1) harbor_instance.harbor_level[i] = 100;
                harbor_instance.harbor_donated = harbor_tier_amounts[tier];
                harbor_instance.harbor_fish_refresh = 0;
                harbor_instance.harbor_status = "";
                building = "tier";
                level = tier;
                result = "donated=" + string(harbor_instance.harbor_donated)
                    + "; title=" + script_execute(title_fn, harbor_instance.harbor_donated) + "; menu=closed";
                filename = "harbor_tier_" + string(tier) + ".png";
            }
            else if (harbor_capture_index == {{StageCaptureCount + TownCaptureCount + TierCaptureCount}})
            {
                harbor_show_menu = true;
                for (var i = 0; i < 4; i += 1) harbor_instance.harbor_level[i] = 100;
                harbor_instance.harbor_donated = 1000000000000000;
                Girl.dollars = 999 * 1000000 * 1000000000;
                harbor_instance.harbor_selected = 0;
                harbor_instance.harbor_status = "";
                building = "menu_max";
                level = 100;
                result = "all=100; donated=1e15; wallet=9.99e17";
                filename = "harbor_menu_max.png";
            }
            else if (harbor_capture_index == {{StageCaptureCount + TownCaptureCount + TierCaptureCount + 1}})
            {
                harbor_show_menu = true;
                for (var i = 0; i < 4; i += 1) harbor_instance.harbor_level[i] = 100;
                harbor_instance.harbor_donated = 1000000000000000;
                Girl.dollars = 999 * 1000000 * 1000000000;
                harbor_instance.harbor_selected = 0;
                harbor_instance.harbor_status = "Usage: harbor <lighthouse|aquarium|statue|research|donate|money> <whole number>.";
                building = "menu_status";
                level = 100;
                result = "long status message";
                filename = "harbor_menu_status.png";
            }
            else
            {
                harbor_show_menu = true;
                for (var i = 0; i < 4; i += 1) harbor_instance.harbor_level[i] = 0;
                harbor_instance.harbor_donated = 0;
                Girl.dollars = 0;
                harbor_instance.harbor_selected = 0;
                harbor_instance.harbor_status = "";
                building = "menu_empty";
                level = 0;
                result = "all=0; donated=0; wallet=0";
                filename = "harbor_menu_empty.png";
            }

            harbor_capture_building = building;
            harbor_capture_level = level;
            harbor_capture_result = result;
            harbor_capture_filename = filename;
            harbor_capture_pending = true;
            """);
        compiler.QueueCodeReplace(probe.EventHandlerFor(EventType.Step, (uint)EventSubtypeStep.EndStep, data), """
            var harbor_instance = instance_find(jmk_harbor_town_object_harbor, 0);
            if (instance_exists(harbor_instance))
            {
                harbor_instance.harbor_near = harbor_show_menu;
                harbor_instance.harbor_menu = harbor_show_menu;
                if (!harbor_show_menu && instance_exists(Camera))
                {
                    var view_cx = harbor_instance.x - 145;
                    var view_cy = harbor_instance.y - 40;
                    Camera.x = view_cx;
                    Camera.y = view_cy;
                    if (variable_instance_exists(Camera.id, "ORIGIN_X")) Camera.ORIGIN_X = view_cx;
                    if (variable_instance_exists(Camera.id, "ORIGIN_Y")) Camera.ORIGIN_Y = view_cy;
                    view_xview[0] = clamp(view_cx - view_wview[0] * 0.5, 0, max(0, room_width - view_wview[0]));
                    view_yview[0] = clamp(view_cy - view_hview[0] * 0.5, 0, max(0, room_height - view_hview[0]));
                }
            }
            """);
        compiler.QueueCodeReplace(probe.EventHandlerFor(EventType.Draw, (uint)EventSubtypeDraw.DrawGUIEnd, data), """
            if (!harbor_capture_pending) exit;
            screen_save(harbor_capture_filename);
            var output = file_text_open_append("jamm_bench_harbor.csv");
            file_text_write_string(output, harbor_capture_building + "," + string(harbor_capture_level) + ","
                + harbor_capture_result + "," + harbor_capture_filename);
            file_text_writeln(output);
            file_text_close(output);
            harbor_capture_pending = false;
            harbor_capture_index += 1;
            harbor_rows_written += 1;
            harbor_last_capture = current_time;
            """);
        ModObjects.PlaceInstance(data, "NewWorld", probe, first: false);
        ModObjects.Compile(compiler);
    }
}
