# YATs – Yet Another Timesaver

YATs ist eine webbasierte Zeiterfassung. Zeiteinträge lassen sich über eine Formularansicht buchen und in einem Wochen- bzw. Monatskalender anzeigen, bearbeiten und löschen.

## Funktionen

- **Login / Logout** mit Cookie-Authentifizierung (Sitzung 8 Stunden, gleitende Verlängerung). Alle Seiten außer dem Login sind geschützt.
- **Zeiterfassung** (`/zeiterfassung`): Zeiteinträge mit Titel, Start- und optionaler Endzeit anlegen.
- **Kalender** (`/calendar`): Wochen- und Monatsansicht (Radzen Scheduler) mit Dialogen zum Anlegen, Bearbeiten und Löschen von Einträgen.
- **Wochenansicht-Einstellungen**: Wochenstart (Wochentag) wählen und optional nur die Arbeitswoche anzeigen. Die Einstellungen werden im Browser gespeichert.
- **Zeitzonen**: Einträge werden in der Datenbank in UTC gespeichert und in der Oberfläche in der Zeitzone `Europe/Berlin` angezeigt.
- **Validierung**: Die Endzeit muss nach der Startzeit liegen.
- **Mehrsprachigkeit**: Englisch (Standard) und Deutsch, Umschaltung über `/culture/set`.

## Technologie

| Bereich       | Technologie                                        |
|---------------|----------------------------------------------------|
| Framework     | .NET 10, ASP.NET Core, Blazor Server (interaktiv)  |
| UI            | [Radzen Blazor](https://blazor.radzen.com/), Bootstrap |
| Datenbank     | PostgreSQL über EF Core (Npgsql); lokal optional In-Memory |
| Authentifizierung | Cookie-Authentifizierung                       |
| CI/CD         | GitHub Actions, Deployment auf Azure Web App       |

## Projektstruktur

```
YATs.slnx
Yet Another Timesaver/
├── Backend/          # Datenmodell (TimeEntry), AppDbContext, TimeService, Migrationen, Ressourcen (de/en)
├── Components/
│   ├── Layout/       # MainLayout, Navigationsmenü, Reconnect-Dialog
│   └── Pages/        # Home, Login, Calendar, Zeiterfassung, Add-/Edit-Dialoge, Einstellungen
├── Properties/       # launchSettings.json
├── wwwroot/          # Statische Dateien (CSS, JS, Icons, Bootstrap)
├── Program.cs        # Konfiguration, Authentifizierung, Lokalisierung, Endpunkte
└── appsettings*.json
```

## Voraussetzungen

- [.NET 10 SDK](https://dotnet.microsoft.com/download)
- Optional: PostgreSQL für dauerhafte lokale Speicherung
- Optional: `dotnet-ef` (als lokales Tool in `.config/dotnet-tools.json` hinterlegt)

## Einrichtung

1. Repository klonen:
   ```bash
   git clone https://github.com/Chuu2byou/YATs.git
   cd YATs
   ```
2. Anwendung direkt starten. In `Development` wird standardmäßig eine In-Memory-Datenbank verwendet; Docker, PostgreSQL und eine lokale Konfigurationsdatei sind dafür nicht erforderlich. Falls bereits eine lokale `appsettings.Development.json` existiert, wird ein darin enthaltener Connection String ohne `Database:UsePostgres: true` ignoriert.

## Starten

```bash
dotnet run --project "Yet Another Timesaver"
```

Standardmäßig ist die Anwendung unter `https://localhost:7230` bzw. `http://localhost:5083` erreichbar.

Die lokalen Zeiteinträge bleiben für alle Benutzer in diesem laufenden App-Prozess verfügbar, werden aber beim Beenden oder Neustarten der Anwendung gelöscht. Sie werden weder in eine Datei geschrieben noch mit anderen App-Instanzen geteilt.

### PostgreSQL lokal verwenden

Für dauerhafte lokale Daten kann stattdessen eine erreichbare PostgreSQL-Datenbank verwendet werden. Kopiere `Yet Another Timesaver/appsettings.Development.example.json` nach `Yet Another Timesaver/appsettings.Development.json`, setze dort `Database:UsePostgres` auf `true` und trage den passenden `ConnectionStrings:DefaultConnection` ein. Die lokale Konfigurationsdatei ist ignoriert und wird nicht committet.

Vor dem ersten Start mit PostgreSQL die Migrationen anwenden:

```bash
dotnet tool restore
dotnet ef database update --project "Yet Another Timesaver"
```

## Tests

Die .NET-Unit-Tests verwenden eine In-Memory-Datenbank und benötigen kein PostgreSQL. Sie prüfen:

- `TimeService`: Einträge anlegen, laden, aktualisieren und löschen; Verhalten bei fehlenden IDs und ungültigen Zeitbereichen.
- Zeitumrechnung: UTC und Berliner Ortszeit im Winter und Sommer sowie Zeitpunkte an den Sommerzeit-Umstellungen; offene Endzeiten bleiben leer.
- Zeiterfassungskomponente mit bUnit: Starten, Beenden und Wiederherstellen offener Sitzungen, Löschen einer aktiven Sitzung sowie Tages- und Wochensummen mit Anzeige des heutigen Eintrags.

```bash
dotnet test YATs.slnx
```

Die Tests prüfen keine PostgreSQL-Integration, Authentifizierung oder Kalenderansichten im Browser.

### Anmeldung

Aktuell ist ein fest codierter Test-Zugang hinterlegt (nur für Entwicklung, `Program.cs`):

| Benutzer | Passwort   |
|----------|------------|
| `admin`  | `Start123` |

> Hinweis: Dieser Zugang ist nur ein Platzhalter und darf nicht produktiv verwendet werden.

## Datenbank-Migrationen

Migrationen sind nur für PostgreSQL relevant; die lokale In-Memory-Datenbank wird bei jedem App-Start frisch erstellt. PostgreSQL muss in Development über `Database:UsePostgres` aktiviert sein, bevor Migrationen erstellt oder angewendet werden.

Neue Migration nach Änderungen am Modell erstellen:

```bash
dotnet ef migrations add <Name> --project "Yet Another Timesaver" --output-dir Backend/Migrations
dotnet ef database update --project "Yet Another Timesaver"
```

## Deployment

Bei jedem Push auf `main` baut der GitHub-Actions-Workflow (`.github/workflows`) die Anwendung (`dotnet publish -c Release`) und veröffentlicht sie in der Azure Web App `yats`. Der Workflow lässt sich auch manuell starten (`workflow_dispatch`).

## Mitarbeit

- Entwicklung in eigenen Branches, Änderungen per Pull Request nach `main`.
- Der Code-Stil wird über `.editorconfig` vorgegeben (z. B. UTF-8 ohne BOM, file-scoped Namespaces).
- Der Lint-Workflow prüft mit `dotnet format --verify-no-changes --severity error`; Formatfehler einschließlich Kommentar- und Leerraumänderungen blockieren ihn, Analyzer-Warnungen nicht.

## Lizenz

Siehe [LICENSE](LICENSE).
