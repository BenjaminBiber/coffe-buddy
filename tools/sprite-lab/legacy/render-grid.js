// Rendert ein Text-Raster aus parts/ als 8x-PNG (zum Prüfen von Hand-Korrekturen).
// node render-grid.js parts/ben-hold.txt [weitere ...]  -> parts/_preview/<name>@8x.png
const fs = require("fs"), path = require("path");
const { PNG } = require("pngjs");
const S = require("./sprites.js");
for (const file of process.argv.slice(2)) {
  const rows = fs.readFileSync(file, "utf8").replace(/\r/g, "").split("\n").filter(r => r.length);
  const h = rows.length, w = Math.max(...rows.map(r => r.length)), sc = 8, pad = 2;
  const png = new PNG({ width: (w + pad * 2) * sc, height: (h + pad * 2) * sc });
  for (let p = 0; p < png.width * png.height; p++) png.data.set([138, 160, 196, 255], p * 4);
  rows.forEach((r, y) => [...r].forEach((ch, x) => {
    const key = S.CHAR_KEY[ch]; if (!key) { if (ch !== ".") console.warn(`unbekanntes Zeichen '${ch}' bei ${x},${y}`); return; }
    const n = parseInt(S.PAL[key].slice(1), 16), rgb = [(n >> 16) & 255, (n >> 8) & 255, n & 255, 255];
    for (let yy = 0; yy < sc; yy++) for (let xx = 0; xx < sc; xx++) png.data.set(rgb, (((y + pad) * sc + yy) * png.width + (x + pad) * sc + xx) * 4);
  }));
  const out = path.join(path.dirname(file), "_preview", path.basename(file, ".txt") + "@8x.png");
  fs.mkdirSync(path.dirname(out), { recursive: true });
  fs.writeFileSync(out, PNG.sync.write(png));
  console.log(out);
}
