# Mitarbeit

Beiträge stehen wie NovaOS unter der [GPL-3.0](LICENSE).

## Einrichten

- Windows 11 mit .NET SDK 10
- unter Linux lassen sich das Projekt bauen und die Unit-Tests ausführen

```powershell
powershell -ExecutionPolicy Bypass -File scripts\build.ps1 -Configuration Debug
```

Das Skript baut alles und führt alle Tests aus. Die Integrationstests öffnen dabei kurz Desktop, Dock und Startmenü. Sie nutzen einen eigenen Datenordner. Eine laufende NovaOS-Instanz vorher beenden.

## Regeln

- Nur dokumentierte Windows-Schnittstellen, keine geschützten Systemdateien
- Kein Code in fremden Prozessen, keine Eingriffe in Spiele oder Anti-Cheat
- Keine Administratorrechte im normalen Betrieb, sonst über die Benutzerkontensteuerung
- Keine Telemetrie, keine Werbung, kein Kontozwang
- Nur echte Messwerte. Was nicht lesbar ist, wird als nicht verfügbar gezeigt
- Jede Systemänderung ist erklärt und umkehrbar
- Nichts gilt als fertig, bevor es umgesetzt und getestet ist
- Neue fremde Pakete nur mit gutem Grund

## Code

- Logik ohne Windows-Bezug gehört nach `NovaOS.Core` und bekommt Unit-Tests
- Farben, Abstände und Symbole kommen aus `NovaOS.UI`
- Jeder Text steht in `de.json` und `en.json`, ein Test prüft die Vollständigkeit
- Kommentare nur als kurze Beschriftung, Erklärungen gehören in die Dokumentation
- Commit-Nachrichten: eine kurze Zeile

## Vor einem Commit

1. `scripts/build.ps1` läuft ohne Fehler und Warnungen durch
2. `CHANGELOG.md`, `ROADMAP.md`, `docs/TESTSTAND.md` und `docs/HANDBUCH.md` sind aktuell

## Veröffentlichen

1. Version in `Directory.Build.props` setzen, für eine fertige Version `VersionSuffix` leer lassen
2. `scripts/build.ps1 -Package` ausführen und das Paket mit `scripts/sandbox.ps1` prüfen
3. [Test unter Windows 11](docs/WINDOWS-TEST.md) durchgehen, Ergebnisse in den Teststand eintragen
4. Tag `v` plus Version pushen, zum Beispiel `v1.0.0`. GitHub baut, prüft und legt einen Entwurf an
5. Entwurf ansehen und von Hand veröffentlichen
