# Fish AI state-machine optimizer — analysis, passes, measurements (2026-12-27)

> **Status:** only the FishAiSafe pass described here is part of this branch. The collision prefilter was measured
> slower and is documented as an experiment; its code, profile switch and bench flag live on `exp/fsm-optimizer` only.

Branch `exp/fsm-optimizer`. Inputs: the legacy 2023 build (merge base), the Public-5 pack (`pub5`, 5 mods)
and the All-7 pack (`all7`, 7 mods), built without perf passes. All game runs were hidden on Xvfb, silent,
through `~/jamm-bench/run-headless.sh` (60 s capture after warm-up), serialised by the bench lock. Archives,
extracted code and per-species dumps stay outside the repository; this report contains names and numbers only.

## Summary

| Item | Result | Shipped as |
|---|---|---|
| Fish AI analyzer (FSM extraction, effects, query sites, per-species report, DOT graphs) | Works on all7 (2613 entries, 481 species) in ~24 s | `cgfmm fish-ai analyze` |
| Formal state minimization (Moore-style partition refinement) | **No merge is provable.** `state` is read by 92 and written by 81 code entries outside the species' own handlers, and it is saved/loaded, so every dispatch state is externally observable (all partitions are singletons; 0 structurally similar groups; 0 provably dead arms) | Analysis only (reports the reason per species) |
| `FishAiSafe`: cheap state test before the `CaveRockBig` query in Fish End Step, removal of the implied `state != 12`, switch order by measured state frequency, guarded call-site promotion | Behavior-preserving (deterministic traces byte-identical to base in 3 scenes). Loop time −1.9 … −4.5 % on all7/pub5, −4.6 % (p99 −16 %) with every fish awake, neutral on vanilla | `PerfSettings.FishAiSafe`, `profile perf <name> fish-ai-safe on\|off`, **default on** |
| Collision query prefilter (memoised empty cells per static rock family) | Correct (0 false negatives in 2.83 M shadow-checked queries (990 k predicted empty, 12 runs); shadow and on traces identical) but **slower**: all7 dock loop +15 % | `PerfSettings.CollisionPrefilter`, default Off, marked experimental/measured slower |
| Extended Fish Sleep for custom-Step species, decision LOD | Not implemented (see "Not done") | — |

## Phase 1 — analysis

`src/Jamm.Core/Builtins/FishAi/` decompiles every code entry to the Underanalyzer AST and builds, per entry, an
effect summary (self/other/global reads and writes, queries with their target object, RNG calls, lifecycle
calls, event dispatch, unknowns). `FishMachine` resolves each species' effective handlers through the parent
chain, the End Step dispatch table (`state` → user event / script), post-dispatch transitions, external readers
and writers of `state`, and the initial state. Output: `fish-ai.json`, `fish-ai.md` and one DOT graph per species.

Archive facts (all7; pub5 is the same shape):

- Dispatch table: 0→Other10, 1→Other11, 2→Other12, 3→Other13, 4→Other14, 5→`fish_not_hungry`, 6→Other16,
  7→Other18, 8→`fish_was_just_bombed`, 9→Other23, 10→Other25, 12→`fish_disabled`, 13→Other15,
  14→`fish_dead_float`, 15→`fish_in_net`. State 11 has no case.
- `state` has 92 external readers and 81 external writers (bosses, sonar, quests, nets, catching, save/load).
- Most common query sites: `collision_line`→CaveRock/Collidable and `collision_point`→Collidable (481 species
  each, via shared scripts), `collision_point`→CaveRockBig in Fish End Step (468 species),
  `instance_nearest`→FishHuge (258), →FishLarge (149).
- Recommendations (mechanical, all7): CP 38, SW 14, SLEEP 4, GP 1, CSE 0.

Hotspot species (all7):

| Species | Tier | Fish Sleep | Reachable states | Transitions | Query sites | RNG sites | Notes |
|---|---|---|---|---|---|---|---|
| Abyssal | FishHuge | exempt (boss parent) | 17 | 116 | 19 | 14 | own End Step switch |
| Magnalav | FishHuge | exempt (boss parent) | 17 | 124 | 19 | 15 | |
| Kingfish | FishSmall | exempt (partner species) | 17 | 118 | 24 | 22 | `Other_10` 0.47 ms/tick (pub5 dock, profiled) |
| Ancient_Kingfish | FishLarge | exempt (custom Step) | 17 | 116 | 17 | 13 | SLEEP candidate |
| Ak / Jade / Magnapinna | FishLarge | exempt (custom Step) | 17 | 112–135 | 20–24 | 17–20 | SLEEP candidates |
| Cuddlefish | FishSmall | covered | 17 | 118 | 23 | 19 | |
| Bulbfish | FishSmall | covered | 17 | 120 | 26 | 22 | 24 % of all fish instances |

Measured cost (profiler, includes instrumentation overhead):

- all7 dock with Fish Sleep + Decor Sleep: loop 32.7 ms, `Fish_Step_2` 13.2 ms inclusive.
- Script profile: `fish_avoid_wall` is the largest single script (2.1 ms/tick on all7 dock; 3.1 ms + 0.8 ms
  `fish_avoid_wall_stun` on deepwater). `fish_avoid_fish` 1.8 ms (all7 deepwater), 4.5 ms (pub5 deepwater).
- pub5 is heavier than all7 although it has fewer mods: 592 vs 390 fish awake on dock (fewer pub5 species are
  covered by Fish Sleep). The Cusper family's state-0 handler costs ~150 µs per call because
  `fish_avoid_fish(FishLarge, …)` loops over every FishLarge instance — that is FishGrid's domain.
- The 76 Fish-Sleep-exempt species account for ~2.1 ms/tick of their own event time on pub5 dock (profiled).

State occupancy (bench `--fish-states`, every tick, all active Fish instances):

| Scene | 12 (disabled) | 0 | 2 | 7 | 9 | other |
|---|---|---|---|---|---|---|
| all7 dock | 77.7 % | 19.1 % | 0.6 % | 1.8 % | 0.9 % | — |
| pub5 deepwater | 79.7 % | 7.3 % | 10.7 % | 1.2 % | 1.0 % | 11: 0.1 % |

Most frequent transitions are `0→12` (moving out of the active zone) and, for some species, `0↔2`.

## Phase 2 — minimization

`StateRefinement` runs a Moore-style partition refinement on two views: an observable view (states that are
read outside the species' own handlers, saved or compared externally are singletons) and a structural view
(handler effect signatures, successor blocks, timers, RNG order, queries). On both real archives:

- observable view: every reachable state is its own block (FSM002 "state value is externally observable",
  e.g. `gml_Object_Abyssal_Eye_Step_0` reads it);
- structural view: 0 non-trivial groups; 0 provably dead dispatch arms (non-constant external writers make every
  arm reachable).

Consequence: merging numeric states would be unsound and is not attempted. Following the task's fallback, work
moved to expensive operations inside states.

## Phase 3 — passes

### FishAiSafe (behavior-preserving)

`FishAiRewrites` works on Fish and Fish-descendant code plus scripts reachable from it (2.3–2.5 s on all7).

1. **Cheap-first conditions.** In `A && Q && B`, where `Q` is a collision/nearest query with pure, total
   arguments and `B` only reads built-in instance variables, `B` moves before `Q`. Fish End Step changes from
   `collision_point(…CaveRockBig…) && (state == 0 || state == 1 || state == 9 || state == 5) && state != 12` to
   `(state == 0 || state == 1 || state == 9 || state == 5) && collision_point(…)`. About 80 % of fish ticks
   are in state 12 and no longer run that query.
2. **Redundant condition.** `state != 12` is implied by the preceding state set and is removed.
3. **Switch order.** Cases of `switch (state)` without default, fallthrough, duplicates or non-constant labels are
   reordered by measured frequency (`FishAiRewrites.DefaultStateFrequencies`, from the histograms above):
   Fish End Step now tests 12, 0, 2, 7, 9, then the rest in source order.
4. **Guard promotion** of argument-free script calls whose leading guard is pure: implemented, but skipped on
   both real archives (`fish_check_trawler`'s guard reads `size`, which is not proven assigned in every caller's
   Create chain).

Decisions are listed per candidate (`[CGF-PERF-AI] … applied|skipped (reason)`), in build decisions and in
`cgfmm fish-ai analyze … --plan` (`fish-ai-plan.md`). Anything that fails to recompile is left unchanged.

### Collision query prefilter (experimental, rejected)

Design: per static rock family (CaveRock, CaveRockBig, Collidable, Rock, BreakableRock, Fossil) a lazily filled
grid of 64 px cells, each proven empty by one native `collision_rectangle` over the cell plus a 2 px margin and
memoised with a per-family generation. Query sites are renamed to wrappers (`jamm_cq_point/line/circle/rect`) that
return `noone` only when every covered cell is proven empty. Lifecycle wrappers (create/copy/change/activate) and
touches inserted before geometry/motion writes on possible members dirty the affected families; the single
clear point is the controller's Begin Step. Instances moved by other objects are promoted to a live-checked
mover list. Animated multi-mask sprites prove cells with bounding boxes only (GameMaker 1.4 keeps one union
bounding box per sprite). Unsupported constructs leave the whole archive unchanged. Modes: Off / Shadow
(verifies every prediction against the native call) / On; runtime switch `[Perf] CollisionPrefilter=0|1|2`.

Bugs found and fixed in-game along the way:

- UTML compiles ds accessors (`list[|i]`, `map[? k]`) to **array access** for bytecode 16; the runner crashed with
  "trying to index a variable which is not an array". Generated GML now uses `ds_*_find_value`; a unit test pins
  the compiler behavior.
- Activation wrappers rescanned movers before the controller initialised (crash in `Torby_Create_0`).
- Shadow builds started disabled (wrong INI default).
- Room-change window: new-room Create events ran with the previous room's memo; wrappers now fall back while
  `room != global.jamm_cq_room`.
- One global dirty flag made the memo useless; replaced by per-family generations, root-keyed query slots (nested
  families must not share memo maps) and promotion of moved statics (`GlowCrystal_Draw_72` moves its
  `CaveRockBigCrystal` every frame).

Validation: shadow mode in dock, deepwater, sonar, lightcycle (all7) and deepwater (pub5): **0 false negatives**;
deterministic traces of shadow and on mode are byte-identical on dock and deepwater (900 ticks). Predicted-empty
share: 24–27 % of queries on dock, 27–41 % on deepwater.

Result: **slower**. Quiet A/B, all7 dock, 3 interleaved runs each: base loop 29 373 ± 375 µs, prefilter on
33 770 ± 923 µs (+15 %), fish step +4.2 ms. With ~127 wrapped queries per tick the GML wrapper (script call,
`variable_global_exists`, global and array reads, ds_map lookups in the GM 1.4 VM under Proton) costs more than
the native scans it saves on the ~25 % predicted-empty queries. A leaner inline variant could at best save
~0.25 ms/tick by estimate, so it was not pursued. The code stays in the tree, off by default, documented as
measured slower.

## Phase 4 — validation

### Method

- Bench: `run-headless.sh`, 8 s warm-up, 60 s capture, Fish Sleep + Decor Sleep on (the realistic Perf
  configuration) unless stated otherwise. Matrices run configurations strictly interleaved with rotating order
  per repetition (3 repetitions). Values are means over runs ± standard deviation between runs.
- Noise: the PC also ran a Google Drive upload and, at times, another session's game tests (serialised by the
  bench lock, so never two games at once). Runs taken while Codex builds ran in parallel had up to 4.6 ms sd and
  showed a false 2–3 ms FishAiSafe gain; they are discarded. All numbers below come from runs without parallel
  builds. Run-to-run sd of the loop mean is 0.4–1.3 ms.
- Differential testing: `--trace-fish 900 --seed 7` replaces time, FPS and RNG with deterministic stand-ins and
  writes an md5 per tick over every fish's fields (id, object, position, speeds, state and ~100 optional fields)
  plus the cumulative RNG call count. Base vs base was byte-identical.

### Behaviour

| Check | Result |
|---|---|
| FishAiSafe vs base, all7 dock / all7 deepwater / pub5 deepwater, 900 ticks | byte-identical (3/3) |
| Collision prefilter shadow vs on, all7 dock and deepwater (also with FishAiSafe) | byte-identical |
| Collision prefilter shadow, false negatives (dock, deepwater, sonar, lightcycle all7; deepwater pub5) | 0 in 2.83 M checked queries, 990 k of them predicted empty (12 runs) |
| Collision prefilter vs base | traces differ from tick 1, also in shadow mode, which returns the native result: the extra persistent controller instance and its ds structures shift instance/ds ids that the trace hashes, and some mod code draws random numbers depending on them. Prediction exactness is shown by shadow == on, not by on == base |

The trace cannot prove identity to base for a pass that adds instances or ds structures; FishAiSafe adds neither.

### Performance (quiet final matrix, 3 interleaved repetitions)

Loop time mean (µs; game step+draw without present wait), p99 loop, fish End-Step time:

| Pack / scene | base loop | FishAiSafe loop | Δ loop | base p99 → FishAiSafe p99 | Δ fish step |
|---|---|---|---|---|---|
| all7 dock | 29 612 ± 387 | 28 712 ± 823 | −3.0 % | 34 224 → 32 845 | −486 |
| all7 deepwater | 30 580 ± 628 | 30 002 ± 902 | −1.9 % | 36 452 → 35 041 | −317 |
| pub5 dock | 32 581 ± 617 | 31 143 ± 622 | −4.4 % | 43 387 → 38 362 | −1 262 |
| pub5 deepwater | 34 810 ± 821 | 33 246 ± 908 | −4.5 % | 46 549 → 41 953 | −1 622 |
| vanilla dock | 9 181 ± 151 | 9 360 ± 201 | +1.9 % (within noise) | 11 043 → 12 137 | +52 |
| vanilla deepwater | 8 457 ± 253 | 8 361 ± 182 | −1.1 % (within noise) | 11 474 → 10 467 | −81 |

FPS: all7 dock 31.2 → 32.3, all7 deepwater 30.2 → 30.9, pub5 dock 28.9 → 30.1, pub5 deepwater 27.0 → 28.2.
Vanilla stays at its present-limited ~35–36 FPS. An earlier separate quiet dock run (all7) gave −1.0 %
(29 373 → 29 069); the pooled all7 dock effect is about −2 %, i.e. small. The pub5 effect is larger and
consistent (−4.4 %/−4.5 %, ≈ 2 sd).

Rejected configurations (same matrix):

| all7 | dock loop | deepwater loop |
|---|---|---|
| base | 29 612 | 30 580 |
| collision prefilter on | 34 333 (+16 %) | 48 092 (+57 %) |
| FishGrid (existing opt-in) | 41 323 (+40 %) | 42 754 (+40 %) |
| FishAiSafe + FishGrid | 38 174 | 41 312 |

FishGrid is an existing, already opt-in feature; its fixed cost dominates in these scenes (consistent with
`docs/reports/fish-perf-grid.md`). It is reported here only because the task asked for combinations.

Stress (all7 dock, 3 interleaved repetitions):

| Configuration | base loop | FishAiSafe loop | Δ loop | p99 base → FishAiSafe | Δ fish step |
|---|---|---|---|---|---|
| Fish Sleep and Decor Sleep off (every fish awake) | 57 695 ± 1 206 | 55 033 ± 1 070 | −4.6 % | 72 095 → 60 449 (−16 %) | −2 848 (−13.6 %) |
| `--fish-scale 2` with Fish Sleep + Decor Sleep | 66 421 ± 1 130 | 65 322 ± 1 102 | −1.7 % | 79 854 → 77 032 | −591 |

The gain grows with the number of awake fish: without Fish Sleep every fish runs the End-Step query, which is
exactly the situation of custom AI that cannot use Fish Sleep.

Optimizer overhead: FishAiSafe takes 1.5–3.3 s per build (all7 2.5 s, pub5 2.0 s, vanilla 1.5 s); the
read-only analyzer takes ~24 s on all7. No runtime overhead (it only reorders existing code).

Long-run stability with FishAiSafe (no code error, stable fish count): all7 deepwater 10 min (19 224 frames,
loop mean 28.6 ms), all7 sonar 5 min (7 713 frames), pub5 lightcycle (scene default length). End-to-end profile
build (`cgfmm build --profile`, isolated data dir, Antiquity + Abyss, default perf settings): exit 0, semantic and
catalog verification passed, `[CGF-PERF-AI] gml_Object_Fish_Step_2: … applied and recompiled`; build time 41.1 s
vs 38.9 s with the pass off.

## Phase 5 — integration

- `PerfSettings.FishAiSafe` (default **on**; older profiles without the key get on, an explicit off is kept),
  `PerfSettings.CollisionPrefilter` (default Off).
- `ArchiveBuilder` runs FishAiSafe as the last perf pass before the collision prefilter (which must see the
  original `collision_*` names); edited entries go through the read-back verifier.
- Profile toggles: `cgfmm profile perf <name> fish-ai-safe on|off`, `… collision off|shadow|on`; profile summary
  marks the prefilter "experimental, measured slower".
- Analysis-only mode: `cgfmm fish-ai analyze <archive> --out <dir> [--species A,B] [--dot] [--plan]`.
- Bench (tools/Jamm.ModMaker): `--fish-ai-safe`, `--collision-prefilter shadow|on` (per-family counters,
  dirty sources), `--fish-states` (state occupancy and transitions).
- Tests: `dotnet test` 1 006 passed, 22 skipped (real-file tests skipped without env vars); `dotnet build -c Release`
  has zero warnings in JAMM projects (the six NU1903 warnings come from the pinned UndertaleModTool dependency).

## Not done / not verified

- **Gameplay paths not exercised in-game:** catching, quests, boss fights, nets, save/load. The available
  autoplay harness drives the game with synthetic keyboard input (XTEST), which is not allowed on this PC.
  Coverage is the dock, deepwater, sonar and lightcycle bench scenes, the long runs and the deterministic traces
  (which include `state` and every field read by the neighbour scripts). FishAiSafe changes only the order of
  pure, total conditions and of switch cases, so these paths are covered by the static argument, not by a test.
- **No boss-heavy scene exists** in the bench; boss species were covered only through the mixed populations
  (Fish Sleep off stress run keeps every boss awake).
- **Not measured together with the F8 Perf scheduler or the Smooth mod**; only with Fish Sleep, Decor Sleep and
  FishGrid.
- **Not implemented:** extended Fish Sleep for the 4 custom-Step species the analyzer marks as sleep-safe
  (Ak, Ancient_Kingfish, Jade, Magnapinna) and distance-based decision LOD. The profiled cost of all 76
  sleep-exempt species is ~2.1 ms/tick on pub5 dock, and both would change behaviour; they were deprioritised
  after the collision work. Guard promotion is implemented but applies nowhere in the real archives.
- **Collision prefilter:** correct but slower; kept in the tree as an experimental, default-off setting.
  Removing it is a reasonable follow-up if nobody wants to try a leaner inline variant.
- **Differential traces vs base** only prove identity for passes that add no instances or ds structures
  (true for FishAiSafe, not for the prefilter).
- **Measurement noise:** n = 3 per cell; all7 effects (−1.9 … −3.0 %) are about one standard deviation, the
  pub5 and stress effects about two or more. A Google Drive upload and another session's game tests shared the
  machine (serialised, never two games at once).
- **Formal minimization** produced no merges on the real archives; the analyzer and refinement remain useful as a
  report, not as an optimizer.

## Reproduction

```sh
cgfmm fish-ai analyze <archive.win> --out <dir> --dot --plan      # read-only report, DOT graphs and rewrite plan
dotnet tools/Jamm.ModMaker/bin/Release/net10.0/jamm-modmaker.dll bench <in.win> <out.win> --scene dock \
    --fish-sleep --decor-sleep --fish-ai-safe [--trace-fish 900 --seed 7] [--fish-states]
```

