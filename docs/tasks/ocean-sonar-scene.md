# Task: worldgen bench must really test the Endless Ocean 0.3 sonar and marker

First real in-game run (2026-12-26): the world part is fine, but `sonar_visible` was 0 and `noise_alpha` -1 in every
row, and `marker_label_shown` 0 at every point. Cause: the scene moves a `CatSwim` diver, so `Girl.hide_ui` is set and
the lure is never cast (`Lure.state == 0`). `SonarPanel_Step_0` then keeps the panel off. The feature was not tested.

Only change `tools/Jamm.ModMaker/WorldgenScene.cs` (validation route, not the showcase), its tests and the report.
Do not change the mod itself. If you find a real mod bug, describe it in the report. Do not commit, push or launch the game.

Add sonar stages AFTER the `returned` stage (rename nothing that exists; keep all current rows and columns):
no CatSwim, `Girl.hide_ui = 0`, SonarPanel.active = 1, SonarPanelAdvanced.active = 0, lure held in the water every
Begin Step (`Lure.state = 2`, x/y pinned, no fish), boat and girl placed at the wanted x. Hold each stage at least 20 steps
so SonarPanel_Step_0 and _Draw_0 have run in view 3, then record a row and save a full `screen_save`
(`jamm_worldgen_<label>.png`, taken in Draw GUI End like now).

Stages (labels):
1. `sonar_vanilla_far`: x = ocean_start - 6000, lure y 3500, non-Tech boat (`boost_radar = 0` on the TEST instance only).
   Expected: inside 0, noise_alpha > 0 (vanilla jammer noise kept).
2. `sonar_vanilla_deep`: same x, lure y 7000. Expected: inside 0, view_visible[3] 0 (vanilla switches off).
3. `sonar_ocean_shallow`: x = ocean_start + 3000, lure y 3000, boost_radar 0. Expected: visible, noise 0, inside 1.
4. `sonar_ocean_5000`, `sonar_ocean_8000`, `sonar_ocean_12000`: same x, those depths, boost_radar 0.
   Expected: visible, noise_alpha 0, view 3 contains the lure (xview <= x <= xview+wview, same for y), cave_sonar 0.
5. `sonar_ocean_advanced`: y 8000, SonarPanelAdvanced.active = 1. Expected: visible, cave_sonar 1, lure inside view 3.
6. `marker_entry`: boat crosses ocean_start from the west with UI shown. Expected: label shown, entry message exists.

Append columns at the end: `panel_visible` (the real view_visible[3]), `cave_sonar`, `lure_y`, `view3_x,view3_y,view3_w,view3_h`,
`lure_in_view`, `entry_message`, `expected_ok` (1/0 against the expectations above). Read values after the panel's own Step
and Draw, not values the probe has set itself. `noise_alpha` is only computed while the panel draws.
At the end, if any sonar row has expected_ok 0, still write everything and finish normally (the orchestrator reads the CSV).
Remove the probe's direct `shouldDraw = 1` / `view_visible[3] = 1` forcing: that would hide a failure.

Relevant game facts are in `docs/tasks/endless-ocean-sonar-marker.md`; mod scripts in `src/Jamm.Core/Builtins/Worldgen/`.
Checks: `dotnet build -c Release` without errors or new warnings, `dotnet test tests/Jamm.Core.Tests -c Release` green.
Add a short section to `docs/reports/endless-ocean-sonar-marker.md`. Do not claim in-game results.
