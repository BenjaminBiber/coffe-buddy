// Gibt ein (gesnapptes) PNG als Zeichenraster aus – zum Analysieren von Referenzen.
// node dump-grid.js <png>
const fs = require("fs");
const { PNG } = require("pngjs");
const S = require("./sprites.js");
const png = PNG.sync.read(fs.readFileSync(process.argv[2]));
const CH = { O: "#", W: "w", s1: "a", s2: "b", s3: "c", s4: "d", h1: "1", h2: "2", h3: "3", h4: "4",
  t1: "T", t2: "U", t3: "V", t4: "X", p1: "P", p2: "Q", p3: "R", f1: "F", f2: "G", e: "e", m: "m", b: "+",
  u1: "u", u2: "v", u3: "x", c: "k", z: "z", g1: "g", g2: "l" };
const rev = {};
for (const [k, h] of Object.entries(S.PAL)) rev[h.toLowerCase()] = CH[k] || "?";
const hx = (r, g, b) => "#" + [r, g, b].map(v => v.toString(16).padStart(2, "0")).join("");
let minX = 1e9, maxX = -1, minY = 1e9, maxY = -1;
const rows = [];
for (let y = 0; y < png.height; y++) {
  let row = "";
  for (let x = 0; x < png.width; x++) {
    const i = (y * png.width + x) * 4;
    if (png.data[i + 3] < 128) { row += "."; continue; }
    const c = rev[hx(png.data[i], png.data[i + 1], png.data[i + 2])] || "?";
    row += c; minX = Math.min(minX, x); maxX = Math.max(maxX, x); minY = Math.min(minY, y); maxY = Math.max(maxY, y);
  }
  rows.push(row);
}
console.log(`size ${png.width}x${png.height}, content x ${minX}..${maxX}, y ${minY}..${maxY}`);
rows.slice(minY, maxY + 1).forEach((r, i) => console.log(String(minY + i).padStart(3) + " " + r.slice(minX, maxX + 1)));
