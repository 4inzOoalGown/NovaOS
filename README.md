<p align="center"><img src="assets/branding/logo.svg" width="110" alt="NovaOS-Logo"></p>
<h1 align="center">NovaOS</h1>
<p align="center">Eigene Desktopumgebung für Windows 11.<br><b>Your computer. Your rules.</b></p>

NovaOS legt einen eigenen Desktop, ein eigenes Dock, ein eigenes Startmenü und eine eigene Fensterverwaltung über Windows 11, dazu einen Dateimanager und eine Prozessübersicht. Der Windows-Kernel, alle Treiber und alle Programme bleiben unverändert, damit Spiele, Hardware und Anti-Cheat weiter funktionieren können.

**Stand: 1.1.0-alpha, Entwicklungsversion.** NovaOS läuft als normales Programm im Vorschau-Modus neben der Windows-Oberfläche. Es ersetzt den Explorer nicht, ändert keine Systemdateien und braucht im Alltag keine Administratorrechte. Nur für Regeln von Windows Update, Wiederherstellungspunkte und Dienste fragt Windows einmal nach. Windows-Einstellungen ändert es nur auf deinen Wunsch, merkt sich den alten Wert und nimmt sie auf Knopfdruck zurück.

> **Noch nicht unter Windows 11 getestet.** Ausprobiert wurde es bisher unter Linux mit Wine, die automatischen Tests laufen auch unter Windows Server 2025. Was geprüft ist und was nicht, steht im [Teststand](docs/TESTSTAND.md). 1.0.0 erscheint erst nach dem [Test unter Windows 11](docs/WINDOWS-TEST.md).

![Desktop mit Widgets, Dock und Startmenü](docs/bilder/desktop.jpg)

| Designs | Schnellzugriff | Fensterübersicht |
| --- | --- | --- |
| ![Galerie der Designs](docs/bilder/designs.jpg) | ![Schnellzugriff](docs/bilder/schnellzugriff.jpg) | ![Fensterübersicht](docs/bilder/uebersicht.jpg) |

| Nova Explorer | Nova Monitor |
| --- | --- |
| ![Nova Explorer](docs/bilder/explorer.jpg) | ![Nova Monitor](docs/bilder/monitor.jpg) |

| Datenschutz | Aufräumen |
| --- | --- |
| ![Datenschutz](docs/bilder/datenschutz.jpg) | ![Aufräumen](docs/bilder/aufraeumen.jpg) |

| Nova Store, mit Testdaten | Installation bestätigt und in der Warteschlange |
| --- | --- |
| ![Nova Store](docs/bilder/store.jpg) | ![Aufträge](docs/bilder/store-auftraege.jpg) |

| Setup: Bestandteile wählen | Setup: Vorschau der Änderungen |
| --- | --- |
| ![Bestandteile wählen](docs/bilder/setup.jpg) | ![Vorschau](docs/bilder/setup-vorschau.jpg) |

| Ersteinrichtung | Bestandteile in den Einstellungen |
| --- | --- |
| ![Ersteinrichtung](docs/bilder/ersteinrichtung.jpg) | ![Bestandteile](docs/bilder/bestandteile.jpg) |

| Nova Update, mit Testdaten | Regeln für Windows Update |
| --- | --- |
| ![Nova Update](docs/bilder/update.jpg) | ![Regeln](docs/bilder/update-regeln.jpg) |

| Kontrastdesign | Textgröße 150 % |
| --- | --- |
| ![Kontrastdesign](docs/bilder/kontrast.jpg) | ![Große Schrift](docs/bilder/grosse-schrift.jpg) |

| Selbstprüfung, unter Wine mit erwarteten Fehlern |
| --- |
| ![Selbstprüfung](docs/bilder/selbstpruefung.jpg) |

| Nova Gaming Hub, mit Beispieldaten | Gaming-Modus |
| --- | --- |
| ![Nova Gaming Hub](docs/bilder/spiele.jpg) | ![Gaming-Modus](docs/bilder/gaming-modus.jpg) |

<sub>Aufgenommen unter Wine. Dort fehlen die Glaseffekte und die Schrift von Windows 11, Netzwerk und Bluetooth der Testumgebung und die Live-Bilder der Fenster.</sub>

## Ausprobieren

1. `NovaOS-1.1.0-alpha-win-x64.zip` entpacken
2. `NovaOS-Setup.exe` starten und NovaOS installieren, oder ohne Installation direkt `NovaOS.exe` starten
3. Beenden mit Rechtsklick auf Dock oder Desktop, dann „NovaOS beenden“

Die ausführliche Anleitung mit Hinweisen zu SmartScreen, Notfallmodus und Entfernen steht in [docs/INSTALLATION.md](docs/INSTALLATION.md).

## Was es schon gibt

| Bereich | Funktionen |
| --- | --- |
| Nova Installer | Installation ohne Administratorrechte, Profile und einzelne Bestandteile, Prüfung von System, Speicherplatz und Dateien, Vorschau, Reparatur, vollständiges Entfernen, auch über „Installierte Apps“ in Windows |
| Nova Desktop | Dateien des echten Desktop-Ordners, Mehrfachauswahl, Ziehen und Ablegen, Umbenennen, Papierkorb, Kontextmenüs, automatische oder freie Anordnung, verschiebbare Widgets für Uhr, Auslastung, Kalender, Netzwerk und Notizen, eigener Hintergrund je Bildschirm |
| Nova Dock | Angeheftete und laufende Programme, Fenstervorschau, Sortieren per Ziehen, vier Bildschirmränder, automatisches Ausblenden, Uhr mit Kalender, Schnellzugriff mit WLAN, Bluetooth, Lautstärke und virtuellen Desktops, Benachrichtigungen, auf Wunsch ein Dock je Bildschirm |
| Fenster | Übersicht aller offenen Fenster, Anordnen in Hälften, Vierteln und Dritteln, mehrere Fenster nebeneinander, „Desktop anzeigen“, Verschieben auf einen anderen Bildschirm |
| Nova Launcher | Installierte Programme, Sofortsuche in Programmen, Dateien, offenen Fenstern und Einstellungen, Rechner, Ordner, Sortieren per Ziehen, eigene Kategorien, zuletzt Verwendetes, Sperren bis Herunterfahren |
| Nova Explorer | Tabs, geteilte Ansicht, Vorschau für Bilder und Texte, Ziehen und Ablegen, Suche in Unterordnern, ZIP packen und entpacken, Rückgängig |
| Nova Monitor | Prozesse mit CPU, Speicher und Ein-/Ausgabe, Verläufe für Prozessor, Speicher, Datenträger, Netzwerk und Grafik, Autostart-Einträge ein- und ausschalten, Dienste, Speicher und Nutzung je Programm, Leistungsmodus für Spiele und lokale KI |
| Nova Store | Programme suchen, installieren, aktualisieren und entfernen mit WinGet, Auswahl nach Kategorien, Favoriten, mehrere auf einmal, Herausgeber und Signatur, Paketquellen |
| Nova Update | Updates von Windows anzeigen und einordnen, Verlauf, Pausen, Aufschub, Treiber, Nutzungszeit, Neustart planen, neue Versionen von NovaOS suchen. Installiert wird in Windows |
| Nova Gaming Hub | Spiele von Steam, Epic Games, Xbox und Battle.net in einer Bibliothek, eigene Spiele, Spielzeit, Favoriten, Profile je Spiel, Gaming-Modus, Bedienung mit Controller |
| Datenschutz | Acht dokumentierte Windows-Einstellungen, von der Werbe-ID bis zu Feedback-Anfragen, einzeln umkehrbar |
| Aufräumen | Temporäre Dateien, Absturzabbilder, Fehlerberichte, Shader-Zwischenspeicher und Papierkorb, erst ansehen, dann löschen; große Dateien finden |
| Energie | Energiesparplan wählen, Zeiten für Bildschirm und Standby |
| Nova Settings | Ersteinrichtung in vier Schritten, Bestandteile ein- und ausschalten, Designs mit Galerie, eigene Designs speichern und als Datei weitergeben, hell und dunkel, Akzentfarbe, Transparenz, Animationen, Deutsch und Englisch, Export, Import, Zurücksetzen |
| Barrierefreiheit | Farben aus den Kontrastdesigns von Windows, Textgröße bis 150 % oder wie in Windows, Dock und Menüs mit der Tastatur, Namen für Bildschirmleser |
| Selbstprüfung | Zeigt, welche Windows-Funktionen auf deinem PC antworten, mit Bericht ohne persönliche Daten |
| Sicherung und Rückkehr | Tägliche Sicherungen der Einstellungen, Änderungsprotokoll, jede Änderung an Windows einzeln oder ganz zurücknehmen, Wiederherstellungspunkte, Neustart nach Abstürzen, Notfallmodus, vollständig entfernen |

Neu in 1.1.0-alpha ist der Leistungsmodus im Nova Monitor. Mit 1.0.0-rc2 kam dort die Seite „Nutzung“. Mit rc1 kamen das Handbuch, eine automatische Prüfung des Pakets, auch in der Windows-Sandbox, und viele Korrekturen für den Dauerbetrieb. Einzelheiten stehen in den [Änderungen](CHANGELOG.md).

Was Windows nicht erlaubt, baut NovaOS nicht nach: Fenster anderer Programme lassen sich nicht zwischen virtuellen Desktops verschieben, und Benachrichtigungen zeigt NovaOS nur, wenn Windows sie herausgibt und du zugestimmt hast.

Der Stand jedes Punkts steht in der [Roadmap](ROADMAP.md).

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

- [Handbuch](docs/HANDBUCH.md)
- [Installation, Notfall und Entfernen](docs/INSTALLATION.md)
- [Test unter Windows 11](docs/WINDOWS-TEST.md)
- [Teststand](docs/TESTSTAND.md)
- [Architektur](ARCHITECTURE.md)
- [Roadmap](ROADMAP.md) und [Änderungen](CHANGELOG.md)
- [Mitarbeit](CONTRIBUTING.md) und [Sicherheit](SECURITY.md)

## Früheres NovaOS

Bis Version 0.3.0 war NovaOS ein Betriebssystem mit eigenem Bootloader, Kernel und Dateisystem. Dieser Stand bleibt vollständig im Branch `legacy/novaos-core` und unter dem Tag `novaos-core-0.3.0` erhalten.

## Lizenz

Der Quellcode ist öffentlich einsehbar, alle Rechte bleiben beim Inhaber des Repositorys. Nutzung, Veränderung und Weitergabe nur mit dessen Erlaubnis. Eine Gewährleistung gibt es nicht. NovaOS enthält keine Windows-Dateien. Fremde Bestandteile stehen unter [Drittanbieter](docs/DRITTANBIETER.md). Windows ist eine Marke von Microsoft, NovaOS steht in keiner Verbindung zu Microsoft.
