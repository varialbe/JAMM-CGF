# Endless Ocean 0.3.0, Silo 2.3.1, Harbor Town 0.2.0 — in-game verification (2026-12-26)

Run on the PC (RTX 2070 Super, Proton Experimental) on a hidden Xvfb display, separate Proton prefix, no audio.
Workers: Gemini Helium; review, builds and game runs: Claude.

## Found in the game and fixed
| Mod | Problem | Fix |
|---|---|---|
| Harbor Town | Menu texts overlapped, footer left the panel, click areas did not match the buttons | New layout with fitted text, matching click areas |
| Harbor Town | Research Station, flags and lanterns floated | Station moved left of the lighthouse, poles and posts |
| Harbor Town bench | 45 s deadline ended the run after 16 of 20 stages; unplaced raw package gave empty CSVs | Separate capture deadline, clear error |
| Endless Ocean | HUD label used the current font: huge, over the sonar and the boat box | Fixed font, max 40 % width, in the free strip below the boat box; a first fix at the top left covered the rod/hat/boat icons and was moved |
| Endless Ocean bench | Sonar was never on, so 0.3 was untested | Eight real sonar/marker stages with expectations |
| Silo | Dashed dark seam and grey patch below the hatch | Masked sprites keep RGB at alpha 0; overlay removed |

## Results
| Run | Solo | 9-mod pack |
|---|---|---|
| Harbor | 34 rows, bonus caps 10/8/5 % at level 200 | 34 rows |
| Worldgen + sonar | 8/8 expectations | 8/8 expectations |
| Silo cycle | 25 rows, 4/4 fish caught | 25 rows, 4/4 fish caught |
| Autoplay | - | 15 min seed 7 (76 steps) and 15 min seed 23 (112 steps): no Code Error, ocean reached (x 159968); 8 min seed 23 (67 steps) after the last label change |

9-mod pack: perf, hd-lite, console, smooth, silo, weather-pack, endless-ocean, submarine, harbor-town.
Unit tests: 712 Core and 131 GUI passed, 10 node tests passed. `tools/run-real-tests.sh`: passed.

## Open, not caused by this work
- `RealBuildTests.SingleModsAndBothLoadOrdersBuildVerifyAndRestore` fails for `the-abyss-beta.win / gml_Script_fish_appraise`,
  identically on main 6979829.
- `RealSevenModSet…` was not run: fixture `oops-all-chaws.win` is missing.
- After the last label change only worldgen (pack) and autoplay were repeated; harbor, silo and the solo runs are from the build before it.
