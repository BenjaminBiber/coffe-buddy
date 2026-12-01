# Client-Release

Der Windows-Client wird mit [Velopack](https://velopack.io) verteilt: ein `CoffeeBuddy-win-Setup.exe`
zur Erstinstallation, danach aktualisiert sich der Client selbst aus den GitHub Releases von
`BenjaminBiber/coffe-buddy` (öffentlich, ohne Token).

## Ablauf

1. **Version wählen** (SemVer, größer als das letzte Release, z. B. `1.3.0`).
2. **Workflow starten:** GitHub → Actions → `client-release` → *Run workflow*, Version eintragen.
   Die Server-URL kommt aus der Repo-Variable `COFFEE_SERVER_URL` (Settings → Variables) oder aus
   der optionalen Eingabe `server_url`. Der Workflow testet, published (win-x64, self-contained),
   packt mit `vpk pack` und veröffentlicht das Release `v<version>` mit `vpk upload github`.
3. **Erstinstallation:** Kollegen laden `CoffeeBuddy-win-Setup.exe` aus dem Release und starten es.
   Die Installation landet unter `%LOCALAPPDATA%\CoffeeBuddy`, Autostart (`HKCU\…\Run\CoffeeBuddy`)
   wird gesetzt und bei Deinstallation wieder entfernt.
4. **Team-Schlüssel:** Er ist nicht im Build enthalten. Der Client fragt ihn beim ersten Start ab
   und speichert ihn in den lokalen Einstellungen.
5. **Updates:** Der Client prüft beim Start und alle 6 Stunden, lädt neue Versionen im Hintergrund
   und installiert sie beim nächsten Neustart – oder sofort über den Tray-Eintrag
   „Update bereit – Neustart“. Fehler (z. B. offline) werden nur geloggt.

## Lokal ausprobieren (ohne Upload)

```powershell
dotnet tool install -g vpk
dotnet publish src/CoffeeBuddy.Client -p:PublishProfile=win-x64 -p:Version=0.0.1 -p:DefaultServerUrl=https://coffee.example.org -o $env:TEMP\cb-publish
vpk pack -u CoffeeBuddy -v 0.0.1 -p $env:TEMP\cb-publish -e CoffeeBuddy.Client.exe --packTitle "Coffee Buddy" --icon src/CoffeeBuddy.Client/Assets/app.ico --splashImage art/branding/splash.png -o $env:TEMP\cb-releases
```

In `cb-releases` liegen danach `CoffeeBuddy-win-Setup.exe`, das Full-Paket (`.nupkg`) und
`releases.win.json`. Beim Start aus `dotnet run`/Debug ist der Client nicht installiert; die
Update-Prüfung wird dann still übersprungen.
