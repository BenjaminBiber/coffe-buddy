# Sprite-Lab: Avatar-Konfigurator und Rig

| Befehl | Zweck |
|---|---|
| `node serve.js` → http://localhost:5178 | Konfigurator: Charakter bauen, Animationen ansehen, Rezept kopieren, Spritesheet speichern |
| `node export.js [rezept.json]` | Spritesheets aller Animationen und Übersichten nach `art/claude/` |
| `node branding.js` | Logo (`art/branding/`), App-/Installer-Icon (`src/CoffeeBuddy.Client/Assets/app.ico`), Velopack-Splash und README-Bilder (`docs/images/`) aus dem Rig |
| `node export-fixtures.js` | Referenz-PNGs + `manifest.json` für die Snapshot-Tests des C#-Ports nach `tests/CoffeeBuddy.Avatar.Tests/Fixtures/` – nach jeder Änderung an `rig.js` neu erzeugen und `src/CoffeeBuddy.Avatar/Rig/` nachziehen |

- `rig.js` ist die einzige Quelle: Formen der Körperteile, Shader (`paint`), Farbrampen (`ramp`), Frisuren, Kleidung, Gegenstände und Animationen (`ANIMS`).
- Neue Frisur: Eintrag in `HAIRSTYLES` und ein `case` in `hairMasks`. Neue Animation: Eintrag in `ANIMS` mit Gelenkwinkeln pro Frame.
- `legacy/` enthält die verworfene Pipeline zum Ausschneiden aus KI-Bildern.
