# Client-Release

Der Windows-Client wird mit [Velopack](https://velopack.io) verteilt: ein `CoffeeBuddy-win-Setup.exe`
zur Erstinstallation, danach aktualisiert sich der Client selbst aus den GitHub Releases von
`BenjaminBiber/coffe-buddy` (öffentlich, ohne Token).

## Ablauf

1. **Version wählen** (SemVer, größer als das letzte Release, z. B. `1.3.0`).
2. **Workflow starten:** GitHub → Actions → `client-release` → *Run workflow*, Version eintragen.
   Der Workflow testet, published (win-x64, self-contained), packt mit `vpk pack` und
   veröffentlicht das Release `v<version>` mit `vpk upload github`. Der Build enthält **keinen
   Server** – ein Release passt für jeden.
3. **Erstinstallation:** Wer will, lädt `CoffeeBuddy-win-Setup.exe` aus dem Release und startet es.
   Die Installation landet unter `%LOCALAPPDATA%\CoffeeBuddy`, Autostart (`HKCU\…\Run\CoffeeBuddy`)
   wird gesetzt und bei Deinstallation wieder entfernt.
4. **Server und Raum:** Beim ersten Start fragt der Client nach der Server-Adresse und danach, ob
   man einem Raum beitritt (Raum-Code) oder einen neuen erstellt. Beides landet in den lokalen
   Einstellungen; verwaltet und gewechselt wird später im Fenster „Räume“ (Tray-Menü → „Räume …“).
5. **Updates:** Der Client prüft beim Start und alle 6 Stunden, lädt neue Versionen im Hintergrund
   und installiert sie beim nächsten Neustart – oder sofort über den Tray-Eintrag
   „Update bereit – Neustart“. Fehler (z. B. offline) werden nur geloggt.

## Lokal ausprobieren (ohne Upload)

```powershell
dotnet tool install -g vpk
dotnet publish src/CoffeeBuddy.Client -p:PublishProfile=win-x64 -p:Version=0.0.1 -o $env:TEMP\cb-publish
vpk pack -u CoffeeBuddy -v 0.0.1 -p $env:TEMP\cb-publish -e CoffeeBuddy.Client.exe --packTitle "Coffee Buddy" --icon src/CoffeeBuddy.Client/Assets/app.ico --splashImage art/branding/splash.png -o $env:TEMP\cb-releases
```

In `cb-releases` liegen danach `CoffeeBuddy-win-Setup.exe`, das Full-Paket (`.nupkg`) und
`releases.win.json`. Beim Start aus `dotnet run`/Debug ist der Client nicht installiert; die
Update-Prüfung wird dann still übersprungen.
