# Coffee Buddy

Windows-Tray-App, mit der Kollegen sich Kaffee, Wasser, Zigarette oder Mittag anbieten – mit animiertem Avatar. Fachliche Grundlage: [docs/PLAN.md](docs/PLAN.md).

## Solution

| Projekt | Ziel | Inhalt |
| --- | --- | --- |
| `src/CoffeeBuddy.Shared` | net10.0 | DTOs, Hub-Verträge |
| `src/CoffeeBuddy.Server` | net10.0 | ASP.NET Core + SignalR |
| `src/CoffeeBuddy.Avatar` | net10.0-windows | Avatar-Rendering (WPF) |
| `src/CoffeeBuddy.Client` | net10.0-windows | WPF-Tray-App |
| `tests/*` | | xUnit-Tests je Projekt |

## Befehle

```
dotnet build CoffeeBuddy.sln -c Debug
dotnet test CoffeeBuddy.sln
dotnet run --project src/CoffeeBuddy.Server        # http://localhost:5080, GET /health
dotnet run --project src/CoffeeBuddy.Client -- --user Alice --data %TEMP%\cb-alice --server http://localhost:5080
```

Sprite-Lab: `cd tools/sprite-lab && npm ci`, dann `node export.js`.

Der Dev-Team-Schlüssel `dev-team-key` steht in `appsettings.Development.json` und gilt nur lokal. Echte Schlüssel gehören nicht ins Repo.
