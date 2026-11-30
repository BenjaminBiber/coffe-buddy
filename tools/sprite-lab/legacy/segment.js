// segment: zerlegt ein gesnapptes Referenzbild (ohne Quantisierung) in Materialien + Helligkeitsstufen.
// Ergebnis ist ein Text-Raster (ein Zeichen pro Pixel) in parts/, das danach von Hand korrigiert werden kann.
//   node segment.js <raw.png> --waist <y> --shoe <y> [--mirror] [--out parts/x.txt]
// Zeichen: Haut a b c d D(Kontur) · Haare 1 2 3 4 5(Kontur) · Oberteil T U V X · Hose P Q R · Schuhe F G
//          Tasse u v x y(Kontur) k(Kaffee) · Gesicht e(Auge) m(Mund) +(Bäckchen)
const fs = require("fs"), path = require("path");
const { PNG } = require("pngjs");
const args = process.argv.slice(2);
const opt = (n, d) => { const i = args.indexOf("--" + n); return i >= 0 ? args[i + 1] : d; };
const png = PNG.sync.read(fs.readFileSync(args[0]));
const W = png.width, H = png.height;
const waist = +opt("waist", 50), shoe = +opt("shoe", 63), mirror = args.includes("--mirror");

function hsl([r, g, b]) {
  r /= 255; g /= 255; b /= 255;
  const mx = Math.max(r, g, b), mn = Math.min(r, g, b); let l = (mx + mn) / 2, s = 0, h = 0;
  if (mx !== mn) { const d = mx - mn; s = l > .5 ? d / (2 - mx - mn) : d / (mx + mn); h = mx === r ? (g - b) / d + (g < b ? 6 : 0) : mx === g ? (b - r) / d + 2 : (r - g) / d + 4; h *= 60; }
  return [h, s * 100, l * 100];
}
const MAT = { skin: "abcd", hair: "1234", top: "TUVX", pants: "PQ", shoes: "F", mug: "uvx" };
const EDGE = { skin: "D", hair: "5", top: "X", pants: "R", shoes: "G", mug: "y" };
const col = (x, y) => { const i = (y * W + x) * 4; return png.data[i + 3] < 128 ? null : [png.data[i], png.data[i + 1], png.data[i + 2]]; };
const idx = (x, y) => y * W + x, inside = (x, y) => x >= 0 && y >= 0 && x < W && y < H;
const N4 = [[1, 0], [-1, 0], [0, 1], [0, -1]], N8 = [...N4, [1, 1], [1, -1], [-1, 1], [-1, -1]];

// 0) nur die größte zusammenhängende Figur behalten (entfernt Dampf, Krümel, Schatteninseln)
const keep = new Uint8Array(W * H);
{
  const comp = new Int32Array(W * H).fill(-1); const sizes = [];
  for (let y = 0; y < H; y++) for (let x = 0; x < W; x++) {
    if (!col(x, y) || comp[idx(x, y)] >= 0) continue;
    const id = sizes.length, st = [[x, y]]; let n = 0; comp[idx(x, y)] = id;
    while (st.length) { const [cx, cy] = st.pop(); n++; for (const [dx, dy] of N8) { const nx = cx + dx, ny = cy + dy; if (inside(nx, ny) && col(nx, ny) && comp[idx(nx, ny)] < 0) { comp[idx(nx, ny)] = id; st.push([nx, ny]); } } }
    sizes.push(n);
  }
  const big = sizes.indexOf(Math.max(...sizes));
  for (let p = 0; p < W * H; p++) keep[p] = comp[p] === big ? 1 : 0;
}

// 1) Material pro Pixel
const mat = new Array(W * H).fill(null), lum = new Float32Array(W * H), sat = new Float32Array(W * H), hue = new Float32Array(W * H);
for (let y = 0; y < H; y++) for (let x = 0; x < W; x++) {
  const p = idx(x, y), c = col(x, y); if (!c || !keep[p]) continue;
  const [h, s, l] = hsl(c); lum[p] = l; sat[p] = s; hue[p] = h;
  let m;
  if (l < 14) m = "dark";
  else if (l > 80 && (h >= 48 || s < 30)) m = "mug";
  else if (s < 18 && l > 55) m = y >= shoe - 2 ? null : "mug";          // grauer Bodenschatten fliegt raus
  else if (h >= 12 && h <= 50 && l >= 55) m = "skin";
  else if ((h < 45 || h >= 320) && l < 55) m = "hair";
  else if (h >= 170 && h <= 250) m = y >= shoe ? "shoes" : y >= waist ? "pants" : "top";
  else m = "skin";
  mat[p] = m;
}
// grauer Bodenschatten unter den Schuhen
for (let y = shoe; y < H; y++) for (let x = 0; x < W; x++) { const p = idx(x, y); if (mat[p] === "mug" || (mat[p] === "skin" && sat[p] < 40)) mat[p] = null; }

// 2) Hilfsfunktionen für Nachbarschaft
const nearBg = (x, y, r) => { for (let dy = -r; dy <= r; dy++) for (let dx = -r; dx <= r; dx++) { const nx = x + dx, ny = y + dy; if (!inside(nx, ny) || !mat[idx(nx, ny)]) return true; } return false; };
const majority = (x, y, r, skip) => {
  const cnt = {};
  for (let dy = -r; dy <= r; dy++) for (let dx = -r; dx <= r; dx++) { const nx = x + dx, ny = y + dy; if (!inside(nx, ny)) continue; const m = mat[idx(nx, ny)]; if (m && !skip.includes(m)) cnt[m] = (cnt[m] || 0) + 1 / (1 + Math.abs(dx) + Math.abs(dy)); }
  const b = Object.entries(cnt).sort((a, b) => b[1] - a[1])[0]; return b ? b[0] : null;
};

// 3) kleine Haar-Inseln: an der Tasse = Kaffee, rötlich im Gesicht = Mund, sonst Augenbraue (bleibt Haar)
{
  const seen = new Uint8Array(W * H), comps = [];
  for (let y = 0; y < H; y++) for (let x = 0; x < W; x++) {
    const p = idx(x, y); if (mat[p] !== "hair" || seen[p]) continue;
    const pts = [], st = [[x, y]]; seen[p] = 1;
    while (st.length) { const [cx, cy] = st.pop(); pts.push([cx, cy]); for (const [dx, dy] of N8) { const nx = cx + dx, ny = cy + dy; if (inside(nx, ny) && !seen[idx(nx, ny)] && mat[idx(nx, ny)] === "hair") { seen[idx(nx, ny)] = 1; st.push([nx, ny]); } } }
    comps.push(pts);
  }
  comps.sort((a, b) => b.length - a.length);
  for (const pts of comps.slice(1)) {
    const touchesMug = pts.some(([x, y]) => N8.some(([dx, dy]) => inside(x + dx, y + dy) && mat[idx(x + dx, y + dy)] === "mug"));
    const red = pts.reduce((s, [x, y]) => s + sat[idx(x, y)], 0) / pts.length > 42;
    for (const [x, y] of pts) mat[idx(x, y)] = touchesMug ? "coffee" : red ? "mouth" : "hair";
  }
}

// 4) dunkle Pixel: im Gesicht (nicht am Rand) = Auge, sonst Kontur des Nachbarmaterials
const fin = new Array(W * H).fill(null);
for (let y = 0; y < H; y++) for (let x = 0; x < W; x++) {
  const p = idx(x, y), m = mat[p]; if (!m) continue;
  if (m === "dark") {
    const nb = majority(x, y, 2, ["dark"]);
    if (nb === "skin" && !nearBg(x, y, 2) && y < waist) fin[p] = "e";
    else if (nb === "coffee") fin[p] = "y";
    else fin[p] = EDGE[nb] || "5";
  } else if (m === "coffee") fin[p] = "k";
  else if (m === "mouth") fin[p] = "m";
  else fin[p] = m;
}
// 5) Helligkeitsstufe = nächstliegende Palettenfarbe innerhalb des Materials (einheitlich über alle Posen)
const S = require("./sprites.js");
const rgbOf = ch => { const n = parseInt(S.PAL[S.CHAR_KEY[ch]].slice(1), 16); return [(n >> 16) & 255, (n >> 8) & 255, n & 255]; };
const lumOf = c => 0.299 * c[0] + 0.587 * c[1] + 0.114 * c[2];
const pickLevel = (m, c) => { let best = MAT[m][0], bd = 1e9; for (const ch of MAT[m]) { const d = Math.abs(lumOf(rgbOf(ch)) - lumOf(c)); if (d < bd) { bd = d; best = ch; } } return best; };
const sums = {}, out = [];
for (let y = 0; y < H; y++) {
  let row = "";
  for (let xx = 0; xx < W; xx++) {
    const x = mirror ? W - 1 - xx : xx, p = idx(x, y), m = fin[p];
    if (!m) { row += "."; continue; }
    let ch = m;
    const c = col(x, y);
    if (MAT[m]) ch = pickLevel(m, c); (sums[ch] = sums[ch] || [0, 0, 0, 0]); sums[ch][0] += c[0]; sums[ch][1] += c[1]; sums[ch][2] += c[2]; sums[ch][3]++;
    row += ch;
  }
  out.push(row);
}
const ys = out.map((r, i) => (/[^.]/.test(r) ? i : -1)).filter(i => i >= 0);
let x0 = 1e9, x1 = -1;
out.forEach(r => { const a = r.search(/[^.]/); if (a >= 0) { x0 = Math.min(x0, a); x1 = Math.max(x1, r.replace(/\.+$/, "").length - 1); } });
const grid = out.slice(ys[0], ys[ys.length - 1] + 1).map(r => r.slice(x0, x1 + 1).padEnd(x1 - x0 + 1, ".").split(""));

// 6) Aufräumen auf dem Zeichenraster
{
  const gh = grid.length, gw = grid[0].length;
  const g = (x, y) => (x < 0 || y < 0 || x >= gw || y >= gh ? "." : grid[y][x]);
  const nb8 = (x, y) => N8.map(([dx, dy]) => g(x + dx, y + dy));
  // a) dünne Dampf-Schwaden (Tassen-Pixel mit kaum Nachbarn) entfernen
  for (let it = 0; it < 6; it++) for (let y = 0; y < gh; y++) for (let x = 0; x < gw; x++)
    if ("uvxy".includes(grid[y][x]) && nb8(x, y).filter(c => c !== ".").length <= 2) grid[y][x] = ".";
  // b) "Mund"-Pixel am Gesichtsrand sind in Wahrheit die rötliche Hautkontur
  for (let y = 0; y < gh; y++) for (let x = 0; x < gw; x++)
    if (grid[y][x] === "m" && nb8(x, y).some(c => !"abcdme+".includes(c))) grid[y][x] = "D";
  // c) Schuhe: alles in den Schuhzeilen ist Schuh, Rand = Schuhkontur
  const shoeTop = grid.findIndex(r => r.filter(c => c === "F").length >= 4);
  if (shoeTop >= 0) for (let y = shoeTop; y < gh; y++) for (let x = 0; x < gw; x++) {
    const c = grid[y][x]; if (c === "." || "uvxyk".includes(c)) continue;
    grid[y][x] = N4.some(([dx, dy]) => g(x + dx, y + dy) === ".") ? "G" : (c === "F" || c === "G" ? c : "G");
  }
  // c2) Gegenstands-Bereich (--item x0,y0,x1,y1 im fertigen Raster): alles darin ist Tasse.
  //     Kaffee = dunkle Pixel, die rundum von Tasse umgeben sind; dunkler Rand = Tassenkontur.
  const box = opt("item", null);
  if (box) {
    const [bx0, by0, bx1, by1] = box.split(",").map(Number);
    const inBox = (x, y) => x >= bx0 && x <= bx1 && y >= by0 && y <= by1;
    const orig = grid.map(r => r.slice());
    for (let y = by0; y <= by1; y++) for (let x = bx0; x <= bx1; x++) {
      const c = orig[y]?.[x]; if (!c || c === ".") continue;
      const dark = "kDy5m4e".includes(c);
      if (dark) {
        const enclosed = N4.every(([dx, dy]) => { const n = orig[y + dy]?.[x + dx]; return n && n !== "." && inBox(x + dx, y + dy); });
        const rowDark = orig[y].slice(bx0, bx1 + 1).filter(ch => "kDy5m4e".includes(ch)).length;
        grid[y][x] = enclosed && rowDark >= 4 ? "k" : "y";
      } else grid[y][x] = "ab".includes(c) ? "u" : c === "c" ? "v" : c === "d" ? "x" : "uvx".includes(c) ? c : "u";
    }
    // Dampf oberhalb der Tasse entfernen (macht die App als Partikel)
    for (let y = 0; y < by0; y++) for (let x = bx0; x <= bx1 + 2; x++) if ("uvxy".includes(grid[y]?.[x])) grid[y][x] = ".";
  }
  // d) Hosenrand = Hosenkontur
  for (let y = 0; y < gh; y++) for (let x = 0; x < gw; x++)
    if ("PQ".includes(grid[y][x]) && N4.some(([dx, dy]) => g(x + dx, y + dy) === ".")) grid[y][x] = "R";
}
grid.forEach((r, i) => (grid[i] = r.join("")));
const txt = grid.join("\n") + "\n";
const file = opt("out", null);
if (file) { fs.mkdirSync(path.dirname(file), { recursive: true }); fs.writeFileSync(file, txt); }
console.log(txt);
console.log(Object.entries(sums).sort().map(([ch, s]) => `${ch} #${[0, 1, 2].map(i => Math.round(s[i] / s[3]).toString(16).padStart(2, "0")).join("")} (${s[3]})`).join("  "));
