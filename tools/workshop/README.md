# Workshop

The Create tab and the editor on varialbe.xyz/jamm use the same parts and make the
same mods.

- `build.mjs` draws all parts and writes `src/Jamm.Core/Workshop/workshop.json`.
- `core.js` turns a design into package files on the website. The app does the
  same in `src/Jamm.Core/Workshop/WorkshopMod.cs`.
- `golden.mjs` writes `tests/Jamm.Core.Tests/Workshop/golden.json`. The tests
  compare the app with it, so run it after every change to `core.js` or the parts.
