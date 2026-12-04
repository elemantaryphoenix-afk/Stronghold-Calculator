# CLAUDE.md – Stronghold Ring Tracker

## Projektziel
Eine Desktop-App für **Windows 11** (plus eine Web-App mit derselben Logik), die alle 8 Stronghold-Ringe einer Minecraft-**Java-Edition**-Welt grafisch darstellt.
Der Nutzer trägt gefundene Strongholds ein. Die App schätzt daraus die ungefähren Positionen der übrigen Strongholds im selben Ring und zeigt sie als ablesbare Koordinaten an.
Ein Seed wird **nicht** benötigt. Gedacht ist die App für Server, deren Seed man nicht kennt.

## Tech-Stack
- **C# / .NET 8**, **WPF**
- MVVM, ohne schweres Framework. `CommunityToolkit.Mvvm` ist erlaubt.
- Persistenz: JSON-Dateien über `System.Text.Json` in `%AppData%\StrongholdTracker\`
- Web-App: **Blazor WebAssembly** (.NET 8), speichert im Browser (localStorage) im selben JSON-Format
- IDE: Visual Studio 2022 oder VS Code
- Weitere NuGet-Pakete nur nach Rückfrage hinzufügen.

### Befehle
```
dotnet build
dotnet run --project src/StrongholdTracker
dotnet test
dotnet publish src/StrongholdTracker -c Release -r win-x64 --self-contained true -p:PublishSingleFile=true
dotnet run --project src/StrongholdTracker.Web
dotnet publish src/StrongholdTracker.Web -c Release
```
Die Web-App ist rein statisch (Ausgabe in `bin/Release/net8.0/publish/wwwroot`). Manche Hoster (z. B. Claude-Artifacts)
reservieren Namen mit `_`: dann den Ordner `_framework` in `framework` umbenennen, `index.html` findet beide.

### Veröffentlichung (GitHub Actions)
- Web-App: `.github/workflows/pages.yml` baut bei jedem Push auf `main` und veröffentlicht auf GitHub Pages.
- Desktop-App: Tag `vX.Y.Z` pushen (oder den Workflow manuell starten) → `.github/workflows/release.yml`
  erstellt ein Release mit `StrongholdTracker.exe`. Text dazu: `.github/release-notes.md`.

## Projektstruktur
```
src/StrongholdTracker/
  Models/        Ring, Stronghold, World (reine Datenklassen)
  Services/      RingMath (Schätzlogik), WorldStorage (JSON laden/speichern)
  ViewModels/
  Views/         MainWindow, RingMapControl (Canvas-Zeichnung)
src/StrongholdTracker.Web/       Blazor-WebAssembly-App. Bindet Models/, Services/ und
                                 ViewModels/StatusOption.cs der Desktop-App als verlinkte Dateien ein (keine Kopien).
tests/StrongholdTracker.Tests/   xUnit, vor allem für RingMath
```

## Minecraft-Fakten (Java Edition, nicht ändern)
Die Strongholds liegen in 8 konzentrischen Ringen um den Ursprung (0, 0). Insgesamt sind es 128.

| Ring | Anzahl | Min. Abstand (Blöcke) | Max. Abstand (Blöcke) |
|------|--------|-----------------------|-----------------------|
| 1 | 3  | 1.280  | 2.816  |
| 2 | 6  | 4.352  | 5.888  |
| 3 | 10 | 7.424  | 8.960  |
| 4 | 15 | 10.496 | 12.032 |
| 5 | 21 | 13.568 | 15.104 |
| 6 | 28 | 16.640 | 18.176 |
| 7 | 36 | 19.712 | 21.248 |
| 8 | 9  | 22.784 | 24.320 |

- Mittlerer Radius von Ring *i* (0-basiert): `2048 + 3072 * i` Blöcke
- Die Strongholds eines Rings liegen ungefähr gleichmäßig verteilt, im Abstand von `360° / Anzahl`. Der Startwinkel pro Ring ist zufällig.
- Jeder Stronghold kann durch Zufall beim Abstand und durch Biom-Ausrichtung leicht von seiner idealen Position abweichen (Winkel ± einige Grad, Radius innerhalb des Ringbands).
- Koordinatensystem: +X = Osten, +Z = Süden. Auf der Karte zeigt **+Z nach unten**, wie auf einer Minecraft-Karte.
- **Bedrock Edition** hat dieses Ringsystem nicht und wird nicht unterstützt. Das soll in der UI klar sichtbar sein.

## Schätzlogik (`RingMath`)
1. Ring bestimmen: Der Abstand `sqrt(x² + z²)` des eingetragenen Strongholds legt den Ring fest. Liegt der Wert außerhalb aller Ringbänder, gibt es eine Warnung, und der Nutzer wählt den Ring manuell.
2. Winkel: `atan2(z, x)`
3. Für jeden noch fehlenden Slot `k` im Ring: `winkel_k = winkel_gefunden + k * (2π / Anzahl)`. Position = mittlerer Radius × (cos, sin).
4. Bei **mehreren** gefundenen Strongholds im selben Ring den Startwinkel als Kreismittel ihrer Offsets berechnen, nicht als einfaches arithmetisches Mittel.
5. Jede Schätzung wird als **Suchzone** angezeigt, also als Ringsegment mit Winkeltoleranz (Standard ±10°, einstellbar) über die volle Ringbreite. Zusätzlich gibt es einen Mittelpunkt mit runden Koordinaten zum Ablesen.
6. Ohne gefundenen Stronghold im Ring: nur das Ringband zeigen, keine Schätzpunkte.
7. Die Logik muss rein und testbar sein, ohne UI-Abhängigkeiten. Für jede Regel oben gibt es Unit-Tests.

## Features (MVP)
- Zoom- und verschiebbare Karte (Mausrad, Drag) mit allen 8 Ringbändern, Ursprung und Koordinatengitter
- Stronghold eintragen: X/Z-Eingabe und optional Name/Notiz. Status: *gefunden*, *Portal aktiviert*, *geplündert*
- Geschätzte Positionen werden halbtransparent dargestellt, gefundene Strongholds deutlich
- Seitenleiste mit Liste pro Ring: gefunden oder geschätzt, Koordinaten, Entfernung und Richtung von einer eingebbaren Spielerposition
- Klick auf eine Koordinate kopiert `X Z` in die Zwischenablage
- Mehrere Welten bzw. Server verwalten, je eine JSON-Datei
- Automatisch speichern bei jeder Änderung
- Export/Import einer Welt als JSON (gleiches Format wie die Speicherdateien), in Desktop- und Web-App.
  Existiert die Welt schon: ersetzen oder als Kopie importieren. Desktop zusätzlich „Aus Zwischenablage importieren“.

## Später (nicht ohne Auftrag umsetzen)
- Nether-Koordinaten (÷ 8) zusätzlich anzeigen
- Triangulation aus zwei Eye-of-Ender-Würfen

## UI-Stil
- Dunkles Theme, gut lesbar
- Ringfarben unterscheidbar, kein reines Rot/Grün als einziges Unterscheidungsmerkmal
- UI-Sprache: **Deutsch**. Code, Bezeichner und Kommentare: Englisch

## Arbeitsregeln
- Nur ändern, was ausdrücklich verlangt wurde. Kein ungefragtes Refactoring, keine Zusatzfeatures.
- Vor größeren Strukturentscheidungen (neue Abhängigkeit, Architekturänderung, Dateiformat) kurz nachfragen.
- Die Ringdaten oben sind fest. Nicht „korrigieren“, ohne mit Quelle Rückfrage zu halten.
- Nach Änderungen an `RingMath` immer `dotnet test` ausführen.
- `Models/` und `Services/` werden von Desktop-App, Web-App und Tests gemeinsam genutzt: dort keine WPF- oder Browser-Abhängigkeiten.
- Das JSON-Format abwärtskompatibel halten. Bei Änderungen ein `version`-Feld nutzen und alte Dateien migrieren.
