# Coffee Buddy – Server auf Hetzner

Das Image `benjaminbiber/coffe-buddy:latest` baut die GitHub Action „server-image“ (nur manuell gestartet). Auf dem Server wird nichts gebaut.

## Erstinstallation

```sh
mkdir -p /opt/coffee-buddy && cd /opt/coffee-buddy
# docker-compose.yml und .env.example aus diesem Ordner hierher kopieren
cp .env.example .env    # optional: CB_CREATE_ROOM_KEY, CB_TEAM_KEY
docker network create proxy   # nur falls das Proxy-Netz noch nicht existiert
docker compose pull
docker compose up -d
```

## Räume

Wer den Client installiert, gibt beim ersten Start nur die Server-Adresse an und landet im **offenen
Bereich** (ohne Code): dort sehen sich alle, die keinen eigenen Raum gewählt haben. Eigene Räume (Gruppen)
erstellt man danach im Fenster „Räume“ (Tray-Menü → „Räume …“) oder tritt ihnen per Code bei; der Code ist
dort jederzeit wieder zu kopieren. Der Server speichert nur einen Hash des Codes. Räume sind voneinander
getrennt: Buddies, Anfragen, Nachrichten, Avatare und Stummschaltungen gelten nur im eigenen Raum.

- `CB_OPEN_LOBBY=false` → kein offener Bereich: hinein kommt man nur mit einem Raum-Code (der Client fragt
  dann beim ersten Start danach). Standard: offen.
- `CB_CREATE_ROOM_KEY` gesetzt → Räume erstellen nur mit diesem Schlüssel (Feld „Ersteller-Schlüssel“ im
  Client). Leer → jeder, der den Server erreicht (höchstens `CoffeeBuddy__RoomsPerMinute`, Standard 10/min).
- `CB_TEAM_KEY` gesetzt → fester Raum „Team“ mit diesem Schlüssel als Code. Er ist zugleich der offene
  Bereich: neue Installationen ohne Code und bestehende mit Team-Schlüssel landen zusammen dort. Die
  Datenbank wird beim Update automatisch umgestellt.

## Premium-Outfits

Manche Outfits (derzeit das Maid-Outfit, 9,99 €) sind im Editor mit Schloss und Preis markiert und werden
per Freischalt-Code für einen Nutzer dauerhaft freigeschaltet (in allen Räumen dieses Servers). Dafür
`CB_UNLOCK_SECRET` setzen (z. B. `openssl rand -base64 32`) und Codes erzeugen:

```sh
docker compose exec coffee-buddy dotnet CoffeeBuddy.Server.dll unlock-codes maid 10
```

Jeder Code (`XXXX-XXXX-XXXX-XXXX`) gilt einmal; den Verkauf (z. B. per PayPal) und das Verschicken der Codes
übernimmst du selbst. Der Server speichert nur einen Hash eingelöster Codes und ersetzt gesperrte Outfits
beim Speichern durch den Standard. Hinweis: Nutzer melden sich mit ihrem Windows-Namen an, ohne Passwort –
eine Freischaltung hängt also an diesem Namen.

Der Container veröffentlicht keinen Port. Den Reverse-Proxy (TLS) auf `coffee-buddy:8080` zeigen lassen und WebSockets durchreichen (nginx: `Upgrade`/`Connection`-Header).

## Update

GitHub → Actions → „server-image“ → *Run workflow*, danach:

```sh
docker compose pull && docker compose up -d
```

## Rollback

Es gibt nur `latest`. Die Action erneut starten und dabei den älteren Branch/Tag wählen, danach wieder `docker compose pull && docker compose up -d`.

## Backup

Die SQLite-Datei liegt im Volume `coffee-data` unter `/data/coffeebuddy.db`. Entweder vom Hetzner-Backup erfassen lassen oder per Cron sichern:

```sh
docker run --rm -v coffee-buddy_coffee-data:/data -v /opt/coffee-buddy/backup:/backup \
  alpine sh -c "apk add --no-cache sqlite >/dev/null && sqlite3 /data/coffeebuddy.db \".backup /backup/coffeebuddy-$(date +%F).db\""
```

## GIFs in Nachrichten

Im Nachrichten-Dialog lassen sich GIFs von Giphy suchen und mitschicken. Dafür auf developers.giphy.com eine App
vom Typ **API** (nicht SDK) anlegen und deren Key als `CB_GIPHY_API_KEY` setzen. Der Key bleibt auf dem Server;
die Clients suchen über den Server, der Ergebnisse 15 Minuten zwischenspeichert (Beta-Keys erlauben nur
begrenzt viele Abrufe pro Stunde). Verschickt wird nur die Giphy-Id, die Empfänger laden das Bild direkt von
`media.giphy.com`. Ohne Key bleibt die GIF-Suche leer und zeigt einen Hinweis.
