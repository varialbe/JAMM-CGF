# Task: Harbor Town 0.2 — menu layout and bench scene

Found in the first real in-game run on 2026-12-26 (screenshots, 1200x720 port). Work only in this worktree.
Do not commit, push or launch the game; the orchestrator does that. No game data in the repo.

## 1. Menu layout (`examples/modkit/harbor-town/hooks/menu.gml`)

The GUI layer is 800 x 480. Panel: 207,76 .. 593,433. What is wrong now:

- Wallet amount and "Close" overlap in the header; the patron title is drawn half under the first row card.
- "Research Station   Lv 0" overlaps its price. "Lv 100" touches the price in every row.
- The Research effect line ("+25.0% sale, +15.0% bite, +10.0% lure luck") runs under the Build/Upgrade button.
- "Display up to six caught species" touches the button.
- The donation line: "Donated $1.0Qa  Harbor Legend" overlaps "Next $0". With everything donated there is no next goal,
  so show "All titles unlocked" instead of "Next $0" and do not offer an active Donate button.
- The footer "Up / Down to select   Space to buy   D to donate" runs out of the panel on the right.
- The permanent patron title at the top (548,24) is dark text on the sky; keep it, but hide it while the menu is open
  because the menu shows it already.

Required: no text overlaps other text, a button or the panel edge, for levels 0..999, wallet and prices up to "$999.9Qa",
all four titles, keyboard and gamepad footers, and every `harbor_status` message returned by buy/donate/command.
You may enlarge the panel (stay inside 800 x 480 and above the level bar at y ~445), use smaller fonts, separate lines,
shorter wording, or measure with `string_width` and scale with `draw_text_transformed`. A single helper for "draw text
fitted to max width" is preferred over many magic numbers. Keep the look (colours, row cards, fonts).

If any hit area moves, update the mouse/touch rectangles in `hooks/step.gml` to match exactly. Behaviour, prices, bonuses,
save format and controls stay unchanged. Always restore draw state (alpha, colour, halign, valign).

## 2. Bench scene (`tools/Jamm.ModMaker/HarborScene.cs`)

- The 45 s deadline must only guard REACHING the Harbor feature. Once bootstrapped it must not fire: the 20 captures need
  about 57 s, so the run aborted after 16. Give the capture phase its own generous deadline (120 s after bootstrap).
- Instrumentation must fail with a clear message when `jmk_harbor_town_object_harbor` is not placed in room NewWorld
  (raw `modkit build` output only declares the area; it is placed by `cgfmm build`). Tell the user to run `cgfmm build` first.
- The menu hides Golden Cat and Research Station in every capture. Add captures with the menu CLOSED after the 20 stages:
  `harbor_town_1.png`, `_5`, `_20`, `_100` with all four buildings at that level, plus one per donation tier
  (`harbor_tier_0..4.png`: 0, 1M, 1B, 1T, 1Qa). Move the camera so the whole dock town (x-270..x+260) is in view.
- Add menu captures `harbor_menu_max.png` (all levels 100, everything donated, wallet 9.99e17) and
  `harbor_menu_status.png` (long status text), and one with nothing donated and wallet 0.
- One CSV row per capture; finishing without all rows must still raise the error.

## 3. Tests and checks

- Extend `tests/Jamm.Core.Tests/HarborTownTests.cs` for the changed behaviour and the placement check.
- `dotnet build -c Release`: 0 errors, no new warnings. `dotnet test tests/Jamm.Core.Tests -c Release`: green.
- Short section "Menu layout" in `docs/reports/harbor-town-v2.md`: what changed and test output. Do not claim in-game results.
