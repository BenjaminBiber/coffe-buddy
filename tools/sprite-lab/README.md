# Sprite-Lab: Avatar-Konfigurator und Rig

| Befehl | Zweck |
|---|---|
| `node serve.js` → http://localhost:5178 | Konfigurator: Charakter bauen, Animationen ansehen, Rezept kopieren, Spritesheet speichern |
| `node export.js [rezept.json]` | Spritesheets aller Animationen und Übersichten nach `art/claude/` |
| `node branding.js` | Logo (`art/branding/`), App-/Installer-Icon (`src/CoffeeBuddy.Client/Assets/app.ico`), Velopack-Splash und README-Bilder (`docs/images/`) aus dem Rig |
| `node export-fixtures.js` | Referenz-PNGs + `manifest.json` für die Snapshot-Tests des C#-Ports nach `tests/CoffeeBuddy.Avatar.Tests/Fixtures/` – nach jeder Änderung an `rig.js` neu erzeugen und `src/CoffeeBuddy.Avatar/Rig/` nachziehen; ruft auch `export-anims.js` auf |
| `node export-anims.js` | Animationen und Gesichtsformen fertig berechnet nach `src/CoffeeBuddy.Avatar/Rig/RigAnims.json` – der C#-Port liest sie von dort, sie werden nicht von Hand portiert |

- `rig.js` ist die einzige Quelle: Formen der Körperteile, Shader (`paint`), Farbrampen (`ramp`), Frisuren, Kleidung, Gegenstände und Animationen (`ANIMS`).
- Neue Frisur: Eintrag in `HAIRSTYLES` und ein `case` in `hairMasks`.
- Neue Körperbewegung: Eintrag in `ANIMS` aus bis zu vier Schichten – `all` (gilt in jedem Frame), `tracks` (je Pose-Feld ein Wert pro Frame, z. B. `jump: [0, -3, -5, -3]`), `frames` (Keyframes mit Teil-Posen) und `pose(i, b, recipe)` für Berechnetes. Die Länge ergibt sich aus Frames bzw. Spuren. Benannte Arm- und Beinstellungen stehen in `ARM` und `LEGS`.
- Fließende Bewegung: `frames: timeline([...])` – Schlüsselposen mit `t` (Frames bis dorthin), `ease` (`in` zum Ausholen, `out` für den Schlag, `io` weich), `hold` (stehen bleiben) und `on` (nur unterwegs). Die Zwischenbilder werden berechnet. Faustregel: langsam ausholen, den Schlag ohne Zwischenbild (`t: 1`), danach kurz halten und weich zurück.
- Körperhaltung: `lean` neigt den Oberkörper ab der Hüfte (positiv = nach vorn), z. B. vor beim Stoß, zurück beim Tritt. Füße in der Luft folgen in `timeline` von selbst dem Unterschenkel (Schuhstellungen 3–6), stehende bleiben flach.
- Neue Mundbewegung: Spur in der Animation, z. B. `tracks: { mouth: "flat*2 big o" }` (`name*anzahl` wiederholt); ebenso `eyes` und `brows`.
- Neue Mund-, Augen- oder Brauenform: eine Zeile Pixelraster in `FACE`.
- Gegenstand mit eigener Animation (wie Lichtschwert, Angel): Eintrag in `ITEM_ANIMS` mit eigener Länge und eigenem Tempo (`fps`); sie ersetzt für diesen Gegenstand alle Animationen.
- Danach `node export-fixtures.js` – C# braucht nur dann Code, wenn ein neues Pose-Feld (`POSE0`) gezeichnet werden soll: Feld in `Pose` (`RigAnims.cs`) und Zeichencode in beiden Renderern.
- `legacy/` enthält die verworfene Pipeline zum Ausschneiden aus KI-Bildern.
