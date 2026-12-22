<p align="center"><img src="assets/branding/logo.svg" width="110" alt="NovaOS-Logo"></p>
<h1 align="center">NovaOS</h1>
<p align="center">Eigene Desktopumgebung für Windows 11.<br><b>Your computer. Your rules.</b></p>

NovaOS legt einen eigenen Desktop, ein eigenes Dock und ein eigenes Startmenü über Windows 11. Der Windows-Kernel, alle Treiber und alle Programme bleiben unverändert, damit Spiele, Hardware und Anti-Cheat weiter funktionieren können.

**Stand: 0.1.0-alpha.** NovaOS läuft als normales Programm im Vorschau-Modus neben der Windows-Oberfläche. Es ersetzt den Explorer nicht, ändert keine Systemdateien und keine Registry-Einträge, trägt sich nicht in den Autostart ein und braucht keine Administratorrechte. Nach dem Beenden ist alles wie vorher.

> **Noch nicht unter Windows 11 getestet.** Gebaut und ausprobiert wurde bisher unter Linux mit Wine. Was geprüft ist und was nicht, steht im [Teststand](docs/TESTSTAND.md).

![Desktop mit Dock und Startmenü](docs/bilder/desktop.jpg)

<sub>Aufgenommen unter Wine. Dort fehlen die Glaseffekte und die Schrift von Windows 11.</sub>

## Ausprobieren

1. `NovaOS-0.1.0-alpha-win-x64.zip` entpacken
2. `NovaOS.exe` starten
3. Beenden mit Rechtsklick auf Dock oder Desktop, dann „NovaOS beenden“

Die ausführliche Anleitung mit Hinweisen zu SmartScreen, Notfallmodus und Entfernen steht in [docs/INSTALLATION.md](docs/INSTALLATION.md).

## Was es schon gibt

| Bereich | Funktionen |
| --- | --- |
| Nova Desktop | Dateien des echten Desktop-Ordners, Mehrfachauswahl, Ziehen und Ablegen, Umbenennen, Papierkorb, Kontextmenüs, automatische oder freie Anordnung, Uhr und Auslastung, eigenes Hintergrundbild |
| Nova Dock | Angeheftete und laufende Programme, Fensterliste, Sortieren per Ziehen, vier Bildschirmränder, Größe, automatisches Ausblenden, Netzwerk, Lautstärke, Akku, Uhr mit Kalender |
| Nova Launcher | Installierte Programme, Sofortsuche in Programmen und Einstellungen, Rechner, Angeheftetes, zuletzt Verwendetes, Sperren bis Herunterfahren |
| Nova Settings | Hell und dunkel, Akzentfarbe, Transparenz, Animationen, Deutsch und Englisch, Export, Import, Zurücksetzen |
| Sicherheit | Notfallmodus nach wiederholten Abstürzen, Sicherungskopie der Einstellungen, lokales Protokoll |

Dateimanager, Task-Manager, Store, Gaming Hub, Update-Verwaltung und Installer sind geplant und noch nicht vorhanden. Der Stand jedes Punkts steht in der [Roadmap](ROADMAP.md).

## Selbst bauen

Benötigt wird das [.NET SDK 10](https://dotnet.microsoft.com/download/dotnet/10.0).

```powershell
winget install Microsoft.DotNet.SDK.10
```

Entwicklungsversion mit eigenem Datenordner starten:

```powershell
powershell -ExecutionPolicy Bypass -File scripts\start.ps1
```

Bauen, testen und ZIP erstellen, Ergebnis in `artifacts`:

```powershell
powershell -ExecutionPolicy Bypass -File scripts\build.ps1 -Package
```

## Dokumentation

- [Installation, Notfall und Entfernen](docs/INSTALLATION.md)
- [Teststand](docs/TESTSTAND.md)
- [Architektur](ARCHITECTURE.md)
- [Roadmap](ROADMAP.md) und [Änderungen](CHANGELOG.md)
- [Mitarbeit](CONTRIBUTING.md) und [Sicherheit](SECURITY.md)

## Früheres NovaOS

Bis Version 0.3.0 war NovaOS ein Betriebssystem mit eigenem Bootloader, Kernel und Dateisystem. Dieser Stand bleibt vollständig im Branch `legacy/novaos-core` und unter dem Tag `novaos-core-0.3.0` erhalten.

## Lizenz

Die eigenen Komponenten sollen Open Source werden. Eine Lizenz ist noch nicht festgelegt, bis dahin gelten die üblichen Urheberrechte. NovaOS enthält keine Windows-Dateien. Windows ist eine Marke von Microsoft, NovaOS steht in keiner Verbindung zu Microsoft.
