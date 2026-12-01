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

// Neue Teile im Zusammenspiel: Frisuren × Kopfbedeckungen, Gesicht übereinander, Kleidung in Bewegung
const newHats = ["wizard", "viking", "beret", "halo"], newHair = ["spacebuns", "mohawk", "spiky", "mullet"];
for (const hair of [...newHair, "short", "long", "afro", "none"]) for (const hat of newHats) add(`newhat-${hair}-${hat}`, v({ hair, hat }, { accent: "#8662b8" }), "idle", 0);
for (const hair of newHair) for (const hat of ["beanie", "cap", "tophat", "crown", "chef", "party", "bow", "headphones", "catears", "santa"]) add(`newhair-${hair}-${hat}`, v({ hair, hat }, { accent: "#c8504a" }), "idle", 0);
const newFace = [
  v({ beard: "longbeard", glasses: "browline", hat: "wizard", neck: "tie" }, { hair: "#f4ead2", accent: "#5a7ed8" }), v({ beard: "longbeard", neck: "scarf", extra: "scar" }, { hair: "#b9482e" }),
  v({ beard: "handlebar", glasses: "monocle", hat: "tophat", extra: "mole" }, { accent: "#3c3844" }), v({ beard: "sideburns", glasses: "visor", hair: "mohawk", extra: "piercing" }, { accent: "#3aa39a" }),
  v({ beard: "chinstrap", glasses: "anaglyph", hair: "spiky", extra: "warpaint" }, { accent: "#c8504a" }), v({ glasses: "heart", hair: "spacebuns", extra: "blush", hat: "halo" }, { hair: "#e87a9a" }),
  v({ glasses: "heart", hair: "pigtails", extra: "freckles" }), v({ glasses: "visor", hat: "headphones", hair: "short", beard: "full" }, { accent: "#e07a9a" }),
  v({ glasses: "browline", hair: "mullet", beard: "stubble", extra: "earring" }), v({ glasses: "anaglyph", hat: "cap", hair: "buzz", extra: "plaster" }),
];
newFace.forEach((r, n) => add(`newface${String(n).padStart(2, "0")}`, r, "idle", 0));
const newMoving = {
  hawaii: v({ top: "hawaii", pants: "cargo", item: "cocktail", glasses: "sun" }, { top: "#3aa39a", accent: "#e8823c", pants: "#c4a674" }),
  jersey: v({ top: "jersey", pants: "flares", legs: "rainboots", item: "donut" }, { top: "#c8504a", accent: "#ece6dc", shoes: "#e2a83a" }),
  labcoat: v({ top: "labcoat", pants: "ripped", glasses: "round", item: "coffee", hair: "mullet" }, { top: "#ece6dc", accent: "#3c74a4", pants: "#3e5a8c" }),
  dino: v({ top: "dino", item: "pizza" }, { accent: "#e8823c" }), dinohat: v({ top: "dino", hat: "viking", item: "icecream", hair: "spacebuns" }, { accent: "#9a9aa6" }),
  tutu: v({ pants: "tutu", legs: "striped", top: "croptop", hair: "spacebuns", item: "icecream" }, { pants: "#e07a9a", accent: "#8662b8", top: "#ece6dc" }),
  fishnet: v({ pants: "skirt", legs: "fishnet", top: "blazer", neck: "bandana", hair: "bob" }, { pants: "#2e2c36", top: "#2e2c36", accent: "#c8504a" }),
  fishshorts: v({ pants: "dolphin", legs: "fishnet", top: "jersey", neck: "medal" }, { pants: "#2e2c36", accent: "#e9b949" }),
  skates: v({ legs: "rollerskates", pants: "shorts", top: "hawaii", neck: "lei", hat: "beret", item: "icecream" }, { accent: "#e07a9a", top: "#ece6dc" }),
  cape: v({ neck: "cape", beard: "longbeard", hat: "halo", top: "gown" }, { accent: "#c8504a", top: "#5a7ed8" }),
  capeskates: v({ neck: "cape", legs: "rollerskates", top: "tshirt", pants: "flares", hair: "mohawk" }, { accent: "#8662b8" }),
  boots: v({ legs: "rainboots", pants: "tutu", top: "labcoat", hair: "spiky", item: "none" }, { shoes: "#4c9a5c", pants: "#ece6dc" }),
  maid: v({ top: "maid", hair: "long", item: "tea", legs: "thighhighs" }, { top: "#2e2c36", accent: "#ece6dc" }),
  maidhat: v({ top: "maid", hair: "pigtails", hat: "catears", pants: "lederhose", neck: "bowtie", item: "coffee" }, { top: "#e07a9a", accent: "#2e2a33" }),
};
for (const [name, r] of Object.entries(newMoving)) for (const a of ["walk", "happy", "sad"]) for (let i = 0; i < R.ANIMS[a].n; i++) add(`newmoving-${name}`, r, a, i);
for (const a of ["backflip", "dance", "use"]) for (let i = 0; i < R.ANIMS[a].n; i++) { add(`newanim-capeskates`, newMoving.capeskates, a, i); add(`newanim-dino`, newMoving.dino, a, i); }

// Dritte Runde: neue Frisuren × Kopfbedeckungen, Gesichter übereinander, Kleidung/Schuhe/Gegenstände in Bewegung
const hats3 = ["bucket", "pirate", "flowers", "antlers", "propeller"], hair3 = ["bowl", "undercut", "curtains", "dreads", "topknot"];
for (const hair of [...hair3, "messy", "long", "pigtails", "afro", "none"]) for (const hat of hats3) add(`hat3-${hair}-${hat}`, v({ hair, hat }, { accent: "#4c9a5c" }), "idle", 0);
// Haarreif, Blumenkranz und Heiligenschein folgen der Haarkontur jeder Frisur
for (const hair of Object.keys(R.HAIRSTYLES)) for (const hat of ["flowers", "antlers", "halo"]) add(`contour-${hair}-${hat}`, v({ hair, hat, item: "none" }, { accent: "#c8504a" }), "idle", 0);
// Brillenbügel verschwinden unter der Kopfhörer-Muschel
for (const glasses of Object.keys(R.GLASSES).filter(k => k !== "none")) add(`phones-${glasses}`, v({ glasses, hat: "headphones", extra: "earring", item: "none" }), "idle", 0);
for (const hair of hair3) for (const hat of ["beanie", "cap", "crown", "party", "bow", "headphones", "catears", "halo", "viking", "santa"]) add(`hair3-${hair}-${hat}`, v({ hair, hat }, { accent: "#c8504a" }), "idle", 0);
const face3 = [
  v({ beard: "viking", neck: "camera", hair: "dreads" }, { hair: "#b9482e", accent: "#3c74a4" }), v({ beard: "viking", neck: "scarf", top: "xmas", hat: "antlers" }, { accent: "#c8504a" }),
  v({ beard: "vandyke", glasses: "aviator", hat: "pirate", extra: "teardrop" }, { accent: "#3c3844" }), v({ beard: "pencil", glasses: "cateye", extra: "lipstick", hair: "curtains" }, { accent: "#e07a9a" }),
  v({ beard: "soulpatch", glasses: "pixel", hair: "undercut", extra: "sweat" }), v({ glasses: "ski", hat: "beanie", extra: "eyebags", neck: "whistle" }, { accent: "#3aa39a" }),
  v({ extra: "whiskers", hat: "catears", hair: "bowl", neck: "bell" }, { accent: "#2e2a33" }), v({ extra: "lashes", hair: "topknot", glasses: "cateye", neck: "pearls" }, { accent: "#8662b8" }),
  v({ extra: "lipstick", beard: "full", hat: "flowers" }), v({ glasses: "aviator", hat: "propeller", hair: "short", extra: "whiskers" }, { accent: "#e8823c" }),
];
face3.forEach((r, n) => { add(`face3-${String(n).padStart(2, "0")}`, r, "idle", 0); add(`face3-${String(n).padStart(2, "0")}`, r, "happy", 3); add(`face3-${String(n).padStart(2, "0")}`, r, "use", 3); });
const moving3 = {
  tanktop: v({ top: "tanktop", pants: "jogger", legs: "sneakers", item: "milkshake" }, { top: "#ece6dc", accent: "#c8504a" }),
  tuxedo: v({ top: "tuxedo", item: "champagne", hair: "curtains" }, { top: "#2e2c36", accent: "#c8504a" }),
  superhero: v({ top: "superhero", neck: "cape", pants: "pajama", legs: "slippers", item: "syringe" }, { accent: "#e2a83a" }),
  xmas: v({ top: "xmas", pants: "camo", legs: "rainboots", hat: "antlers", item: "wine" }, { top: "#c8504a", accent: "#ece6dc" }),
  bathrobe: v({ top: "bathrobe", legs: "slippers", item: "bubbletea", hair: "topknot" }, { top: "#ece6dc", accent: "#3c74a4" }),
  kilt: v({ pants: "kilt", legs: "kneesocks", top: "shirt", beard: "viking", item: "book" }, { pants: "#3e5a8c", accent: "#c8504a", top: "#ece6dc" }),
  sandals: v({ pants: "shorts", legs: "sandals", top: "hawaii", item: "juice", hat: "bucket" }, { accent: "#e8823c" }),
  flipflops: v({ pants: "dolphin", legs: "flipflops", top: "tanktop", item: "croissant", glasses: "pixel" }, { shoes: "#e07a9a" }),
  pajama: v({ pants: "pajama", top: "tshirt", legs: "slippers", item: "phone", hair: "bowl" }, { accent: "#8662b8" }),
  camo: v({ pants: "camo", top: "jersey", legs: "sneakers", item: "banana" }, { pants: "#6a8a56", accent: "#ece6dc" }),
  catflip: v({ top: "panther", legs: "sneakers", item: "wine" }),
};
for (const [name, r] of Object.entries(moving3)) for (const a of ["walk", "happy", "sad"]) for (let i = 0; i < R.ANIMS[a].n; i++) add(`moving3-${name}`, r, a, i);
for (const a of ["backflip", "dance", "karate"]) for (let i = 0; i < R.ANIMS[a].n; i++) { add(`anim3-superhero`, moving3.superhero, a, i); add(`anim3-kilt`, moving3.kilt, a, i); }

// Werkzeuge mit eigener Benutzen-Animation: Lichtschwert in Akzentfarbe, Angel mit Fang; auch mit Haaren über der Schulter und im Kostüm
const tools = { saber: v({ item: "saber", hair: "long", top: "bathrobe" }, { accent: "#c8504a", top: "#ece6dc" }), rod: v({ item: "rod", hat: "bucket", beard: "viking", legs: "rainboots" }, { accent: "#4c9a5c" }),
  saberdino: v({ item: "saber", top: "dino" }, { accent: "#3aa39a" }), rodmaid: v({ item: "rod", top: "maid", hair: "pigtails" }, { top: "#2e2c36", accent: "#ece6dc" }) };
// sie bringen Länge und Tempo selbst mit (animInfo) und spielen in jeder Animation dasselbe: einmal ganz, sonst nur der Anfang
for (const [name, r] of Object.entries(tools)) for (const a of ["use", "walk", "sad", "happy"]) for (let i = 0; i < (a === "use" ? R.animInfo(r, a) : R.ANIMS[a]).n; i++) add(`tool-${name}`, r, a, i);

// Blinzeln und ohne Sticker-Rand
add("blink", v({}), "idle", 0, { blink: true });
add("blink-walk", v({}), "walk", 3, { blink: true });
add("nosticker", v({}), "idle", 0, { sticker: false });
add("nosticker-use", v({ hat: "crown" }), "use", 4, { sticker: false });

fs.writeFileSync(path.join(out, "manifest.json"), "[\n" + entries.map(e => JSON.stringify(e)).join(",\n") + "\n]\n");
require("./export-anims.js");   // der C#-Port liest Animationen und Gesichtsformen aus RigAnims.json
console.log(`fixtures ok -> ${out} (${entries.length} frames)`);
