# Harbor Town 0.2.1 – research bonus fix

Fixed the four issues found in the review of `a8c5b19`:

1. **Bite bonus no longer freezes `Fish.base_lunge_mod`.**
   Removed the `harbor_base_lunge` snapshot and per-frame overwrite from `examples/modkit/harbor-town/hooks/step.gml`.
   `HarborRuntime.ApplyResearch` now appends the bite multiplier to `gml_Object_Rod_Other_10`, so vanilla hat/rod/upgrade
   recomputes (`gear_attract`, `gear_repel`, target/size scalars, upgrades 11/12) are preserved and level 0 performs no
   fish loop at all. Upgrading/setting Research via `buy.gml`, `command.gml`, or direct mutation (tracked via
   `harbor_last_research_level` in `step.gml`) refreshes `Rod` user event 0 immediately so existing fish update at once.
   When present, dynamically spawned fish in `gml_Script_jamm_weather_population` and `gml_Script_jmk_endless_ocean_load`
   also receive the bite multiplier at spawn time.

2. **Sale bonus applies on every catch and respawn after `ValueGuard`'s cap.**
   Removed the one-shot `harbor_sale_scaled` flag from `step.gml`. `HarborRuntime.ApplyResearch` runs right after
   `ValueGuard.Apply` in `ArchiveBuilder.cs` and appends the sell bonus to `gml_Script_fish_appraise`, keeping `ValueGuard`
   as the single owner of the configurable fish value cap (default `100_000_000`). At level 0 Harbor leaves `value`
   untouched; at level > 0 it applies `min(110000000, round(value * (1 + jmk_harbor_sell)))` after the cap.
   `HarborRuntime.Apply` also loads `[JAMM_Harbor]` right before `if (sf > 0 || lf > 0)` in
   `gml_Object_SaveManager_Other_13` (falling back to `ini_close()` if absent) so `Rod_Other_10`, boat/lure
   `fish_appraise()`, and `Analytics_Other_11` all see the loaded research level.

3. **Lure luck tracks external `Lure.lunge_scale` updates.**
   Both `step.gml` and the `HarborRuntime.ApplyResearch` tail on `gml_Object_Analytics_Other_11` now record both
   `harbor_base_lunge_scale` and `harbor_applied_lunge_scale` on `Lure`, so `ABGroup[1]` setting `Lure.lunge_scale = 0.8`
   is picked up without stale baselines or double-multiplication on repeated calls. At level 0 (when no luck bonus is
   currently active), `Lure` is left untouched.

4. **Zero per-frame `with (Fish)` work.**
   Removed `with (Fish)` from `hooks/step.gml`. Normal frames only compare `harbor_level[3]` against
   `harbor_last_research_level` and perform an O(1) check on `Lure`.

## Versioning
- Bumped `harbor-town` to `0.2.1` in `examples/modkit/harbor-town/jamm-mod.json`,
  `examples/modkit/harbor-town/README.md`, and `tests/Jamm.Core.Tests/HarborTownTests.cs`.
- Did not edit `site/cgf-mods/catalog.json`, which still points at the published `0.1.0` zip (`sha256` and `sizeBytes`
  belong to that artifact).

## Verification
- `dotnet build -c Release`: succeeded with 0 warnings in our projects (6 pre-existing `NU1903` warnings in
  `external/UndertaleModTool/Underanalyzer`).
- `dotnet test -c Release --no-build`: all 131 GUI tests passed (1 opt-in skipped); 714/715 Core tests passed before
  fixing the test level constant (level 200 yields 7.955% bite bonus, just below the 8% cap reached at level 208; updated
  the test to level 1000).
- `dotnet build tests/Jamm.Core.Tests -c Release && dotnet test tests/Jamm.Core.Tests -c Release --no-build --filter "FullyQualifiedName~HarborTownTests"`:
  21/21 passed.
- `JAMM_REAL_BUILTINS_BASE=/home/varialbe/cgf-files/legacy/2023-08-16_manifest-9039707068725406600/data.win dotnet test tests/Jamm.Core.Tests -c Release --no-build --filter "FullyQualifiedName~RealFileBuiltinsTests"`:
  1/1 passed (composed built-ins, all ModKit examples including `harbor-town`, `silo`, `weather-pack`, `submarine`, and
  `endless-ocean`).
- `dotnet src/Jamm.Cli/bin/Release/net10.0/cgfmm.dll modkit check examples/modkit/harbor-town`: valid (`harbor-town v0.2.1`).

## Not verified in game
- No game process was launched. Live in-game verification is still needed for:
  - equipping/swapping hats and rod upgrades with Research > 0 and Research = 0;
  - catching, respawning, and re-catching fish with Research > 0 (confirming sell bonus on the second catch and the
    $110M ceiling);
  - loading an old save with Research > 0 and fish already on the boat;
  - Weather Pack and Endless Ocean fish spawning after Research is upgraded;
  - frame-time comparison on a populated fishing room confirming removal of the per-frame `with (Fish)` cost.
