# Task: Silo 2.3.1 — seam and smudge below the hatch

Seen in the real game at 1200x720 (2026-12-26, scene silo, open and closed). `examples/modkit/silo/jamm-mod.json`:

1. A broken, dashed, dark hairline runs in an arc about 70 px below the hatch opening, along the lower edge of the
   `silo-rim` sprite (`parts/rim-mask.svg`). The rim is a copy of the `spr_silo` pixels drawn over the identical body, so its
   border must be invisible. The likely cause: soft mask pixels next to transparent black, filtered by the GPU. Find the
   real cause (render the composed sprite with the recipe code/tests and inspect edge pixels) and fix it.
2. The translucent `shaft-shadow-mask` overlay (tint #d0d8d4, opacity 0.62) in `silo-body` reads as a stray grey block: its
   top edge is a hard, almost straight cut. It should read as a soft hint of the shaft behind the rock or be gone.
   Prefer the simplest result that looks clean; removing the overlay (and its unused part file) is fine.

Keep hatch, door travel, collision masks, rim occlusion of the line/fish, fish and areas unchanged. Prefer a recipe/SVG fix;
touch the shared sprite compositor in Jamm.Core only if the cause is really there, with a test, and without changing
opaque pixels of other packages. Version stays 2.3.1 (not released yet).
Checks: `dotnet build -c Release` without errors or new warnings; `dotnet test tests/Jamm.Core.Tests -c Release` green.
Add a short section to `docs/reports/silo-polish.md`. No in-game claims. Do not commit, push or launch the game.
