# Task: Harbor Town 0.2 — dock art fixes

Real in-game captures (2026-12-26, all buildings level 1 / 100, donation tier 4) show:

1. **Research Station hovers over the cliff edge.** `harbor_offset[3] = 173`, but the grass of the `Cliff` ends at about
   x + 125 (relative to the harbor object). It stands in the air in front of the background. Move it onto solid grass: the free place
   is left of the lighthouse (about x - 310). All four buildings, their level-0 build plots and level-100 scale must stand
   on grass without covering each other. Adapt the area `bounds` in `jamm-mod.json`, the visible/`harbor_near` range and
   the bench camera (`HarborScene.cs` town/tier captures) so the whole town is in view.
2. **Research Station roof parts float**: the lit lantern box and the dish hang above the roof with a gap. Attach them
   (mast/bracket in the recipe or remove the box) at every stage. The building also looks pale and washed out next to the others:
   use the same colour strength as lighthouse and aquarium.
3. **Donation decorations float**: flags have no pole and lanterns no post. Flags need a pole that reaches the ground, lanterns a
   post or hook, all standing on the grass (nothing right of x + 120), clear of the buildings.

Only recipe/SVG/hook/bench changes in `examples/modkit/harbor-town` and `HarborScene.cs`; prices, bonuses, saves, menu unchanged.
No vanilla asset files in the repo (recipes may reference vanilla sprites as they do now). Update tests and the report section.
Checks: `dotnet build -c Release` without errors or new warnings; `dotnet test tests/Jamm.Core.Tests -c Release` green.
