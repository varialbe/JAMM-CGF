using UndertaleModLib;
using UndertaleModLib.Compiler;
using UndertaleModLib.Models;

namespace Jamm.ModMaker;

/// <summary>Verifies Endless Ocean 0.3.1 sonar visibility, view-3 restore, and marker rendering in the real game.</summary>
internal static class OceanSonarScene
{
    private const string Probe = "obj_jamm_bench_ocean_sonar";
    private const string Report = "jamm_bench_ocean-sonar.csv";
    private const string Controller = "obj_jmk_endless_ocean";

    private static readonly string[] RequiredObjects =
    [
        Controller, "Girl", "Camera", "Boat", "Boat7", "Lure", "SonarPanel", "SaveManager"
    ];

    private static readonly string[] RequiredScripts =
    [
        "jmk_endless_ocean_setup",
        "jmk_endless_ocean_sonar_view",
        "jmk_endless_ocean_sonar_clear",
        "jmk_endless_ocean_inside"
    ];

    internal static bool Requested(string[] args)
    {
        int index = Array.IndexOf(args, "--scene");
        return args[0] == "bench" && index >= 3 && args.ElementAtOrDefault(index + 1) == "ocean-sonar";
    }

    internal static void Apply(UndertaleData data)
    {
        foreach (string name in RequiredObjects)
            if (data.GameObjects.ByName(name) is null)
                throw new InvalidDataException($"The ocean-sonar scene needs '{name}'. Build and merge Endless Ocean first.");
        foreach (string name in RequiredScripts)
            if (data.Scripts.ByName(name) is null)
                throw new InvalidDataException($"The ocean-sonar scene needs script '{name}'. Rebuild Endless Ocean 0.3.1 before running it.");
        var newWorld = data.Rooms.ByName("NewWorld")
            ?? throw new InvalidDataException("The ocean-sonar scene needs room 'NewWorld'.");
        var oceanObj = data.GameObjects.ByName(Controller)!;
        if (!newWorld.GameObjects.Any(instance => instance.ObjectDefinition == oceanObj))
            throw new InvalidDataException($"Endless Ocean object '{Controller}' is not placed in room 'NewWorld'.");

        string dismiss = string.Join("\n", new[] { "GameModeMenu", "GM_Classic", "GM_Realism" }
            .Where(name => data.GameObjects.ByName(name) is not null)
            .Select(name => $"if (instance_exists({name})) {{ with ({name}) instance_destroy(); exit; }}"));

        var probe = ModObjects.Create(data, Probe, persistent: false);
        var compiler = new CompileGroup(data);
        compiler.QueueCodeReplace(probe.EventHandlerFor(EventType.Create, 0u, data), $$"""
            os_phase = 0;
            os_done = false;
            os_bootstrap_deadline = current_time + 45000;
            os_deadline = -1;
            os_wait_frames = 0;
            os_target_x = 0;
            os_target_y = 0;
            os_pending_shot = "";
            os_shot_saved = false;
            os_row_check = "";
            os_row_expected = 0;
            os_row_actual = 0;
            os_row_ok = 0;
            var output = file_text_open_write("{{Report}}");
            file_text_write_string(output, "check,expected,actual,ok");
            file_text_writeln(output);
            file_text_close(output);
            """);

        compiler.QueueCodeReplace(probe.EventHandlerFor(EventType.Other, (uint)EventSubtypeOther.User0, data), $$"""
            if (os_done) exit;
            var output = file_text_open_append("{{Report}}");
            file_text_write_string(output, os_row_check + ","
                + string_format(os_row_expected, 0, 6) + ","
                + string_format(os_row_actual, 0, 6) + ","
                + (os_row_ok ? "1" : "0"));
            file_text_writeln(output);
            file_text_close(output);
            """);

        compiler.QueueCodeReplace(probe.EventHandlerFor(EventType.Other, (uint)EventSubtypeOther.User1, data), """
            Girl.x = os_target_x;
            Girl.hspeed_base = 0;
            Girl.hspeed = 0;
            if (instance_exists(Boat)) Boat.x = os_target_x;
            Lure.x = os_target_x;
            Camera.x = os_target_x;
            Camera.y = Girl.y + Camera.RELATIVE_ANCHOR_Y;
            Camera.target_x = os_target_x;
            Camera.target_y = Camera.y;
            """);

        compiler.QueueCodeReplace(probe.EventHandlerFor(EventType.Step, (uint)EventSubtypeStep.BeginStep, data), $$"""
            if (os_done) exit;
            if (os_phase == 0)
            {
                if (current_time >= os_bootstrap_deadline)
                {
                    os_done = true;
                    show_error("Ocean sonar bench did not reach the bootstrapped NewWorld Endless Ocean state before its deadline.", true);
                    game_end();
                    exit;
                }
            }
            else if (current_time >= os_deadline)
            {
                os_done = true;
                show_error("Ocean sonar bench exceeded its deadline at phase " + string(os_phase) + ".", true);
                game_end();
                exit;
            }

            if (!instance_exists(SaveManager) || !SaveManager.loaded) exit;
            {{dismiss}}
            var ocean = instance_find({{Controller}}, 0);
            if (!instance_exists(ocean) || !instance_exists(Girl) || !instance_exists(Lure) || !instance_exists(Camera)) exit;

            // Keep SonarPanel active and SonarPanelAdvanced inactive for every check.
            if (!instance_exists(SonarPanel)) instance_create(0, 0, SonarPanel);
            SonarPanel.active = 1;
            var sonar_adv_obj = asset_get_index("SonarPanelAdvanced");
            if (sonar_adv_obj >= 0 && instance_exists(sonar_adv_obj))
            {
                var sonar_adv = instance_find(sonar_adv_obj, 0);
                if (instance_exists(sonar_adv)) sonar_adv.active = 0;
            }

            if (os_phase == 0)
            {
                os_wait_frames += 1;
                if (os_wait_frames < 6) exit;
                window_set_fullscreen(false);
                window_set_size(1200, 720);
                with (Boat) instance_destroy();
                instance_create(0, 1294, Boat7);
                Girl.level = max(25, Girl.level);
                Girl.boatMessageShown = 1;
                Girl.startMessageShown = 1;
                Girl.hide_ui = 0;
                Boat.moveLocked = 0;
                Boat.move_left = 0;
                Boat.move_right = 0;
                Camera.hold_position = 0;

                os_target_x = ocean.ocean_start + 3000;
                os_target_y = 12000;
                event_user(1);
                os_deadline = current_time + 120000;
                os_wait_frames = 0;
                os_shot_saved = false;
                os_pending_shot = "";
                os_phase = 1;
                exit;
            }

            Girl.hide_ui = 0;
            if (instance_exists(Boat))
            {
                Boat.move_left = 0;
                Boat.move_right = 0;
            }
            Camera.hold_position = 0;

            if (os_phase == 1)
            {
                // Check 1: lure in the ocean at y = 12000 for 30 frames.
                os_target_x = ocean.ocean_start + 3000;
                os_target_y = 12000;
                Girl.x = os_target_x;
                Girl.hspeed_base = 0;
                Girl.hspeed = 0;
                if (instance_exists(Boat)) Boat.x = os_target_x;
                Lure.state = 2;
                Lure.x = os_target_x;
                Lure.y = os_target_y;
                Lure.hspeed = 0;
                Lure.vspeed = 0;
                Lure.speed = 0;
                Lure.fish = noone;

                os_wait_frames += 1;
                if (os_wait_frames == 30)
                {
                    var vis = view_visible[3] ? 1 : 0;
                    var inside_v3 = (Lure.x >= view_xview[3] && Lure.x <= view_xview[3] + view_wview[3]
                        && Lure.y >= view_yview[3] && Lure.y <= view_yview[3] + view_hview[3]) ? 1 : 0;

                    os_row_check = "ocean_12000_view_visible";
                    os_row_expected = 1;
                    os_row_actual = vis;
                    os_row_ok = (vis == 1);
                    event_user(0);

                    os_row_check = "ocean_12000_lure_in_view";
                    os_row_expected = 1;
                    os_row_actual = inside_v3;
                    os_row_ok = (inside_v3 == 1);
                    event_user(0);

                    os_pending_shot = "jamm_ocean_sonar_12000.png";
                    os_shot_saved = false;
                }
                else if (os_wait_frames > 30 && os_shot_saved)
                {
                    os_target_x = ocean.ocean_start - 3000;
                    os_target_y = 4800;
                    event_user(1);
                    os_wait_frames = 0;
                    os_phase = 2;
                }
                exit;
            }

            if (os_phase == 2)
            {
                // Check 2: lure west of ocean_start at y = 4800 (after deep ocean sonar): view 3 restored to 1255/3700/3700 and visible.
                os_target_x = ocean.ocean_start - 3000;
                os_target_y = 4800;
                Girl.x = os_target_x;
                Girl.hspeed_base = 0;
                Girl.hspeed = 0;
                if (instance_exists(Boat)) Boat.x = os_target_x;
                Lure.state = 2;
                Lure.x = os_target_x;
                Lure.y = os_target_y;
                Lure.hspeed = 0;
                Lure.vspeed = 0;
                Lure.speed = 0;
                Lure.fish = noone;

                os_wait_frames += 1;
                if (os_wait_frames < 10) exit;

                var vis = view_visible[3] ? 1 : 0;
                os_row_check = "west_4800_view_visible";
                os_row_expected = 1;
                os_row_actual = vis;
                os_row_ok = (vis == 1);
                event_user(0);

                os_row_check = "west_4800_view3_y";
                os_row_expected = 1255;
                os_row_actual = view_yview[3];
                os_row_ok = (abs(view_yview[3] - 1255) <= 0.0001);
                event_user(0);

                os_row_check = "west_4800_view3_w";
                os_row_expected = 3700;
                os_row_actual = view_wview[3];
                os_row_ok = (abs(view_wview[3] - 3700) <= 0.0001);
                event_user(0);

                os_row_check = "west_4800_view3_h";
                os_row_expected = 3700;
                os_row_actual = view_hview[3];
                os_row_ok = (abs(view_hview[3] - 3700) <= 0.0001);
                event_user(0);

                os_target_x = ocean.ocean_start - 3000;
                os_target_y = 6000;
                event_user(1);
                os_wait_frames = 0;
                os_phase = 3;
                exit;
            }

            if (os_phase == 3)
            {
                // Check 3: lure west of ocean_start at y = 6000: view 3 hidden as in vanilla.
                os_target_x = ocean.ocean_start - 3000;
                os_target_y = 6000;
                Girl.x = os_target_x;
                Girl.hspeed_base = 0;
                Girl.hspeed = 0;
                if (instance_exists(Boat)) Boat.x = os_target_x;
                Lure.state = 2;
                Lure.x = os_target_x;
                Lure.y = os_target_y;
                Lure.hspeed = 0;
                Lure.vspeed = 0;
                Lure.speed = 0;
                Lure.fish = noone;

                os_wait_frames += 1;
                if (os_wait_frames < 10) exit;

                var vis = view_visible[3] ? 1 : 0;
                os_row_check = "west_6000_view_hidden";
                os_row_expected = 0;
                os_row_actual = vis;
                os_row_ok = (vis == 0);
                event_user(0);

                os_row_check = "marker_depth";
                os_row_expected = 0;
                os_row_actual = ocean.depth;
                os_row_ok = (abs(ocean.depth - 0) <= 0.0001);
                event_user(0);

                os_target_x = ocean.ocean_start - 150;
                os_target_y = 1294;
                event_user(1);
                os_wait_frames = 0;
                os_shot_saved = false;
                os_pending_shot = "";
                os_phase = 4;
                exit;
            }

            if (os_phase == 4)
            {
                // Check 4a: marker near the buoy in the main view (sonar closed).
                os_target_x = ocean.ocean_start - 150;
                Girl.x = os_target_x;
                Girl.hspeed_base = 0;
                Girl.hspeed = 0;
                if (instance_exists(Boat)) Boat.x = os_target_x;
                Lure.state = 0;
                Lure.x = os_target_x;
                Lure.fish = noone;

                os_wait_frames += 1;
                if (os_wait_frames == 12)
                {
                    var vis = view_visible[3] ? 1 : 0;
                    os_row_check = "marker_main_shot";
                    os_row_expected = 0;
                    os_row_actual = vis;
                    os_row_ok = (vis == 0);
                    event_user(0);

                    os_pending_shot = "jamm_ocean_marker_main.png";
                    os_shot_saved = false;
                }
                else if (os_wait_frames > 12 && os_shot_saved)
                {
                    os_target_x = ocean.ocean_start - 150;
                    os_target_y = 2000;
                    event_user(1);
                    os_wait_frames = 0;
                    os_shot_saved = false;
                    os_pending_shot = "";
                    os_phase = 5;
                }
                exit;
            }

            if (os_phase == 5)
            {
                // Check 4b: marker near the buoy with the sonar open.
                os_target_x = ocean.ocean_start - 150;
                os_target_y = 2000;
                Girl.x = os_target_x;
                Girl.hspeed_base = 0;
                Girl.hspeed = 0;
                if (instance_exists(Boat)) Boat.x = os_target_x;
                Lure.state = 2;
                Lure.x = os_target_x;
                Lure.y = os_target_y;
                Lure.hspeed = 0;
                Lure.vspeed = 0;
                Lure.speed = 0;
                Lure.fish = noone;

                os_wait_frames += 1;
                if (os_wait_frames == 12)
                {
                    var vis = view_visible[3] ? 1 : 0;
                    os_row_check = "marker_sonar_shot";
                    os_row_expected = 1;
                    os_row_actual = vis;
                    os_row_ok = (vis == 1);
                    event_user(0);

                    os_pending_shot = "jamm_ocean_marker_sonar.png";
                    os_shot_saved = false;
                }
                else if (os_wait_frames > 12 && os_shot_saved)
                {
                    os_done = true;
                    game_end();
                    exit;
                }
                exit;
            }
            """);

        compiler.QueueCodeReplace(probe.EventHandlerFor(EventType.Draw, (uint)EventSubtypeDraw.DrawGUIEnd, data), """
            if (os_done || os_pending_shot == "") exit;
            screen_save(os_pending_shot);
            os_pending_shot = "";
            os_shot_saved = true;
            """);

        ModObjects.Compile(compiler);
        ModObjects.PlaceInstance(data, "NewWorld", probe, first: false);
    }
}
