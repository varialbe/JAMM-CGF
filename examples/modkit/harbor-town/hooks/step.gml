if (!harbor_ready || !instance_exists(Girl)) exit;

// Sync Lure luck in O(1) and trigger a Rod recompute only when the Research level changes.
var luck_bonus = jmk_harbor_town_script_research(harbor_level[3], 2);
if (!variable_instance_exists(id, "harbor_last_research_level")) harbor_last_research_level = 0;
if (harbor_level[3] != harbor_last_research_level)
{
    harbor_last_research_level = harbor_level[3];
    if (instance_exists(Rod))
    {
        with (Rod) event_perform(ev_other, ev_user0);
    }
}

// The first patron tier gives the equipped vanilla or ModKit hat a persistent gold recolour.
if (harbor_donated >= 1000000 && variable_instance_exists(Girl, "gear") && instance_exists(Girl.gear))
{
    with (Girl.gear)
    {
        if (!variable_instance_exists(id, "harbor_hat_native_blend")) harbor_hat_native_blend = image_blend;
        var patron_tint = make_color_rgb(255, 232, 168);
        if (other.harbor_donated >= 1000000000) patron_tint = make_color_rgb(255, 211, 111);
        if (other.harbor_donated >= 1000000000000) patron_tint = make_color_rgb(255, 191, 67);
        if (other.harbor_donated >= 1000000000000000) patron_tint = make_color_rgb(255, 228, 120);
        image_blend = merge_color(harbor_hat_native_blend, patron_tint, 0.42);
    }
}
if (instance_exists(Lure))
{
    with (Lure)
    {
        var harbor_has_luck = variable_instance_exists(id, "harbor_applied_lunge_scale")
            && variable_instance_exists(id, "harbor_base_lunge_scale");
        var harbor_luck_active = harbor_has_luck && harbor_applied_lunge_scale != harbor_base_lunge_scale;
        if (luck_bonus > 0 || harbor_luck_active)
        {
            var harbor_raw_lunge = (harbor_has_luck && lunge_scale == harbor_applied_lunge_scale)
                ? harbor_base_lunge_scale
                : lunge_scale;
            var harbor_next_lunge = luck_bonus > 0 ? harbor_raw_lunge * (1 + luck_bonus) : harbor_raw_lunge;
            harbor_base_lunge_scale = harbor_raw_lunge;
            harbor_applied_lunge_scale = harbor_next_lunge;
            if (lunge_scale != harbor_next_lunge) lunge_scale = harbor_next_lunge;
        }
    }
}

// The Lighthouse improves the lure's native light only at night or in deep water.
if (instance_exists(Lightbulb))
{
    var bulb = Lightbulb.light;
    if (instance_exists(bulb))
    {
        if (!variable_instance_exists(bulb, "harbor_native_scale"))
        {
            bulb.harbor_native_scale = bulb.image_scale;
            bulb.harbor_native_glow = bulb.special_scale;
        }
        var multiplier = 1;
        if (Lure.y >= 2000 || is_it_night())
            multiplier += jmk_harbor_town_script_bonus(harbor_level[0]);
        bulb.image_scale = bulb.harbor_native_scale * multiplier;
        bulb.special_scale = bulb.harbor_native_glow * multiplier;
    }
}

var console_object = asset_get_index("obj_jamm_console");
var console = noone;
if (console_object >= 0) console = instance_find(console_object, 0);
var console_open = instance_exists(console) && console.jamm_console_open;
harbor_near = abs(Girl.x - (x - 135)) < 285 && abs(Girl.y - y) < 90
    && Lure.state == 0 && !instance_exists(CatSwim) && !instance_exists(Handler);
if (!harbor_near || console_open)
{
    harbor_menu = false;
}
else
{
    var pad = gamepad_is_supported() && gamepad_is_connected(0);
    var toggle = keyboard_check_pressed(ord("E")) || (pad && gamepad_button_check_pressed(0, gp_face3));
    if (toggle)
    {
        harbor_menu = !harbor_menu;
        harbor_status = "";
    }
    else if (harbor_menu)
    {
        var close = keyboard_check_pressed(vk_escape) || (pad && gamepad_button_check_pressed(0, gp_face2));
        if (close)
        {
            keyboard_clear(vk_escape);
            harbor_menu = false;
        }
        else
        {
            var up = keyboard_check_pressed(vk_up) || (pad && gamepad_button_check_pressed(0, gp_padu));
            var down = keyboard_check_pressed(vk_down) || (pad && gamepad_button_check_pressed(0, gp_padd));
            harbor_selected = (harbor_selected + down - up + 5) mod 5;
            var buy = keyboard_check_pressed(vk_space) || (pad && gamepad_button_check_pressed(0, gp_face1));
            if (keyboard_check_pressed(ord("D")) || (pad && gamepad_button_check_pressed(0, gp_face2) && keyboard_check(vk_shift)))
            {
                var needed = 1000000;
                if (harbor_donated >= 1000000) needed = 1000000000;
                if (harbor_donated >= 1000000000) needed = 1000000000000;
                if (harbor_donated >= 1000000000000) needed = 1000000000000000;
                harbor_status = jmk_harbor_town_script_donate(min(needed - harbor_donated, Girl.dollars));
            }
            if (mouse_check_button_pressed(mb_left))
            {
                var mx = device_mouse_x_to_gui(0);
                var my = device_mouse_y_to_gui(0);
                if (point_in_rectangle(mx, my, 588, 63, 666, 91)) harbor_menu = false;
                if (harbor_donated < 1000000000000000 && point_in_rectangle(mx, my, 560, 356, 656, 394))
                {
                    harbor_selected = 4;
                    buy = true;
                }
                for (var i = 0; i < 4; i += 1)
                {
                    if (!point_in_rectangle(mx, my, 560, 125 + i * 57, 656, 163 + i * 57)) continue;
                    harbor_selected = i;
                    buy = true;
                    break;
                }
            }
            if (buy && harbor_menu)
            {
                keyboard_clear(vk_space);
                if (harbor_selected == 4)
                {
                    var needed = 1000000;
                    if (harbor_donated >= 1000000) needed = 1000000000;
                    if (harbor_donated >= 1000000000) needed = 1000000000000;
                    if (harbor_donated >= 1000000000000) needed = 1000000000000000;
                    harbor_status = jmk_harbor_town_script_donate(min(needed - harbor_donated, Girl.dollars));
                }
                else harbor_status = jmk_harbor_town_script_buy(harbor_selected);
            }
        }
    }
}
if (abs((x - 145) - Camera.x) < 900 && current_time >= harbor_fish_refresh)
{
    jmk_harbor_town_script_fish();
    harbor_fish_refresh = current_time + 1000;
}
