var prev_alpha = draw_get_alpha();
var prev_color = draw_get_color();

var current_title = jmk_harbor_town_script_title(harbor_donated);
if (current_title != "" && !harbor_menu)
{
    draw_set_alpha(1);
    draw_set_color(Colors.ui_dark);
    draw_set_font(fnt_babyVerySmall);
    draw_set_halign(fa_right);
    draw_set_valign(fa_top);
    draw_text(548, 24, current_title);
}

if (harbor_menu)
{
    var px1 = 120;
    var py1 = 56;
    var px2 = 680;
    var py2 = 436;
    var card_x1 = 132;
    var card_x2 = 668;
    var card_w = card_x2 - card_x1;
    var card_h = 52;
    var text_x = 146;
    var price_x = 548;
    var btn_x1 = 560;
    var btn_x2 = 656;
    var btn_cx = (btn_x1 + btn_x2) * 0.5;
    var btn_text_w = btn_x2 - btn_x1 - 12;
    var close_x1 = 588;
    var close_y1 = 63;
    var close_x2 = 666;
    var close_y2 = 91;
    var header_y = (close_y1 + close_y2) * 0.5;

    draw_set_alpha(1);
    draw_set_color(Colors.ui_dark);
    draw_roundrect(px1, py1, px2, py2, false);

    draw_set_color(Colors.ui_light);
    draw_set_font(fnt_babySmall);
    draw_set_valign(fa_middle);
    draw_set_halign(fa_left);
    jmk_harbor_town_script_fit_text(138, header_y, "Harbor Town", 180);

    draw_set_halign(fa_right);
    jmk_harbor_town_script_fit_text(574, header_y, jmk_harbor_town_script_format(Girl.dollars), 236);

    draw_set_color(Colors.ui_dark);
    draw_roundrect(close_x1, close_y1, close_x2, close_y2, false);
    draw_set_color(Colors.ui_light2);
    draw_roundrect(close_x1, close_y1, close_x2, close_y2, true);
    draw_set_color(Colors.ui_light);
    draw_set_font(fnt_babyVerySmall);
    draw_set_halign(fa_center);
    jmk_harbor_town_script_fit_text((close_x1 + close_x2) * 0.5, header_y, "Close", close_x2 - close_x1 - 10);

    if (current_title != "")
    {
        draw_set_color(Colors.ui_light);
        draw_set_font(fnt_babyVerySmall);
        draw_set_halign(fa_right);
        jmk_harbor_town_script_fit_text(664, 103, current_title, 526);
    }

    for (var i = 0; i < 4; i += 1)
    {
        var yy = 118 + i * 57;
        var level = harbor_level[i];
        var price = jmk_harbor_town_script_cost(harbor_base[i], level);
        var tint = i == harbor_selected ? c_white : Colors.ui_light2;
        draw_sprite_stretched_ext(spr_rowcard, 0, card_x1, yy, card_w, card_h, tint, 1);

        draw_set_color(Colors.ui_dark);
        draw_set_font(fnt_babySmall);
        draw_set_halign(fa_left);
        draw_set_valign(fa_middle);
        jmk_harbor_town_script_fit_text(text_x, yy + 15, harbor_name[i] + "  Lv " + string_format(level, 0, 0), 282);

        draw_set_font(fnt_babyVerySmall);
        draw_set_halign(fa_right);
        jmk_harbor_town_script_fit_text(price_x, yy + 15, jmk_harbor_town_script_format(price), 108);

        var effect = "A gilded dock landmark";
        if (i == 0) effect = "+" + string(floor(100 * jmk_harbor_town_script_bonus(level))) + "% lighthouse radius";
        if (i == 1) effect = level > 0 ? string(harbor_fish_count) + " / 6 caught species on display" : "Display up to six caught species";
        if (i == 3) effect = "+" + string_format(100 * jmk_harbor_town_script_research(level, 0), 2, 1) + "% sale, +" + string_format(100 * jmk_harbor_town_script_research(level, 1), 2, 1) + "% bite, +" + string_format(100 * jmk_harbor_town_script_research(level, 2), 2, 1) + "% lure luck";
        draw_set_halign(fa_left);
        jmk_harbor_town_script_fit_text(text_x, yy + 38, effect, price_x - text_x);

        draw_set_color(Colors.ui_dark);
        draw_roundrect(btn_x1, yy + 7, btn_x2, yy + 45, false);
        draw_set_color(Girl.dollars >= price ? Colors.ui_light : Colors.ui_dark2);
        draw_set_halign(fa_center);
        jmk_harbor_town_script_fit_text(btn_cx, yy + 26, level == 0 ? "Build" : "Upgrade", btn_text_w);
    }

    var all_donated = harbor_donated >= 1000000000000000;
    var next_donation = 1000000;
    if (harbor_donated >= 1000000) next_donation = 1000000000;
    if (harbor_donated >= 1000000000) next_donation = 1000000000000;
    if (harbor_donated >= 1000000000000) next_donation = 1000000000000000;
    var donate_cost = max(0, next_donation - harbor_donated);
    var don_y = 349;
    var don_selected = harbor_selected == 4;
    var don_fg = don_selected ? Colors.ui_dark : Colors.ui_light;

    draw_set_color(don_selected ? Colors.ui_light : Colors.ui_dark);
    draw_roundrect(card_x1, don_y, card_x2, don_y + card_h, false);
    if (!don_selected)
    {
        draw_set_color(Colors.ui_light2);
        draw_roundrect(card_x1, don_y, card_x2, don_y + card_h, true);
    }

    draw_set_color(don_fg);
    draw_set_font(fnt_babyVerySmall);
    draw_set_valign(fa_middle);
    draw_set_halign(fa_left);
    jmk_harbor_town_script_fit_text(text_x, don_y + 16, "Donated " + jmk_harbor_town_script_format(harbor_donated), 210);
    draw_set_halign(fa_right);
    jmk_harbor_town_script_fit_text(price_x, don_y + 16, all_donated ? "All titles unlocked" : "Next " + jmk_harbor_town_script_format(donate_cost), 180);

    draw_set_halign(fa_left);
    jmk_harbor_town_script_fit_text(text_x, don_y + 36, current_title == "" ? "Donate to earn titles and dock decor" : current_title, price_x - text_x);

    draw_set_halign(fa_center);
    if (!all_donated)
    {
        draw_set_color(Colors.ui_dark);
        draw_roundrect(btn_x1, don_y + 7, btn_x2, don_y + 45, false);
        if (!don_selected)
        {
            draw_set_color(Colors.ui_light2);
            draw_roundrect(btn_x1, don_y + 7, btn_x2, don_y + 45, true);
        }
        draw_set_color(Girl.dollars > 0 ? Colors.ui_light : Colors.ui_dark2);
        jmk_harbor_town_script_fit_text(btn_cx, don_y + 26, "Donate", btn_text_w);
    }
    else
    {
        draw_set_color(don_selected ? Colors.ui_dark2 : Colors.ui_light2);
        jmk_harbor_town_script_fit_text(btn_cx, don_y + 26, "Maxed", btn_text_w);
    }

    var footer = harbor_status;
    if (footer == "") footer = gamepad_is_connected(0) ? "D-pad to select   A to buy/donate   B to close" : "Up / Down to select   Space to buy   D to donate";
    draw_set_color(Colors.ui_light);
    draw_set_halign(fa_left);
    jmk_harbor_town_script_fit_text(138, 419, footer, 524);
}

draw_set_halign(fa_left);
draw_set_valign(fa_top);
draw_set_color(prev_color);
draw_set_alpha(prev_alpha);
