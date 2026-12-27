using UndertaleModLib;
using UndertaleModLib.Compiler;
using UndertaleModLib.Models;

namespace Jamm.ModMaker;

/// <summary>Verifies Harbor Town 0.2.1 research bonuses end-to-end against real game events and scripts.</summary>
internal static class HarborValuesScene
{
    private const string Probe = "obj_jamm_bench_harbor_values";
    private const string Report = "jamm_bench_harbor-values.csv";
    private const string Controller = "jmk_harbor_town_object_harbor";
    private const int BenchSaveSlot = 7;

    private static readonly string[] RequiredObjects =
    [
        Controller, "Girl", "Rod", "Lure", "Fish", "SaveManager", "Analytics", "UpgradeData", "CatalogData", "GearData", "Fez"
    ];

    private static readonly string[] RequiredScripts =
    [
        "jmk_harbor_town_script_command",
        "jmk_harbor_town_script_research",
        "jmk_harbor_town_script_save",
        "fish_appraise",
        "fish_respawn",
        "get_index_for_object",
        "gear_equip",
        "gear_destroy"
    ];

    internal static bool Requested(string[] args)
    {
        int index = Array.IndexOf(args, "--scene");
        return args[0] == "bench" && index >= 3 && args.ElementAtOrDefault(index + 1) == "harbor-values";
    }

    internal static void Apply(UndertaleData data)
    {
        foreach (string name in RequiredObjects)
            if (data.GameObjects.ByName(name) is null)
                throw new InvalidDataException($"The harbor-values scene needs '{name}'. Build and merge Harbor Town first.");
        foreach (string name in RequiredScripts)
            if (data.Scripts.ByName(name) is null)
                throw new InvalidDataException($"The harbor-values scene needs script '{name}'. Rebuild Harbor Town before running it.");
        var newWorld = data.Rooms.ByName("NewWorld")
            ?? throw new InvalidDataException("The harbor-values scene needs room 'NewWorld'.");
        var harborObj = data.GameObjects.ByName(Controller)!;
        if (!newWorld.GameObjects.Any(instance => instance.ObjectDefinition == harborObj))
            throw new InvalidDataException(
                $"Harbor Town object '{Controller}' is not placed in room 'NewWorld'. " +
                "Raw 'modkit build' output only declares the area; run 'cgfmm build' first to place it.");

        bool hasWeather = data.GameObjects.ByName("obj_jamm_weather") is not null
            && data.Scripts.ByName("jamm_weather_population") is not null
            && data.Scripts.ByName("jamm_weather_change") is not null
            && data.Scripts.ByName("jamm_weather_command") is not null;
        bool hasEndlessOcean = data.GameObjects.ByName("obj_jmk_endless_ocean") is not null
            && data.Scripts.ByName("jmk_endless_ocean_load") is not null
            && data.Scripts.ByName("jmk_endless_ocean_dispose") is not null;

        string waitForOptional = hasWeather ? "if (!instance_exists(obj_jamm_weather)) exit;" : "";
        string vanillaWeatherFilter = hasWeather
            ? """
                    if (!variable_instance_exists(obj_jamm_weather.id, "weather_vanilla_fish")
                        || !ds_exists(obj_jamm_weather.weather_vanilla_fish, ds_type_map)) continue;
                    if (!ds_map_exists(obj_jamm_weather.weather_vanilla_fish, object_index)) continue;
                    var hv_stay_night = variable_instance_exists(id, "stayOutAtNight") && stayOutAtNight;
                    if (!hv_stay_night && variable_instance_exists(id, "TRUE_START_Y") && TRUE_START_Y >= 1294 && TRUE_START_Y <= 1950) continue;
            """
            : "";
        string weatherSpawnChecks = hasWeather
            ? """
                // Weather Pack check: spawn a fresh weather fish via the real mod scripts at research 1000.
                var wp_ctrl = instance_find(obj_jamm_weather, 0);
                if (!instance_exists(wp_ctrl))
                {
                    hv_row_check = "weather_fish_skipped_no_controller";
                    hv_row_expected = 0;
                    hv_row_actual = 0;
                    hv_row_ok = 0;
                    show_debug_message("harbor-values: weather_fish_skipped: obj_jamm_weather missing.");
                    event_user(0);
                }
                else if (!variable_instance_exists(CatalogData.id, "jamm_fish_names"))
                {
                    hv_row_check = "weather_fish_skipped_no_catalog_map";
                    hv_row_expected = 0;
                    hv_row_actual = 0;
                    hv_row_ok = 0;
                    show_debug_message("harbor-values: weather_fish_skipped: CatalogData.jamm_fish_names missing.");
                    event_user(0);
                }
                else
                {
                    var wp_pre = ds_map_create();
                    var wp_fish = noone;
                    var wp_tried = false;
                    var wp_count = wp_ctrl.weather_count;
                    with (wp_ctrl)
                    {
                        weather_override = -1;
                        jamm_weather_change(-1, true);
                    }
                    with (Fish)
                    {
                        if (variable_instance_exists(id, "jamm_weather_owner"))
                            ds_map_add(wp_pre, id, 1);
                    }
                    for (var wp_w = 0; wp_w < wp_count && wp_fish == noone; wp_w += 1)
                    {
                        if (wp_ctrl.weather_species[wp_w] <= 0) continue;
                        wp_tried = true;
                        var wp_key = wp_ctrl.weather_key[wp_w];
                        jamm_weather_command(wp_key);
                        with (wp_ctrl)
                        {
                            weather_override = wp_w;
                            jamm_weather_change(wp_w, true);
                        }
                        with (Fish)
                        {
                            if (wp_fish == noone && variable_instance_exists(id, "jamm_weather_owner") && !ds_map_exists(wp_pre, id))
                                wp_fish = id;
                        }
                    }
                    ds_map_destroy(wp_pre);
                    if (!instance_exists(wp_fish))
                    {
                        hv_row_check = wp_tried ? "weather_fish_skipped_no_spawn" : "weather_fish_skipped_no_species";
                        hv_row_expected = 0;
                        hv_row_actual = 0;
                        hv_row_ok = 0;
                        show_debug_message("harbor-values: " + hv_row_check + ": real weather scripts did not spawn a new weather fish.");
                        event_user(0);
                    }
                    else
                    {
                        var wp_spawn_mod = wp_fish.base_lunge_mod;
                        with (Rod) event_perform(ev_other, ev_user0);
                        var wp_after_rod_mod = wp_fish.base_lunge_mod;
                        harbor.harbor_level[3] = 0;
                        with (Rod) event_perform(ev_other, ev_user0);
                        var wp_l0 = wp_fish.base_lunge_mod;
                        harbor.harbor_level[3] = 1000;
                        with (Rod) event_perform(ev_other, ev_user0);
                        var wp_expected = wp_l0 * (1 + hv_bite_bonus);
                        hv_row_check = "weather_fish_spawn_r1000";
                        hv_row_expected = wp_expected;
                        hv_row_actual = wp_spawn_mod;
                        hv_row_ok = (hv_bite_bonus > 0) && (abs(wp_spawn_mod - wp_expected) <= 0.0001);
                        event_user(0);
                        hv_row_check = "weather_fish_after_rod_r1000";
                        hv_row_expected = wp_expected;
                        hv_row_actual = wp_after_rod_mod;
                        hv_row_ok = (hv_bite_bonus > 0) && (abs(wp_after_rod_mod - wp_expected) <= 0.0001);
                        event_user(0);
                    }
                    with (wp_ctrl)
                    {
                        weather_override = -1;
                        jamm_weather_change(-1, true);
                    }
                }
            """
            : "";
        string oceanSpawnChecks = hasEndlessOcean
            ? """
                // Endless Ocean check: load a real content chunk while research is 1000.
                var eo_ctrl = instance_find(obj_jmk_endless_ocean, 0);
                if (!instance_exists(eo_ctrl))
                {
                    hv_row_check = "endless_ocean_fish_skipped_no_controller";
                    hv_row_expected = 0;
                    hv_row_actual = 0;
                    hv_row_ok = 0;
                    show_debug_message("harbor-values: endless_ocean_fish_skipped: obj_jmk_endless_ocean missing.");
                    event_user(0);
                }
                else if (!variable_instance_exists(eo_ctrl.id, "ocean_chunks") || !ds_exists(eo_ctrl.ocean_chunks, ds_type_map))
                {
                    hv_row_check = "endless_ocean_fish_skipped_not_ready";
                    hv_row_expected = 0;
                    hv_row_actual = 0;
                    hv_row_ok = 0;
                    show_debug_message("harbor-values: endless_ocean_fish_skipped: ocean_chunks not initialized.");
                    event_user(0);
                }
                else
                {
                    var eo_owned = -1;
                    var eo_fish = noone;
                    for (var eo_try = 0; eo_try < 8 && eo_fish == noone; eo_try += 1)
                    {
                        var eo_chunk = eo_ctrl.ocean_content_chunk + eo_try;
                        if (eo_chunk >= eo_ctrl.ocean_chunk_count) break;
                        if (ds_map_exists(eo_ctrl.ocean_chunks, eo_chunk)) continue;
                        var eo_list = ds_list_create();
                        with (eo_ctrl) jmk_endless_ocean_load(eo_chunk, eo_list);
                        for (var eo_i = 0; eo_i < ds_list_size(eo_list); eo_i += 1)
                        {
                            var eo_cand = ds_list_find_value(eo_list, eo_i);
                            if (instance_exists(eo_cand) && variable_instance_exists(eo_cand, "jmk_endless_ocean_fish"))
                            {
                                eo_fish = eo_cand;
                                break;
                            }
                        }
                        if (eo_fish != noone)
                        {
                            eo_owned = eo_list;
                        }
                        else
                        {
                            with (eo_ctrl)
                            {
                                for (var eo_i = 0; eo_i < ds_list_size(eo_list); eo_i += 1)
                                    jmk_endless_ocean_dispose(ds_list_find_value(eo_list, eo_i));
                            }
                            ds_list_destroy(eo_list);
                        }
                    }
                    if (!instance_exists(eo_fish))
                    {
                        hv_row_check = "endless_ocean_fish_skipped_no_spawn";
                        hv_row_expected = 0;
                        hv_row_actual = 0;
                        hv_row_ok = 0;
                        show_debug_message("harbor-values: endless_ocean_fish_skipped: jmk_endless_ocean_load did not spawn a fish across 8 chunks.");
                        event_user(0);
                    }
                    else
                    {
                        var eo_spawn_mod = eo_fish.base_lunge_mod;
                        with (Rod) event_perform(ev_other, ev_user0);
                        var eo_after_rod_mod = eo_fish.base_lunge_mod;
                        harbor.harbor_level[3] = 0;
                        with (Rod) event_perform(ev_other, ev_user0);
                        var eo_l0 = eo_fish.base_lunge_mod;
                        harbor.harbor_level[3] = 1000;
                        with (Rod) event_perform(ev_other, ev_user0);
                        var eo_expected = eo_l0 * (1 + hv_bite_bonus);
                        hv_row_check = "endless_ocean_fish_spawn_r1000";
                        hv_row_expected = eo_expected;
                        hv_row_actual = eo_spawn_mod;
                        hv_row_ok = (hv_bite_bonus > 0) && (abs(eo_spawn_mod - eo_expected) <= 0.0001);
                        event_user(0);
                        hv_row_check = "endless_ocean_fish_after_rod_r1000";
                        hv_row_expected = eo_expected;
                        hv_row_actual = eo_after_rod_mod;
                        hv_row_ok = (hv_bite_bonus > 0) && (abs(eo_after_rod_mod - eo_expected) <= 0.0001);
                        event_user(0);
                    }
                    if (eo_owned >= 0)
                    {
                        with (eo_ctrl)
                        {
                            for (var eo_i = 0; eo_i < ds_list_size(eo_owned); eo_i += 1)
                                jmk_endless_ocean_dispose(ds_list_find_value(eo_owned, eo_i));
                        }
                        ds_list_destroy(eo_owned);
                    }
                }
            """
            : "";

        string dismiss = string.Join("\n", new[] { "GameModeMenu", "GM_Classic", "GM_Realism" }
            .Where(name => data.GameObjects.ByName(name) is not null)
            .Select(name => $"if (instance_exists({name})) {{ with ({name}) instance_destroy(); exit; }}"));

        var probe = ModObjects.Create(data, Probe, persistent: true);
        var compiler = new CompileGroup(data);
        compiler.QueueCodeReplace(probe.EventHandlerFor(EventType.Create, 0u, data), $$"""
            hv_phase = 0;
            hv_done = false;
            hv_room_requested = false;
            hv_bootstrap_deadline = current_time + 45000;
            hv_deadline = -1;
            hv_wait_frames = 0;
            hv_fish_count = 0;
            hv_sale_fish = noone;
            hv_fez = noone;
            hv_fez_id = -1;
            hv_rod_id = -1;
            hv_orig_base = 0;
            hv_orig_life = 3;
            hv_orig_ab1 = 0;
            hv_sale0 = 0;
            hv_sale_cap0 = 0;
            hv_lure_base0 = 0;
            hv_r1000_nohat0 = 0;
            hv_bite_bonus = 0;
            hv_sell_bonus = 0;
            hv_luck_bonus = 0;
            hv_pre_level = 0;
            hv_pre_sale = 0;
            hv_pre_lunge = 0;
            hv_row_check = "";
            hv_row_expected = 0;
            hv_row_actual = 0;
            hv_row_ok = 0;
            var output = file_text_open_write("{{Report}}");
            file_text_write_string(output, "check,expected,actual,ok");
            file_text_writeln(output);
            file_text_close(output);
            """);

        compiler.QueueCodeReplace(probe.EventHandlerFor(EventType.Other, (uint)EventSubtypeOther.User0, data), $$"""
            if (hv_done) exit;
            var output = file_text_open_append("{{Report}}");
            file_text_write_string(output, hv_row_check + ","
                + string_format(hv_row_expected, 0, 6) + ","
                + string_format(hv_row_actual, 0, 6) + ","
                + (hv_row_ok ? "1" : "0"));
            file_text_writeln(output);
            file_text_close(output);
            """);

        compiler.QueueCodeReplace(probe.EventHandlerFor(EventType.Step, (uint)EventSubtypeStep.BeginStep, data), $$"""
            if (hv_done) exit;
            if (hv_phase == 0)
            {
                if (current_time >= hv_bootstrap_deadline)
                {
                    hv_done = true;
                    show_error("Harbor values bench did not reach the bootstrapped NewWorld Harbor state before its deadline.", true);
                    game_end();
                    exit;
                }
            }
            else if (current_time >= hv_deadline)
            {
                hv_done = true;
                show_error("Harbor values bench exceeded its deadline at phase " + string(hv_phase) + ".", true);
                game_end();
                exit;
            }

            {{dismiss}}
            if (room != NewWorld)
            {
                if (!hv_room_requested)
                {
                    hv_room_requested = true;
                    room_goto(NewWorld);
                }
                exit;
            }
            if (!instance_exists(SaveManager) || !SaveManager.loaded) exit;
            if (!instance_exists(Girl) || !instance_exists(Rod) || !instance_exists(Lure)) exit;
            if (!instance_exists(Analytics) || !instance_exists(UpgradeData) || !instance_exists(CatalogData) || !instance_exists(GearData)) exit;
            {{waitForOptional}}
            var harbor = instance_find({{Controller}}, 0);
            if (!instance_exists(harbor)) exit;

            if (hv_phase == 0)
            {
                if (hv_wait_frames == 0)
                {
                    SaveManager.saving_locked = 0;
                    SaveManager.saveflag = {{BenchSaveSlot}};
                    SaveManager.loadflag = {{BenchSaveSlot}};
                    with (harbor)
                    {
                        harbor_ready = true;
                        harbor_menu = false;
                    }
                    jmk_harbor_town_script_command("research 0");
                }
                hv_wait_frames += 1;
                if (hv_wait_frames < 3) exit;

                hv_fez_id = -1;
                for (var gi = 0; gi < GearData.n_gear; gi += 1)
                {
                    if (GearData.gear[gi] == Fez)
                    {
                        hv_fez_id = gi;
                        break;
                    }
                }
                if (hv_fez_id < 0)
                {
                    hv_done = true;
                    show_error("Harbor values bench could not find Fez in GearData.", true);
                    game_end();
                    exit;
                }

                if (Girl.gear > 0)
                {
                    var hv_dollars_before = Girl.dollars;
                    gear_destroy();
                    Girl.dollars = hv_dollars_before;
                }
                hv_fez = noone;
                Girl.gear = -1;
                Girl.gear_id = -1;
                with (Girl) event_perform(ev_other, ev_user0);

                hv_fish_count = 0;
                hv_sale_fish = noone;
                with (Fish)
                {
                    if (other.hv_fish_count >= 5) continue;
                    // Track only persistent vanilla population: weather schools and ocean chunks despawn/recycle fish,
                    // Weather Pack parks replaceable daytime surface fish (TRUE_START_Y in [1294, 1950]) during weather,
                    // and FishThinner_Other_10 deactivates distant fish when instance_number(object_index) > 5 (except
                    // Bulbfish / Boom_Puff) once fps < 60 pushes cull_trigger past 120.
                    if (variable_instance_exists(id, "jamm_weather_owner")) continue;
                    if (variable_instance_exists(id, "jmk_endless_ocean_fish")) continue;
                    {{vanillaWeatherFilter}}
                    if (instance_number(object_index) > 5) continue;
                    if (variable_instance_exists(id, "hollow") && hollow) continue;
                    if (!variable_instance_exists(id, "base_lunge_mod")) continue;
                    if (!variable_instance_exists(id, "display_size") || display_size < 1 || display_size > 4) continue;
                    if (!variable_instance_exists(id, "BASE_VALUE") || BASE_VALUE <= 0) continue;
                    if (!variable_instance_exists(id, "MAX_LIFE") || MAX_LIFE != 3) continue;
                    if (!variable_instance_exists(id, "life") || life <= 0) continue;
                    if (!variable_instance_exists(id, "size")) continue;
                    if (other.hv_fish_count == 0)
                    {
                        if (!variable_instance_exists(id, "hollow")) continue;
                        if (!variable_instance_exists(id, "start_x")) continue;
                        if (!variable_instance_exists(id, "MAX_STAMINA")) continue;
                        if (!variable_instance_exists(id, "old_depth")) continue;
                        other.hv_fish_ids[0] = id;
                        other.hv_fish_names[0] = object_get_name(object_id);
                        other.hv_sale_fish = id;
                        other.hv_fish_count = 1;
                    }
                    else if (object_id != other.hv_fish_ids[0].object_id)
                    {
                        other.hv_fish_ids[other.hv_fish_count] = id;
                        other.hv_fish_names[other.hv_fish_count] = object_get_name(object_id);
                        other.hv_fish_count += 1;
                    }
                }
                if (hv_fish_count < 2 || !instance_exists(hv_sale_fish)) exit;

                hv_rod_id = Rod.rod_id;
                var target_obj = hv_fish_ids[0].object_id;
                for (var s = 0; s < 8; s += 1)
                {
                    if (UpgradeData.upg[hv_rod_id, s] == 4 && UpgradeData.object[hv_rod_id, s] == target_obj)
                    {
                        UpgradeData.upg[hv_rod_id, s] = -1;
                        UpgradeData.object[hv_rod_id, s] = -1;
                    }
                }
                UpgradeData.upg[hv_rod_id, 0] = 4;
                UpgradeData.object[hv_rod_id, 0] = target_obj;

                hv_deadline = current_time + 120000;
                hv_wait_frames = 0;
                hv_phase = 1;
                exit;
            }

            for (var fi = 0; fi < hv_fish_count; fi += 1)
            {
                if (!instance_exists(hv_fish_ids[fi]))
                {
                    hv_done = true;
                    show_error("Harbor values bench lost a tracked fish instance (" + hv_fish_names[fi] + ") at phase " + string(hv_phase) + ".", true);
                    game_end();
                    exit;
                }
            }
            if (!instance_exists(hv_sale_fish))
            {
                hv_done = true;
                show_error("Harbor values bench lost its sale test fish at phase " + string(hv_phase) + ".", true);
                game_end();
                exit;
            }

            if (hv_phase == 1)
            {
                // Research 0 baseline: live fish, sale value, 100M cap baseline, and ABGroup[1] lure baseline.
                with (Rod) event_perform(ev_other, ev_user0);
                for (var i = 0; i < hv_fish_count; i += 1)
                    hv_base0[i] = hv_fish_ids[i].base_lunge_mod;

                hv_orig_base = hv_sale_fish.BASE_VALUE;
                hv_orig_life = hv_sale_fish.life;
                hv_sale_fish.life = 3;
                with (hv_sale_fish) fish_appraise();
                hv_sale0 = hv_sale_fish.value;
                hv_sale_fish.BASE_VALUE = 100000000;
                hv_sale_fish.life = 3;
                with (hv_sale_fish) fish_appraise();
                hv_sale_cap0 = hv_sale_fish.value;
                hv_sale_fish.BASE_VALUE = hv_orig_base;
                hv_sale_fish.life = hv_orig_life;

                hv_orig_ab1 = Analytics.ABGroup[1];
                Analytics.ABGroup[1] = 1;
                with (Analytics) event_perform(ev_other, ev_user1);
                hv_lure_base0 = Lure.lunge_scale;

                // Equip Fez the way the game does: set gear_id from GearData, then call gear_equip().
                var hv_dollars_before = Girl.dollars;
                hv_fez = instance_create(Girl.x, Girl.y, Fez);
                hv_fez.gear_id = hv_fez_id;
                with (hv_fez) gear_equip();
                for (var i = 0; i < hv_fish_count; i += 1)
                    hv_hat0[i] = hv_fish_ids[i].base_lunge_mod;

                var r0_bite = jmk_harbor_town_script_research(harbor.harbor_level[3], 1);
                var hat_expected = hv_base0[0] * power(1.58, Girl.gear_attract_scalar - 1);
                hv_row_check = "r0_hat_attract_follows";
                hv_row_expected = hat_expected;
                hv_row_actual = hv_hat0[0];
                hv_row_ok = (r0_bite == 0) && (abs(hv_hat0[0] - hat_expected) <= 0.0001) && (abs(hv_hat0[0] - hv_base0[0]) > 0.0001);
                event_user(0);

                var other_worst = 1;
                var other_max_diff = -1;
                for (var i = 1; i < hv_fish_count; i += 1)
                {
                    var d = abs(hv_hat0[i] - hv_base0[i]);
                    if (d > other_max_diff)
                    {
                        other_max_diff = d;
                        other_worst = i;
                    }
                }
                hv_row_check = "r0_hat_other_fish_unchanged";
                hv_row_expected = hv_base0[other_worst];
                hv_row_actual = hv_hat0[other_worst];
                hv_row_ok = (other_max_diff <= 0.0001);
                event_user(0);

                gear_destroy();
                hv_fez = noone;
                Girl.dollars = hv_dollars_before;

                var rm_worst = 0;
                var rm_max_diff = -1;
                for (var i = 0; i < hv_fish_count; i += 1)
                {
                    var d = abs(hv_fish_ids[i].base_lunge_mod - hv_base0[i]);
                    if (d > rm_max_diff)
                    {
                        rm_max_diff = d;
                        rm_worst = i;
                    }
                }
                hv_row_check = "r0_hat_removed_no_bonus";
                hv_row_expected = hv_base0[rm_worst];
                hv_row_actual = hv_fish_ids[rm_worst].base_lunge_mod;
                hv_row_ok = (rm_max_diff <= 0.0001);
                event_user(0);

                hv_phase = 2;
                exit;
            }

            if (hv_phase == 2)
            {
                // Research 1000 via the real `harbor research` command.
                jmk_harbor_town_script_command("research 1000");
                hv_sell_bonus = jmk_harbor_town_script_research(1000, 0);
                hv_bite_bonus = jmk_harbor_town_script_research(1000, 1);
                hv_luck_bonus = jmk_harbor_town_script_research(1000, 2);

                hv_row_check = "r1000_command_level";
                hv_row_expected = 1000;
                hv_row_actual = harbor.harbor_level[3];
                hv_row_ok = (abs(harbor.harbor_level[3] - 1000) <= 0.0001);
                event_user(0);

                var bite_worst = 0;
                var bite_max_diff = -1;
                for (var i = 0; i < hv_fish_count; i += 1)
                {
                    var exp_i = hv_base0[i] * (1 + hv_bite_bonus);
                    var d = abs(hv_fish_ids[i].base_lunge_mod - exp_i);
                    if (d > bite_max_diff)
                    {
                        bite_max_diff = d;
                        bite_worst = i;
                    }
                }
                hv_row_check = "r1000_bite_existing_fish";
                hv_row_expected = hv_base0[bite_worst] * (1 + hv_bite_bonus);
                hv_row_actual = hv_fish_ids[bite_worst].base_lunge_mod;
                hv_row_ok = (hv_bite_bonus > 0) && (bite_max_diff <= 0.0001);
                event_user(0);

                hv_r1000_nohat0 = hv_fish_ids[0].base_lunge_mod;

                var hv_dollars_before = Girl.dollars;
                hv_fez = instance_create(Girl.x, Girl.y, Fez);
                hv_fez.gear_id = hv_fez_id;
                with (hv_fez) gear_equip();

                var hat1000_expected = hv_hat0[0] * (1 + hv_bite_bonus);
                hv_row_check = "r1000_hat_change";
                hv_row_expected = hat1000_expected;
                hv_row_actual = hv_fish_ids[0].base_lunge_mod;
                hv_row_ok = (abs(hv_fish_ids[0].base_lunge_mod - hat1000_expected) <= 0.0001)
                    && (abs(hv_fish_ids[0].base_lunge_mod - hv_r1000_nohat0) > 0.0001);
                event_user(0);

                for (var rep = 0; rep < 5; rep += 1)
                    with (Rod) event_perform(ev_other, ev_user0);

                var rep_worst = 0;
                var rep_max_diff = -1;
                for (var i = 0; i < hv_fish_count; i += 1)
                {
                    var exp_i = hv_hat0[i] * (1 + hv_bite_bonus);
                    var d = abs(hv_fish_ids[i].base_lunge_mod - exp_i);
                    if (d > rep_max_diff)
                    {
                        rep_max_diff = d;
                        rep_worst = i;
                    }
                }
                hv_row_check = "r1000_no_compound_5x";
                hv_row_expected = hv_hat0[rep_worst] * (1 + hv_bite_bonus);
                hv_row_actual = hv_fish_ids[rep_worst].base_lunge_mod;
                hv_row_ok = (rep_max_diff <= 0.0001);
                event_user(0);

                gear_destroy();
                hv_fez = noone;
                Girl.dollars = hv_dollars_before;

                {{weatherSpawnChecks}}
                {{oceanSpawnChecks}}

                hv_phase = 3;
                exit;
            }

            if (hv_phase == 3)
            {
                // Sale value through the real fish_appraise / fish_respawn path, plus 100M cap.
                hv_sale_fish.life = 3;
                with (hv_sale_fish) fish_appraise();
                var sale_expected = min(110000000, round(hv_sale0 * (1 + hv_sell_bonus)));
                hv_row_check = "sale_r1000";
                hv_row_expected = sale_expected;
                hv_row_actual = hv_sale_fish.value;
                hv_row_ok = (hv_sell_bonus > 0) && (abs(hv_sale_fish.value - sale_expected) <= 0.0001);
                event_user(0);

                CatalogData.pop_loaded = 1;
                CatalogData.max_pop_loaded = 1;
                var cat_ii = hv_sale_fish.size;
                var cat_jj = get_index_for_object(hv_sale_fish.object_id);
                if (cat_ii >= 0 && cat_ii < array_height_2d(CatalogData.pop)
                    && cat_jj >= 0 && cat_jj < array_length_2d(CatalogData.pop, cat_ii))
                {
                    if (CatalogData.pop[cat_ii, cat_jj] <= instance_number(hv_sale_fish.object_id))
                        CatalogData.pop[cat_ii, cat_jj] = instance_number(hv_sale_fish.object_id) + 2;
                }

                var respawn_ret = noone;
                with (hv_sale_fish) respawn_ret = fish_respawn();
                var respawn_ok = (respawn_ret != noone) && (!hv_sale_fish.hollow)
                    && variable_instance_exists(hv_sale_fish.id, "hollow_me")
                    && instance_exists(hv_sale_fish.hollow_me);
                if (variable_instance_exists(hv_sale_fish.id, "hollow_me") && instance_exists(hv_sale_fish.hollow_me))
                    with (hv_sale_fish.hollow_me) instance_destroy();

                with (hv_sale_fish) fish_appraise();
                hv_row_check = "sale_respawn_once";
                hv_row_expected = sale_expected;
                hv_row_actual = hv_sale_fish.value;
                hv_row_ok = respawn_ok && (abs(hv_sale_fish.value - sale_expected) <= 0.0001);
                event_user(0);

                hv_sale_fish.BASE_VALUE = 100000000;
                hv_sale_fish.life = 3;
                with (hv_sale_fish) fish_appraise();
                var cap_expected = min(110000000, round(hv_sale_cap0 * (1 + hv_sell_bonus)));
                hv_row_check = "sale_cap_100m";
                hv_row_expected = cap_expected;
                hv_row_actual = hv_sale_fish.value;
                hv_row_ok = (hv_sale_cap0 > 0) && (hv_sale_fish.value <= 110000000)
                    && (abs(hv_sale_fish.value - cap_expected) <= 0.0001);
                event_user(0);

                hv_sale_fish.BASE_VALUE = hv_orig_base;
                hv_sale_fish.life = 3;

                hv_phase = 4;
                exit;
            }

            if (hv_phase == 4)
            {
                Analytics.ABGroup[1] = 1;
                with (Analytics) event_perform(ev_other, ev_user1);
                var lure_expected = hv_lure_base0 * (1 + hv_luck_bonus);
                hv_row_check = "lure_abgroup1_r1000";
                hv_row_expected = lure_expected;
                hv_row_actual = Lure.lunge_scale;
                hv_row_ok = (hv_luck_bonus > 0) && (abs(hv_lure_base0 - 0.8) <= 0.0001)
                    && (abs(Lure.lunge_scale - lure_expected) <= 0.0001);
                event_user(0);

                hv_wait_frames = 0;
                hv_phase = 5;
                exit;
            }

            if (hv_phase == 5)
            {
                hv_wait_frames += 1;
                if (hv_wait_frames < 60) exit;
                var lure_expected = hv_lure_base0 * (1 + hv_luck_bonus);
                hv_row_check = "lure_abgroup1_r1000_60f";
                hv_row_expected = lure_expected;
                hv_row_actual = Lure.lunge_scale;
                hv_row_ok = (abs(Lure.lunge_scale - lure_expected) <= 0.0001);
                event_user(0);

                jmk_harbor_town_script_command("research 0");
                hv_wait_frames = 0;
                hv_phase = 6;
                exit;
            }

            if (hv_phase == 6)
            {
                hv_wait_frames += 1;
                if (hv_wait_frames < 2) exit;
                hv_row_check = "lure_abgroup1_back_r0";
                hv_row_expected = 0.8;
                hv_row_actual = Lure.lunge_scale;
                hv_row_ok = (abs(Lure.lunge_scale - 0.8) <= 0.0001);
                event_user(0);

                jmk_harbor_town_script_command("research 1000");
                hv_wait_frames = 0;
                hv_phase = 7;
                exit;
            }

            if (hv_phase == 7)
            {
                hv_wait_frames += 1;
                if (hv_wait_frames < 2) exit;

                if (Girl.gear > 0)
                {
                    var hv_dollars_before = Girl.dollars;
                    gear_destroy();
                    Girl.dollars = hv_dollars_before;
                }
                Girl.gear = -1;
                Girl.gear_id = -1;
                hv_pre_level = harbor.harbor_level[3];
                for (var i = 0; i < hv_fish_count; i += 1)
                    hv_pre_bite[i] = hv_fish_ids[i].base_lunge_mod;
                with (hv_sale_fish) fish_appraise();
                hv_pre_sale = hv_sale_fish.value;
                hv_pre_lunge = Lure.lunge_scale;

                SaveManager.saving_locked = 0;
                SaveManager.saveflag = {{BenchSaveSlot}};
                SaveManager.loadflag = {{BenchSaveSlot}};
                with (SaveManager) event_perform(ev_other, ev_user4);

                // Clear in-memory research state so reload must actually load [JAMM_Harbor] from the bench slot.
                harbor.harbor_level[3] = 0;
                harbor.harbor_last_research_level = 0;
                with (SaveManager) event_perform(ev_other, ev_user3);

                hv_wait_frames = 0;
                hv_phase = 8;
                exit;
            }

            if (hv_phase == 8)
            {
                hv_wait_frames += 1;
                if (hv_wait_frames < 3) exit;

                hv_row_check = "reload_research_level";
                hv_row_expected = hv_pre_level;
                hv_row_actual = harbor.harbor_level[3];
                hv_row_ok = (hv_pre_level == 1000) && (abs(harbor.harbor_level[3] - hv_pre_level) <= 0.0001);
                event_user(0);

                var rl_worst = 0;
                var rl_max_diff = -1;
                var rl_ok = true;
                for (var i = 0; i < hv_fish_count; i += 1)
                {
                    var d = abs(hv_fish_ids[i].base_lunge_mod - hv_pre_bite[i]);
                    var d_base = abs(hv_fish_ids[i].base_lunge_mod - hv_base0[i] * (1 + hv_bite_bonus));
                    if (d > rl_max_diff)
                    {
                        rl_max_diff = d;
                        rl_worst = i;
                    }
                    if (d > 0.0001 || d_base > 0.0001) rl_ok = false;
                }
                hv_row_check = "reload_bite_not_compounded";
                hv_row_expected = hv_pre_bite[rl_worst];
                hv_row_actual = hv_fish_ids[rl_worst].base_lunge_mod;
                hv_row_ok = rl_ok;
                event_user(0);

                with (hv_sale_fish) fish_appraise();
                hv_row_check = "reload_sale_not_compounded";
                hv_row_expected = hv_pre_sale;
                hv_row_actual = hv_sale_fish.value;
                hv_row_ok = (abs(hv_sale_fish.value - hv_pre_sale) <= 0.0001);
                event_user(0);

                var expected_lunge = hv_lure_base0 * (1 + hv_luck_bonus);
                hv_row_check = "reload_lure_not_compounded";
                hv_row_expected = hv_pre_lunge;
                hv_row_actual = Lure.lunge_scale;
                hv_row_ok = (abs(Lure.lunge_scale - hv_pre_lunge) <= 0.0001)
                    && (abs(Lure.lunge_scale - expected_lunge) <= 0.0001);
                event_user(0);

                Analytics.ABGroup[1] = hv_orig_ab1;
                hv_done = true;
                game_end();
                exit;
            }
            """);

        ModObjects.PlaceInstance(data, "NewWorld", probe, first: false);
        ModObjects.Compile(compiler);
    }
}
