ocean_label_visible = 0;
ocean_label_x = -1;
ocean_label_y = -1;
ocean_label_w = 0;
ocean_label_h = 0;
if (!instance_exists(Girl) || !instance_exists(obj_jmk_endless_ocean)) exit;
var girl = instance_find(Girl, 0);
if (!jmk_endless_ocean_inside() || girl.hide_ui) exit;
var gui_w = display_get_gui_width();
var gui_h = display_get_gui_height();
if (gui_w <= 0 || gui_h <= 0) exit;

var ocean_distance = max(0, (girl.x - ocean_start) / 1000);
var ocean_label_chunk = floor((girl.x - ocean_start) / 2048);
if (ocean_label_chunk != ocean_label_chunk_cached)
{
    ocean_label_chunk_cached = ocean_label_chunk;
    ocean_label_biome_name = "";
    if (ocean_label_chunk >= ocean_content_chunk)
    {
        var ocean_biome = jmk_endless_ocean_biome(jmk_endless_ocean_floor(ocean_seed, ocean_label_chunk * 4 + 2, ocean_anchor_y, room_height, ocean_content_chunk), room_height);
        ocean_label_biome_name = ocean_biome == 0 ? "Sandy Shelf" : (ocean_biome == 1 ? "Rocky Slope" : "Deep Trench");
    }
}
var ocean_label_text = "ENDLESS OCEAN - " + string_format(ocean_distance, 1, 1) + " km";
if (ocean_label_biome_name != "") ocean_label_text += " - " + ocean_label_biome_name;

var prev_color = draw_get_color();
var prev_alpha = draw_get_alpha();
var prev_font = -1;
if (variable_global_exists("jamm_hud_font")) prev_font = global.jamm_hud_font;
var prev_halign = fa_left;
if (variable_global_exists("jamm_hud_halign")) prev_halign = global.jamm_hud_halign;
var prev_valign = fa_top;
if (variable_global_exists("jamm_hud_valign")) prev_valign = global.jamm_hud_valign;

var ocean_font = asset_get_index("fnt_babyVerySmall");
if (ocean_font >= 0 && asset_get_type("fnt_babyVerySmall") == asset_font && font_exists(ocean_font))
    draw_set_font(ocean_font);
else
    draw_set_font(-1);
draw_set_halign(fa_left);
draw_set_valign(fa_top);
draw_set_alpha(1);

// Keep the label in the empty top-left GUI corner, clear of the top-centre boat box,
// top-right sonar panel (x 605..790, y 10..195 at 800x480), bottom bars, and sub HUD (y >= 62).
var ocean_pad_x = max(8, round(gui_w * 0.015));
var ocean_pad_y = max(8, round(gui_h * 0.025));
var ocean_gui_scale = max(0.5, min(gui_w / 800, gui_h / 480));
var ocean_outline = max(1, round(ocean_gui_scale));
var ocean_raw_w = string_width(ocean_label_text);
var ocean_raw_h = string_height(ocean_label_text);
var ocean_max_w = max(1, min(floor(gui_w * 0.40), gui_w - ocean_pad_x * 2) - ocean_outline * 2);
var ocean_scale = ocean_gui_scale;
if (ocean_raw_w > 0 && ocean_raw_w * ocean_scale > ocean_max_w)
    ocean_scale = ocean_max_w / ocean_raw_w;

var draw_x = ocean_pad_x + ocean_outline;
var draw_y = ocean_pad_y + ocean_outline;
ocean_label_visible = 1;
ocean_label_x = ocean_pad_x;
ocean_label_y = ocean_pad_y;
ocean_label_w = ceil(ocean_raw_w * ocean_scale) + ocean_outline * 2;
ocean_label_h = ceil(ocean_raw_h * ocean_scale) + ocean_outline * 2;

draw_set_color(c_black);
draw_text_transformed(draw_x + ocean_outline, draw_y + ocean_outline, ocean_label_text, ocean_scale, ocean_scale, 0);
draw_text_transformed(draw_x - ocean_outline, draw_y + ocean_outline, ocean_label_text, ocean_scale, ocean_scale, 0);
draw_text_transformed(draw_x + ocean_outline, draw_y - ocean_outline, ocean_label_text, ocean_scale, ocean_scale, 0);
draw_text_transformed(draw_x - ocean_outline, draw_y - ocean_outline, ocean_label_text, ocean_scale, ocean_scale, 0);
draw_set_color(c_white);
draw_text_transformed(draw_x, draw_y, ocean_label_text, ocean_scale, ocean_scale, 0);

draw_set_font(prev_font);
draw_set_halign(prev_halign);
draw_set_valign(prev_valign);
draw_set_color(prev_color);
draw_set_alpha(prev_alpha);
