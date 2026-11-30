// Coffee Buddy – Sprite-Generator v2 (Stil der Referenzbilder, 72x72, Anzeige 2x = 144 px).
// Läuft im Browser (window.Sprites, braucht parts.js davor) und in Node (require('./sprites.js')).
// Posen liegen als Text-Raster in parts/*.txt (ein Zeichen = ein Pixel) und werden per
// `node build-parts.js` nach parts.js gebündelt. Jedes Zeichen steht für eine Schlüsselfarbe;
// die Schlüsselfarben werden zur Laufzeit per Palette-Swap umgefärbt.
(function (root) {
  "use strict";
  const PARTS = (typeof module !== "undefined" && module.exports) ? require("./parts.js") : root.PARTS;
  const SIZE = 72;
  const GROUND = 69;        // unterste Pixelreihe der Schuhe

  // ---------- Palette (aus den Referenzbildern abgeleitet) ----------
  const PAL = {
    W: "#ffffff",
    s1: "#fde4c0", s2: "#fccc8c", s3: "#f6ae74", s4: "#e08654", s5: "#5e2a22",
    h1: "#86493a", h2: "#663d31", h3: "#4c2b25", h4: "#38211f", h5: "#1e1317",
    t1: "#4a84b6", t2: "#3c74a4", t3: "#2d5886", t4: "#18234a",
    p1: "#62a6ba", p2: "#3e6a8c", p3: "#1e2d50",
    f1: "#335a86", f2: "#151e3e",
    u1: "#fffbef", u2: "#e4dbd4", u3: "#b0a5aa", u4: "#4a3a3e", c: "#54342c",
    e: "#1c1418", m: "#8c3b2e", bl: "#f59a78",
  };
  const CHAR_KEY = {
    a: "s1", b: "s2", c: "s3", d: "s4", D: "s5",
    1: "h1", 2: "h2", 3: "h3", 4: "h4", 5: "h5",
    T: "t1", U: "t2", V: "t3", X: "t4",
    P: "p1", Q: "p2", R: "p3", F: "f1", G: "f2",
    u: "u1", v: "u2", x: "u3", y: "u4", k: "c",
    e: "e", m: "m", "+": "bl", w: "W",
  };
  const RAMPS = {
    skin: ["s1", "s2", "s3", "s4", "s5"], hair: ["h1", "h2", "h3", "h4", "h5"], top: ["t1", "t2", "t3", "t4"],
    pants: ["p1", "p2", "p3"], shoes: ["f1", "f2"], mug: ["u1", "u2", "u3", "u4", "c"], face: ["e", "m", "bl"],
  };
  // Ebenen = Materialgruppen (für Export und Palette-Swap)
  const LAYER_OF = {};
  for (const [layer, keys] of Object.entries({ skin: RAMPS.skin, hair: RAMPS.hair, top: RAMPS.top, legs: [...RAMPS.pants, ...RAMPS.shoes], item: RAMPS.mug, face: RAMPS.face }))
    keys.forEach(k => (LAYER_OF[k] = layer));

  const PRESETS = {
    skin: [
      ["#fde4c0", "#fccc8c", "#f6ae74", "#e08654", "#5e2a22"], ["#fff1e2", "#fde0c2", "#f6c49e", "#e0a07c", "#6e3428"],
      ["#f4cc9e", "#e2a670", "#c98850", "#a8643a", "#4e2618"], ["#d8a074", "#bc7e52", "#9c603a", "#7a452a", "#3a1e12"],
      ["#ac744c", "#8c5836", "#6e4228", "#52301c", "#26140c"],
    ],
    hair: [
      ["#86493a", "#663d31", "#4c2b25", "#38211f", "#1e1317"], ["#f2c868", "#dca848", "#b88234", "#865a24", "#3a2414"],
      ["#4e4654", "#3a3440", "#2c2632", "#1e1a22", "#100c12"], ["#e8844a", "#c86432", "#a04a26", "#70301a", "#2e140e"],
      ["#e2dee6", "#bcb6c4", "#948ea0", "#666070", "#2a2630"], ["#f496b2", "#d87494", "#b05674", "#7c3a52", "#341a26"],
      ["#7ea8e8", "#5c86cc", "#4466a8", "#2e4678", "#141e38"], ["#b05a44", "#8c4234", "#6a3028", "#481e1c", "#20100e"],
    ],
    top: [
      ["#4a84b6", "#3c74a4", "#2d5886", "#18234a"], ["#d65e56", "#bc4a46", "#943638", "#401418"],
      ["#5aa866", "#4a9056", "#387444", "#14321e"], ["#ecbc4a", "#d4a23c", "#ac7e2c", "#4c3410"],
      ["#9670c4", "#7e5aaa", "#64448c", "#2a1a42"], ["#9a9aa6", "#828290", "#686876", "#26262e"],
      ["#ea84a2", "#d06a8a", "#ac5070", "#4c1e30"], ["#46424e", "#38343e", "#2a2630", "#100e14"],
      ["#4ab0a6", "#3a968e", "#2c7670", "#10302e"], ["#f0904e", "#d8763a", "#b05a2c", "#4e2410"],
    ],
    pants: [
      ["#62a6ba", "#3e6a8c", "#1e2d50"], ["#666c86", "#4a5068", "#1c2030"],
      ["#ccac7c", "#a2865a", "#4a3a24"], ["#54505c", "#3a3640", "#141218"],
    ],
    shoes: [["#335a86", "#151e3e"], ["#86533a", "#3a2014"], ["#ece8e4", "#6a6670"], ["#3e3a44", "#121016"]],
  };

  // ---------- Posen aus den Text-Rastern ----------
  const POSES = {};
  for (const [name, rows] of Object.entries(PARTS)) {
    const h = rows.length, w = Math.max(...rows.map(r => r.length));
    const isLeg = ch => "PQRFG".includes(ch);
    // Taille = erste Zeile, die überwiegend Hose ist
    let waist = h;
    for (let y = 0; y < h; y++) { const cs = [...rows[y]].filter(c => c !== "."); if (cs.length && cs.filter(c => "PQR".includes(c)).length / cs.length > 0.5) { waist = y; break; } }
    // Anker: linke Kante der Hose in der Taillenzeile, unterste Zeile = Boden
    const ax = waist < h ? rows[waist].search(/[PQR]/) : 0;
    // Hosen-Breite für prozedurale Beine
    let px1 = ax; for (let x = ax; x < w; x++) if ("PQR".includes(rows[waist]?.[x])) px1 = x;
    // Tasse: oberste Kante (für Dampf-Partikel)
    let mug = null;
    rows.forEach((r, y) => [...r].forEach((ch, x) => { if (!mug && "uvxk".includes(ch)) mug = [x, y]; }));
    POSES[name] = { rows, w, h, waist, ax, legW: px1 - ax + 1, mug, isLeg };
  }

  // ---------- Animationen ----------
  // bob: Oberkörper 1 px tiefer · legs: prozedurale Beine [fdx, flift, bdx, blift] statt der gezeichneten
  const ANIMS = {
    idle: { fps: 5, loop: true, frames: [
      { pose: "ben-hold", bob: 0 }, { pose: "ben-hold", bob: 0 }, { pose: "ben-hold", bob: 1 }, { pose: "ben-hold", bob: 1 },
    ]},
    walk: { fps: 10, loop: true, frames: [
      { pose: "ben-hold", bob: 1, legs: [-2, 0, 2, 0] },
      { pose: "ben-hold", bob: 0, legs: [-1, 0, 1, 2] },
      { pose: "ben-hold", bob: 0, legs: [0, 1, 0, 0] },
      { pose: "ben-hold", bob: 1, legs: [2, 0, -2, 0] },
      { pose: "ben-hold", bob: 0, legs: [1, 2, -1, 0] },
      { pose: "ben-hold", bob: 0, legs: [0, 0, 0, 1] },
    ]},
    sip: { fps: 6, loop: false, frames: [
      { pose: "ben-hold", bob: 0 }, { pose: "ben-hold", bob: 1 },
      { pose: "ben-sip", bob: 0 }, { pose: "ben-sip", bob: 0, face: "closed" }, { pose: "ben-sip", bob: 0 },
      { pose: "ben-hold", bob: 1 }, { pose: "ben-hold", bob: 0 },
    ]},
  };

  // ---------- Zeichnen ----------
  function blank() { return new Array(SIZE * SIZE).fill(null); }
  function put(K, x, y, k) { if (x >= 0 && y >= 0 && x < SIZE && y < SIZE) K[y * SIZE + x] = k; }
  function rect(K, x0, y0, x1, y1, k) { for (let y = y0; y <= y1; y++) for (let x = x0; x <= x1; x++) put(K, x, y, k); }

  // Platzierung: Hosen-Anker landet bei x=30, unterste Zeile auf GROUND
  function origin(P) { return [30 - P.ax, GROUND - (P.h - 1)]; }

  function drawLegs(K, P, f) {
    const [ox, oy] = origin(P);
    const top = oy + P.waist, bottom = GROUND;
    const legW = Math.max(5, Math.floor(P.legW / 2));
    const shoeH = 5, legBot = bottom - shoeH;
    const [fdx, fl, bdx, bl] = f.legs;
    const leg = (x, lift, back) => {
      const y1 = legBot - lift;
      rect(K, x, top + 2, x + legW - 1, y1, back ? "p2" : "p1");
      if (!back) rect(K, x + legW - 2, top + 2, x + legW - 2, y1, "p2");
      rect(K, x, top + 2, x, y1, "p3"); rect(K, x + legW - 1, top + 2, x + legW - 1, y1, "p3");
      // Schuh: Spitze nach links
      const sy = y1 + 1;
      rect(K, x - 2, sy, x + legW - 1, sy + shoeH - 1, back ? "f2" : "f1");
      rect(K, x - 1, sy + 1, x + legW - 2, sy + shoeH - 2, "f1");
      if (back) rect(K, x - 1, sy + 1, x + legW - 2, sy + shoeH - 2, "f2");
      rect(K, x - 2, sy, x + legW - 1, sy, "f2"); rect(K, x - 2, sy + shoeH - 1, x + legW - 1, sy + shoeH - 1, "f2");
      rect(K, x - 2, sy, x - 2, sy + shoeH - 1, "f2"); rect(K, x + legW - 1, sy, x + legW - 1, sy + shoeH - 1, "f2");
    };
    const lx = ox + P.ax;
    leg(lx + P.legW - legW + bdx, bl, true);   // hinteres Bein
    leg(lx + fdx, fl, false);                  // vorderes Bein
    // Hüfte/Gesäß (Hosenbund) über beiden Beinen
    rect(K, lx, top, lx + P.legW - 1, top + 2, "p2"); rect(K, lx + 1, top, lx + legW, top + 1, "p1");
    rect(K, lx, top, lx, top + 2, "p3"); rect(K, lx + P.legW - 1, top, lx + P.legW - 1, top + 2, "p3");
  }

  function drawPose(K, f, recipe) {
    const P = POSES[f.pose]; const [ox, oy] = origin(P);
    const blink = recipe.forceBlink || f.face === "closed";
    const hip = P.waist + 3;                         // bis hier bewegt sich nichts beim Laufen
    const split = P.ax + Math.floor(P.legW / 2);     // links davon vorderes, rechts hinteres Bein
    // Laufen: Original-Beine aus der Referenz in zwei Hälften verschieben (erst hinten, dann vorn)
    if (f.legs) {
      const [fdx, fl, bdx, bl] = f.legs;
      for (const back of [true, false]) P.rows.forEach((row, y) => {
        if (y < P.waist) return;
        [...row].forEach((ch, x) => {
          if (!P.isLeg(ch) || (x >= split) !== back) return;
          const moving = y >= hip;
          const dx = moving ? (back ? bdx : fdx) : 0, dy = moving ? -(back ? bl : fl) : 0;
          put(K, ox + x + dx, oy + y + dy, back && moving ? (ch === "P" ? "p2" : ch === "F" ? "f2" : CHAR_KEY[ch]) : CHAR_KEY[ch]);
        });
      });
    }
    P.rows.forEach((row, y) => {
      const upper = y < P.waist;
      [...row].forEach((ch, x) => {
        if (f.legs && !upper && P.isLeg(ch)) return;
        let key = CHAR_KEY[ch]; if (!key) return;
        // Blinzeln: von jedem Auge bleibt nur die unterste Reihe
        if (blink && ch === "e" && P.rows[y + 1]?.[x] === "e") key = "s2";
        put(K, ox + x, oy + y + (upper || !P.isLeg(ch) ? f.bob || 0 : 0), key);
      });
    });
    // beim Bob entsteht unter dem Oberkörper eine Lücke zur Hose: auffüllen
    if (f.bob && !f.legs) [...P.rows[P.waist] || ""].forEach((ch, x) => { const k = CHAR_KEY[ch]; if (k && !K[(oy + P.waist) * SIZE + ox + x]) put(K, ox + x, oy + P.waist, k); });
  }

  function grow(K, k) {
    const add = [];
    for (let p = 0; p < K.length; p++) {
      if (K[p]) continue;
      const x = p % SIZE, y = (p / SIZE) | 0;
      for (let dy = -1; dy <= 1; dy++) for (let dx = -1; dx <= 1; dx++) {
        const nx = x + dx, ny = y + dy;
        if ((dx || dy) && nx >= 0 && ny >= 0 && nx < SIZE && ny < SIZE && K[ny * SIZE + nx]) { add.push(p); dy = dx = 2; }
      }
    }
    add.forEach(p => (K[p] = k));
  }

  function frameDef(anim, i) { const a = ANIMS[anim]; return a.frames[i % a.frames.length]; }

  function renderKeys(recipe, anim, i, opts = {}) {
    const K = blank(); drawPose(K, frameDef(anim, i), recipe);
    // 1-px-Lücken zwischen den Beinen schließen (sonst zieht der Sticker-Rand einen weißen Schlitz hinein)
    for (let y = 45; y < SIZE; y++) for (let x = 1; x < SIZE - 1; x++) {
      const p = y * SIZE + x;
      if (!K[p] && K[p - 1] && K[p + 1] && LAYER_OF[K[p - 1]] === "legs" && LAYER_OF[K[p + 1]] === "legs") K[p] = "p3";
    }
    if (opts.sticker !== false && opts.outline !== false) grow(K, "W");
    return K;
  }

  function swapMap(colors = {}) {
    const map = Object.assign({}, PAL);
    for (const ramp of ["skin", "hair", "top", "pants", "shoes"]) {
      const preset = PRESETS[ramp][colors[ramp] || 0];
      RAMPS[ramp].forEach((k, i) => (map[k] = preset[i]));
    }
    return map;
  }
  const hexToRgb = h => { const n = parseInt(h.slice(1), 16); return [(n >> 16) & 255, (n >> 8) & 255, n & 255]; };
  function toRGBA(K, map) {
    const data = new Uint8ClampedArray(SIZE * SIZE * 4);
    K.forEach((k, p) => { if (k) data.set([...hexToRgb(map[k]), 255], p * 4); });
    return data;
  }
  function renderFrame(recipe, anim, i, opts = {}) { return toRGBA(renderKeys(recipe, anim, i, opts), swapMap(recipe.colors)); }
  function renderLayerKeyed(recipe, anim, i, layer) {
    const K = renderKeys(recipe, anim, i, { sticker: false }).map(k => (k && LAYER_OF[k] === layer ? k : null));
    return toRGBA(K, PAL);
  }
  function mugAnchor(anim, i) {
    const f = frameDef(anim, i), P = POSES[f.pose]; if (!P.mug) return null;
    const [ox, oy] = origin(P); return [ox + P.mug[0] + 1, oy + P.mug[1] - 1 + (f.bob || 0)];
  }

  const api = { SIZE, PAL, CHAR_KEY, RAMPS, PRESETS, ANIMS, POSES, LAYERS: ["legs", "skin", "top", "face", "hair", "item"],
                HAIRSTYLES: ["messy"], frameDef, renderFrame, renderLayerKeyed, swapMap, mugAnchor };
  if (typeof module !== "undefined" && module.exports) module.exports = api; else root.Sprites = api;
})(this);
