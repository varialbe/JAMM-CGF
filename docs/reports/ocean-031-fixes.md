# Endless Ocean 0.3.1 — review fixes for a8c5b19

All four review points reproduced with failing tests first and were fixed with minimal changes. Seeds and world generation (`jmk_endless_ocean_layout`, `floor`, `height`, `biome`, `poi`, `species`, `underlay_cell`) are unchanged.

## Fixes

1. **Sanitizer removed deep sonar (`ModSanitizer.cs`, `ModSanitizer.Sonar.cs`).**
   - `ModSanitizer.SanitizeAddedSonarCode` stripped `view_visible[3] = true;` from `gml_Script_jmk_endless_ocean_sonar_view` when the recipe was installed via `ModLibrary`.
   - Bumped `ModSanitizer.Version` from `5` to `6` so cached sanitized patches refresh automatically.
   - Added a narrow exemption in `SanitizeAddedSonarCode` / `RewriteAddedOrMixedSonarGml` that preserves `view_visible[3] = true;` only when `objects.Added` contains `obj_jmk_endless_ocean`, the script is `gml_Script_jmk_endless_ocean_sonar_view`, the script contains a non-comment `if (!jmk_endless_ocean_inside())` guard, and the assignment itself is immediately guarded by `if (active && shouldDraw)`.
   - `ModSanitizer.IsJammMod` was not widened; third-party mods forcing `view_visible[3]`, reusing the script name without `obj_jmk_endless_ocean`, or bypassing unlocks/guards inside the script are still sanitized.

2. **View 3 kept the 2000×2000 deep rectangle after leaving (`jmk_endless_ocean_sonar_view.gml`).**
   - When the lure left the ocean with `4500 < y <= 4955` and Deep Sonar off, vanilla `SonarPanel_Step_0` left `view_yview[3]`, `view_wview[3]`, and `view_hview[3]` at the 2000×2000 deep window.
   - Added an instance flag `jmk_ocean_sonar_deep` on `SonarPanel`, set when Endless Ocean writes the deep 2000×2000 rectangle and cleared otherwise (including when `cave_sonar` is active or `lure.deep` is false).
   - On leaving (`!jmk_endless_ocean_inside()`), if `jmk_ocean_sonar_deep` is true it clears the flag and restores `view_yview[3] = 1255; view_wview[3] = 3700; view_hview[3] = 3700;` once, guarded by `if (!cave_sonar)` so Deep Sonar and cave sonar are untouched.

3. **World marker drew in every view at depth `-1000000` (`EndlessOceanMod.cs`).**
   - Set `obj_jmk_endless_ocean.Depth = 0` (matching vanilla `Buoy` and `BuoyAbstract`, below `Message` at `-30`, `SonarPanel` at `-23`, `Light` at `-20`, `LightingSystem` at `-19.5`, `Boat` at `-2.5`, `Lure` at `-3`, and `Girl` at `-2`).
   - Added `if (view_current != 0) exit;` at the top of `Marker(...)` (matching vanilla `Message_Draw_0`, `Light_Draw_0`, and `LightingSystem_Draw_0`).

4. **`RefreshMergedLayout` failed on 0.2.x archives (`EndlessOceanMod.cs`).**
   - Guarded `PatchSonarEvents(...)` on the presence of both `gml_Script_jmk_endless_ocean_sonar_view` and `gml_Script_jmk_endless_ocean_sonar_clear` (in `data.Code` and `data.Scripts`), skipping the sonar hook injection on 0.2.x archives that lack those scripts.

## Version & catalog

- Bumped `examples/modkit/endless-ocean/jamm-recipe.json` and `examples/modkit/endless-ocean/README.md` from `0.3.0` to `0.3.1`.
- `site/cgf-mods/catalog.json` was left untouched: it still lists the packaged `0.2.1` ZIP (`sha256` / `sizeBytes` tied to `site/cgf-mods/packages/endless-ocean.zip`) and was not updated for `0.3.0`. Repackaging and updating the catalog entry belong to publishing.

## Verification

- Reproduced all four points with failing tests before fixing:
  - `ModSanitizerTests.SonarSanitizerExemptsOnlyEndlessOceanGuardedViewScript` (`Expected: 0, Actual: 1`).
  - `chunks.test.mjs` view-3 restoration test (`4000 !== 1255`).
  - `EndlessOceanTests.SpritesPackOntoSingleAtlasPageAndCompileAllWorldgenGmlCleanly` (`Expected: 0, Actual: -1000000`).
  - `EndlessOceanTests.RefreshMergedLayoutOnLegacy02xArchiveSkipsMissingSonarHooksAndCompiles` (injected `jmk_endless_ocean_sonar_view`).
- After fixes:
  - `dotnet build -c Release --no-restore`: passed, 0 warnings in our projects (4 pre-existing `NU1903` warnings in `external/UndertaleModTool/Underanalyzer`).
  - `node --test tests/worldgen/*.mjs`: 11 passed, 0 failed (including 6 view-3 restoration cases).
  - `dotnet test -c Release --no-build`: `Jamm.Core.Tests` 714 passed, 0 failed, 20 skipped; `Jamm.Gui.Tests` 131 passed, 0 failed, 1 skipped.
  - `JAMM_REAL_BUILTINS_BASE=.../2023-08-16_manifest-9039707068725406600/data.win dotnet test tests/Jamm.Core.Tests -c Release --no-build --filter "RealFileBuiltinsTests"`: 2 passed, 0 failed, 0 skipped — covers both the full composition test and the new `EndlessOceanRecipeZipThroughLibraryAndProfileBuildKeepsSonarView` (recipe ZIP -> `ModLibrary.Add` -> `ManagerOperations.Build`, solo and combined with Smooth + Console + Submarine).

## Not checked in game

- Game launch and in-game visuals/gameplay were not run (per task instructions).
- Deep sonar rendering inside the Endless Ocean when installed through the library path, view-3 rectangle restoration in live play at `4500 < y <= 4955`, Deep Sonar / cave sonar interaction in game, marker rendering order below messages/lighting and absence from the sonar view, and Draw GUI label layering after changing `obj_jmk_endless_ocean.Depth` to `0` remain to be verified in game.
