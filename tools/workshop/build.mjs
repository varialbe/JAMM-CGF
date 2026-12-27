// Builds workshop.json: every part, slider and fish state of the JAMM Workshop.
// The app and varialbe.xyz/jamm read the same file, so both make the same mods.
// Usage: node tools/workshop/build.mjs
import { writeFileSync } from "node:fs";
const n = x => +(+x).toFixed(1), P = (s, ...v) => String.raw({ raw: s }, ...v.map(x => typeof x === "number" ? n(x) : x));
const el = (x, y, rx, ry = rx, rot = 0) => { const c = Math.cos(rot), s = Math.sin(rot); return P`M${x - rx * c} ${y - rx * s}A${rx} ${ry} ${rot * 180 / Math.PI} 1 0 ${x + rx * c} ${y + rx * s}A${rx} ${ry} ${rot * 180 / Math.PI} 1 0 ${x - rx * c} ${y - rx * s}Z`; };
const rr = (x, y, w, h, r = 0) => { r = Math.min(r, w / 2, h / 2); return P`M${x + r} ${y}H${x + w - r}Q${x + w} ${y} ${x + w} ${y + r}V${y + h - r}Q${x + w} ${y + h} ${x + w - r} ${y + h}H${x + r}Q${x} ${y + h} ${x} ${y + h - r}V${y + r}Q${x} ${y} ${x + r} ${y}Z`; };
const star = (x, y, r) => "M" + Array.from({ length: 10 }, (_, i) => { const a = -Math.PI / 2 + i * Math.PI / 5, q = i % 2 ? r * .45 : r; return P`${x + q * Math.cos(a)} ${y + q * Math.sin(a)}`; }).join("L") + "Z";
const DARK = "#1c0a12", WOOD = "#8a5a34", GLASS = "#bfe6ff", STEEL = "#8d99ad", shade = "rgba(0,0,0,.16)", light = "rgba(255,255,255,.22)";
class Art {
  layers = []; clips = [];
  add(when, d, f, more = {}) { this.layers.push({ ...(Object.keys(when).length && { if: when }), d, ...(f && { f }), ...more }); return this; }
  line(when, d, s, w, more = {}) { return this.add(when, d, null, { s, w, ...more }); }
  clip(d) { const i = this.clips.indexOf(d); return i < 0 ? this.clips.push(d) - 1 : i; }
}

/* ---------- Fish: looks left, middle at 0/0 ---------- */
const fish = new Art();
for (const [body, l, h] of [["reef", 41, 25], ["long", 53, 14], ["round", 34, 32], ["tall", 33, 39], ["shark", 56, 19]]) {
  const form = body === "tall" ? P`M${-l} 4C${-l * .7} ${-h * .5} ${-l * .3} ${-h} ${l * .2} ${-h}C${l * .7} ${-h * .7} ${l} ${-h * .2} ${l} 0C${l} ${h * .2} ${l * .7} ${h * .7} ${l * .2} ${h}C${-l * .3} ${h} ${-l * .7} ${h * .6} ${-l} 4Z`
    : body === "shark" ? P`M${-l} 1C${-l * .6} ${-h * 1.05} ${-l * .05} ${-h * 1.1} ${l} -3L${l} 4C${l * .2} ${h * .95} ${-l * .5} ${h * .95} ${-l} 1Z`
    : P`M${-l} 2C${-l * .85} ${-h * 1.02} ${l * .15} ${-h * 1.45} ${l} ${-h * .16}L${l} ${h * .16}C${l * .15} ${h * 1.45} ${-l * .85} ${h * 1.02} ${-l} 2Z`;
  const o = l - 5, t = { t: o }, c = { c: fish.clip(form) }, b = { body };
  fish.add({ body, tail: "fork" }, P`M${o} -4L${o + 31} -25Q${o + 20} 0 ${o + 31} 25L${o} 4Z`, "b", t)
    .add({ body, tail: "fan" }, P`M${o} -4Q${o + 14} -27 ${o + 31} -20Q${o + 37} 0 ${o + 31} 20Q${o + 14} 27 ${o} 4Z`, "b", t)
    .add({ body, tail: "thin" }, P`M${o} -4Q${o + 26} -8 ${o + 45} -23Q${o + 34} 2 ${o} 5Z`, "b", t)
    .add({ body, fin: "small" }, P`M${-l * .2} ${-h * .6}Q${l * .1} ${-h - 15} ${l * .42} ${-h - 9}L${l * .45} ${-h * .45}Z`, "b")
    .add({ body, fin: "sail" }, P`M${-l * .45} ${-h * .5}Q${-l * .3} ${-h - 27} ${l * .1} ${-h - 25}Q${l * .55} ${-h - 17} ${l * .7} ${-h * .2}Z`, "b")
    .add({ body, fin: "spikes" }, P`M${-l * .5} ${-h * .4}` + [0, 1, 2, 3].map(i => { const x = -l * .42 + i * l * .3; return P`L${x + 5} ${-h - 13 + i * 2.5}L${x + l * .22} ${-h * .62}`; }).join("") + P`L${l * .7} 0Z`, "b")
    .add(b, form, "a")
    .add({ body, pattern: "stripes" }, [-.18, .22, .6].map(x => el(l * x, 0, l * .085, h * 1.3, .12)).join(""), "b", c)
    .add({ body, pattern: "spots" }, [[-.12, -.35, .17], [.3, .15, .2], [.05, .5, .13], [.42, -.42, .13], [.7, -.05, .1], [-.3, .35, .1]].map(([x, y, r]) => el(l * x, h * y, r * Math.min(l, h * 1.4))).join(""), "b", c)
    .add({ body, pattern: "belly" }, el(-l * .1, h * .95, l * 1.15, h * .75), "b", c)
    .add(b, el(0, h * 1.5, l * 1.5, h * .95), "rgba(0,0,0,.13)", c)
    .add(b, P`M${-l * .12} ${h * .22}Q${l * .3} ${h * .2} ${l * .3} ${h * .62}Q${l * .02} ${h * .66} ${-l * .12} ${h * .22}Z`, "b", { s: "a", w: 2.5 });
  const x = -l * .58, y = -h * .14, r = Math.min(7.5, Math.max(5, h * .25)), dreh = (px, py, a) => [x + px * Math.cos(a) - py * Math.sin(a), y + px * Math.sin(a) + py * Math.cos(a)];
  const lid = (hoch, a) => { const e = [[-r * 1.4, -r * 1.7], [r * 1.4, -r * 1.7], [r * 1.4, -r * 1.7 + hoch], [-r * 1.4, -r * 1.7 + hoch]].map(q => dreh(...q, a)); return "M" + e.map(q => P`${q[0]} ${q[1]}`).join("L") + "Z"; };
  fish.add(b, el(x, y, r), "#fff").add(b, el(x - r * .2, y, r * .58), DARK).add({ body, eyes: "angry" }, lid(r * 1.15, -.5), "a").add({ body, eyes: "sleepy" }, lid(r * 1.65, 0), "a");
}

/* ---------- Boat: game pixels x2, the cat stands at 742/85, water at y 283 ---------- */
const boat = new Art();
const HULLS = {
  rowboat: { d: "M300 116H962Q930 304 770 304H450Q326 304 300 116Z", y: 116, x: 440, stern: 306, bow: 948, trim: [rr(284, 104, 694, 28, 14)] },
  cruiser: { d: "M66 188H560Q622 188 652 150Q672 116 724 116H990Q952 250 850 290Q816 304 760 304H214Q100 300 66 188Z", y: 188, x: 300, stern: 86, bow: 965, band: "M66 190H560Q622 190 652 152Q672 118 724 118H988" },
  speedboat: { d: "M92 166L600 150Q690 116 760 116H900Q990 118 1024 134Q960 240 860 280Q800 304 700 304H210Q112 296 92 166Z", y: 160, x: 320, stern: 104, bow: 975, band: "M92 168L600 152Q690 118 760 118H900Q985 120 1018 134" },
  raft: { d: rr(120, 116, 840, 60, 12), y: 118, x: 320, stern: 140, bow: 936 },
  bathtub: { d: "M322 104H970Q966 292 826 292H466Q326 292 322 104Z", y: 96, x: 440, stern: 322, bow: 960, trim: [rr(296, 88, 700, 34, 17)] },
};
for (const [hull, u] of Object.entries(HULLS)) {
  const x = u.x, y = u.y + 4, w = (o = {}) => ({ hull, ...o });
  // behind the hull
  boat.add(w({ top: "cabin" }), rr(x - 130, y - 122, 260, 126, 12), "b").add(w({ top: "cabin" }), rr(x - 130, y - 122, 260, 34), shade).add(w({ top: "cabin" }), rr(x - 104, y - 92, 92, 58, 10) + rr(x + 12, y - 92, 92, 58, 10), GLASS)
    .add(w({ top: "cabin" }), P`M${x - 80} ${y - 34}L${x - 46} ${y - 92}H${x - 26}L${x - 60} ${y - 34}ZM${x + 36} ${y - 34}L${x + 70} ${y - 92}H${x + 90}L${x + 56} ${y - 34}Z`, "rgba(255,255,255,.45)").add(w({ top: "cabin" }), rr(x - 156, y - 150, 312, 36, 18), "a").add(w({ top: "cabin" }), rr(x - 156, y - 130, 312, 16, 8), shade);
  const s = Math.min(1, (650 - x) / 240);
  boat.add(w({ top: "sail" }), rr(x - 7, y - 400, 14, 404, 5), WOOD).add(w({ top: "sail" }), P`M${x + 16} ${y - 390}Q${x + 215 * s} ${y - 270} ${x + 200 * s} ${y - 60}H${x + 16}Z`, "b").add(w({ top: "sail" }), P`M${x - 16} ${y - 350}Q${x - 110} ${y - 220} ${x - 130} ${y - 60}H${x - 16}Z`, "b")
    .add(w({ top: "sail" }), P`M${x + 16} ${y - 236}Q${x + 100 * s} ${y - 226} ${x + 192 * s} ${y - 236}L${x + 205 * s} ${y - 172}Q${x + 100 * s} ${y - 162} ${x + 16} ${y - 172}Z`, "a").add(w({ top: "sail" }), P`M${x - 16} ${y - 350}Q${x - 110} ${y - 220} ${x - 130} ${y - 60}H${x - 16}Z`, shade).add(w({ top: "sail" }), P`M${x} ${y - 412}L${x + 50} ${y - 398}L${x} ${y - 384}Z`, "a");
  const o = y - 214; boat.add(w({ top: "parasol" }), rr(x - 6, y - 290, 12, 294, 5), WOOD).add(w({ top: "parasol" }), P`M${x - 178} ${o}Q${x - 140} ${o - 126} ${x} ${o - 132}Q${x + 140} ${o - 126} ${x + 178} ${o}Q${x + 148} ${o - 22} ${x + 118} ${o}Q${x + 90} ${o - 22} ${x + 60} ${o}Q${x} ${o - 26} ${x - 60} ${o}Q${x - 90} ${o - 22} ${x - 118} ${o}Q${x - 148} ${o - 22} ${x - 178} ${o}Z`, "a")
    .add(w({ top: "parasol" }), P`M${x} ${o - 132}Q${x + 50} ${o - 100} ${x + 60} ${o}Q${x} ${o - 26} ${x - 60} ${o}Q${x - 50} ${o - 100} ${x} ${o - 132}ZM${x} ${o - 132}Q${x + 126} ${o - 104} ${x + 118} ${o}Q${x + 148} ${o - 22} ${x + 178} ${o}Q${x + 140} ${o - 126} ${x} ${o - 132}ZM${x} ${o - 132}Q${x - 126} ${o - 104} ${x - 118} ${o}Q${x - 148} ${o - 22} ${x - 178} ${o}Q${x - 140} ${o - 126} ${x} ${o - 132}Z`, "b").add(w({ top: "parasol" }), el(x, o - 134, 9), "a");
  boat.add(w({ top: "funnel" }), el(x - 34, y - 262, 34) + el(x - 86, y - 304, 26) + el(x - 128, y - 336, 17), "rgba(255,255,255,.8)").add(w({ top: "funnel" }), P`M${x - 46} ${y + 4}L${x - 38} ${y - 196}H${x + 38}L${x + 46} ${y + 4}Z`, "a").add(w({ top: "funnel" }), P`M${x - 42} ${y - 96}L${x - 40} ${y - 146}H${x + 40}L${x + 42} ${y - 96}Z`, "b").add(w({ top: "funnel" }), rr(x - 48, y - 216, 96, 26, 8), DARK).add(w({ top: "funnel" }), P`M${x + 12} ${y + 4}L${x + 10} ${y - 190}H${x + 38}L${x + 46} ${y + 4}Z`, shade);
  const hx = u.stern + 14, bx = u.bow - 14;
  boat.add(w({ extra: "flag" }), rr(hx - 5, y - 210, 10, 214, 5), WOOD).add(w({ extra: "flag" }), P`M${hx + 5} ${y - 206}Q${hx + 40} ${y - 228} ${hx + 72} ${y - 206}T${hx + 130} ${y - 206}V${y - 132}Q${hx + 104} ${y - 154} ${hx + 72} ${y - 132}T${hx + 5} ${y - 132}Z`, "b").add(w({ extra: "flag" }), el(hx + 66, y - 169, 17), "a")
    .add(w({ extra: "motor" }), rr(u.stern - 22, 200, 20, 130, 8), "#4d5a70").add(w({ extra: "motor" }), el(u.stern - 34, 322, 9, 30) + rr(u.stern - 34, 314, 32, 16, 8), STEEL)
    .add(w({ extra: "lantern" }), el(bx, 34, 62), "rgba(255,224,130,.28)").add(w({ extra: "lantern" }), rr(bx - 5, 56, 10, 64, 4), WOOD).add(w({ extra: "lantern" }), rr(bx - 20, 8, 40, 50, 12), "#ffe082").add(w({ extra: "lantern" }), rr(bx - 24, 0, 48, 13, 6) + rr(bx - 24, 52, 48, 12, 6), DARK);
  if (hull === "bathtub") boat.add(w(), el(420, 296, 30, 20) + el(872, 296, 30, 20), "b").add(w(), el(370, 84, 34) + el(420, 74, 42) + el(480, 82, 34) + el(530, 90, 24), "#fff").add(w(), el(404, 66, 12) + el(492, 72, 9), "rgba(120,190,255,.4)");
  if (hull === "raft") boat.add(w(), rr(150, 168, 780, 50, 8), "a").add(w(), rr(150, 168, 780, 50, 8), "rgba(0,0,0,.3)");
  // the hull
  const c = { c: boat.clip(u.d) };
  boat.add(w(), u.d, "a");
  if (hull === "raft") {
    const logs = [178, 282, 386, 490, 594, 698, 802, 902]; boat.add(w(), logs.map(q => el(q, 248, 52)).join(""), "a").add(w(), logs.map(q => el(q, 248, 52)).join(""), shade).add(w(), logs.map(q => el(q, 248, 40)).join(""), "b").line(w(), logs.map(q => el(q, 248, 25) + el(q, 248, 10)).join(""), "a", 5)
      .add(w(), rr(120, 156, 840, 20, 10), shade).add(w(), rr(228, 108, 26, 78, 8) + rr(800, 108, 26, 78, 8), "b");
  } else boat.add(w(), P`M0 262Q500 316 1100 236V360H0Z`, shade, c).add(w(), P`M0 ${y + 44}H1100V${y + 58}H0Z`, light, c);
  const tief = hull === "raft" ? 146 : 232, dick = hull === "raft" ? 16 : 34;
  boat.add(w({ pattern: "stripe" }), rr(0, tief - dick / 2, 1100, dick), "b", c)
    .add(w({ pattern: "dots" }), Array.from({ length: 16 }, (_, i) => el(90 + i * 62, tief + (i % 2 ? -1 : 1) * dick * .3, dick * .42)).join(""), "b", c)
    .add(w({ pattern: "waves" }), P`M0 ${tief}` + Array.from({ length: 14 }, (_, i) => P`Q${i * 80 + 20} ${tief - dick * 1.5} ${i * 80 + 40} ${tief}T${i * 80 + 80} ${tief}`).join("") + "V340H0Z", "b", c)
    .add(w({ pattern: "stars" }), Array.from({ length: 9 }, (_, i) => star(140 + i * 104, tief + (i % 2 ? 8 : -8), dick * .72)).join(""), "b", c);
  if (u.band) boat.line(w(), u.band, "b", 24);
  for (const t of u.trim ?? []) boat.add(w(), t, "b").add(w(), t, "rgba(255,255,255,.12)");
  if (hull === "speedboat") boat.add(w(), "M856 116L886 58Q892 48 904 52L950 118Z", "rgba(170,225,255,.75)").line(w(), "M856 116L886 58Q892 48 904 52", "#fff", 6);
  if (hull === "bathtub") boat.line(w(), "M352 92V46Q352 20 380 20Q404 20 404 40", STEEL, 16).add(w(), rr(332, 58, 40, 12, 6), STEEL);
  // in front
  boat.add(w({ extra: "motor" }), rr(u.stern - 62, 132, 82, 74, 18), "b").add(w({ extra: "motor" }), rr(u.stern - 62, 176, 82, 30, 14), shade)
    .add(w({ extra: "duck" }), el(bx, 92, 50, 34) + el(bx + 20, 46, 27) + P`M${bx - 50} 88Q${bx - 72} 58 ${bx - 62} 46Q${bx - 34} 58 ${bx - 20} 72Z`, "#ffd23f").add(w({ extra: "duck" }), P`M${bx + 42} 42Q${bx + 74} 40 ${bx + 74} 52Q${bx + 62} 62 ${bx + 42} 58Z`, "#ff8a3d").add(w({ extra: "duck" }), el(bx + 28, 38, 5.5), DARK).add(w({ extra: "duck" }), P`M${bx - 30} 84Q${bx - 6} 112 ${bx + 20} 84Q${bx - 4} 92 ${bx - 30} 84Z`, "#e8b11e");
}

/* ---------- Rod: game pixels, held at 0/0, tip at 201/0 ---------- */
const rod = new Art(), schaft = "M4 -6Q100 -14 201 -.6V1.200Q100 -9 4 -.8Z", sc = { c: rod.clip(schaft) };
rod.add({ shaft: "classic" }, schaft, "a").line({ shaft: "classic" }, "M80 -10V-5.500M130 -9V-5M172 -5.500V-2", "b", 2.4)
  .add({ shaft: "bamboo" }, schaft, "a").line({ shaft: "bamboo" }, "M58 -11.500V-5M88 -12V-6M118 -11V-6M146 -9V-5M172 -6.500V-2.500", shade.replace(".16", ".5"), 2).line({ shaft: "bamboo" }, "M88 -10L96 -18M146 -8L154 -14", "#5fae4e", 2.4)
  .add({ shaft: "branch" }, "M4 -7L52 -12L90 -8.500L132 -11L170 -5L201 -.6L201 1.200L168 -1.500L132 -6L92 -3.500L52 -6.500L4 -.8Z", "a").line({ shaft: "branch" }, "M66 -10L78 -20M126 -9L142 -19M108 -5L118 3", "a", 2.4).add({ shaft: "branch" }, el(82, -22, 6, 3, -.6) + el(146, -21, 6, 3, -.5), "#5fae4e")
  .add({ shaft: "candy" }, schaft, "a").line({ shaft: "candy" }, Array.from({ length: 14 }, (_, i) => P`M${10 + i * 14} 2L${18 + i * 14} -16`).join(""), "b", 5, sc)
  .add({ reel: "small" }, el(50, 3, 7), DARK).add({ reel: "small" }, el(50, 3, 4), "b").add({ reel: "big" }, el(52, 6, 11), DARK).add({ reel: "big" }, el(52, 6, 7.5), "b").add({ reel: "big" }, el(52, 6, 2.6), DARK).line({ reel: "big" }, "M52 6L64 13", STEEL, 2.6).add({ reel: "big" }, el(65, 14, 3), DARK)
  .add({ grip: "cork" }, rr(-2, -8.500, 40, 9, 4), "b").add({ grip: "cork" }, el(6, -5, 1.1) + el(15, -3, 1.1) + el(24, -6, 1.1) + el(32, -3, 1.1), shade)
  .add({ grip: "wrap" }, rr(-2, -8.500, 40, 9, 3), "b").line({ grip: "wrap" }, "M2 .5L8 -8.500M10 .5L16 -8.500M18 .5L24 -8.500M26 .5L32 -8.500", "rgba(0,0,0,.35)", 2)
  .add({ grip: "sword" }, rr(-2, -7.500, 34, 7, 3), DARK).add({ grip: "sword" }, rr(31, -15, 6, 22, 3) + el(-3, -4, 5), "b")
  .line({ charm: "bell" }, "M188 -2V7", DARK, 1.2).add({ charm: "bell" }, "M181 17Q183 7 188 7Q193 7 195 17Z", "#ffd23f").add({ charm: "bell" }, el(188, 18, 2), DARK)
  .line({ charm: "feather" }, "M74 -6V4", DARK, 1.2).add({ charm: "feather" }, "M74 3Q84 10 78 28Q66 20 74 3Z", "b").line({ charm: "feather" }, "M74 5L77 25", shade, 1.2)
  .add({ charm: "star" }, star(112, -11, 9), "#ffd23f").add({ charm: "bow" }, "M100 -9L88 -17V-1ZM100 -9L112 -17V-1Z", "b").add({ charm: "bow" }, el(100, -9, 3), "b");

/* ---------- Hat: game pixels x4, worn on a head at 164/252 with radius 104 ---------- */
const hat = new Art(), H = {
  beanie: { at: [222, 208], draw(w) { const d = "M64 214Q52 92 164 90Q276 92 264 214Z"; hat.add(w, el(164, 80, 27), "b").add(w, d, "a").line(w, "M112 200Q104 130 134 98M164 200V94M216 200Q224 130 194 98", shade, 7, { c: hat.clip(d) }).add(w, rr(50, 184, 228, 46, 22), "b").line(w, "M88 188V226M126 188V226M164 188V226M202 188V226M240 188V226", shade, 6); } },
  cap: { at: [130, 164], draw(w) { hat.add(w, "M66 208Q62 100 164 100Q262 100 262 208Z", "a").line(w, "M164 102Q112 130 112 206", shade, 6).add(w, el(164, 100, 10, 7), "b").add(w, "M190 208Q200 178 262 182Q334 190 350 222Q280 226 190 212Z", "b").add(w, "M190 208Q270 204 350 222Q280 226 190 212Z", shade); } },
  captain: { at: [224, 142], draw(w) { hat.add(w, "M66 168Q26 118 92 102Q164 82 236 102Q302 118 262 168Z", "a").add(w, "M66 168Q50 146 64 124Q160 158 264 124Q278 146 262 168Z", shade).add(w, rr(64, 160, 200, 40, 8), "b").add(w, "M150 198Q264 186 306 218Q230 232 150 208Z", DARK).line(w, "M150 196Q210 184 262 194", "#ffd23f", 7); } },
  tophat: { at: [214, 156], draw(w) { hat.add(w, "M88 192L76 44Q164 22 252 44L240 192Z", "a").add(w, "M200 192L206 34Q236 38 252 44L240 192Z", shade).add(w, "M86 172L83 136Q164 148 245 136L242 172Q164 186 86 172Z", "b").add(w, el(164, 192, 142, 21), "a").add(w, el(164, 198, 142, 15), shade); } },
  straw: { at: [222, 162], draw(w) { hat.add(w, el(164, 198, 172, 25), "a").line(w, "M10 200Q164 236 318 200M30 188Q164 214 298 188", shade, 4).add(w, "M84 194Q80 104 164 102Q248 104 244 194Q164 208 84 194Z", "a").line(w, "M100 136Q164 146 228 136M112 118Q164 126 216 118", shade, 4).add(w, "M84 190L85 158Q164 172 243 158L244 190Q164 206 84 190Z", "b"); } },
  crown: { at: [164, 142], draw(w) { hat.add(w, "M74 202L58 92L110 138L164 66L218 138L270 92L254 202Q164 218 74 202Z", "a").add(w, "M218 138L270 92L254 202L212 208Z", shade).add(w, el(58, 90, 11) + el(164, 64, 13) + el(270, 90, 11), "b").add(w, "M74 200L71 176Q164 192 257 176L254 200Q164 216 74 200Z", light).add(w, el(110, 192, 9) + el(164, 197, 11) + el(218, 192, 9), "b"); } },
  wizard: { at: [204, 174], draw(w) { const d = "M78 194Q118 88 214 6Q206 52 222 92Q236 136 250 194Q164 212 78 194Z"; hat.add(w, d, "a").add(w, star(150, 122, 17) + star(196, 74, 12) + star(206, 132, 13) + el(120, 160, 5) + el(178, 156, 5), "b").add(w, "M196 200Q204 100 214 6Q206 52 222 92Q236 136 250 194Z", shade).add(w, el(164, 196, 158, 23), "a").add(w, el(164, 203, 158, 16), shade); } },
  party: { at: [196, 160], draw(w) { const d = "M84 200L164 24L244 200Q164 220 84 200Z"; hat.add(w, d, "a").line(w, "M70 178L190 100M96 220L236 130M130 82L180 48", "b", 18, { c: hat.clip(d) }).add(w, "M176 214L164 24L244 200Q210 212 176 214Z", "rgba(0,0,0,.1)").add(w, star(164, 22, 26), "b"); } },
};
for (const [shape, { at: [x, y], draw }] of Object.entries(H)) {
  draw({ shape }); const w = charm => ({ shape, charm });
  hat.add(w("feather"), P`M${x} ${y + 8}Q${x + 6} ${y - 70} ${x + 62} ${y - 116}Q${x + 70} ${y - 40} ${x} ${y + 8}Z`, "#fff").line(w("feather"), P`M${x + 2} ${y + 6}Q${x + 20} ${y - 50} ${x + 56} ${y - 104}`, "#ff8a3d", 5)
    .add(w("star"), star(x, y, 27), "#ffd23f").line(w("star"), star(x, y, 27), "#e0a516", 3)
    .add(w("flower"), Array.from({ length: 6 }, (_, i) => el(x + 19 * Math.cos(i * Math.PI / 3), y + 19 * Math.sin(i * Math.PI / 3), 13)).join(""), "#ff7bb0").add(w("flower"), el(x, y, 12), "#ffd23f")
    .add(w("fish"), P`M${x + 32} ${y}Q${x + 4} ${y - 30} ${x - 24} ${y}Q${x + 4} ${y + 30} ${x + 32} ${y}ZM${x - 18} ${y}L${x - 44} ${y - 20}V${y + 20}Z`, "#36c5d8").add(w("fish"), el(x + 16, y - 5, 4.5), DARK);
}

/* ---------- The cat in the previews: 200x200, stands at 94/135 ---------- */
const cat = new Art();
cat.line({}, "M58 168Q24 158 40 122Q46 104 34 90", "#fff", 17).add({}, "M60 128Q100 104 132 132Q152 168 132 176H70Q48 160 60 128Z", "#fff").add({}, "M64 160Q100 186 138 158Q144 174 132 176H70Q58 170 64 160Z", "#ffe3ea")
  .add({ ears: "yes" }, "M72 58L84 6Q88 0 94 5L124 40ZM124 40L150 12Q156 8 159 15L164 60Z", "#fff").add({ ears: "yes" }, "M84 46L91 20L108 40ZM138 40L152 24L156 52Z", "#ff9db6")
  .add({}, el(117, 82, 52), "#fff").add({}, el(112, 80, 7, 10) + el(152, 80, 6, 10), DARK).add({}, el(114, 76, 2.5) + el(154, 76, 2.2), "#fff").add({}, el(98, 98, 10, 6) + el(158, 98, 7, 5), "#ffb3c7").add({}, "M129 91H138L133.500 97Z", DARK).line({}, "M126 101Q130 105 133.500 101Q137 105 141 101", DARK, 3);

const COLORS = ["#ff3366", "#ff8a3d", "#ffd166", "#5fe0a0", "#36c5d8", "#4f7cff", "#a06bff", "#f5f5f7", "#3a4256", "#8a5a34"];
const MONEY = [0, 100, 250, 500, 1000, 2500, 5000, 8000, 15000, 25000, 50000, 100000, 250000, 500000, 1000000, 5000000];
const range = (key, label, min, max, step, def, unit = "", more = {}) => ({ key, label, type: "range", min, max, step, def, unit, ...more }), steps = (key, label, values, def, unit = "", more = {}) => ({ key, label, type: "steps", values, def, unit, ...more });
const pick = (key, label, options, def) => ({ key, label, type: "pick", options, def }), sw = (key, label, def = false) => ({ key, label, type: "switch", def });
const part = (label, options) => ({ label, options }), none = { none: "None" };
const round = art => ({ layers: art.layers, clips: art.clips });
const s = (act, light, x, y, ...rules) => ({ act, light, x, y, rules: rules.map(([when, n, to]) => ({ when, n, to })) });
const X = 300, Y = 200; // one column and one row on the board
const out = {
  version: 1, colors: COLORS,
  kinds: {
    fish: { label: "Fish", box: [-75, -80, 170, 150], pic: [110], parts: { body: part("Body", { reef: "Reef", long: "Long", round: "Round", tall: "Tall", shark: "Hunter" }), tail: part("Tail", { fork: "Fork", fan: "Fan", thin: "Whip" }), fin: part("Top fin", { ...none, small: "Small", sail: "Sail", spikes: "Spikes" }), pattern: part("Pattern", { plain: "Plain", stripes: "Stripes", spots: "Spots", belly: "Belly" }), eyes: part("Eyes", { round: "Round", angry: "Angry", sleepy: "Sleepy" }) },
      a: "Body color", b: "Second color", ...round(fish),
      stats: [pick("size", "Size", { small: "Small", medium: "Medium", large: "Large", huge: "Huge" }, "medium"), pick("home", "Home", { dock: "Near the dock", far: "Farther out" }, "dock"), steps("value", "Value", [25, 50, 100, 200, 300, 500, 800, 1200, 2000, 3500, 6000, 10000, 20000, 50000, 100000], 300, "$"), range("speed", "Speed", .5, 5, .1, 1.5), range("strength", "Strength on the hook", 10, 300, 5, 70), range("count", "How many live there", 1, 12, 1, 4), sw("night", "Stays out at night")],
      start: { name: "Sunfin", text: "It hides as soon as it sees a hook.", parts: { body: "reef", tail: "fork", fin: "small", pattern: "stripes", eyes: "round" }, a: "#ff8a3d", b: "#ffd166" } },
    boat: { label: "Boat", box: [-20, -330, 1090, 700], anchor: [742, 85], pic: [900, 94, 304], card: [120, 48], parts: { hull: part("Hull", { rowboat: "Rowboat", cruiser: "Cruiser", speedboat: "Speedboat", raft: "Raft", bathtub: "Bathtub" }), top: part("On deck", { ...none, cabin: "Cabin", sail: "Sail", parasol: "Parasol", funnel: "Steam" }), extra: part("Extra", { ...none, flag: "Flag", lantern: "Lantern", motor: "Motor", duck: "Duck" }), pattern: part("Pattern", { plain: "Plain", stripe: "Stripe", dots: "Dots", waves: "Waves", stars: "Stars" }) },
      a: "Hull color", b: "Second color", ...round(boat), // where the catch lies: deposit_start, deposit_stop and the depth below the cat
      deck: Object.fromEntries(Object.entries(HULLS).map(([k, u]) => [k, [Math.round((742 - u.stern) / 2) - 8, -30, Math.round((u.y - 85) / 2) + 6]])),
      stats: [range("speed", "Speed", 2, 18, .5, 7), range("room", "Room for fish", 1, 30, 1, 8), steps("reach", "How far it goes", [2500, 4000, 6500, 9000, 14000, 18000, 34000, 65000], 14000, "m"), steps("cost", "Price", MONEY, 15000, "$"), sw("owned", "You own it from the start")],
      start: { name: "Sea Biscuit", text: "Small, round and very proud of it.", parts: { hull: "rowboat", top: "parasol", extra: "duck", pattern: "stripe" }, a: "#ff3366", b: "#f5f5f7" } },
    rod: { label: "Rod", box: [-14, -34, 226, 70], anchor: [0, 0], pic: [205, -4, 6], parts: { shaft: part("Rod", { classic: "Classic", bamboo: "Bamboo", branch: "Branch", candy: "Candy" }), reel: part("Reel", { ...none, small: "Small", big: "Big" }), grip: part("Handle", { cork: "Cork", wrap: "Wrapped", sword: "Sword" }), charm: part("Charm", { ...none, bell: "Bell", feather: "Feather", star: "Star", bow: "Bow" }) },
      a: "Rod color", b: "Second color", ...round(rod),
      stats: [range("cast", "Casting", 6, 25, .5, 13), range("power", "Strength", 1, 3, .05, 1.8), range("reel", "Reeling", 6, 20, .5, 11), steps("depth", "Line length", [1200, 2000, 3000, 4200, 5500, 7500, 10000, 14000], 4200, "m"), range("slots", "Upgrade slots", 0, 16, 1, 6), steps("cost", "Price", MONEY, 25000, "$"), sw("owned", "You own it from the start")],
      start: { name: "Candy Caster", text: "", parts: { shaft: "candy", reel: "big", grip: "wrap", charm: "bell" }, a: "#f5f5f7", b: "#ff3366" } },
    hat: { label: "Hat", box: [-15, -20, 380, 290], anchor: [174, 190], pic: [240, 44, 212], parts: { shape: part("Hat", { beanie: "Beanie", cap: "Cap", captain: "Captain", tophat: "Top hat", straw: "Straw", crown: "Crown", wizard: "Wizard", party: "Party" }), charm: part("Charm", { ...none, feather: "Feather", star: "Star", flower: "Flower", fish: "Fish" }) },
      a: "Hat color", b: "Second color", ...round(hat),
      stats: [range("sell", "Fish sell for", 1, 3, .05, 1.2, "×"), range("attract", "Fish notice the lure", .5, 3, .1, 1, "×"), range("boatspeed", "Boat speed", 0, 8, .5, 0, "+"), range("boatroom", "Room on the boat", 0, 20, 1, 0, "+"), range("line", "Line length", 0, 6000, 250, 0, "+"), steps("cost", "Price", [0, 300, 750, 1500, 3000, 6000, 12000, 30000, 60000, 150000, 300000], 3000, "$"), range("drift", "How often it floats by", 0, 20, 1, 5)],
      start: { name: "Lucky Crown", text: "Fish pay more for royalty.", parts: { shape: "crown", charm: "star" }, a: "#ffd166", b: "#ff3366" } },
  },
  cat: { box: [0, 0, 200, 200], ...round(cat) },
  sizes: { small: [64, 50], medium: [100, 70], large: [160, 85], huge: [240, 100] },
  homes: { dock: { x: [1100, 2400], y: [1400, 1950] }, far: { x: [1400, 2800], y: [1600, 2300] } },
  // Fish states. gml runs 30 times a second; "lure" states only pull while a lure is in the water.
  acts: {
    wander: { label: "Swim around", icon: "M3 9q3-4 6 0t6 0M3 14q3-4 6 0t6 0", hue: "#36c5d8", pace: 1, gml: "" },
    rest: { label: "Rest", icon: "M5 4h8L5 14h8", hue: "#7f98c4", pace: .15, gml: "hspeed *= 0.9;\nvspeed *= 0.9;" },
    dart: { label: "Dart about", icon: "M10 2L4 10h5l-1 6 6-8H9z", hue: "#ffd166", pace: 2.6, gml: "" },
    flee: { label: "Flee from the lure", icon: "M14 9H4M8 5L4 9l4 4", hue: "#ff8a3d", pace: 3, lure: true, gml: "" },
    chase: { label: "Chase the lure", icon: "M4 9h10M10 5l4 4-4 4", hue: "#ff5c7f", pace: 2.2, lure: true, gml: "" },
    circle: { label: "Circle the lure", icon: "M14 9a5 5 0 1 1-2-4M12 2v3h-3", hue: "#a06bff", pace: 1.9, lure: true, gml: "" },
    dive: { label: "Dive down", icon: "M9 3v11M5 10l4 4 4-4", hue: "#4f7cff", pace: 1.8, gml: "" },
    rise: { label: "Swim up", icon: "M9 15V4M5 8l4-4 4 4", hue: "#5fe0a0", pace: 1.8, gml: "" },
  },
  lights: { normal: "Normal", glow: "Glow", hide: "Fade" },
  // "#" is the number the player picks.
  whens: {
    near: { label: "Lure closer than", min: 70, max: 450, step: 10, def: 160, unit: "px", gml: "fb_dist < #" }, far: { label: "Lure farther than", min: 70, max: 450, step: 10, def: 280, unit: "px", gml: "fb_dist > #" },
    time: { label: "After", min: 1, max: 30, step: 1, def: 3, unit: "s", gml: "fb_time >= #", ticks: true }, chance: { label: "At random, about every", min: 1, max: 30, step: 1, def: 5, unit: "s", gml: "random(#) < 1", ticks: true },
    night: { label: "It is night", gml: "is_it_night()" }, day: { label: "It is day", gml: "!is_it_night()" },
  },
  brains: {
    shy: { label: "Shy", states: [s("wander", "normal", 0, Y * .5, ["near", 160, 1]), s("flee", "normal", X, 0, ["far", 280, 2]), s("rest", "normal", X * 2, Y * .5, ["near", 160, 1], ["time", 3, 0])] },
    hunter: { label: "Hunter", states: [s("wander", "normal", 0, Y * .5, ["near", 300, 1]), s("circle", "normal", X, 0, ["time", 3, 2], ["far", 420, 0]), s("chase", "glow", X * 2, Y * .5, ["far", 350, 0])] },
    ghost: { label: "Ghost", states: [s("wander", "normal", 0, Y * .5, ["near", 220, 1], ["night", 0, 2]), s("dive", "hide", X, 0, ["time", 4, 0]), s("dart", "glow", X, Y, ["day", 0, 0])] },
    lazy: { label: "Lazy", states: [s("rest", "normal", 0, 0, ["chance", 4, 1]), s("wander", "normal", X, 0, ["time", 5, 0])] },
  },
};
Object.assign(out.acts.dart, { gml: "if (random(1) < 0.07)\n{\n    fb_turn = random(360);\n    hspeed += lengthdir_x(5, fb_turn);\n    vspeed += lengthdir_y(3, fb_turn);\n}" }); Object.assign(out.acts.flee, { gml: "hspeed -= lengthdir_x(0.8, fb_dir);\nvspeed -= lengthdir_y(0.8, fb_dir);" }); Object.assign(out.acts.chase, { gml: "hspeed += lengthdir_x(0.6, fb_dir);\nvspeed += lengthdir_y(0.6, fb_dir);" });
Object.assign(out.acts.circle, { gml: "fb_pull = median(-1, 1, (fb_dist - 130) * 0.02);\nhspeed += lengthdir_x(0.6, fb_dir + 90) + lengthdir_x(0.6 * fb_pull, fb_dir);\nvspeed += lengthdir_y(0.6, fb_dir + 90) + lengthdir_y(0.6 * fb_pull, fb_dir);" }); out.acts.dive.gml = "if (y < start_y + 450) vspeed += 0.5;"; out.acts.rise.gml = "if (y > max(1340, start_y - 450)) vspeed -= 0.5;";
const ziel = process.argv[2] ?? new URL("../../src/Jamm.Core/Workshop/workshop.json", import.meta.url).pathname;
writeFileSync(ziel, JSON.stringify(out)); console.log(ziel, JSON.stringify(out).length);
