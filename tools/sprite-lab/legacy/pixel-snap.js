// pixel-snap: macht aus einem KI-"Pixel-Art"-Bild echte Pixel-Art auf unserer Palette.
//   1. erkennt die Größe eines Kunst-Pixels (z. B. 15 Bildpixel) und den Raster-Versatz
//   2. nimmt pro Rasterzelle die häufigste Farbe (robust gegen Kantenmatsch)
//   3. entfernt den Hintergrund (Flutfüllung von den Rändern aus)
//   4. quantisiert jede Farbe auf die nächstliegende Farbe aus art/claude/palette.json bzw. sprites.js
// Aufruf: node pixel-snap.js <bild> [--px 15] [--out art/chatgpt/snapped] [--no-quantize]
const fs = require("fs"), path = require("path");
const sharp = require("sharp");
const { PNG } = require("pngjs");
const S = require("./sprites.js");

const args = process.argv.slice(2);
const input = args.find(a => !a.startsWith("--") && !/^\d+$/.test(a));
const opt = (n, d) => { const i = args.indexOf("--" + n); return i >= 0 ? args[i + 1] : d; };
if (!input) { console.error("Aufruf: node pixel-snap.js <bild> [--px N] [--out ordner] [--no-quantize]"); process.exit(1); }
const outDir = path.resolve(opt("out", path.resolve(__dirname, "..", "..", "art", "chatgpt", "snapped")));
const quantize = !args.includes("--no-quantize");

const hex = h => { const n = parseInt(h.slice(1), 16); return [(n >> 16) & 255, (n >> 8) & 255, n & 255]; };
const PALETTE = [...new Set(Object.values(S.PAL))].map(hex);
const dist = (a, b) => { const dr = a[0] - b[0], dg = a[1] - b[1], db = a[2] - b[2]; return 2 * dr * dr + 4 * dg * dg + 3 * db * db; };
const nearest = c => PALETTE.reduce((best, p) => (dist(c, p) < dist(c, best) ? p : best), PALETTE[0]);

(async () => {
  const { data, info } = await sharp(input).ensureAlpha().raw().toBuffer({ resolveWithObject: true });
  const W = info.width, H = info.height;
  const at = (x, y) => { const i = (y * W + x) * 4; return [data[i], data[i + 1], data[i + 2], data[i + 3]]; };
  const same = (a, b) => Math.abs(a[0] - b[0]) + Math.abs(a[1] - b[1]) + Math.abs(a[2] - b[2]) < 24;

  // 1) Pixelgröße: Häufigkeit der Abstände zwischen Farbwechseln (horizontal + vertikal)
  let px = parseInt(opt("px", "0"), 10);
  if (!px) {
    const hist = new Array(80).fill(0);
    const scan = (len, get) => { let run = 1; for (let i = 1; i < len; i++) { if (same(get(i), get(i - 1))) run++; else { if (run < 80) hist[run]++; run = 1; } } };
    for (let y = 0; y < H; y += 3) scan(W, x => at(x, y));
    for (let x = 0; x < W; x += 3) scan(H, y => at(x, y));
    // Bewertung: Kandidat k bekommt die Läufe, die ganzzahlige Vielfache von k sind (±1)
    let bestK = 0, bestScore = 0;
    const kMin = Math.max(3, Math.floor(Math.min(W, H) / 96)), kMax = Math.min(79, Math.ceil(Math.min(W, H) / 24));
    for (let k = kMin; k <= kMax; k++) {
      let s = 0;
      for (let r = 2; r < 80; r++) { const m = Math.round(r / k); if (m >= 1 && Math.abs(r - m * k) <= 1) s += hist[r] * (m <= 3 ? 1 : 0.5); }
      s *= Math.pow(k, 0.35);   // leichte Bevorzugung größerer k (sonst gewinnen Teiler)
      if (s > bestScore) { bestScore = s; bestK = k; }
    }
    px = bestK;
  }

  // 2) Feinsuche: Pixelgröße auch als Bruchzahl (KI-Bilder haben oft 15,3 px) + Raster-Versatz.
  //    Kosten = Farbunterschied zwischen Zellmitte und Punkten innerhalb derselben Zelle.
  const diff = (a, b) => Math.abs(a[0] - b[0]) + Math.abs(a[1] - b[1]) + Math.abs(a[2] - b[2]);
  const cost = (p, ox, oy) => {
    let err = 0, n = 0; const q = p * 0.3;
    for (let cy = oy; cy + p <= H; cy += p * 2) for (let cx = ox; cx + p <= W; cx += p * 2) {
      const mx = cx + p / 2, my = cy + p / 2, c = at(mx | 0, my | 0);
      err += diff(c, at((mx - q) | 0, (my - q) | 0)) + diff(c, at((mx + q) | 0, (my + q) | 0))
           + diff(c, at((mx + q) | 0, (my - q) | 0)) + diff(c, at((mx - q) | 0, (my + q) | 0));
      n++;
    }
    return err / Math.max(1, n);
  };
  let best = { px, ox: 0, oy: 0, err: Infinity };
  const fixed = !!parseInt(opt("px", "0"), 10);
  for (let p = fixed ? px : px - 1; p <= (fixed ? px : px + 1) + 1e-9; p += 0.05) {
    const step = Math.max(1, p / 6);
    for (let oy = 0; oy < p; oy += step) for (let ox = 0; ox < p; ox += step) {
      const e = cost(p, ox, oy); if (e < best.err) best = { px: p, ox, oy, err: e };
    }
  }
  px = best.px;
  const gw = Math.floor((W - best.ox) / px), gh = Math.floor((H - best.oy) / px);

  // 3) pro Zelle häufigste Farbe aus dem inneren Bereich
  const cells = [];
  for (let gy = 0; gy < gh; gy++) for (let gx = 0; gx < gw; gx++) {
    const counts = new Map(); const m = Math.max(1, px / 4);
    const x0 = Math.round(gx * px + best.ox + m), x1 = Math.round((gx + 1) * px + best.ox - m);
    const y0 = Math.round(gy * px + best.oy + m), y1 = Math.round((gy + 1) * px + best.oy - m);
    for (let y = y0; y < Math.max(y1, y0 + 1); y++) for (let x = x0; x < Math.max(x1, x0 + 1); x++) {
      const c = at(x, y); const k = (c[3] < 128) ? "t" : ((c[0] >> 3) << 10 | (c[1] >> 3) << 5 | (c[2] >> 3));
      counts.set(k, (counts.get(k) || 0) + 1);
    }
    let top = null, n = -1; for (const [k, v] of counts) if (v > n) { n = v; top = k; }
    cells.push(top === "t" ? null : [((top >> 10) & 31) << 3 | 4, ((top >> 5) & 31) << 3 | 4, (top & 31) << 3 | 4]);
  }

  // 4) Hintergrund per Flutfüllung von allen Rändern
  const bg = cells[0] || [255, 255, 255];
  const isBg = c => !c || (Math.abs(c[0] - bg[0]) + Math.abs(c[1] - bg[1]) + Math.abs(c[2] - bg[2]) < 18);
  const seen = new Uint8Array(gw * gh), stack = [];
  for (let x = 0; x < gw; x++) stack.push([x, 0], [x, gh - 1]);
  for (let y = 0; y < gh; y++) stack.push([0, y], [gw - 1, y]);
  while (stack.length) {
    const [x, y] = stack.pop(); if (x < 0 || y < 0 || x >= gw || y >= gh) continue;
    const i = y * gw + x; if (seen[i] || !isBg(cells[i])) continue;
    seen[i] = 1; cells[i] = null; stack.push([x + 1, y], [x - 1, y], [x, y + 1], [x, y - 1]);
  }

  // 5) quantisieren + schreiben (1x und 8x Vorschau)
  const write = (file, scale) => {
    const png = new PNG({ width: gw * scale, height: gh * scale });
    for (let y = 0; y < gh * scale; y++) for (let x = 0; x < gw * scale; x++) {
      const c = cells[((y / scale) | 0) * gw + ((x / scale) | 0)];
      const d = (y * gw * scale + x) * 4;
      if (!c) { if (scale > 1) png.data.set([138, 160, 196, 255], d); continue; }
      const q = quantize ? nearest(c) : c;
      png.data.set([q[0], q[1], q[2], 255], d);
    }
    fs.mkdirSync(path.dirname(file), { recursive: true });
    fs.writeFileSync(file, PNG.sync.write(png));
  };
  const base = path.join(outDir, path.basename(input).replace(/\.[^.]+$/, ""));
  write(base + ".png", 1);
  write(base + "@8x.png", 8);
  console.log(`${path.basename(input)}: ${W}x${H} -> Kunstpixel ${px.toFixed(2)}px, Versatz ${best.ox.toFixed(1)}/${best.oy.toFixed(1)}, Raster ${gw}x${gh} -> ${base}.png`);
})();
