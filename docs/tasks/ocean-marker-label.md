# Task: Endless Ocean 0.3 — HUD label

Real in-game captures (2026-12-26) show the label from `jmk_endless_ocean` (Draw GUI, "ENDLESS OCEAN · 3.0 km · Transition"):

1. It draws with whatever font is currently set. While a `Message` exists the label becomes huge, runs off both screen edges and
   covers the sonar. Set an explicit vanilla font (`fnt_babyVerySmall`), alignment and alpha; restore what the game expects after.
2. It overlaps the vanilla boat box at the top centre ("Boat / Fish: 0/15 / Value: $0") and could reach the sonar panel
   (top right, GUI about x 605..790, y 10..195 at 800x480). Place it where it collides with neither, nor with the level bar and
   the rod slots (bottom), e.g. top left. Check `Draw_64`/`Wallet`/boat HUD code for other occupied places (wallet, quests).
   The size must follow the GUI size; never exceed about 40 % of the GUI width (scale down with `draw_text_transformed`).
3. The separator `·` does not exist in the font (renders as wide blanks). Use a separator that the font has, e.g. " - ".
4. The biome name "Transition" is internal wording: show nothing for the transition biome; real biome names stay.

Only this label changes. Sonar, world, saves and entry message stay as they are. Also add to the worldgen bench: the label rectangle
(`label_x,label_y,label_w,label_h`, appended columns) and fail `expected_ok` when it leaves the GUI or intersects the sonar panel.
Update tests and the report. Checks: `dotnet build -c Release` without errors or new warnings;
`dotnet test tests/Jamm.Core.Tests -c Release` green.
