# Endless Ocean 0.3.0 — sonar and marker

## What changed

- Added region-scoped, symbol-guarded sonar hooks. In the ocean any boat clears sonar noise; outside, the vanilla noise formula and Boat7 `boost_radar` rule remain in place. Deep basic sonar follows the lure in a 2000×2000 view without setting `cave_sonar`; shallow ocean sonar follows vertically. The basic blip rendering stays active.
- Added one-time entry/exit messages with a 300 px leave hysteresis, a buoy/beam at `ocean_start`, and an ocean distance/biome label that respects `Girl.hide_ui`.
- Bumped the Endless Ocean recipe to 0.3.0 / generator version 3. Boat7 range extension remains in the existing Boat7-only controller block.

## Patch review

The verified archive was decompiled with `tools/Jamm.ModMaker dump`. The vanilla `SonarPanel_Step_0` and `SonarPanel_Draw_0` bodies remain in their existing order. The Step hook is appended after the vanilla tail; the Draw hook is immediately after the original `Boat.boost_radar` block:

```gml
// gml_Object_SonarPanel_Step_0 (added tail)
jmk_endless_ocean_sonar_view();

// gml_Object_SonarPanel_Draw_0 (added after vanilla boost_radar block)
if (jmk_endless_ocean_sonar_clear()) noise_alpha = 0;
```

The decompiled Draw event still contains the vanilla `noise_alpha` expression, the unchanged Boat7 boost check, the regular fish blip loop, and the original scaled noise/panel draws. Re-applying to decompiled output is idempotent, including the compiler’s expanded multi-line form of the Draw hook.

Vanilla sonar sprites cover the moved windows with the current draw offsets and scales: `spr_sonarpanel` is 201×202 at scale 20 (4020×4040); `spr_sonarnoise` is 192×190 at scale 12 (2304×2280). With the deep branch’s -100 px draw offset, both cover the 2000×2000 window. In shallow mode the noise sprite scales to 3840×3800, enough for the 3700×3700 window.

The real archive resolves the buoy marker sprite by symbol to `spr_buoy_1` from `Buoy`. `Boat7_Create_0` and `Boat_Create_0` decompiled identically in the original and generated archives; vanilla Boat7 still has `MAX_X = 65000` and `boost_radar = 1`, while the base Boat keeps `MAX_X = 2000` and `boost_radar = 0`.

## Verification

- `dotnet build -c Release` — passed, 0 warnings and 0 errors.
- `dotnet test -c Release` — passed: 699 Core tests and 131 GUI tests; 19 Core tests and 1 GUI test skipped because their optional inputs were not configured.
- `node --test tests/worldgen/chunks.test.mjs` — passed, 9 tests.
- Real legacy archive build — passed with the task base SHA-256 `dbb2e5c4b788358d0c6465d3005b2e9d46c4c540e423b064d7a5a3629286d2c1`; archive verification reloaded, checked references, decompiled and compiled the result. Scratch output: `/tmp/jamm-endless-ocean-0.3.0.win`.
- Real full composition test — passed (1 test, 1m24s) using the clean legacy base, all four built-ins, every first-party ModKit package, and Endless Ocean. This included the requested `perf`, `hd-lite`, `console`, `smooth`, `silo`, `weather-pack`, `endless-ocean`, `submarine`, and `harbor-town` combination. The composed archive kept exactly one sonar hook in each event.
- Worldgen scene instrumentation — `jamm-modmaker bench ... --scene worldgen` compiled and wrote a verified scratch archive. Its decompile contains `sonar_visible`, `noise_alpha`, `inside`, and `marker_label_shown` checkpoint columns, with object lookups by symbol.
- No game launch or in-game test was performed.

## Decompiled new runtime code

The following sections are from the built and verified archive. The only omitted decompile is the unchanged vanilla body of the two SonarPanel events.

### Inside-region check — `gml_Script_jmk_endless_ocean_inside`

```gml
var ocean_object = asset_get_index("obj_jmk_endless_ocean");
var girl_object = asset_get_index("Girl");
var lure_object = asset_get_index("Lure");
if (ocean_object < 0 || girl_object < 0 || lure_object < 0)
{
    return 0;
}
if (!instance_exists(ocean_object) || !instance_exists(girl_object) || !instance_exists(lure_object))
{
    return 0;
}
var ocean = instance_find(ocean_object, 0);
var girl = instance_find(girl_object, 0);
var lure = instance_find(lure_object, 0);
if (!variable_instance_exists(ocean, "ocean_start"))
{
    return 0;
}
var x_to_check = girl.x;
if (lure.state == 1 || lure.state == 2)
{
    x_to_check = lure.x;
}
return x_to_check >= ocean.ocean_start;
```

### Sonar view — `gml_Script_jmk_endless_ocean_sonar_view`

```gml
if (!jmk_endless_ocean_inside())
{
    exit;
}
var girl_object = asset_get_index("Girl");
var lure_object = asset_get_index("Lure");
if (girl_object < 0 || lure_object < 0)
{
    exit;
}
if (!instance_exists(girl_object) || !instance_exists(lure_object))
{
    exit;
}
var girl = instance_find(girl_object, 0);
var lure = instance_find(lure_object, 0);
if (girl.hide_ui)
{
    exit;
}
if (!((lure.state == 1 || lure.state == 2 || drawOverride) || (lure.fish > 0 && lure.fish.display_size == 4)))
{
    exit;
}
shouldDraw = 1;
if (lure.deep && !cave_sonar)
{
    fixed_y = min(lure.y, room_height - 1000);
    view_xview[3] = lure.x - 1000;
    view_yview[3] = max(fixed_y - 1000, 4000);
    view_wview[3] = 2000;
    view_hview[3] = 2000;
}
else if (!lure.deep)
{
    view_yview[3] = clamp(lure.y - 1850, 0, max(0, room_height - 3700));
    view_wview[3] = 3700;
    view_hview[3] = 3700;
}
if (active && shouldDraw)
{
    view_visible[3] = true;
}
```

### Sonar clear — `gml_Script_jmk_endless_ocean_sonar_clear`

```gml
return jmk_endless_ocean_inside();
```

### Entry and exit messages — `gml_Object_obj_jmk_endless_ocean_Step_0`

```gml
if (!instance_exists(Girl) || !instance_exists(SaveManager) || !SaveManager.loaded)
{
    exit;
}
if (!ocean_inside_initialized)
{
    ocean_was_inside = Girl.x >= ocean_start;
    ocean_inside_initialized = 1;
    exit;
}
if (!ocean_was_inside && Girl.x >= ocean_start)
{
    ocean_was_inside = 1;
    var ocean_message = instance_create(0, 0, obj_jmk_endless_ocean_message);
    if (instance_exists(ocean_message))
    {
        ocean_message.text = "Endless Ocean";
    }
}
else if (ocean_was_inside && Girl.x < (ocean_start - 300))
{
    ocean_was_inside = 0;
    var ocean_message = instance_create(0, 0, obj_jmk_endless_ocean_message);
    if (instance_exists(ocean_message))
    {
        ocean_message.text = "Leaving the Endless Ocean";
    }
}
```

### Buoy marker — `gml_Object_obj_jmk_endless_ocean_Draw_0`

```gml
if (!instance_exists(obj_jmk_endless_ocean))
{
    exit;
}
var marker_sprite = asset_get_index("spr_buoy_1");
if (marker_sprite < 0)
{
    exit;
}
var marker_x = ocean_start;
var marker_y = 1234 + (x_pos_to_y_off(marker_x) * 0.5);
draw_set_blend_mode(bm_add);
draw_set_color(make_color_rgb(92, 214, 255));
draw_set_alpha(0.35);
draw_line_width(marker_x, marker_y - 420, marker_x, marker_y - 16, 18);
draw_set_alpha(0.9);
draw_line_width(marker_x, marker_y - 420, marker_x, marker_y - 16, 4);
draw_set_blend_mode(bm_normal);
draw_set_color(c_white);
draw_set_alpha(1);
draw_sprite_ext(marker_sprite, 0, marker_x, marker_y, 0.8, 0.8, 0, c_white, 1);
```

### GUI label — `gml_Object_obj_jmk_endless_ocean_Draw_64`

```gml
if (!instance_exists(Girl) || !instance_exists(obj_jmk_endless_ocean))
{
    exit;
}
var girl = instance_find(Girl, 0);
if (!jmk_endless_ocean_inside() || girl.hide_ui)
{
    exit;
}
var ocean_distance = max(0, (girl.x - ocean_start) / 1000);
var ocean_biome = jmk_endless_ocean_biome(girl.y, room_height);
var ocean_biome_name = (ocean_biome == 0) ? "Sandy Shelf" : ((ocean_biome == 1) ? "Rocky Slope" : "Lit Trench");
var ocean_label_text = "ENDLESS OCEAN  ·  " + string_format(ocean_distance, 1, 1) + " km  ·  " + ocean_biome_name;
var ocean_label_x = (display_get_gui_width() - string_width(ocean_label_text)) * 0.5;
draw_set_halign(fa_left);
draw_set_valign(fa_top);
draw_set_color(c_black);
draw_text(ocean_label_x + 2, 22, ocean_label_text);
draw_text(ocean_label_x - 2, 22, ocean_label_text);
draw_text(ocean_label_x + 2, 18, ocean_label_text);
draw_text(ocean_label_x - 2, 18, ocean_label_text);
draw_set_color(c_white);
draw_text(ocean_label_x, 20, ocean_label_text);
draw_set_color(c_white);
```

### Message setup — `gml_Object_obj_jmk_endless_ocean_message_Create_0`

```gml
action_inherited();
text = "Endless Ocean";
font = 1;
```

## Worldgen sonar validation route (2026-12-26)

Updated the validation route in `tools/Jamm.ModMaker/WorldgenScene.cs` (showcase mode unchanged) so the bench actually exercises the Endless Ocean sonar and marker instead of running with `CatSwim` hiding the UI and the lure uncast.

- Removed the probe's direct `SonarPanel.shouldDraw = 1` and `view_visible[3] = 1` forcing in stage 0.
- Preserved all existing rows, labels, and columns; after `returned`, the route now continues into stages 10–17:
  1. `sonar_vanilla_far` (`ocean_start - 6000`, lure y `3500`, `boost_radar = 0` on the test instance) — expects `!inside && noise_alpha > 0`.
  2. `sonar_vanilla_deep` (`ocean_start - 6000`, lure y `7000`, `boost_radar = 0`) — expects `!inside && !panel_visible`.
  3. `sonar_ocean_shallow` (`ocean_start + 3000`, lure y `3000`, `boost_radar = 0`) — expects `panel_visible && noise_alpha == 0 && inside`.
  4. `sonar_ocean_5000`, `sonar_ocean_8000`, `sonar_ocean_12000` (`ocean_start + 3000`, those lure depths, `boost_radar = 0`) — expects `panel_visible && noise_alpha == 0 && lure_in_view && cave_sonar == 0`.
  5. `sonar_ocean_advanced` (`ocean_start + 3000`, lure y `8000`, `SonarPanelAdvanced.active = 1`) — expects `panel_visible && cave_sonar == 1 && lure_in_view`.
  6. `marker_entry` (restores `saved_boost_radar`, resets west of the 300 px hysteresis at `ocean_start - 500`, then drives east from `ocean_start - 150` across `ocean_start` with UI shown and lure uncast) — expects `marker_label_shown && entry_message`.
- Sonar stages destroy `CatSwim`, set `Girl.hide_ui = 0`, keep `SonarPanel.active = 1`, pin `Lure.state = 2` with `Lure.fish = noone` and zeroed speed every Begin Step, and hold for 22 ticks before recording the row and saving `jamm_worldgen_<label>.png` in `DrawGUIEnd` (after `SonarPanel_Step_0`, `SonarPanel_Draw_0`, and `DrawGUI` have run). `EndStep` tracks `obj_jmk_endless_ocean_message` instances with `text == "Endless Ocean"` during `marker_entry`.
- Appended CSV columns: `panel_visible,cave_sonar,lure_y,view3_x,view3_y,view3_w,view3_h,lure_in_view,entry_message,expected_ok` (`-1` on pre-sonar rows; `1`/`0` on the eight sonar/marker rows). The scene always writes all rows and finishes normally regardless of `expected_ok`.

### Observations from mod source review (no mod files changed)

- **Report/source drift**: the decompiled snippet pasted earlier in this report includes an `else if (!lure.deep)` shallow vertical-follow branch in `jmk_endless_ocean_sonar_view`, a shorter `ocean_transition`, and an uncached `ocean_label`, whereas the current source files (`src/Jamm.Core/Builtins/Worldgen/jmk_endless_ocean_sonar_view.gml`, `ocean_transition.gml`, `ocean_label.gml`) do not have the shallow-follow branch and do have the boat hint / biome cache. At `sonar_ocean_shallow` (`lure.y = 3000`), vanilla shallow view `1255..4955` already contains the lure; if a shallow lure outside `1255..4955` is needed, the mod script itself lacks that branch.
- **Precondition for `sonar_ocean_advanced`**: vanilla `SonarPanel_Step_0` requires `CaveSonarUnlocked && SonarPanelAdvanced.active` to set `cave_sonar = 1`. Because the legacy base archive was not available here, the validation route only sets `SonarPanelAdvanced.active = 1` as specified and does not force `cave_sonar = 1` or mutate an unverified `CaveSonarUnlocked` symbol; if a fresh test save leaves Deep Sonar locked, `sonar_ocean_advanced` will report `cave_sonar = 0` (`expected_ok = 0`) in-game.

### Verification

- Added `WorldgenValidationSceneCompilesSonarStagesWithoutForcingVisibility` in `tests/Jamm.Core.Tests/EndlessOceanTests.cs` (compiles and reloads the synthetic archive through `Jamm.ModMaker.Program.Main`).
- `dotnet build -c Release -m:1 --no-restore` — passed, 0 errors, 0 warnings in our projects (4 pre-existing `NU1903` warnings in `external/UndertaleModTool/Underanalyzer`). An initial parallel build hit transient MSBuild child-node exits (`MSB4166`).
- `dotnet test tests/Jamm.Core.Tests -c Release --no-build` — passed: 706 passed, 0 failed, 19 skipped (optional real-file tests unset), total 725, 42 s.
- No game launch or in-game run was performed.

## HUD label fix (2026-12-26)

In-game captures (`ocean.jpg`) showed three bugs in `src/Jamm.Core/Builtins/Worldgen/ocean_label.gml`:

1. It drew with whatever font, alignment, and alpha were active (turning huge while a `Message` existed, overflowing both screen edges and covering the sonar).
2. It sat at the top centre, overlapping the vanilla boat box (`Boat / Fish: 0/15 / Value: $0`, documented near `view-x + 300, view-y + 8` in `docs/reports/phase17.md`) and risking overlap with the top-right sonar panel (about `x 605..790, y 10..195` at 800×480).
3. It used `·` (missing from the font, rendered as wide blanks) and showed internal wording `"Transition"` before the content chunks.

### Changes

- **`src/Jamm.Core/Builtins/Worldgen/ocean_label.gml`**:
  - Explicitly sets `fnt_babyVerySmall` via symbol lookup (`asset_get_index` + `asset_get_type` + `font_exists`, falling back to `-1` on synthetic archives without that font), `fa_left`, `fa_top`, and alpha `1`, then restores the prior color, alpha, and (when tracked by `HudRuntime`) `global.jamm_hud_font` / `jamm_hud_halign` / `jamm_hud_valign` (else `-1` / `fa_left` / `fa_top`).
  - Anchors top-left with GUI-scaled margins (`max(8, round(gui_w * 0.015))`, `max(8, round(gui_h * 0.025))`), clear of the top-centre boat box, top-right sonar panel, bottom level bar/rod slots, right-side quest column, and submarine HUD (`y >= 62` in `examples/modkit/submarine/hooks/draw-gui.gml`). Note: the legacy `data.win` archive is not present locally, so vanilla `Wallet_Draw_0` / `BoatData_Draw_0` GML could not be re-read directly; occupied zones come from `ocean.jpg` and `docs/reports/phase17.md` / `phase19.md`.
  - Scales with GUI size (`max(0.5, min(gui_w / 800, gui_h / 480))`) via `draw_text_transformed` and clamps scale down so the full outlined bounding box never exceeds `40 %` of `gui_w` (and stays within GUI margins).
  - Replaces `·` with `" - "` and leaves the biome suffix blank in the transition zone (`"ENDLESS OCEAN - 3.0 km"`); real biome names remain (`" - Sandy Shelf"`, `" - Rocky Slope"`, `" - Deep Trench"`).
  - Publishes `ocean_label_visible`, `ocean_label_x`, `ocean_label_y`, `ocean_label_w`, and `ocean_label_h` on `obj_jmk_endless_ocean` (reset to `0, -1, -1, 0, 0` on early exit and initialized in `Create_0`).
- **`src/Jamm.Core/Builtins/EndlessOceanMod.cs`**: initializes those five `ocean_label_*` fields in `obj_jmk_endless_ocean` `Create_0`.
- **`tools/Jamm.ModMaker/WorldgenScene.cs`**: appends `label_x,label_y,label_w,label_h` to the validation CSV header and rows, and sets `expected_ok = 0` when a shown ocean label is not drawn, leaves the GUI (`label_in_gui`), or intersects the GUI-scaled sonar panel rectangle (`605..790 × 10..195` at 800×480).
- **Tests**: extended `tests/Jamm.Core.Tests/EndlessOceanTests.cs` (compiling `ocean_label.gml` with `fnt_babyVerySmall` and asserting the new `WorldgenScene` CSV columns and bounds checks) and added a `vm` runtime test for `ocean_label.gml` in `tests/worldgen/chunks.test.mjs`.

Sonar, world generation, saves, and entry messages were not changed.
