# Sprite-Lab: Avatar-Konfigurator und Rig

| Befehl | Zweck |
|---|---|
| `node serve.js` → http://localhost:5178 | Konfigurator: Charakter bauen, Animationen ansehen, Rezept kopieren, Spritesheet speichern |
| `node export.js [rezept.json]` | Spritesheets aller Animationen und Übersichten nach `art/claude/` |

- `rig.js` ist die einzige Quelle: Formen der Körperteile, Shader (`paint`), Farbrampen (`ramp`), Frisuren, Kleidung, Gegenstände und Animationen (`ANIMS`).
- Neue Frisur: Eintrag in `HAIRSTYLES` und ein `case` in `hairMasks`. Neue Animation: Eintrag in `ANIMS` mit Gelenkwinkeln pro Frame.
- `legacy/` enthält die verworfene Pipeline zum Ausschneiden aus KI-Bildern.
