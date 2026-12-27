# User guide

Requires your own [legacy 2023 game and matching executable](legacy-version.md).
Install JAMM using the [short README](../README.md#install).

## GUI quick start

1. Use the [installer](../README.md#install), then open JAMM-CGF from the applications/Start menu. For a source checkout, run `dotnet run --project src/Jamm.Gui -c Release`.
2. Open **Settings**, choose a **separate copy of the complete legacy game folder**, and select the untouched base `data.win` outside that folder. The base must pass legacy bytecode validation. Set Wine or Proton there if you plan to play on Linux.
3. Drag `.win` or `.zip` mods into the library, or press **Add mods**. Zip files must contain exactly one `data.win`; other contents are never extracted or executed.
4. Create a profile, enable its mods, and arrange their order by dragging or using the arrow buttons. Later mods win overlaps by default.
5. Press **Check**. Review conflict explanations, use **Details** for local code, and save winners for individual hunks. Press **Install**, then confirm the exact destination and backup paths after verification.
6. Press **Play**. Use **Restore original** to return to the backed-up archive. The activity log explains errors and can be copied.

The desktop window and CLI use the same data directory and settings. Pass `--data-dir <directory>` to either, or set `CGFMM_DATA_DIR`. [Storage and runner settings](data-layout.md).

## Review the overlap

![Conflict choices with neutral example data in the light theme](images/gui-conflicts.png)

The GUI groups **CONFLICT**, **AUTO**, **INFO**, and **WARNING** findings. Independent code edits and structured fields combine automatically; overlapping edits offer a mod choice. List insertion hunks also offer **keep-both**, even when another hunk in the same entry needs a single winner. Details shows read-only local GML with conflict markers. Changing order or enablement clears previous choices so you can review them again.

JAMM automatically allocates distinct slots for supported fish catalog additions; no manual CatalogData Create winner is needed. General keep-both choices do not allocate other gameplay slots. Boat definitions can still conflict. [Catalog API and save migration](catalog-api.md), [conflict rules](conflicts.md).

## Safety and recovery

Input base and mod archives are opened read-only. The manager imports copies, builds a separate output, and installs through the same guarded Core service used by the CLI. It refuses an unknown installed archive, mismatched backup, or modified build. Keep your untouched source folder separate from the folder used for modded play.

Before replacement, SHA-256-verified originals are retained at `data.win.cgfmm-original` in the game folder and under the manager's `backups/` directory. Restore verifies the original hash and retains both backups. Install and restore are disabled while work is running; cancellation happens at safe checkpoints before replacement. If a game file has been changed externally, select a clean legacy copy or follow the [CLI recovery instructions](building.md#install-and-restore).

No game files are distributed. Patches, details and logs can contain local game code or strings: do not redistribute them. Static verification checks archives, references and compilation; gameplay still needs testing with the legacy executable.

## Catalog links and updates

Mods added from local `.win` files are checked against the first-party catalog. A unique archive SHA-256 match is linked automatically; otherwise JAMM uses the normalized name and base SHA-256, using the installed version to disambiguate when available. JAMM records the match kind and the local archive hash for metadata matches. Built-in mods are generated locally and are never linked to or updated from the catalog. The Library marks mods without a catalog origin and offers **Link to catalog** when a unique match can be established. To choose an entry yourself, run `cgfmm link <mod> <catalog-id>`; to check all local mods, run `cgfmm link --auto` (or add `--profile <name>` to limit it to that profile). The command prints the match and evidence, and leaves ambiguous matches unlinked.

`cgfmm update --check` lists enabled mods without a first-party catalog origin separately. Run `cgfmm link --auto` to check them. Only a strictly newer semantic version is an update. A linked local build whose archive differs from the published package at the same version is reported as informational: `local build differs from catalog X`; it is not replaced by `update --apply`. To explicitly replace it with that same-version catalog package, use `cgfmm update --apply --force-replace-local`.

## Author performance changes

Profile builds remove harmful performance hacks by default, including timing overrides, busy-wait frame limiters, FPS-driven fish thinning, fish step throttles that can delay gameplay updates, and cuts to fish sonar visibility. JAMM keeps recognized off-screen draw culls and scene-object throttles that do not change gameplay. In **Advanced mode**, enable **Keep all the author's performance changes** to keep every author performance edit, including changes normally removed as harmful. The choice is per mod and takes effect on the next build.

## Overhauls and their addons

Keep **Settings → Base** pointed at the original August 2023 game. To play an
overhaul with an addon made specifically for it, import both mods and enable them
in the same profile. JAMM lists the overhaul first and indents its addons.

If a mod ships with role metadata, JAMM uses that role when you add it to a
profile. For a legacy archive, open **Advanced mode**, select a profile and
select the overhaul under **Your mods**. Click **Profile role…** and choose
**Base**. Then select the addon, choose **Addon**, and pick its base. Use
**Vanilla** to clear the dependency for an archive made against the original
game. A **Possible base mod** label is a suggestion. Assign **Base** when the
mod's author identifies it as an addon foundation.

Run **Check** before installation. Enable the required base if JAMM reports it
as missing or disabled. The profile can have one enabled base. If JAMM reports
a version or hash mismatch, use the overhaul release specified by the addon
author. Vanilla-targeting mods can share a profile with an overhaul, and JAMM
warns that their changes may overlap.

The same setup is available on the command line. See the [profile commands](cli.md).

## CLI quick start: six steps

1. Buy/install Cat Goes Fishing on Steam. Keep your game and mod files outside this checkout.
2. Download the complete legacy **16 August 2023** folder through Steam's console:
   `download_depot 343780 343782 9039707068725406600`.
   Follow [the legacy build guide](legacy-version.md) for download locations and ownership requirements.
3. Keep that folder as your untouched original, and copy the **whole folder**, including
   `Cat Goes Fishing.exe`, DLLs and music, to a separate location for modded play:

   ```sh
   cp -a "$HOME/Games/CGF-legacy-original" "$HOME/Games/CGF-modded"
   ```

4. Install using the [README](../README.md#install), or build from source below and configure the manager. Here `cgfmm` means
   the built executable (`src/Jamm.Cli/bin/Release/net10.0/cgfmm`), or use
   `dotnet run --project src/Jamm.Cli --` before each command:

   ```sh
   cgfmm config set base "$HOME/Games/CGF-legacy-original/data.win"
   cgfmm config set gameDir "$HOME/Games/CGF-modded"
   cgfmm config set wine.mode wine
   cgfmm config set wine.binary wine
   # Optional isolated Wine prefix:
   cgfmm config set wine.prefix "$HOME/.local/share/cgfmm/wine-prefix"
   ```

5. Add your mods (`.win` or a zip containing one nested `data.win`), create their
   load order, and select the profile. An addon with a declared base gets its
   patch when JAMM checks or builds the profile.

   ```sh
   cgfmm add "$HOME/Cat-Goes-Fishing-Mods/the-abyss-beta.win" --name Abyss
   cgfmm add "$HOME/Cat-Goes-Fishing-Mods/cave-expansion.win" --name Cave
   cgfmm add "$HOME/Cat-Goes-Fishing-Mods/colour-expansion.win" --name Colour
   cgfmm list
   cgfmm profile create combined --mods Abyss,Cave,Colour
   cgfmm profile use combined
   ```

6. Apply, review the printed conflict choices, and accept installation. Then launch:

   ```sh
   cgfmm apply                  # prompts after the verified build; --yes automates acceptance
   cgfmm play                   # skips rebuilding if this exact profile is still installed
   # Return to the original later:
   cgfmm restore
   ```

   Later participating mods win overlaps by default. `profile resolve` records explicit
   asset choices; static verification still needs an in-game desktop check.

For Proton instead of Wine, configure these existing installation directories:

```sh
cgfmm config set wine.mode proton
cgfmm config set proton.path "$HOME/.steam/steam/steamapps/common/Proton - Experimental"
# Optional override; otherwise use STEAM_COMPAT_CLIENT_INSTALL_PATH or a standard Steam folder:
cgfmm config set proton.clientInstallPath "$HOME/.steam/steam"
```

`proton.compatDataPath` is optional. When left empty, it uses
`<data-dir>/proton/<app-id>` (such as `~/.local/share/cgfmm/proton/343780`) in `proton`
mode, or `<Flatpak Steam>/steamapps/compatdata/343780` in `proton-flatpak` mode. To
clear an override, leave it blank in GUI Settings or run:

```sh
cgfmm config set proton.compatDataPath ""
```

## Flatpak Steam

If Steam is installed as `com.valvesoftware.Steam`, start Steam before pressing Play
and select the Flatpak runner in GUI Settings or run:

```sh
cgfmm config set wine.mode proton-flatpak
cgfmm play
```

JAMM detects Steam at
`~/.var/app/com.valvesoftware.Steam/.local/share/Steam` and uses
`steamapps/common/Proton - Experimental/proton` there. Install Proton - Experimental
through Steam if it is missing. Compatibility data defaults to that Steam directory's
`steamapps/compatdata/343780`, which is visible inside the sandbox.

The runner enters the lowest-PID running Steam instance and restores its `steam.sh`
environment before starting Proton with Python. Flatpak must be on PATH and Steam
must already be running. No wrapper script is needed.

`proton.path`, `proton.clientInstallPath`, and `proton.compatDataPath` override these
defaults. If switching from a wrapper or host Proton setup, clear these optional
fields in GUI Settings (or run `cgfmm config set proton.compatDataPath ""` to clear the
compatibility override) to restore automatic detection, or set them to Flatpak-visible
locations with `config set`. Keep the whole legacy game folder in a location Steam
can access, such as under its Flatpak data directory or an allowed `/run/media`
location, and set `gameDir` accordingly. JAMM checks visibility from inside Steam
before installing a profile; an inaccessible folder produces instructions to move
it or grant Steam access.

## CLI at a glance

| Command | Purpose |
| --- | --- |
| `config show / set` | Base, installed folder, Wine and Proton settings |
| `add`, `list`, `remove` | Local library and patch caches |
| `profile create / use / resolve / delete` | Ordered selections and asset or hunk choices |
| `apply`, `play`, `restore` | Verified install, launch, and rollback |
| `inspect`, `compare`, `diff`, `check` | Metadata, semantic patches, and compatibility reports |
| `build`, `verify` | Explicit archive build and verification |

See the [complete CLI reference](cli.md), [patch format](patch-format.md), and [build safety details](building.md).

## FAQ

**Why does the current Steam version fail validation?** It is YYC: code lives in the executable. Known mods require the legacy VM `data.win` **and the matching old executable**. [Legacy guide](legacy-version.md).

**Why does Colour Expansion show a different-base warning?** It targets 15 August 2023; the common base is 16 August. The patch includes those differences. Matching timestamps alone never replace the complete archive hash check.

**Does verification guarantee the mods work together?** No. Dynamic resource lookups, inherited texture warnings and boat definitions need an in-game check. Fish catalog collisions are relocated automatically, including Abyss and Cave additions from `[2,58]`. Their same-name boat 8 implementations still need a conflict choice. [Save compatibility](catalog-api.md#saves-and-changing-profiles).

**How do I remove a mod used by a profile?** Delete profiles that reference it first, then remove it from the library. Disabling a mod retains its place in that profile. Source files and backups are kept.

**Can I use this on Windows?** The GUI targets Windows and Linux. Windows desktop behavior still needs desktop validation. Play currently uses the shared Wine/Proton runner configuration, including on Windows; after Install, Windows players should launch `Cat Goes Fishing.exe` manually from the configured modded game folder. There is no native Windows Play mode today.

**Where is my data?** Use `--data-dir`, `CGFMM_DATA_DIR`, or the default `$XDG_DATA_HOME/cgfmm` (`$HOME/.local/share/cgfmm`). [Layout and configuration keys](data-layout.md).

## Build from source

Requires the **.NET 10 SDK**, Git submodules, and your own game/mod files. .NET 8 is not supported by the pinned UndertaleModLib version.

```sh
git clone --recursive https://github.com/varialbe/JAMM-CGF.git
cd JAMM-CGF
git submodule update --init --recursive
dotnet build -c Release
dotnet test
dotnet run --project src/Jamm.Gui -c Release
```

Publish self-contained builds without committing their output:

```sh
dotnet publish src/Jamm.Gui -c Release -r linux-x64 --self-contained
dotnet publish src/Jamm.Gui -c Release -r win-x64 --self-contained
```

[Packaging, headless tests and screenshot regeneration](building.md#desktop-gui-builds-and-verification). The screenshot above is rendered by Avalonia with invented names and no game assets or personal paths.

| Path | Purpose |
| --- | --- |
| `src/Jamm.Core/` | Archive analysis, patches, merging, profiles and guarded installation |
| `src/Jamm.Gui/` | Avalonia 11 desktop front end, MVVM Toolkit |
| `src/Jamm.Cli/` | Thin `cgfmm` console interface |
| `tests/` | Synthetic, headless and opt-in real-file tests |
| `external/UndertaleModTool/` | Unmodified submodule pinned to 0.9.2.0 |

Read [AGENTS.md](../AGENTS.md) before contributing. Keep game data out of Git and require a zero-warning build in our projects.

## Installer updates and removal

The scripts build `main` from source with recursive pinned submodules; Git is
required on both systems, and Linux also needs curl. Downloads and .NET builds
need internet access. The GUI also needs a working desktop and its platform
libraries; Wine/Proton and Steam are separate game requirements. No admin/root
access is used. Microsoft’s SDK installer can report additional native runtime
prerequisites on minimal distributions; install those using your system package
manager if requested.

Linux source lives at `~/.local/share/jamm-cgf/src`, launchers at
`~/.local/bin`, and the menu entry at
`~/.local/share/applications/jamm-cgf.desktop`. The SDK, if needed, goes to
`~/.dotnet`. Windows uses `%LOCALAPPDATA%\jamm-cgf\src` and
`%LOCALAPPDATA%\jamm-cgf\bin`, with an SDK at
`%LOCALAPPDATA%\Microsoft\dotnet` if no .NET 10 SDK is available.
The launchers use the detected host path; no system-wide .NET is required.
Add the launcher directory to PATH yourself for terminal commands.

Re-run the same install command to update. Updates require a clean checkout on
`main` and fast-forward only; save any local changes elsewhere first. These
commands fetch the public `main` branch, so new installer changes become
available there after they have been merged.

To remove the launchers and menu entry, run the downloaded script with
`bash install.sh --uninstall` or
`powershell -NoProfile -ExecutionPolicy Bypass -File .\install.ps1 -Uninstall`.
Source/builds, the shared .NET SDK, manager profiles/mods/backups and all game
folders are retained. After saving any wanted source changes you can remove the
installer source directory manually. Restore the game in JAMM before uninstalling
if you want its original archive back.

## My PC is slow

Turn on **Weak PC** in the **Manager** tab, then press **Play** to rebuild the
active profile. From the CLI, run `cgfmm profile preset <name> weak-pc`, then
`cgfmm apply --profile <name>`.

| Setting | Effect |
| --- | --- |
| JAMM Perf and F8 mode | Perf includes guarded event optimizations. F8 mode runs fewer updates for eligible distant fish, so they can move less often. The Weak PC default runs their full update every 8 ticks. |
| Fish grid | Uses JAMM Perf's guarded neighbour search when the merged avoidance script is compatible. |
| Pack textures | Packs the same sprite and background pixels into fewer texture pages where it can. Recent default builds already pack textures. |
| HD Lite off | Uses the game's normal rendering size instead of HD Lite scaling. |

Use **Performance settings** to change texture packing, the startup F8 default,
the fish grid or the update interval. Use the **Built-in (JAMM)** switches for
Perf and HD Lite. `cgfmm profile show <name>` lists the settings, and the
[CLI reference](cli.md) lists the matching commands. Turn off **Weak PC** or run
`cgfmm profile preset <name> default` to restore the profile settings you had
before applying the preset. Changes you make to individual settings while Weak PC
is on are kept.

If the game's save folder already has a Perf preference in `jamm_perf.ini`,
JAMM keeps it. Press **F8** in game to change the saved mode. The `[Perf]`
section can also override the profile defaults with `Mode`, `FishGrid` and
`Interval`. When the runner has yet to initialize its save folder, the game
uses the profile defaults on first launch.

### Check it on your PC

1. Install the same pack with Weak PC off and on. Keep the save, scene, window
   size, sonar and fullscreen settings the same. Keep the window visible and
   wait for it to reach the title screen. Record startup time or whether it
   stays black.
2. Use your FPS overlay to record 30 seconds at the dock and in deep water.
   Compare typical FPS and lows over each window. Check the Perf mode toast
   and use F8 if a saved choice overrides the profile.
3. Record GPU memory at the title and during both scenes. In Windows Task Manager,
   open **Performance → GPU** and note both dedicated and shared GPU memory,
   especially on an integrated GPU. On Linux, use your system GPU monitor if it
   exposes those counters. Keep the same monitor and close other GPU-heavy
   apps for both tests.

Weak PC uses the existing texture repacker. The legacy runner still loads atlas
pages at startup, and there is no separate Low-VRAM option. If the all-seven pack
stays black before the title screen, try a profile with fewer large texture mods.

## Performance and launch troubleshooting

- Start Steam before Play (required by the Flatpak runner and the Steam game).
  If Play reports a missing runner, install Wine or Proton and correct Settings.
  On Windows, install the profile, then launch the legacy executable manually.
- Screen lock can throttle rendering to **1 FPS**. Unlock the screen and keep the
  game visible before measuring performance; this is not a mod benchmark.
- Fullscreen 2x textures with all six mods exceeded **8 GB VRAM** in the
  orchestrator’s test. Use **HD Lite**, built without upscaled pages, when memory
  is limited. See [example mods and measurements](example-mods.md).
- Archive verification does not guarantee gameplay compatibility. Review conflicts,
  test your profile in game, and retain the clean complete legacy folder.

See also [example mods](example-mods.md), [CLI reference](cli.md),
[conflict rules](conflicts.md), and [build/recovery details](building.md).

## Create your own mods

Open **Create** and choose Fish, Boat, Rod or Hat. **Look** has the parts and
colours, **Stats** the numbers. The preview on the left moves; for a fish, your
mouse is the lure. **Add to my mods** builds the mod and enables it in the selected
profile. Your designs are kept in the `workshop` folder of the data directory.

Fish also have **Behavior**. Each box is something the fish does, each line in it a
rule that sends the fish to another box. Click a rule to change it. Drag its dot to
another box, or into empty water to make a new one. The first rule that fits wins.

## Browse mods

Open **Browse mods**, select a card to see images and check its content, then press
**Download**. JAMM imports the file and enables it in your active profile (creating a
default profile if needed). Green/grey **Disable/Enable** buttons control your mods.
Press **Play** to build, verify and apply changed selections before starting the game.
The first installation asks you to approve the exact game-copy and backup paths.

Cards show counts computed from the archives, rather than claims from descriptions.
A green check means the patch built and verified with matching build information;
a red cross means it cannot apply; a yellow question mark means unverified, failed
analysis, or a different source build. Hover the icon for the reason. Mods built from another
2023 legacy build whose only difference is the build timestamp count as compatible; the
tooltip names the source build.

**Advanced mode** is saved between sessions. It shows author descriptions, releases,
file choices, load order, conflicts and the existing manager actions. A unique file
from the newest release is chosen automatically; genuinely ambiguous choices require
the advanced picker. Later mods win by default; advanced conflict choices remain available.

First-run setup searches Steam libraries and depot downloads on Windows, Linux
(including Flatpak/Snap Steam) and macOS. A detected legacy game can be copied into
a separate sibling folder with one click. A bounded background search also checks mounted drives and your home folder for moved depot downloads. Add mods and Download open setup when needed and resume afterwards. If only the current game is found, copy the
legacy-depot command into Steam's console, download it, then use **Check again**
or **Choose folder…**.
Found originals are read-only; JAMM never installs into them during automatic setup.

The catalog loads on first visit; **Refresh** retries failures. Offline snapshots
show their last successful fetch time. Selection checks are cancellable and downloaded
archives/facts are cached under the selected manager data directory. Local management
works without the catalog.

Public Game Jolt project pages and direct HTTPS `.win`/`.zip` links are supported.
Unsupported hosts offer a source-page fallback in Advanced mode. Previews without a
release cannot download. SHA-256 identifies bytes, not authorship. New releases never
change existing profiles automatically. [Storage, limits and provenance](docs/data-layout.md#online-catalog-and-downloads).

Shared compatibility results: before checking a mod itself, JAMM asks
`https://varialbe.xyz/jamm/compat/v1/` whether the server already checked exactly this file
against exactly your game version (a plain HTTPS request without cookies or identifiers; the
server sees your IP like any website). Switch it off in Settings. Details: [compat-db.md](compat-db.md).

## Money above $999,999,999

The original game stops the wallet at $999,999,999. Modded builds lift that limit up to
$1,000,000,000,000,000 and show large amounts compactly: `$9,999`, `$25.0K`, `$3.4M`,
`$9.5B`, `$3.4T`, `$1.0Qa`. The short form keeps one decimal and never rounds up, so
$999,999 shows as `$999.9K`. Shop prices, sell dialogs, the Fishalog and quest rewards use
the same format. Fish sale values are unchanged.

Turn it off per profile with **Performance settings → Money above $999,999,999** or
`cgfmm profile bigmoney <name> off`. A vanilla-only install is never changed. Saves keep
the money as an INI real, so large amounts load back exactly. Opening such a save in an
unmodded game shows the old $999,999,999 wallet cap.

## Built-in mods

After choosing your untouched legacy base in Settings, the **Built-in (JAMM)** group
provides **JAMM Perf**, **JAMM Smooth**, **JAMM HD Lite** and **JAMM Console**.
Toggle one on to generate and import it locally, with progress and Cancel available.
It is enabled in your active profile; then use Check/Install (Advanced mode) or Play.
No terminal, SDK, downloads or game assets bundled with JAMM are needed.

- Perf: **F8** toggles the optional performance mode.
- Smooth: **F7** cycles 60/120/off.
- HD Lite: **F11** toggles fullscreen; original textures are retained.
- Console: **F12** or **backtick** opens the console. Type `help` or `unlockall`.
  Unlocks persist in your save at the next autosave or save menu.

Generated archives are cached under the manager's `builtin/` directory by base SHA-256
and generator version. Built-ins use the same merge and conflict checks as other mods.
CLI users can run `cgfmm builtin list` and `cgfmm builtin add console` (or `perf`,
`smooth`, `hd-lite`), then select the imported mod in a profile.
See [example mods](example-mods.md) for full console command behavior and developer ModMaker variants.

## API mods and scrollable menus

Mods built with the **JAMM ModKit** or **JAMM GML API** add new fish, boats, hats,
upgrades, rods, lures, and tools without editing shared game objects, so you can
combine many of them in one profile with zero conflicts:

- **Installing**: Add `.win`/`.zip` API mods as usual in the GUI or CLI, or import a
  ModKit folder directly with `cgfmm add <folder>`. Want to make your own? Start with the
  [Modding guide](modding/README.md).
- **Scrollable menus**: When mods add more boats, rods, lures, tools, or rod upgrades
  than fit on one screen, JAMM automatically adds paging controls (**mouse wheel**,
  **Up/Down arrow keys**, or clickable **▲ / ▼** buttons with **`Page x/y`**) to those
  menus. Single-page shops keep the standard layout. See [scrollable menus](modding/menus.md).
- **Saves across profile changes**: API mods store unlocked items, equipped gear, rod
  upgrades, and Fishalog records by stable name (`[JAMM_Items]` and `[JAMM_Catalog]`),
  so reordering or temporarily removing a mod won't scramble your gear. Always empty your
  boat and reel in your lure before switching profiles, and keep a backup of your save
  folder. Details: [how saves work](modding/saves.md).


## Fish sale cap and Fair-Play

JAMM limits individual fish sales to 100,000,000 by default when you build with mods.
Change **Fish sale cap** in the active profile's **Performance settings**, or run
`cgfmm profile valuecap <name> <n>`. Set it to `0` to disable the cap.

**Fair-Play** in the same menu detects clear debug values in modded fishing gear,
fish XP and shop prices. Values with uncertain intent appear as informational findings
in the build log and are kept. Disable it for a profile with
`cgfmm profile fairplay <name> off`. The fish sale cap and Big Money are independent
settings. Player balances, console money and quest rewards are outside Fair-Play's scope.
Both controls take effect on the next modded build. A vanilla-only build is a byte-for-byte copy.
