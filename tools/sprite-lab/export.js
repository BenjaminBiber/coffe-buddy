// Exportiert Spritesheets aus dem Rig nach art/claude/.
//   node export.js            -> Standard-Charakter: <anim>.png (1x), <anim>@5x.png, gallery@3x.png, parts@3x.png
//   node export.js rezept.json -> dasselbe für ein Rezept aus dem Konfigurator
const fs = require("fs"), path = require("path");
const { PNG } = require("pngjs");
const R = require("./rig.js");
const N = R.SIZE, BG = [138, 160, 196];
const out = path.resolve(__dirname, "..", "..", "art", "claude");
const recipe = process.argv[2] ? JSON.parse(fs.readFileSync(process.argv[2], "utf8")) : R.DEFAULT;

function sheet(file, frames, scale = 1, bg = null, cols = frames.length) {
  const rows = Math.ceil(frames.length / cols), w = cols * N * scale, h = rows * N * scale, png = new PNG({ width: w, height: h });
  if (bg) for (let p = 0; p < w * h; p++) png.data.set([...bg, 255], p * 4);
  frames.forEach((data, i) => {
    const ox = (i % cols) * N * scale, oy = Math.floor(i / cols) * N * scale;
    for (let y = 0; y < N * scale; y++) for (let x = 0; x < N * scale; x++) {
      const s = (((y / scale) | 0) * N + ((x / scale) | 0)) * 4; if (!data[s + 3]) continue;
      png.data.set([data[s], data[s + 1], data[s + 2], 255], ((oy + y) * w + ox + x) * 4);
    }
  });
  fs.mkdirSync(path.dirname(file), { recursive: true }); fs.writeFileSync(file, PNG.sync.write(png));
}
const frames = (r, a) => [...Array(R.ANIMS[a].n)].map((_, i) => R.renderFrame(r, a, i));
for (const a of Object.keys(R.ANIMS)) { sheet(path.join(out, `${a}.png`), frames(recipe, a)); sheet(path.join(out, `${a}@5x.png`), frames(recipe, a), 5, BG); }

// Galerie: jede Option einmal
const D = R.DEFAULT, v = (o, c) => ({ ...D, ...o, colors: { ...D.colors, ...(c || {}) } });
const hairs = Object.keys(R.HAIRSTYLES).map(h => R.renderFrame(v({ hair: h }), "idle", 0));
sheet(path.join(out, "hair@3x.png"), hairs, 3, BG, 7);
const mix = [
  v({ hat: "beanie" }), v({ hat: "pompom", hair: "long" }, { hair: "#ecc66a", accent: "#c8504a" }), v({ hat: "cap", hair: "short" }), v({ hat: "headphones", hair: "short" }, { hair: "#2e2a33" }),
  v({ beard: "stubble", hair: "short" }), v({ beard: "mustache", hair: "sidepart" }), v({ beard: "goatee", hair: "quiff" }), v({ beard: "full", hair: "buzz" }, { hair: "#b9482e" }),
  v({ glasses: "round", hair: "bob" }, { hair: "#e8804a" }), v({ glasses: "square", hair: "curly" }), v({ glasses: "sun", hair: "afro" }, { skin: "#84523a", hair: "#2e2a33" }),
  v({ top: "hoodie" }, { top: "#8a8a96" }), v({ top: "tshirt", pants: "shorts" }, { top: "#c8504a" }), v({ top: "shirt" }, { top: "#ece6dc", pants: "#2e2c36" }),
  v({ top: "striped" }, { top: "#ece6dc", accent: "#c8504a" }), v({ top: "cardigan" }, { top: "#4c9a5c", accent: "#ece6dc" }),
  v({ item: "water", hair: "bun" }, { hair: "#8a5a3a" }), v({ item: "cigarette", hair: "ponytail" }), v({ item: "lunch", hair: "sides" }, { hair: "#9a9aa6" }), v({ item: "none", hair: "none" }, { skin: "#d4915f" }),
];
sheet(path.join(out, "mix@3x.png"), mix.map(r => R.renderFrame(r, "idle", 0)), 3, BG, 7);
// Zubehör: jede Kopfbedeckung, Brille, Hals- und Gesichts-Option einmal
const acc = [...Object.keys(R.HATS).filter(k => k !== "none").map(k => v({ hat: k }, k === "santa" ? { accent: "#c8504a" } : k === "tophat" ? { accent: "#3c3844" } : {})),
  ...["monocle", "patch"].map(k => v({ glasses: k, hair: "short" })), ...Object.keys(R.NECK).filter(k => k !== "none").map(k => v({ neck: k, item: "none" }, { accent: "#c8504a" })),
  ...Object.keys(R.EXTRAS).filter(k => k !== "none").map(k => v({ extra: k, hair: "short" }))];
sheet(path.join(out, "zubehoer@3x.png"), acc.map(r => R.renderFrame(r, "idle", 0)), 3, BG, 8);
sheet(path.join(out, "zylinder-freuen@4x.png"), frames(v({ hat: "tophat", glasses: "monocle", neck: "bowtie" }, { accent: "#3c3844" }), "happy"), 4, BG);
// "use"-Animation für jeden Gegenstand
for (const it of ["water", "cigarette", "lunch"]) sheet(path.join(out, `use-${it}@4x.png`), frames(v({ item: it }), "use"), 4, BG);
console.log("export ok ->", out);
