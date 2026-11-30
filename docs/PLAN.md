# Coffee Buddy – Umsetzungsplan

Stand: 30.11.2026 · Grundlage: Fragenkatalog Runde 1 + 2 und die Referenzbilder (Cozy-Pixel-Look).

## 1. Ziel in einem Satz

Eine Windows-Tray-App für ein Team von bis zu 10 Personen. Wer Lust auf Kaffee, Wasser, eine Zigarette oder Mittagessen hat, schickt eine Anfrage. Bei den anderen läuft dann der **eigene, süße Pixel-Avatar** über den Bildschirm. Dort kann man annehmen, ablehnen oder „später“ antworten. Wer im Meeting ist, wird nicht gestört.

**Leitlinie (U1):** Wird die Zeit knapp, gehen Avatar- und Animationsqualität vor Features.

## 2. Festgelegte Entscheidungen

| Bereich | Entscheidung |
|---|---|
| Nutzer | Inoffizielles Team-Projekt, ≤ 10 Personen, ein Standort, nur Windows |
| Server | ASP.NET Core + SignalR als **Docker-Image auf Docker Hub**, gebaut von einer GitHub Action, auf Hetzner per **Docker Compose** betrieben, hinter dem vorhandenen Reverse-Proxy, `coffee.<domain>` mit Let's Encrypt (Details: Abschnitt 11) |
| Absicherung | TLS + gemeinsamer Team-Schlüssel im Client (keine IP-Allowlist) |
| Identität | Windows-Benutzername automatisch, Anzeigename frei |
| Daten | Profile + Avatar-Rezepte in SQLite (Docker-Volume); Anfragen nur im Speicher |
| Anfragetypen | Kaffee, Wasser, Zigarette, Mittagessen – serverseitig konfiguriert, **Gültigkeit pro Typ** (Default 5 / 5 / 5 / 15 Min.) |
| Empfänger | Alle oder einzelne Personen |
| Antworten | Annehmen / Ablehnen / Später (5, 10, 15 Min.). „Später“ kann der Absender mit einem Klick annehmen → Erinnerung für beide |
| Absender-Sicht | Live-Panel am Tray; zusätzlich taucht der Avatar des Antwortenden kurz auf und freut sich bzw. ist enttäuscht |
| Spam-Schutz | Cooldown pro Absender + Stummschalten einzelner Personen |
| Overlay | Läuft unten rechts herein, Monitor unter der Maus, stiehlt nie den Fokus, verschwindet nach 30 s (Anfrage bleibt im Tray offen), 8-Bit-Sound (abschaltbar) |
| Avatar-Stil | Cozy-Pixel-Look nach den Referenzbildern: großer Kopf, 3/4-Ansicht nach links, farbige Kontur je Material + 1 px weißer Sticker-Rand, **80×80**, Anzeige 2× = 160 px |
| Baukasten | **Prozedurales Rig** (`tools/sprite-lab/rig.js`): 13 Frisuren, 4 Bärte, 3 Brillen, 4 Kopfbedeckungen, 6 Oberteile, lange/kurze Hose. Haut, Haare, Oberteil, Akzent, Hose und Schuhe in **beliebigen Farben** (aus einer Grundfarbe entsteht automatisch eine 5-stufige Rampe) |
| Animationen | Gelenk-Animation (Schulter/Ellbogen, Hüfte/Knie): Stehen 6, Laufen 8, Benutzen 10 (Trinken/Rauchen/Essen je Gegenstand), Winken 8, Freuen 8, Enttäuscht 6 Frames |
| „Juice“ zur Laufzeit | Squash & Stretch, Hüpfer, Schatten, Dampf, Herzchen, Regenwolke, aufploppende Sprechblase „Ben will Kaffee!“, zufälliges Blinzeln |
| Meeting-Erkennung | Lokal: Mikrofon, Kamera, Präsentations-/Vollbildmodus, Windows „Nicht stören“. Anfragen werden gepuffert; der Absender sieht „im Meeting“ |
| Manueller Status | Nicht stören (30 Min / 1 Std / 2 Std / bis morgen), Heute nicht im Büro |
| Technik | .NET 10, WPF, H.NotifyIcon, SignalR-Client, Velopack (Updates über GitHub Releases), Autostart immer, nur Deutsch, Git-Repo auf GitHub: [`BenjaminBiber/coffe-buddy`](https://github.com/BenjaminBiber/coffe-buddy) (öffentlich) |
| Assets | Keine gezeichneten Sprites mehr: Der Avatar wird aus einem Rezept (JSON) berechnet. Das Ausschneiden aus KI-Bildern wurde verworfen (Artefakte), die Skripte liegen in `tools/sprite-lab/legacy/` |

### Annahmen, die ich ohne weitere Frage getroffen habe (bitte widersprechen, wenn falsch)

- **Hose und Schuhe** sind kein Baukasten-Teil. Sie haben eine feste Form, die Farbe ist aber per Palette-Swap wählbar. Sonst wirken alle Avatare unten gleich.
- **Jede Ebene bringt ihre eigene farbige Kontur mit**, wie in der Referenz. Die Kontur ist Teil der Farbrampe und wird beim Palette-Swap mit umgefärbt. Die App ergänzt zur Laufzeit nur den weißen Sticker-Rand um den fertigen Avatar.
- **Kopf-Teile (Frisur, Bart, Brille, Mütze, Kopfhörer) folgen einem Kopf-Anker.** Sie werden nur für wenige Kopfhaltungen gezeichnet: neutral, beim Trinken leicht nach hinten geneigt, enttäuscht gesenkt. Sie werden also nicht für jeden einzelnen Frame gezeichnet. Das spart über 80 % der Zeichenarbeit (Rechnung in Abschnitt 6).

### Noch offen (blockiert nichts, wird in Meilenstein 0 geklärt)

1. **S2:** Hat das Büro eine feste öffentliche IP-Adresse? Das ist nur noch nötig, falls wir die Absicherung doch verschärfen.
2. **S5:** Kommen ausgehende WebSockets auf Port 443 durch die Firmen-Firewall? → Erster Test am Abend 1.
3. **S7 und G6 widersprechen sich:** Updates sollen über GitHub Releases kommen, das Repo aber nur lokal liegen. **Vorschlag:** ein eigenes *öffentliches* GitHub-Repo nur für Releases, ohne Quellcode, zum Beispiel `coffee-buddy-releases`. Velopack lädt von dort ohne Token. Ein privates Release-Repo würde ein Token im Client erfordern, das ist schlechter.
   **✅ Geklärt:** Der Code liegt im **öffentlichen** Repo [`BenjaminBiber/coffe-buddy`](https://github.com/BenjaminBiber/coffe-buddy). Dort läuft auch die Server-Action (Abschnitt 11). Weil das Repo öffentlich ist, kann Velopack die Updates direkt aus dessen GitHub Releases laden, ohne Token. Ein eigenes Release-Repo ist nicht mehr nötig.
   **Folge:** Im Repo darf nichts Geheimes liegen. Der Team-Schlüssel kommt nur über die `.env` auf dem Server und die Client-Konfiguration, nicht über den Quellcode.
4. **Docker-Hub-Repo öffentlich oder privat?** Das Image enthält keine Geheimnisse (Team-Schlüssel kommt per Umgebungsvariable), öffentlich wäre also möglich. **Vorschlag: privat** (Docker Hub Free erlaubt ein privates Repo); dann braucht der Hetzner-Server einmalig ein `docker login` mit einem Read-only-Token.

## 3. Architektur

```
┌────────────────────────── Windows-Client (WPF, .NET 10) ───────────────────────────┐
│ TrayIcon ─ Menü: Kaffee/Wasser/Zigarette/Mittag → an alle | Person …, Status, Editor │
│ ResponsePanel (Live-Liste)        AvatarEditor (Onboarding beim ersten Start)       │
│ OverlayWindow ◄─ AvatarAnimator ◄─ AvatarCompositor ◄─ AssetLibrary (PNG+JSON)       │
│ PresenceMonitor (Mic, Kamera, QUNS, Nicht-stören) ──► BusyState (entprellt)          │
│ BuddyConnection (SignalR, Team-Key, Auto-Reconnect)                                  │
└──────────────────────────────────────┬──────────────────────────────────────────────┘
                                       │ WSS 443
┌──────────────── Hetzner: Reverse-Proxy (TLS) ──► Container coffee-buddy ────────────┐
│ BuddyHub · RequestService (Gültigkeit, Puffer für Beschäftigte, Cooldown)           │
│ PresenceRegistry (online/busy/away) · ProfileStore (SQLite: Profil + Avatar-Rezept) │
└─────────────────────────────────────────────────────────────────────────────────────┘
```

### Solution-Struktur

```
CoffeeBuddy.sln
.github/workflows/
  server-image.yml         Manuell gestartet: baut benjaminbiber/coffe-buddy:latest und lädt es auf Docker Hub (Abschnitt 11)
deploy/
  docker-compose.yml       Betrieb auf Hetzner (Image von Docker Hub, Volume, Proxy-Netz)
  .env.example             Vorlage für Team-Schlüssel, Domain, Image-Tag
docker-compose.yml         Lokale Entwicklung: baut das Image aus dem Quellcode
src/
  CoffeeBuddy.Shared/      net10.0          DTOs, Hub-Verträge, AvatarRecipe, RequestType
  CoffeeBuddy.Server/      net10.0          SignalR-Hub, Services, SQLite, Dockerfile
  CoffeeBuddy.Avatar/      net10.0-windows  AssetLibrary, Compositor, Palette-Swap, Outline, Animator
  CoffeeBuddy.Client/      net10.0-windows  WPF-Tray-App, Overlay, Editor, Presence, Velopack
tests/
  CoffeeBuddy.Server.Tests/   RequestService (Ablauf, Puffer, Cooldown)
  CoffeeBuddy.Avatar.Tests/   Compositor-Snapshots (PNG-Vergleich)
assets/                    finale Sprites (PNG + JSON) – werden in den Client eingebettet
art/
  palette.json             Schlüsselfarben + Swap-Paletten
  chatgpt/                 ChatGPT-Ergebnisse (Rohbilder + gesnappte Sprites)
  claude/                  Claudes Ergebnisse
tools/
  sprite-lab/              Claudes Sprite-Generator, Vorschau, Vergleich, Export
  pixel-snap/              Wandelt KI-Bilder in echte 48×48-Sprites mit Palette um
docs/
```

### Hub-Vertrag (Kern)

```csharp
public interface IBuddyHub
{
    Task<IReadOnlyList<BuddyInfo>> Join(Profile me);                 // Anmeldung, liefert Online-Liste
    Task SetPresence(PresenceState state);                           // Free | Busy | DoNotDisturb(until) | Away
    Task<SendResult> SendRequest(string typeId, string[]? targets);  // null = alle; Ok | Cooldown(rest)
    Task Respond(Guid requestId, ResponseKind kind, int? laterMinutes);
    Task AcceptLater(Guid requestId, string responderId);            // Absender nimmt Gegenvorschlag an
    Task SaveAvatar(AvatarRecipe recipe);
}

public interface IBuddyClient
{
    Task BuddiesChanged(IReadOnlyList<BuddyInfo> buddies);           // inkl. Avatar-Rezept + Status
    Task ReceiveRequest(BuddyRequest request);                       // Overlay zeigen
    Task RequestWithdrawn(Guid requestId);                           // abgelaufen/zurückgezogen
    Task ReceiveResponse(Guid requestId, BuddyResponse response);    // Panel + Reaktions-Avatar
    Task LaterConfirmed(Guid requestId, DateTimeOffset at, string withId);
    Task Reminder(Guid requestId, string withId);                    // „Jetzt Kaffee mit Lisa!“
}
```

### Lebenszyklus einer Anfrage

```
Erstellt ──► pro Empfänger: Zugestellt | Gepuffert (busy) | Stumm (gemutet)
Gepuffert ──(Empfänger wird frei, Anfrage noch gültig)──► Zugestellt
Zugestellt ──► Angenommen | Abgelehnt | Später(n) | Abgelaufen
Später(n) ──(Absender klickt „passt“)──► Verabredet ──(Zeit erreicht)──► Erinnerung an beide
```

Der Server ist die einzige Quelle für Ablaufzeiten. Clients zeigen nur an. Der Cooldown gilt pro Absender (Default: 1 Anfrage pro 5 Minuten). Stummschalten passiert serverseitig, so erfährt der Absender nichts davon.

## 4. Meeting-Erkennung (PresenceMonitor)

Alle 3 Sekunden werden diese Signale abgefragt:

| Signal | Quelle | Verlässlichkeit |
|---|---|---|
| Mikrofon aktiv | Registry `HKCU\…\CapabilityAccessManager\ConsentStore\microphone` (+ `NonPackaged`): `LastUsedTimeStop == 0` | hoch, erkennt jede Call-App |
| Kamera aktiv | dasselbe unter `…\ConsentStore\webcam` | hoch |
| Präsentation / Vollbild | `SHQueryUserNotificationState` → `QUNS_PRESENTATION_MODE`, `QUNS_BUSY`, `QUNS_RUNNING_D3D_FULL_SCREEN` | hoch |
| Windows „Nicht stören“ | Keine offizielle API. Best effort über `QUNS_QUIET_TIME` + Registry der Benachrichtigungseinstellungen | **mittel – Spike in M5** |

**Entprellen:** „beschäftigt“ gilt sofort. „frei“ gilt erst, wenn das 60 Sekunden lang stabil ist, damit kurze Stummschaltungen im Call nicht zur Zustellung führen. Danach stellt der Server die gepufferten, noch gültigen Anfragen zu.

## 5. Avatar-System (Schwerpunkt)

### 5.1 Asset-Vertrag

```
assets/avatar/
  palette.json                     Schlüsselfarben, Swap-Paletten (Haut ×6, Haar ×8, Kleidung ×10 …)
  body/body.png + body.json        Körper (Haut), alle Animationen
  legs/legs.png                    Hose + Schuhe
  top/<variante>.png               Oberteile (je Animation alle Frames)
  head/<teil>/<variante>.png       Frisur, Bart, Brille, Mütze, Kopfhörer – pro Kopfhaltung 1 Bild
  face/face.png                    Augen offen/zu/glücklich/traurig, Mund
  item/<typ>.png                   Tasse, Glas, Zigarette, Lunchbox – pro Armhaltung 1 Bild
  anims.json                       pro Animation: fps, Frames, und pro Frame:
                                   headPose, headOffset, armPose, handAnchor, bodyOffset
```

`anims.json` hält die Animation zusammen. Ein Beispiel:

```json
{ "sip": { "fps": 8, "loop": false, "frames": [
    { "body": 0, "headPose": "neutral", "head": [17, 7],  "arm": "hold", "hand": [10, 23] },
    { "body": 1, "headPose": "neutral", "head": [17, 7],  "arm": "mid",  "hand": [14, 18] },
    { "body": 2, "headPose": "tilt",    "head": [17, 6],  "arm": "up",   "hand": [19, 14], "face": "happy" }
]}}
```

### 5.2 Rendering zur Laufzeit (CoffeeBuddy.Avatar)

1. Ebenen in fester Reihenfolge zusammensetzen: Beine → Körper → Oberteil → Gesicht → Bart → Frisur → Brille → Kopfbedeckung → Kopfhörer → Gegenstand → vordere Hand
2. **Palette-Swap:** Die Schlüsselfarben jeder Farbrampe werden durch die gewählte Palette ersetzt. Haut und Haar haben je 5 Töne inkl. Kontur, Oberteil 4, Hose 3, Schuhe 2.
3. **Sticker-Rand:** 1 px Weiß rund um die Silhouette. 1-px-Lücken zwischen den Beinen werden vorher geschlossen.
4. Ergebnis pro Frame als `WriteableBitmap` cachen. Die Anzeige wird ganzzahlig auf **144 physische Pixel** skaliert, DPI-korrigiert und mit `NearestNeighbor`.

### 5.3 Overlay-Choreografie

```
WalkIn (von rechts, mit Hüpfer) → Land (Squash) → Idle (Atmen, Blinzeln, Dampf, ab und zu ein Schluck)
   ↘ Klick Annehmen  → Happy (Herzchen, Sprung)  → WalkOut (gespiegelt nach rechts)
   ↘ Klick Ablehnen  → Sad (Regenwolke)          → WalkOut
   ↘ Klick Später    → Winken                     → WalkOut
   ↘ 30 s Timeout    → WalkOut, Anfrage bleibt im Tray-Menü
```

Die Sprechblase ploppt mit Overshoot-Easing auf und zeigt „Ben will Kaffee!“ mit Icon. Die drei Buttons sind darunter im Pixel-Stil gestaltet. Das Fenster ist `WS_EX_NOACTIVATE | WS_EX_TOOLWINDOW` und transparent. Klickbar sind nur die Buttons.

## 6. Asset-Umfang

Pro Animation brauchen wir Körper-Frames. Kopf-Teile brauchen wir nur pro Kopfhaltung.

| Animation | Frames | fps |
|---|---|---|
| walk (rein + gespiegelt raus) | 6 | 10 |
| idle | 4 (+ Blinzeln über Gesichts-Ebene) | 6 |
| wave | 6 | 10 |
| sip / smoke / eat (gleiche Armbewegung, anderer Gegenstand) | 6 | 8 |
| happy | 6 | 12 |
| sad | 4 | 6 |
| **Summe** | **32 Körper-Frames** | |

- Kopf-Teile: 10 Frisuren + 5 Bärte + 5 Brillen + 5 Mützen + 3 Kopfhörer = 28 Varianten × **3 Kopfhaltungen = 84 Bilder**
  (ohne Kopf-Anker wären es 28 × 32 = 896)
- Oberteile: 6 Formen × 32 Frames = 192 Frames (größter Brocken → Generator/Variation)
- Körper + Beine: je 32 Frames · Gegenstände: 4 × 3 Armhaltungen

## 7. Meilensteine (ca. 9 Abende über 2–3 Wochen)

| # | Abend | Ergebnis | Fertig, wenn … |
|---|---|---|---|
| M0 | 1 | Git-Repo (`BenjaminBiber/coffe-buddy`), Solution-Gerüst, Dockerfile + GitHub Action → Docker Hub, `deploy/docker-compose.yml` auf Hetzner, **Verbindungstest aus dem Büro** | Ein manueller Lauf der Action erzeugt `benjaminbiber/coffe-buddy:latest` auf Docker Hub, `docker compose pull && up -d` auf Hetzner startet es, und der Ping-Hub antwortet über `wss://coffee.<domain>` im Büro-WLAN |
| M1 | 1–2 (parallel) | **Art Direction:** ✅ Stil festgelegt = Referenzbilder. Pipeline steht: ChatGPT-Bild → `pixel-snap` → `segment` (Material + Stufe als Text-Raster) → `sprites.js` (Animation, Swap) → Export | Ben in idle/walk/sip steht im finalen Format (`art/claude/`) ✅ – offen: weitere Posen (wave, happy, sad) und Baukasten-Teile |
| M2 | 2–3 | Anfragen senden/empfangen über Tray, Online-Liste, Fake-User (`--user Alice`) | Zwei lokale Instanzen schicken sich Kaffee-Anfragen |
| M3 | 3–5 | **Avatar-Engine:** Compositor, Palette-Swap, Kontur, Animator, Overlay mit allen Juice-Effekten + Sound | Die Anfrage erscheint als laufender, süßer Avatar auf dem Monitor unter der Maus |
| M4 | 5–6 | Antworten, Später-Flow, Panel, Reaktions-Avatar, Cooldown, Stummschalten, Gültigkeit pro Typ | Kompletter Ablauf inkl. Erinnerung funktioniert mit Fake-Usern |
| M5 | 6–7 | PresenceMonitor + Pufferung + manuelle Status | Bei laufendem Teams-Call erscheint nichts; danach wird nachgeliefert |
| M6 | 7–8 | Avatar-Editor (Onboarding beim ersten Start), Profil in SQLite | Ein neuer Nutzer baut seinen Avatar und alle sehen ihn |
| M7 | 9 | Velopack + GitHub Releases (`BenjaminBiber/coffe-buddy`) + Autostart, Pilot im Team | Kollegen installieren per Setup.exe, Update kommt automatisch |

Die **Asset-Produktion läuft parallel ab M1** und ersetzt die Platzhalter Datei für Datei. Weil der Vertrag aus Abschnitt 5.1 von Anfang an steht, braucht es dafür keine Code-Änderungen.

**Schnittlinie, wenn es eng wird:** Kopfbedeckung, Kopfhörer und Augenfarbe → v1.1. Winken → v1.1 (Später → direkt WalkOut). Installer ohne Feinschliff. **Nicht** geschnitten werden die Juice-Effekte und die Qualität der Kern-Animationen.

## 8. Testen

- **Fake-User:** `CoffeeBuddy.exe --user Alice --data %TEMP%\cb-alice` startet beliebig viele Instanzen mit eigenem Profil.
- **Server lokal:** `docker compose up`. Der Client nutzt per `--server` die lokale Adresse.
- **Unit-Tests:** RequestService (Ablauf, Puffer, Cooldown, Später-Flow) mit `FakeTimeProvider`. Compositor-Snapshots gegen Referenz-PNGs.
- **Debug-Menü** im Tray (nur Debug-Build): „Beschäftigt simulieren“, „Test-Anfrage an mich“, „Alle Animationen abspielen“.

## 9. Risiken

| Risiko | Gegenmaßnahme |
|---|---|
| Firmen-Firewall/Proxy blockiert WebSockets | Test in M0; SignalR fällt auf SSE/Long-Polling zurück |
| KI-Assets uneinheitlich, kein echtes Pixelraster | `pixel-snap` rastert und quantisiert auf die Palette; Kopf-Anker-Konzept reduziert die Menge; Claude-Generator als Alternative |
| Windows „Nicht stören“ nicht sauber auslesbar | Mikrofon/Kamera/Präsentation decken Meetings ab; manueller „Nicht stören“-Status in der App |
| DPI-Skalierung verschmiert Pixel | Ganzzahlige Skalierung in physischen Pixeln, `NearestNeighbor`, Test bei 100/125/150 % |
| Overlay stiehlt Fokus oder blockiert Klicks | `WS_EX_NOACTIVATE`, Treffertests nur auf Buttons und Avatar |

## 10. Nachtrag: Avatar-Rig statt Sprite-Ebenen (ersetzt 5.1, 5.2 und 6)

- Der Avatar entsteht vollständig aus Code. Jedes Körperteil ist eine Maske aus einfachen Formen; ein gemeinsamer Shader setzt Kontur, Licht und Schatten. Dadurch gibt es keine Artefakte und jede Kombination passt.
- Ein Avatar ist nur noch ein kleines **Rezept**: `{ name, hair, beard, glasses, hat, top, pants, colors: { skin, hair, top, pants, shoes, accent } }`. Der Server speichert und verteilt genau dieses JSON.
- Prototyp und Konfigurator: `tools/sprite-lab/index.html` (`node tools/sprite-lab/serve.js`).
- **Für die App (M3/M6):** `rig.js` (ca. 400 Zeilen, keine Abhängigkeiten) wird 1:1 nach C# in `CoffeeBuddy.Avatar` portiert. Der Konfigurator wird als WPF-Fenster mit denselben Kacheln nachgebaut. Ein Snapshot-Test vergleicht die C#-Frames mit den PNGs aus `node export.js`.
- Dampf, Rauch, Blinzeln und Schatten bleiben Laufzeit-Effekte.

## 11. Server-Hosting: Docker-Image, Docker Compose, GitHub Action

Der Server-Teil (`CoffeeBuddy.Server`) wird nie direkt auf Hetzner gebaut. Eine GitHub Action baut ein Docker-Image und lädt es auf Docker Hub. Auf Hetzner holt Docker Compose nur noch das fertige Image.

```
GitHub → Actions → „server-image“ → Run workflow (manuell)
        │
        ▼
GitHub Action „server-image“ ── dotnet test ── docker build ──► Docker Hub  benjaminbiber/coffe-buddy:latest
                                                                     │
                                                                     ▼
Hetzner: deploy/docker-compose.yml ── docker compose pull && up -d ──► Container hinter Reverse-Proxy
```

### 11.1 Dockerfile (`src/CoffeeBuddy.Server/Dockerfile`)

- Multi-Stage: `mcr.microsoft.com/dotnet/sdk:10.0` zum Bauen, `mcr.microsoft.com/dotnet/aspnet:10.0` (bzw. `-noble-chiseled`) zur Laufzeit.
- Build-Kontext ist das Repo-Root, weil der Server `CoffeeBuddy.Shared` referenziert. Zuerst nur die `.csproj`-Dateien kopieren und `dotnet restore`, damit der Layer-Cache greift.
- Läuft als Nicht-Root-User (`app`), lauscht auf Port `8080`. TLS macht der Reverse-Proxy.
- SQLite-Datei unter `/data/coffeebuddy.db` → Volume.
- `HEALTHCHECK` auf einen Endpunkt `/health` (ASP.NET Core Health Checks).
- `.dockerignore` schließt `bin/`, `obj/`, `art/`, `tools/`, `assets/` und den Client aus, damit das Image klein bleibt.

### 11.2 GitHub Action (`.github/workflows/server-image.yml`)

| Punkt | Festlegung |
|---|---|
| Auslöser | **Nur manuell** über `workflow_dispatch` (GitHub → Actions → „server-image“ → *Run workflow*). Kein automatischer Build bei Push oder Tag. Im Dialog lässt sich der Branch bzw. Tag wählen, der gebaut wird |
| Schritte | Checkout → `dotnet test tests/CoffeeBuddy.Server.Tests` → `docker/setup-buildx-action` → `docker/login-action` → `docker/build-push-action` |
| Ziel-Image | **Immer `benjaminbiber/coffe-buddy:latest`**, fest im Workflow eingetragen. Keine weiteren Tags, jeder Lauf überschreibt `latest` |
| Plattform | `linux/amd64` (Hetzner-Cloud-Server; bei ARM-Server `linux/arm64` ergänzen) |
| Cache | `cache-from/cache-to: type=gha` für schnelle Builds |
| Secrets | `DOCKERHUB_USERNAME`, `DOCKERHUB_TOKEN` (Docker-Hub-Access-Token mit Read/Write, **nicht** das Passwort) |

Kern des Workflows:

```yaml
name: server-image
on:
  workflow_dispatch:
jobs:
  build:
    runs-on: ubuntu-latest
    steps:
      - uses: actions/checkout@v4
      - uses: actions/setup-dotnet@v4
        with: { dotnet-version: '10.0.x' }
      - run: dotnet test tests/CoffeeBuddy.Server.Tests
      - uses: docker/setup-buildx-action@v3
      - uses: docker/login-action@v3
        with:
          username: ${{ secrets.DOCKERHUB_USERNAME }}
          password: ${{ secrets.DOCKERHUB_TOKEN }}
      - uses: docker/build-push-action@v6
        with:
          context: .
          file: src/CoffeeBuddy.Server/Dockerfile
          platforms: linux/amd64
          push: true
          tags: benjaminbiber/coffe-buddy:latest
          cache-from: type=gha
          cache-to: type=gha,mode=max
```

### 11.3 Docker Compose

**Produktion (`deploy/docker-compose.yml`, liegt auf Hetzner z. B. unter `/opt/coffee-buddy/`):**

```yaml
services:
  coffee-buddy:
    image: benjaminbiber/coffe-buddy:latest
    restart: unless-stopped
    environment:
      ASPNETCORE_URLS: http://+:8080
      CoffeeBuddy__TeamKey: ${CB_TEAM_KEY}
      ConnectionStrings__Db: Data Source=/data/coffeebuddy.db
    volumes:
      - coffee-data:/data
    networks: [proxy]
    # Labels bzw. Upstream je nach vorhandenem Reverse-Proxy (Traefik-Labels oder Caddy/nginx-Eintrag auf coffee-buddy:8080)
volumes:
  coffee-data:
networks:
  proxy:
    external: true
```

- Geheimnisse (`CB_TEAM_KEY`) stehen nur in der `.env` auf dem Server, nie im Image oder im Repo. Im Repo liegt `deploy/.env.example`.
- Kein Port nach außen veröffentlicht. Der Container hängt nur im Netz des Reverse-Proxys. Der Proxy muss WebSockets durchreichen (bei nginx `Upgrade`/`Connection`-Header).
- **Update:** Action manuell starten, danach auf Hetzner `docker compose pull && docker compose up -d`.
- **Rollback:** Da es nur `latest` gibt, die Action erneut manuell starten und dabei den älteren Branch/Tag bzw. Commit-Stand wählen, dann wieder `pull && up -d`.
- **Optional später:** Automatisches Ausrollen per SSH-Schritt in der Action oder Watchtower. Für v1 bewusst manuell, damit kein SSH-Schlüssel bei GitHub liegt.
- **Backup:** Die SQLite-Datei im Volume `coffee-data` wird vom vorhandenen Hetzner-Backup erfasst oder per Cron mit `sqlite3 .backup` gesichert.

**Lokal (`docker-compose.yml` im Repo-Root):** gleiches Image `benjaminbiber/coffe-buddy:latest` wie in der Action, Port `5080:8080` veröffentlicht, fester Dev-Team-Schlüssel. Start mit `docker compose pull && docker compose up -d`. Für Änderungen am Server-Code ohne neues Image: `dotnet run --project src/CoffeeBuddy.Server`.
