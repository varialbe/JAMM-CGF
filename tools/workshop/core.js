"use strict";
// JAMM Workshop core: checks a design and turns it into ModKit files. No page, no canvas.
// The app has the same rules in src/Jamm.Core/Workshop/WorkshopMod.cs; golden files keep both equal.
globalThis.JammWorkshop = W => {
  const copy = x => JSON.parse(JSON.stringify(x)), has = (o, k) => typeof k === "string" && Object.hasOwn(o, k), inside = (x, a, b) => typeof x === "number" && x >= a && x <= b;
  const clean = (s, n) => s.replace(/\s+/g, " ").replace(/\p{C}/gu, "").trim().slice(0, n).replace(/[\ud800-\udbff]$/, "").trim();
  const slug = s => s.toLowerCase().replace(/ä/g, "ae").replace(/ö/g, "oe").replace(/ü/g, "ue").replace(/ß/g, "ss").normalize("NFD").replace(/[^a-z0-9]+/g, "-").replace(/^-+|-+$/g, "").slice(0, 32).replace(/-$/, "");
  const brain = name => copy(W.brains[name].states);
  function fresh(kind) {
    const k = W.kinds[kind], d = { kind, ...copy(k.start), picture: null, stats: Object.fromEntries(k.stats.map(s => [s.key, s.def])) };
    if (kind === "fish") d.brain = brain("shy"); return d;
  }
  function valid(d) {
    try {
      const k = W.kinds[d.kind]; if (!has(W.kinds, d.kind) || typeof d.name !== "string" || typeof d.text !== "string") return false;
      if (![d.a, d.b].every(c => /^#[0-9a-f]{6}$/i.test(c)) || !(d.picture === null || /^data:image\/png;base64,/.test(d.picture))) return false;
      if (!Object.entries(k.parts).every(([p, x]) => has(x.options, d.parts[p]))) return false;
      if (!k.stats.every(s => { const v = d.stats[s.key]; return s.type === "pick" ? has(s.options, v) : s.type === "switch" ? typeof v === "boolean" : s.type === "steps" ? s.values.includes(v) : inside(v, s.min, s.max); })) return false;
      return d.kind !== "fish" || d.brain.length >= 1 && d.brain.length <= 8 && d.brain.every(s => has(W.acts, s.act) && has(W.lights, s.light) && inside(s.x, -1e5, 1e5) && inside(s.y, -1e5, 1e5) && s.rules.length <= 5
        && s.rules.every(r => has(W.whens, r.when) && (W.whens[r.when].min === undefined || inside(r.n, W.whens[r.when].min, W.whens[r.when].max)) && Number.isInteger(r.to) && inside(r.to, 0, d.brain.length - 1)));
    } catch { return false; }
  }
  const needsNight = d => d.brain.some(s => s.rules.some(r => r.when === "night" || r.when === "day"));
  // art = { frames } for fish, { origin: [x, y] } for everything else
  function manifest(d, art) {
    const name = clean(d.name, 40) || `My ${d.kind}`, key = slug(name) || `my-${d.kind}`, text = clean(d.text, 160), s = d.stats, label = W.kinds[d.kind].label.toLowerCase(), sprite = `art/${key}.png`;
    const m = { id: `${d.kind}-${key}`, name, version: "1.0.0", author: "JAMM Workshop", description: `Adds the ${label} ${name}.` }, base = { key, name };
    if (d.kind === "fish") {
      const hooks = { create: "hooks/create.gml", step: "hooks/step.gml" }; if (d.brain.some(x => x.light === "glow")) hooks.draw = "hooks/draw.gml";
      m.fish = [{ ...base, size: s.size, sprite, frames: art.frames, value: s.value, xp: Math.max(10, Math.round(s.value / 5)), stamina: s.strength, lungeSpeed: 8, lungeRange: 60, speed: s.speed, spawn: { ...W.homes[s.home], count: s.count }, night: s.night || needsNight(d), ...(text && { description: text }), caughtDescription: `You caught ${name}!`, hooks }];
    }
    if (d.kind === "boat") m.boats = [{ ...base, cost: s.cost, card: `art/${key}-card.png`, sprite, ...(text && { description: text }), unlocked: s.owned, stats: { maxSpeed: s.speed, capacity: s.room, maxDistance: s.reach, moveBonus: 0 }, origin: art.origin, hooks: { create: "hooks/create.gml", step: "hooks/step.gml" } }];
    if (d.kind === "rod") m.rods = [{ ...base, cost: s.cost, cast_speed: s.cast, rod_power: s.power, rod_power_flat: Math.max(0, Math.round((s.power - 1.15) * 5)), reel_speed: s.reel, sinker_distance: s.depth, sprite, origin: art.origin, upgrade_slots: s.slots, unlocked: s.owned }];
    // The shop asks three times the value, or the plain value for hats that never float by.
    if (d.kind === "hat") m.hats = [{ ...base, sprite, value: s.drift === 0 ? s.cost : Math.round(s.cost / 3), weight: s.drift, ...(text && { description: text }), origin: art.origin, hooks: gmlHat(d) ? { effect: "hooks/effect.gml" } : {} }];
    return m;
  }
  const indent = (t, n) => t.split("\n").map(x => x ? " ".repeat(n) + x : x).join("\n"), when = r => W.whens[r.when].gml.replace("#", String(W.whens[r.when].ticks ? r.n * 30 : r.n));
  function gmlHat(d) {
    const s = d.stats, z = [];
    if (s.sell !== 1) for (let i = 0; i < 4; i++) z.push(`value_scalar[${i}] = ${s.sell};`);
    if (s.attract !== 1) z.push(`attract_scalar = ${s.attract};`); if (s.boatspeed) z.push(`boat_speed_mod = ${s.boatspeed};`); if (s.boatroom) z.push(`boat_size_mod = ${s.boatroom};`); if (s.line) z.push(`sinker_mod = ${s.line};`);
    return z.length ? `// What this hat does while the cat wears it\n${z.join("\n")}\n` : "";
  }
  function gmlDeck(d) {
    const deep = d.picture ? 58 : W.kinds.boat.deck[d.parts.hull][2];
    return `// The game lands fish at the top of the picture. Let them drop to the deck.\nwith (Fish)\n{\n    if (state == 4)\n    {\n        if (onBoat && stuck && stick_target == other.id && y < other.y + ${deep - 30}) stuck = 0;\n    }\n}\n`;
  }
  function gmlBoat(d) {
    const [from, to, deep] = d.picture ? [310, -30, 58] : W.kinds.boat.deck[d.parts.hull];
    return `// Lures and fish touch the hull, not the roof\nmask_index = spr_boat_1;\n\n// Where the catch lies. The game counts the depth from the top of the picture.\ndeposit_start = ${from};\ndeposit_stop = ${to};\ndeposit_depth = ${deep} + ((sprite_get_yoffset(sprite_index) - sprite_get_bbox_top(sprite_index)) * 0.5);\n`;
  }
  function gmlStep(d) {
    let t = "// State machine. Runs 30 times a second while the fish swims freely.\nvar fb_dist, fb_dir, fb_go, fb_turn, fb_pull;\nfb_glow = 0;\nif (state == 0)\n{\n    fb_dist = 100000;\n    fb_dir = 0;\n    if (instance_exists(Lure))\n    {\n        if (Lure.state == 2)\n        {\n            fb_dist = point_distance(x, y, Lure.x, Lure.y);\n            fb_dir = point_direction(x, y, Lure.x, Lure.y);\n        }\n    }\n\n    // Change state? The first rule that fits wins.\n    fb_time += 1;\n    fb_go = -1;\n    switch (fb_state)\n    {\n";
    d.brain.forEach((s, i) => { t += `        case ${i}: // ${W.acts[s.act].label}\n`; s.rules.forEach((r, j) => { t += `            ${j ? "else " : ""}if (${when(r)}) fb_go = ${r.to};\n`; }); t += "            break;\n"; });
    t += "    }\n    if (fb_go >= 0)\n    {\n        fb_state = fb_go;\n        fb_time = 0;\n    }\n\n    // Do what the state says\n    switch (fb_state)\n    {\n";
    d.brain.forEach((s, i) => {
      const a = W.acts[s.act]; t += `        case ${i}: // ${a.label}\n            jamm_swim_speed = fb_speed * ${a.pace};\n`;
      if (a.gml) t += a.lure ? `            if (fb_dist < 100000)\n            {\n${indent(a.gml, 16)}\n            }\n` : indent(a.gml, 12) + "\n";
      if (s.light === "glow") t += "            fb_glow = 1;\n"; t += `            fb_hide = ${s.light === "hide" ? 1 : 0};\n            break;\n`;
    });
    t += "    }\n\n    // Other fish and walls push hard. Keep the pace this state asks for.\n    speed = min(speed, max(0.5, jamm_swim_speed) * 1.6);\n}\nelse\n{\n    fb_hide = 0;\n}\n";
    if (d.brain.some(s => s.light === "hide")) t += "\n// Fade in and out\nif (fb_hide == 1) image_alpha = max(0.12, image_alpha - 0.05);\nelse if (state == 0 || state == 1 || state == 3) image_alpha = min(1, image_alpha + 0.1);\n";
    return t;
  }
  const gmlDraw = "// Glow: draw the fish once more, added on top\nif (fb_glow == 1)\n{\n    draw_set_blend_mode(bm_add);\n    draw_sprite_ext(sprite_index, image_index, x, y, image_xscale, image_yscale, image_angle, c_white, 0.45 + (0.3 * sin(current_time * 0.005)));\n    draw_set_blend_mode(bm_normal);\n}\n";
  /** All text files of the mod, by path. The pictures come from whoever draws. */
  function files(d, art) {
    const m = manifest(d, art), t = { "jamm-mod.json": JSON.stringify(m, null, 2) + "\n" };
    if (d.kind === "fish") { t["hooks/create.gml"] = `// Starting values for the state machine\nfb_state = 0;\nfb_time = 0;\nfb_glow = 0;\nfb_hide = 0;\nfb_speed = jamm_swim_speed;\nimage_speed = ${art.frames > 1 ? "0.2" : "0"};\n`; t["hooks/step.gml"] = gmlStep(d); if (m.fish[0].hooks.draw) t["hooks/draw.gml"] = gmlDraw; }
    if (d.kind === "boat") { t["hooks/create.gml"] = gmlBoat(d); t["hooks/step.gml"] = gmlDeck(d); }
    if (d.kind === "hat" && gmlHat(d)) t["hooks/effect.gml"] = gmlHat(d);
    t["design.json"] = JSON.stringify(d) + "\n";
    t["README.txt"] = `${m.name}\n\nMade with the JAMM Workshop: https://varialbe.xyz/jamm/\n\n1. Open JAMM and press "Add mods".\n2. Choose this ZIP file.\n3. Switch the mod on and press "Play".\n`;
    return { manifest: m, texts: t };
  }
  return { fresh, valid, brain, needsNight, files, clean, copy };
};
