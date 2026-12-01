// Erzeugt Referenz-PNGs aus dem Rig für die Snapshot-Tests des C#-Ports (CoffeeBuddy.Avatar.Rig).
//   node export-fixtures.js -> tests/CoffeeBuddy.Avatar.Tests/Fixtures/<name>.png (1x, RGBA) + manifest.json
// manifest.json: [{ file, recipe, anim, frame, opts: { sticker, blink }, info: { item, mouth, puff } }]
const fs = require("fs"), path = require("path");
const { PNG } = require("pngjs");
const R = require("./rig.js");
const N = R.SIZE;
const out = path.resolve(__dirname, "..", "..", "tests", "CoffeeBuddy.Avatar.Tests", "Fixtures");

const D = R.DEFAULT, v = (o, c) => ({ ...D, ...o, colors: { ...D.colors, ...(c || {}) } });
const entries = [];
function add(group, recipe, anim, frame, opts) {
  opts = { sticker: true, blink: false, ...(opts || {}) };
  const info = {}, file = `${group}-${anim}-${frame}.png`;
  const data = R.renderFrame(opts.blink ? { ...recipe, blink: true } : recipe, anim, frame, { sticker: opts.sticker, info });
  const png = new PNG({ width: N, height: N });
  png.data.set(data);
  fs.writeFileSync(path.join(out, file), PNG.sync.write(png));
  entries.push({ file, recipe, anim, frame, opts, info: { item: info.item || null, mouth: info.mouth, puff: info.puff } });
}

fs.rmSync(out, { recursive: true, force: true });
fs.mkdirSync(out, { recursive: true });

// Standard-Rezept: alle Animationen × alle Frames × alle Gegenstände
for (const item of Object.keys(R.ITEMS))
  for (const a of Object.keys(R.ANIMS)) for (let i = 0; i < R.ANIMS[a].n; i++) add(`default-${item}`, v({ item }), a, i);

// je Option eine Variante (idle, Frame 0)
const options = { hair: R.HAIRSTYLES, beard: R.BEARDS, glasses: R.GLASSES, hat: R.HATS, neck: R.NECK, extra: R.EXTRAS, top: R.TOPS, pants: R.PANTS_STYLES, legs: R.LEGWEAR };
for (const [prop, cat] of Object.entries(options)) for (const k of Object.keys(cat)) add(`${prop}-${k}`, v({ [prop]: k }), "idle", 0);

// die Mischungen aus export.js (Galerie mix@3x.png und zubehoer@3x.png)
const mix = [
  v({ hat: "beanie" }), v({ hat: "pompom", hair: "long" }, { hair: "#ecc66a", accent: "#c8504a" }), v({ hat: "cap", hair: "short" }), v({ hat: "headphones", hair: "short" }, { hair: "#2e2a33" }),
  v({ beard: "stubble", hair: "short" }), v({ beard: "mustache", hair: "sidepart" }), v({ beard: "goatee", hair: "quiff" }), v({ beard: "full", hair: "buzz" }, { hair: "#b9482e" }),
  v({ glasses: "round", hair: "bob" }, { hair: "#e8804a" }), v({ glasses: "square", hair: "curly" }), v({ glasses: "sun", hair: "afro" }, { skin: "#84523a", hair: "#2e2a33" }),
  v({ top: "hoodie" }, { top: "#8a8a96" }), v({ top: "tshirt", pants: "shorts" }, { top: "#c8504a" }), v({ top: "shirt" }, { top: "#ece6dc", pants: "#2e2c36" }),
  v({ top: "striped" }, { top: "#ece6dc", accent: "#c8504a" }), v({ top: "cardigan" }, { top: "#4c9a5c", accent: "#ece6dc" }),
  v({ item: "water", hair: "bun" }, { hair: "#8a5a3a" }), v({ item: "cigarette", hair: "ponytail" }), v({ item: "lunch", hair: "sides" }, { hair: "#9a9aa6" }), v({ item: "none", hair: "none" }, { skin: "#d4915f" }),
];
mix.forEach((r, n) => add(`mix${String(n).padStart(2, "0")}`, r, "idle", 0));
const acc = [...Object.keys(R.HATS).filter(k => k !== "none").map(k => v({ hat: k }, k === "santa" ? { accent: "#c8504a" } : k === "tophat" ? { accent: "#3c3844" } : {})),
  ...["monocle", "patch"].map(k => v({ glasses: k, hair: "short" })), ...Object.keys(R.NECK).filter(k => k !== "none").map(k => v({ neck: k, item: "none" }, { accent: "#c8504a" })),
  ...Object.keys(R.EXTRAS).filter(k => k !== "none").map(k => v({ extra: k, hair: "short" }))];
acc.forEach((r, n) => add(`acc${String(n).padStart(2, "0")}`, r, "idle", 0));
// Rasterfrisuren mit jeder Kopfbedeckung (Kappen, Schnittkante, Krone/Kochmütze im Haar, Haargummi in Akzentfarbe)
for (const hair of ["long", "wavy", "braid", "pigtails"]) for (const hat of Object.keys(R.HATS).filter(k => k !== "none"))
  add(`hathair-${hair}-${hat}`, v({ hair, hat }, { accent: "#c8504a" }), "idle", 0);
const tophat = v({ hat: "tophat", glasses: "monocle", neck: "bowtie" }, { accent: "#3c3844" });
for (let i = 0; i < R.ANIMS.happy.n; i++) add("tophat", tophat, "happy", i);
// bewegte Varianten: Kleidung/Haare, die mit Armen, Beinen und Wippen mitlaufen
const moving = { tshirt: v({ top: "tshirt", pants: "shorts", hair: "long" }, { top: "#c8504a" }), striped: v({ top: "striped", hat: "santa", hair: "ponytail" }, { top: "#ece6dc", accent: "#c8504a" }),
  hoodie: v({ top: "hoodie", beard: "full", glasses: "sun", item: "cigarette" }, { top: "#8a8a96" }),
  dress: v({ top: "dress", hair: "long", item: "none" }, { top: "#8662b8" }), skirt: v({ pants: "skirt", top: "blazer", hair: "ponytail" }, { pants: "#3e5a8c", accent: "#ece6dc" }),
  apron: v({ top: "apron", hair: "bun" }, { accent: "#7a5a40" }), overalls: v({ top: "overalls", item: "water" }, { top: "#ece6dc", pants: "#3e5a8c" }),
  gown: v({ top: "gown", neck: "diamonds", hat: "crown", hair: "long" }, { top: "#e07a9a", accent: "#ece6dc" }),
  flannel: v({ top: "flannel", pants: "lederhose", legs: "kneesocks", beard: "full" }, { top: "#c8504a", accent: "#2e2a33", pants: "#7a5a40" }),
  croptop: v({ top: "croptop", pants: "dolphin", legs: "thighhighs", hat: "catears", hair: "ponytail", item: "none" }, { top: "#e07a9a", pants: "#2e2c36", accent: "#ece6dc" }),
  baggy: v({ top: "polo", pants: "baggy", legs: "furboots", item: "water" }, { top: "#4c9a5c", accent: "#ece6dc", shoes: "#7a5a40" }),
  panther: v({ top: "panther", item: "coffee" }), cow: v({ top: "cow", hair: "long", item: "none" }),
  skirtboots: v({ pants: "skirt", legs: "furboots", top: "croptop", hair: "bun", item: "none" }, { shoes: "#ece8e4", pants: "#3c3844", top: "#3c3844" }) };
for (const [name, r] of Object.entries(moving)) for (const a of ["walk", "happy", "sad"]) for (let i = 0; i < R.ANIMS[a].n; i++) add(`moving-${name}`, r, a, i);

// Blinzeln und ohne Sticker-Rand
add("blink", v({}), "idle", 0, { blink: true });
add("blink-walk", v({}), "walk", 3, { blink: true });
add("nosticker", v({}), "idle", 0, { sticker: false });
add("nosticker-use", v({ hat: "crown" }), "use", 4, { sticker: false });

fs.writeFileSync(path.join(out, "manifest.json"), "[\n" + entries.map(e => JSON.stringify(e)).join(",\n") + "\n]\n");
console.log(`fixtures ok -> ${out} (${entries.length} frames)`);
