// Bündelt parts/*.txt (Posen als Text-Raster) nach parts.js – für Browser und Node.
// node build-parts.js
const fs = require("fs"), path = require("path");
const dir = path.join(__dirname, "parts");
const parts = {};
for (const f of fs.readdirSync(dir).filter(f => f.endsWith(".txt")).sort()) {
  parts[path.basename(f, ".txt")] = fs.readFileSync(path.join(dir, f), "utf8").replace(/\r/g, "").split("\n").filter(r => r.length);
}
const js = "// generiert von build-parts.js – nicht von Hand bearbeiten, sondern parts/*.txt\n" +
  "(function (root) { const PARTS = " + JSON.stringify(parts, null, 1) + ";\n" +
  "if (typeof module !== 'undefined' && module.exports) module.exports = PARTS; else root.PARTS = PARTS; })(this);\n";
fs.writeFileSync(path.join(__dirname, "parts.js"), js);
console.log("parts.js:", Object.keys(parts).join(", "));
