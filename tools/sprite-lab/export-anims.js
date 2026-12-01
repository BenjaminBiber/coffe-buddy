// Rechnet Animationen und Gesichtsformen des Rigs für den C#-Port fertig aus.
//   node export-anims.js -> src/CoffeeBuddy.Avatar/Rig/RigAnims.json (eingebettete Ressource, gelesen von RigAnims.cs)
// Aufbau: { fps: { Gegenstand mit eigener Animation: Tempo }, anims: [{ id, label, fps, n }], face: { eyes|brows|mouth: { at, shapes } }, base: Grundpose,
//           poses: [nur die Abweichungen von base], items: { Gegenstand: { Animation: [Index in poses je Frame] } } }
// Die Frame-Liste eines Gegenstands mit eigener Animation hat dessen Länge, nicht die der Animation.
const fs = require("fs"), path = require("path");
const R = require("./rig.js");
const out = path.resolve(__dirname, "..", "..", "src", "CoffeeBuddy.Avatar", "Rig", "RigAnims.json");

const d = R.bakeAnims(), J = JSON.stringify;
const lines = (o, f) => "{\n" + Object.entries(o).map(([k, v]) => `    ${J(k)}: ${f(v)}`).join(",\n") + "\n  }";
fs.writeFileSync(out, `{
  "fps": ${J(d.fps)},
  "anims": [\n${d.anims.map(a => "    " + J(a)).join(",\n")}\n  ],
  "face": ${lines(d.face, J)},
  "base": ${J(d.base)},
  "poses": [\n${d.poses.map(p => "    " + J(p)).join(",\n")}\n  ],
  "items": ${lines(d.items, J)}
}
`);
console.log(`anims ok -> ${out} (${d.anims.length} Animationen, ${d.poses.length} Posen, ${Object.keys(d.items).length} Gegenstände)`);
