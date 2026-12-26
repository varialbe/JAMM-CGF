# Harbor Town v0.2 verification

## Implementation

Harbor Town v0.2 adds a five-stage Research Station made from local sprite recipes and SVG parts. Its sell-price,
bite-rate, and lure-luck modifiers use the documented logarithmic curves and hard caps. Fish sale value is clamped
to $110M after applying the bonus to the $100M base cap.

Donations accrue toward $1M, $1B, $1T, and $1Qa. They deduct money from the wallet, persist in the
`JAMM_Harbor` save section, unlock the four Harbor titles, recolour an equipped hat, and add flags and lanterns
to the dock. Missing v0.1 save keys continue to load as zero. The console command supports Research levels,
money grants, and donations.

The ModMaker Harbor scene exercises the five stages of each of the four buildings, unlocks all donation rewards,
and tests capped bonuses at Research level 200 with $1B and $1T wallets.

## Automated verification

- `dotnet build -c Release`: passed, 0 warnings and 0 errors.
- `dotnet test -c Release` after the crash-hunt merge: passed, 651 tests; 17 opt-in real-file tests skipped.
- ModKit package check: passed; 7 sprite recipes.
- Solo Harbor source build: passed; 7 sprites, 1 object, 12 scripts.
- `REPO=$PWD TAG=harbor2 bash ~/jamm-night/n21/build-personal.sh`: passed after the crash-hunt merge.
- Personal archive merge: passed semantic reference verification; all 20 Harbor assets present.
- ModMaker Harbor scene instrumentation: passed.

## In-game verification and screenshots

Initial attempts exited during `SteamAPI_InitSafe`; neither produced a Harbor Code Error. After restarting Steam,
solo reached the fishing scene and recorded, but the Harbor bench CSV contained only its header. The probe was
non-persistent and was destroyed during the menu-to-fishing-room transition. Commit `f2746e9` makes it persistent.
An interactive solo retry again reached the fishing scene without a Code Error, but recorded only the CSV header.

The latest earlier personal retry used the merged post-merge archive and a window recovery watcher. The game process
stayed alive for the run, but the game window rendered black. Its diagnostic sample was `room=0; menu=0; save=1;
girl=1; harbor=1; loaded=0; harbor_ready=0`, and the CSV remained header-only. `run.sh` reported `RECORDED` because
a header-only CSV was present; this is not counted as successful verification.

The requested screenshots of Research Station stages, titles, and dock decorations were not captured because the
in-game runs did not reach NewWorld. Diagnostic captures and the latest personal CSV/probe are in
`~/jamm-night/harbor-town-v2/`; those images show launch failures, not v0.2 feature evidence.

## Resumed verification

- `dotnet build -c Release`: passed, 0 warnings and 0 errors.
- `dotnet test -c Release`: passed, 651 tests; 17 opt-in real-file tests skipped.
- ModMaker Harbor scene compiled into a throwaway archive successfully.
- `harbor-town-v2-solo-seed2` completed as `RECORDED`, but its CSV contained only the header. The 60 second capture
  showed the fishing room with a Wine `steamwebhelper` error dialog, not Harbor features.
- `harbor-town-v2-personal-seed2` also completed as `RECORDED` with only the CSV header. Its 60 second capture was
  black with the Wine `steamwebhelper` error dialog; it produced no feature screenshots and no Harbor Code Error.
- Updated the bench fixture to run without a loaded save, create the Harbor instance when missing, force its menu
  visible after normal Step events, and log room/player/save/Harbor state while waiting.
- The first solo run with this fixture exited during `SteamAPI_InitSafe`. Its logs were preserved externally, its
  `game` copy was deleted, and a Steam restart plus retry is queued through the shared lock. A personal run using
  the diagnostic fixture is also queued.
- On 2026-11-22, `dotnet build -c Release` passed with 0 warnings and `dotnet test -c Release` passed (651 passed,
  17 opt-in skipped). The queued solo retry then reached its one-hour lock limit before starting (`GAME RUNNER BUSY`);
  both unused Harbor staging `game` copies were deleted. A fresh serial sequence is queued after the external
  `PAUSE-GAMES` lock holder: Steam restart, solo, then personal. The pause marker is still active, so these retries
  have not launched.
- Round 2 found an unguarded Harbor save callback: `SaveManager_Other_14` calls Harbor's INI script, which indexed
  per-instance arrays without ensuring that the instance had completed initialization. The save script now repairs
  missing arrays before reading or writing; v0.1 saves default the newer `research` and `donated` keys to zero, and
  fresh saves follow the same path. A synthetic archive regression compiles and round-trips both SaveManager hooks.
- The Harbor bench now waits for NewWorld, requests that room transition after the title menu, uses the Harbor
  instance placed in that room, and emits a Code Error if it cannot reach or finish all 20 stage captures. This
  prevents a header-only CSV from being reported as a successful capture.
- `dotnet build -c Release`: passed with 0 warnings and 0 errors. `dotnet test -c Release`: passed (652 passed,
  17 opt-in skips).
- Rebuilt and verified the solo and 8-mod personal Harbor packages from the legacy base. The personal package has
  0 missing acceptance assets; ModMaker instrumentation compiled into a temporary personal archive.
- Solo, personal, and 20-minute personal autoplay runs remain queued behind `~/jamm-night/PAUSE-GAMES`. Screenshots
  will be copied to `~/jamm-night/harbor-town-v2/` after the lock releases; no game was launched while paused.
- Diagnostic captures and CSVs remain under `~/jamm-night/harbor-town-v2/`; none are game files in the repository.

## Menu layout

- Enlarged the Harbor Town GUI panel from `207,76 .. 593,433` to `120,56 .. 680,436` (still inside `800 x 480` and
  above the level bar at `y ~445`), keeping the existing colours, `spr_rowcard` cards, and fonts.
- Added `scripts/fit_text.gml` (`jmk_harbor_town_script_fit_text`) to measure with `string_width` and scale down
  uniformly with `draw_text_transformed` only when text exceeds its slot width. Used it across header, building rows,
  donation card, buttons, and footer/status line so levels `0..999`, wallet/prices up to `$999.9Qa`, all four titles,
  keyboard/gamepad footers, and every `harbor_status` message stay inside their bounds without overlap.
- Separated the header into two rows (Harbor Town / wallet / Close button box on top, patron title below), hid the
  top `(548, 24)` patron title while the menu is open, separated building rows into Name+Lv / Price on the top line
  and Effect on the bottom line, and fixed the donation card contrast and selection outline.
- Once `harbor_donated >= 1e15`, the donation card displays `"All titles unlocked"` instead of `"Next $0"` and shows
  muted `"Maxed"` text with no active Donate button.
- Restored draw state via `draw_get_alpha()`/`draw_get_color()` and reset alignment to `fa_left`/`fa_top` (legacy
  GameMaker 1.4 bytecode 16 does not provide `draw_get_halign`, `draw_get_valign`, or `draw_get_font`).
- Updated mouse/touch hit rectangles in `hooks/step.gml` to match the moved Close (`588,63..666,91`), row action
  (`560,125+i*57..656,163+i*57`), and Donate (`560,356..656,394`, disabled when all titles are unlocked) buttons.
- Updated `tools/Jamm.ModMaker/HarborScene.cs`:
  - Fail fast with an `InvalidDataException` mentioning `cgfmm build` when `jmk_harbor_town_object_harbor` is not
    placed in room `NewWorld`.
  - Scoped the 45 s `harbor_feature_deadline` to reaching/bootstrapping Harbor only; added a separate 120 s
    `harbor_capture_deadline` after bootstrap.
  - Added closed-menu captures (`harbor_town_1`, `_5`, `_20`, `_100`, and `harbor_tier_0..4`) with the camera
    centered on `harbor_instance.x - 5` so `x-270..x+260` is in view, plus menu captures `harbor_menu_max.png`,
    `harbor_menu_status.png`, and `harbor_menu_empty.png`.
  - Tracked `harbor_rows_written` alongside `harbor_capture_index` so finishing without all 32 capture rows raises
    an error.
- Added `tools/Jamm.ModMaker/AssemblyInfo.cs` (`InternalsVisibleTo("Jamm.Core.Tests")`) and extended
  `tests/Jamm.Core.Tests/HarborTownTests.cs` with synthetic GM 1.4 bytecode-16 compilation tests for `menu.gml`,
  `step.gml`, `fit_text.gml`, the placement error, and the updated `HarborScene`.
- Verification (no in-game run performed in this task):
  - `dotnet build -c Release`: `Build succeeded. 6 Warning(s), 0 Error(s)` (the 6 warnings are pre-existing `NU1903`
    on `external/UndertaleModTool/Underanalyzer`; 0 warnings in our projects).
  - `dotnet test tests/Jamm.Core.Tests -c Release --no-build`: `Passed! - Failed: 0, Passed: 708, Skipped: 19, Total: 727, Duration: 40 s`.

## Dock art fixes

- Moved Research Station onto solid grass left of the Lighthouse (`harbor_offset[3] = -310` instead of `173`, keeping
  Lighthouse at `-190`, Aquarium at `-68`, and Golden Cat Statue at `+55`). All four buildings and all five donation
  decorations sit strictly left of `x + 120` with positive gaps at both level 100 (`scale = 1.0`) and the asymptotic
  max scale (`1.12`).
- Updated `areas[0]` (`dock`) in `jamm-mod.json` from `x: 518, w: 422, piece.x: 222` to `x: 320, w: 540, piece.x: 420`
  (preserving the harbor object at room position `(740, 1155)` while covering `x - 420 .. x + 120`).
- Centered the draw/aquarium-refresh visibility range on the town (`abs((x - 145) - Camera.x)` with threshold `900`),
  widened `harbor_near` in `hooks/step.gml` to `abs(Girl.x - (x - 135)) < 285` (`x - 420 .. x + 150`), and centered the
  `HarborScene.cs` closed-menu town/tier camera on `harbor_instance.x - 145` so the whole town (`x - 409 .. x + 114`)
  is framed in view.
- Fixed Research Station roof parts and colour strength: removed the floating `parts/lantern.svg` box at all stages,
  placed `parts/dish.svg` behind `spr_landscape4` with a solid 30 px filled mast extending into the roof ridge at every
  built stage (1–4), grounded every stage flush at `y + h = 123`, and remapped `paletteMap` from `#728b80`/`#a6c0a4` to
  `#938a66`/`#e7d9a4` for stronger contrast against the dark background tower (`#3a7058`), bright hills, and grass.
- Fixed floating donation decorations: ImageMagick's `Msvg` renderer drops `fill="none"` stroke-only lines (which hid
  the flag pole and dish mast). Rewrote `parts/flag.svg` (`22×34`, origin `[5, 33]`) and `parts/dish.svg` (`38×44`)
  using solid filled primitives only, added freestanding `parts/lantern-post.svg` (`24×34`, origin `[12, 33]`) for the
  `lantern` sprite (leaving `parts/lantern.svg` unchanged for the Lighthouse), and placed all flags and lanterns flush
  at ground `y` (`x - 406`, `x - 378`, `x - 248`, `x + 7`, `x + 99`) clear of every building.
- Extended `tests/Jamm.Core.Tests/HarborTownTests.cs` to verify the updated bench camera, `dock` bounds and placement
  invariants, non-overlapping spans at scales `1.0` and `1.12`, Research Station layer order/palette/grounding, and
  pixel-level continuous pole/mast rendering through `ModKitComposition`.
- Verification (no in-game run performed in this task):
  - `dotnet build -c Release`: `Build succeeded. 6 Warning(s), 0 Error(s)` (the 6 warnings are pre-existing `NU1903`
    on `external/UndertaleModTool/Underanalyzer`; 0 warnings in our projects).
  - `dotnet test tests/Jamm.Core.Tests -c Release --no-build`: `Passed! - Failed: 0, Passed: 710, Skipped: 19, Total: 729, Duration: 1 m 1 s`.
