// Exportiert Claudes Sprites (v2, 72x72) nach art/claude/:
//   preview/<anim>.png          fertig (Default-Farben + weißer Sticker-Rand), 1x
//   preview/<anim>@6x.png       vergrößert zum Ansehen
//   preview/colors@4x.png       Palette-Swap-Beispiele
//   layers/<ebene>/<anim>.png   einzelne Materialebenen in Schlüsselfarben – das App-Format
//   anims.json, palette.json
const fs = require("fs"), path = require("path");
const { PNG } = require("pngjs");
const S = require("./sprites.js");
const N = S.SIZE;
const out = path.resolve(__dirname, "..", "..", "art", "claude");

function writeSheet(file, frames, scale = 1, gap = 0, bg = null) {
  const w = frames.length * (N * scale + gap) - gap, h = N * scale;
  const png = new PNG({ width: w, height: h });
  if (bg) for (let p = 0; p < w * h; p++) png.data.set([...bg, 255], p * 4);
  frames.forEach((data, i) => {
    for (let y = 0; y < h; y++) for (let x = 0; x < N * scale; x++) {
      const s = (((y / scale) | 0) * N + ((x / scale) | 0)) * 4;
      if (!data[s + 3]) continue;
      png.data.set([data[s], data[s + 1], data[s + 2], 255], (y * w + i * (N * scale + gap) + x) * 4);
    }
  });
  fs.mkdirSync(path.dirname(file), { recursive: true });
  fs.writeFileSync(file, PNG.sync.write(png));
}
const BG = [138, 160, 196];
const ben = { hair: "messy", item: "coffee", colors: {} };
for (const anim of Object.keys(S.ANIMS)) {
  const n = S.ANIMS[anim].frames.length;
  const frames = [...Array(n)].map((_, i) => S.renderFrame(ben, anim, i));
  writeSheet(path.join(out, "preview", `${anim}.png`), frames);
  writeSheet(path.join(out, "preview", `${anim}@6x.png`), frames, 6, 12, BG);
  for (const layer of S.LAYERS)
    writeSheet(path.join(out, "layers", layer, `${anim}.png`), [...Array(n)].map((_, i) => S.renderLayerKeyed(ben, anim, i, layer)));
}
const variants = [
  {}, { hair: 1, top: 1, skin: 1 }, { hair: 2, top: 2, skin: 3, pants: 1 }, { hair: 3, top: 4, pants: 2, shoes: 1 }, { hair: 4, top: 7, skin: 4, pants: 3 },
];
writeSheet(path.join(out, "preview", "colors@4x.png"), variants.map(c => S.renderFrame({ ...ben, colors: c }, "idle", 0)), 4, 16, BG);
const anims = {};
for (const [k, a] of Object.entries(S.ANIMS)) anims[k] = { fps: a.fps, loop: a.loop, frames: a.frames.map((f, i) => ({ ...f, steam: S.mugAnchor(k, i) })) };
fs.writeFileSync(path.join(out, "anims.json"), JSON.stringify({ size: N, displayScale: 2, anims }, null, 2));
fs.writeFileSync(path.join(out, "palette.json"), JSON.stringify({ keys: S.PAL, chars: S.CHAR_KEY, ramps: S.RAMPS, presets: S.PRESETS }, null, 2));
console.log("export ok ->", out);
