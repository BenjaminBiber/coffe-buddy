// node branding.js -> Logo, App-/Installer-Icon, Splash und README-Grafiken aus dem Rig
//   art/branding/logo.png, logo-256.png, splash.png, banner.png
//   src/CoffeeBuddy.Client/Assets/app.ico
//   docs/images/*.png|gif
const fs = require('fs'), path = require('path'), sharp = require('sharp'), R = require('./rig.js');

const ROOT = path.resolve(__dirname, '../..');
const out = (...p) => { const f = path.join(ROOT, ...p); fs.mkdirSync(path.dirname(f), { recursive: true }); return f; };
const W = R.SIZE;
const D = R.DEFAULT, v = (o, c) => ({ ...D, ...o, colors: { ...D.colors, ...(c || {}) } });

const BG_TOP = '#9a6a45', BG_BOTTOM = '#5a3a28', CREAM = '#f6ead6';

/** Ein Frame als RGBA-Buffer (80×80) → sharp-Bild, ausgeschnitten und per Nearest-Neighbour skaliert. */
const frame = (recipe, anim = 'idle', i = 0, opts) => Buffer.from(R.renderFrame(recipe, anim, i, opts));
const pixels = (buf, scale, crop = { left: 0, top: 0, width: W, height: W }) =>
  sharp(buf, { raw: { width: W, height: W, channels: 4 } }).extract(crop)
    .resize(crop.width * scale, crop.height * scale, { kernel: 'nearest' }).png().toBuffer();

const tileSvg = (s, r = 0.22) => `<svg xmlns="http://www.w3.org/2000/svg" width="${s}" height="${s}">
  <defs><linearGradient id="g" x1="0" y1="0" x2="0" y2="1"><stop offset="0" stop-color="${BG_TOP}"/><stop offset="1" stop-color="${BG_BOTTOM}"/></linearGradient></defs>
  <rect width="${s}" height="${s}" rx="${s * r}" fill="url(#g)"/>
  <g fill="none" stroke="${CREAM}" stroke-opacity=".55" stroke-linecap="round" stroke-width="${s * 0.028}">
    <path d="M${s * .30} ${s * .30} q${-s * .04} ${-s * .05} 0 ${-s * .10} t0 ${-s * .10}"/>
    <path d="M${s * .19} ${s * .34} q${-s * .04} ${-s * .05} 0 ${-s * .10} t0 ${-s * .08}"/>
  </g></svg>`;
const maskSvg = (s, r = 0.22) => `<svg xmlns="http://www.w3.org/2000/svg" width="${s}" height="${s}"><rect width="${s}" height="${s}" rx="${s * r}"/></svg>`;

/** App-Icon: Brustbild mit Kaffeetasse auf abgerundeter Kachel, unten von der Kachel angeschnitten. */
async function icon(size) {
  const crop = { left: 17, top: 9, width: 42, height: 46 };
  const scale = Math.max(1, Math.floor(size * 0.9 / crop.width));
  const av = await pixels(frame(D), scale, crop);
  const left = Math.round((size - crop.width * scale) / 2) + Math.round(size * 0.04), top = size - crop.height * scale + Math.round(scale * 2);
  const composed = await sharp(Buffer.from(tileSvg(size))).composite([{ input: av, left, top }]).png().toBuffer();
  return sharp(composed).composite([{ input: Buffer.from(maskSvg(size)), blend: 'dest-in' }]).png().toBuffer();
}

/** ICO mit PNG-Einträgen (Windows Vista+). */
function writeIco(file, pngs) {
  const head = Buffer.alloc(6 + 16 * pngs.length);
  head.writeUInt16LE(0, 0); head.writeUInt16LE(1, 2); head.writeUInt16LE(pngs.length, 4);
  let offset = head.length;
  pngs.forEach(({ size, data }, i) => {
    const o = 6 + 16 * i;
    head.writeUInt8(size >= 256 ? 0 : size, o); head.writeUInt8(size >= 256 ? 0 : size, o + 1);
    head.writeUInt16LE(1, o + 4); head.writeUInt16LE(32, o + 6);
    head.writeUInt32LE(data.length, o + 8); head.writeUInt32LE(offset, o + 12);
    offset += data.length;
  });
  fs.writeFileSync(file, Buffer.concat([head, ...pngs.map(p => p.data)]));
}

const CAST = [
  v({ item: 'coffee' }),
  v({ hair: 'long', top: 'dress', item: 'water' }, { hair: '#ecc66a', top: '#c8504a', accent: '#ece6dc', skin: '#ffe2c6' }),
  v({ hair: 'short', beard: 'full', top: 'flannel', item: 'cigarette' }, { hair: '#2e2a33', top: '#4c9a5c', accent: '#2e2a33', skin: '#d4915f', pants: '#3e5a8c' }),
  v({ hair: 'bun', glasses: Object.keys(R.GLASSES)[1], top: 'apron', item: 'lunch' }, { hair: '#b9482e', top: '#ece6dc', accent: '#7a5a40', skin: '#eeb07a' }),
  v({ hair: 'afro', hat: 'catears', top: 'hoodie', item: 'none' }, { hair: '#2e2a33', top: '#8662b8', accent: '#e07a9a', skin: '#84523a', pants: '#2e2c36' }),
];

const esc = s => s.replace(/&/g, '&amp;').replace(/</g, '&lt;');
const FONT = "'Segoe UI', 'Helvetica Neue', Arial, sans-serif";

async function banner() {
  const Wd = 1280, H = 640, sc = 4;
  const svg = `<svg xmlns="http://www.w3.org/2000/svg" width="${Wd}" height="${H}">
    <defs><linearGradient id="g" x1="0" y1="0" x2="0" y2="1"><stop offset="0" stop-color="#f8eedd"/><stop offset="1" stop-color="#ecd6b4"/></linearGradient></defs>
    <rect width="${Wd}" height="${H}" fill="url(#g)"/>
    <rect y="${H - 120}" width="${Wd}" height="120" fill="#d9b98c"/>
    <text x="${Wd / 2}" y="150" text-anchor="middle" font-family="${FONT}" font-weight="800" font-size="104" fill="#4a3022">Coffee Buddy</text>
    <text x="${Wd / 2}" y="212" text-anchor="middle" font-family="${FONT}" font-size="36" fill="#7a5a40">${esc('Kaffee, Wasser, Rauchpause, Mittag – dein Pixel-Avatar fragt für dich.')}</text>
  </svg>`;
  const frames = await Promise.all(CAST.map((r, i) => pixels(frame(r, i === 4 ? 'wave' : 'idle', i === 4 ? 2 : 0), sc)));
  const step = 230, x0 = Math.round((Wd - (CAST.length - 1) * step - W * sc) / 2);
  return sharp(Buffer.from(svg)).composite(frames.map((f, i) => ({ input: f, left: x0 + i * step, top: H - 40 - W * sc + 8 }))).png().toBuffer();
}

async function splash() {
  const s = 400, sc = 4;
  const av = await pixels(frame(D, 'wave', 2), sc);
  const svg = `<svg xmlns="http://www.w3.org/2000/svg" width="${s}" height="${s}"><rect width="${s}" height="${s}" rx="40" fill="${CREAM}"/>
    <text x="${s / 2}" y="${s - 22}" text-anchor="middle" font-family="${FONT}" font-weight="800" font-size="34" fill="#4a3022">Coffee Buddy</text></svg>`;
  return sharp(Buffer.from(svg)).composite([{ input: av, left: (s - W * sc) / 2, top: 0 }]).png().toBuffer();
}

/** Raster aus Avataren (Galerie). */
async function grid(recipes, cols, scale, bg) {
  const s = W * scale, rows = Math.ceil(recipes.length / cols);
  const tiles = await Promise.all(recipes.map(([r, a, i]) => pixels(frame(r, a || 'idle', i || 0), scale)));
  return sharp({ create: { width: cols * s, height: rows * s, channels: 4, background: bg } })
    .composite(tiles.map((t, i) => ({ input: t, left: (i % cols) * s, top: Math.floor(i / cols) * s }))).png().toBuffer();
}

const animFrames = a => R.ANIMS[a].n;

async function animatedGif(file, recipe, seq, scale, bg, delay) {
  const s = W * scale, raws = [];
  for (const [a, from, to] of seq) for (let i = from; i < to; i++) {
    const f = await pixels(frame(recipe, a, i), scale);
    raws.push(await sharp({ create: { width: s, height: s, channels: 4, background: bg } }).composite([{ input: f }]).removeAlpha().raw().toBuffer());
  }
  await sharp(Buffer.concat(raws), { raw: { width: s, height: s * raws.length, channels: 3, pageHeight: s } })
    .gif({ loop: 0, delay: raws.map(() => delay) }).toFile(file);
}

async function main() {
  // Logo & Icons
  const logo = await icon(512);
  fs.writeFileSync(out('art/branding/logo.png'), logo);
  fs.writeFileSync(out('art/branding/logo-256.png'), await icon(256));
  const sizes = [16, 20, 24, 32, 40, 48, 64, 128, 256];
  const big = await icon(256);
  const pngs = [];
  for (const size of sizes) pngs.push({ size, data: size >= 48 ? await icon(size) : await sharp(big).resize(size, size, { kernel: 'lanczos3' }).png().toBuffer() });
  writeIco(out('src/CoffeeBuddy.Client/Assets/app.ico'), pngs);
  fs.copyFileSync(path.join(ROOT, 'src/CoffeeBuddy.Client/Assets/app.ico'), out('art/branding/app.ico'));
  fs.writeFileSync(out('art/branding/splash.png'), await splash());
  fs.writeFileSync(out('art/branding/banner.png'), await banner());

  // README-Grafiken
  const cream = { r: 246, g: 234, b: 214, alpha: 1 };
  const n = a => animFrames(a);
  await animatedGif(out('docs/images/hero.gif'), D, [['walk', 0, n('walk')], ['walk', 0, n('walk')], ['wave', 0, n('wave')], ['use', 0, n('use')], ['happy', 0, n('happy')]], 3, cream, 110);
  const emotes = ['idle', 'walk', 'use', 'wave', 'happy', 'sad', 'backflip', 'karate', 'dance'];
  const strip = [];
  for (const a of emotes) strip.push([D, a, Math.floor(n(a) / 2)]);
  const strip_ = await grid(strip, emotes.length, 2, cream), sw = emotes.length * W * 2;
  const labels = `<svg xmlns="http://www.w3.org/2000/svg" width="${sw}" height="34"><rect width="${sw}" height="34" fill="#f6ead6"/>${emotes.map((a, i) => `<text x="${i * W * 2 + W}" y="22" text-anchor="middle" font-family="${FONT}" font-size="16" fill="#7a5a40">${esc(R.ANIMS[a].label || a)}</text>`).join('')}</svg>`;
  fs.writeFileSync(out('docs/images/emotes.png'), await sharp({ create: { width: sw, height: W * 2 + 34, channels: 4, background: cream } })
    .composite([{ input: strip_, top: 0, left: 0 }, { input: Buffer.from(labels), top: W * 2, left: 0 }]).png().toBuffer());
  const looks = [...CAST.map(r => [r]),
    [v({ hat: 'tophat', neck: 'tie', top: 'blazer', item: 'none', hair: 'short' }, { top: '#3c3844', accent: '#3c3844' })],
    [v({ top: 'gown', neck: 'diamonds', hat: 'crown', item: 'none', hair: 'long' }, { top: '#e07a9a', accent: '#ece6dc', hair: '#ecc66a' })],
    [v({ pants: 'lederhose', legs: 'kneesocks', top: 'shirt', item: 'none', hair: 'short' }, { top: '#ece6dc', pants: '#7a5a40', accent: '#ece6dc' })],
    [v({ top: 'cow', item: 'none', hair: 'curly' })],
    [v({ hat: 'santa', item: 'coffee', beard: 'full', hair: 'short' }, { accent: '#c8504a', hair: '#f4ead2' })],
  ];
  fs.writeFileSync(out('docs/images/avatars.png'), await grid(looks, 5, 2, cream));
  console.log('fertig');
}

main().catch(e => { console.error(e); process.exit(1); });
