// Writes the golden files that keep the website and the app equal. Usage: node tools/workshop/golden.mjs
import { readFileSync, writeFileSync } from "node:fs";
import "./core.js";
const at = p => new URL(p, import.meta.url), W = JSON.parse(readFileSync(process.argv[2] ?? at("../../src/Jamm.Core/Workshop/workshop.json"))), J = globalThis.JammWorkshop(W), list = [];
const add = (d, art) => { if (!J.valid(d)) throw new Error("invalid " + d.kind); const { "README.txt": _, ...files } = J.files(d, art).texts; list.push({ design: d, art, files }); };
for (const b of Object.keys(W.brains)) { const d = J.fresh("fish"); d.brain = J.brain(b); d.name = `Ghöst  "${b}" ß#1`; d.stats.size = Object.keys(W.sizes)[list.length % 4]; d.stats.speed = 2.3; add(d, { frames: list.length % 2 ? 1 : 4 }); }
{ const d = J.fresh("fish"); d.name = "💧"; d.text = ""; d.stats.home = "far"; d.stats.value = 25; d.brain = Object.keys(W.acts).map((act, i) => ({ act, light: Object.keys(W.lights)[i % 3], x: i, y: -i, rules: Object.keys(W.whens).slice(0, i % 6).map(when => ({ when, n: W.whens[when].def ?? 0, to: (i + 1) % 8 })) })); add(d, { frames: 4 }); }
for (const hull of Object.keys(W.kinds.boat.parts.hull.options)) { const d = J.fresh("boat"); d.parts.hull = hull; d.name = hull; d.stats.speed = 7.5; d.stats.owned = hull === "raft"; add(d, { origin: [481, 323] }); }
{ const d = J.fresh("boat"); d.picture = "data:image/png;base64,AA=="; add(d, { origin: [600, 200] }); }
for (const power of [1, 1.05, 1.35, 2.15, 3]) { const d = J.fresh("rod"); d.stats.power = power; d.text = "x"; add(d, { origin: [4, 11] }); }
{ const d = J.fresh("rod"); d.name = "a".repeat(39) + "💧"; add(d, { origin: [4, 11] }); }
add(J.fresh("hat"), { origin: [128, 140] }); { const d = J.fresh("hat"); Object.assign(d.stats, { sell: 1, drift: 0 }); add(d, { origin: [1, 2] }); } { const d = J.fresh("hat"); Object.assign(d.stats, { sell: 1.35, attract: 2.2, boatspeed: 1.5, boatroom: 4, line: 750, cost: 750 }); add(d, { origin: [1, 2] }); }
const out = process.argv[3] ?? at("../../tests/Jamm.Core.Tests/Workshop/golden.json"); writeFileSync(out, JSON.stringify(list, null, 1) + "\n"); console.log(list.length, "designs");
