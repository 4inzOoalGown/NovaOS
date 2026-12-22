# Roadmap

Stand: Version 0.1.0-alpha

- ✅ umgesetzt und unter Wine geprüft
- 🔵 umgesetzt, aber noch ungeprüft
- 🟡 teilweise vorhanden
- ⬜ geplant, noch kein Code

Unter Windows 11 ist noch nichts geprüft, Einzelheiten im [Teststand](docs/TESTSTAND.md).

## 0.1 Desktop Alpha

| Funktion | Stand | Hinweis |
| --- | --- | --- |
| Projektmigration, eigener Kernel gesichert | ✅ | Branch `legacy/novaos-core` |
| Technische Grundarchitektur | ✅ | [ARCHITECTURE.md](ARCHITECTURE.md) |
| NovaUI-Designsystem | ✅ | hell, dunkel, Akzentfarbe, Transparenz |
| Glaseffekte Mica und Acrylic | 🔵 | Windows 11 ab 22H2 |
| Desktop mit Symbolen, Ziehen und Ablegen, Kontextmenüs | ✅ | |
| Eigenes Hintergrundbild | ✅ | Dateiauswahl noch ungeprüft |
| Dock mit angehefteten und laufenden Programmen | ✅ | |
| Reservierter Platz am Bildschirmrand | 🔵 | |
| Netzwerk, Lautstärke, Akku im Dock | 🔵 | Geräte fehlen in der Testumgebung |
| Uhr, Datum, Kalender | ✅ | |
| Startmenü, Programmstart, Suche, Rechner | ✅ | |
| Sperren, Benutzerwechsel, Abmelden, Neustart, Herunterfahren | 🔵 | |
| Einstellungen dauerhaft speichern, Export, Import | ✅ | Export und Import automatisch getestet, Dateiauswahl noch nicht |
| Prozessor, Arbeitsspeicher, Laufwerk | ✅ | echte Messwerte |
| Test unter Windows 11 | ⬜ | nächster Schritt |

## 0.2 Desktop Experience

| Funktion | Stand | Hinweis |
| --- | --- | --- |
| Fensterverwaltung | 🟡 | Liste, Wechsel und Schließen; Vorschau und Anordnen fehlen |
| Virtuelle Desktops | ⬜ | nur soweit Windows es offiziell erlaubt |
| Suche nach Dateien | ⬜ | über den Windows-Suchindex |
| Startmenü mit Ordnern und eigenen Kategorien | ⬜ | |
| Benachrichtigungen | ⬜ | |
| Mehrere Bildschirme | 🔵 | Desktop auf allen, Dock wahlweise |
| Personalisierung | 🟡 | weitere Widgets und Design-Pakete fehlen |
| Schnellzugriff, Bluetooth-Status | ⬜ | |

## 0.3 Anwendungen

⬜ Nova Explorer (Tabs, geteilte Ansicht, Vorschau, ZIP, Rückgängig), Nova Monitor (Prozesse, Leistung, Autostart, Dienste), Systemeinstellungen in Nova Settings.

## 0.4 Systemverwaltung

⬜ Nova Privacy, Autostart, Nova Clean mit Übersicht vor jedem Löschen, Energieverwaltung.

## 0.5 Gaming

⬜ Nova Gaming Hub mit Spielebibliothek, Gaming-Modus und Hardwareüberwachung. Kompatibilität mit Spielen und Anti-Cheat wird erst nach echten Tests genannt.

## 0.6 Softwareverwaltung

⬜ Nova Store auf Grundlage von WinGet, Softwareupdates.

## 0.7 Updates und Wiederherstellung

| Funktion | Stand | Hinweis |
| --- | --- | --- |
| Update-Manager | ⬜ | |
| Sicherung und Wiederherstellung | 🟡 | bisher nur für NovaOS-Einstellungen |
| Notfallmodus | ✅ | startet nach zwei Abstürzen von selbst |

## 0.8 Installation

⬜ Nova Installer mit Auswahl der Bestandteile, Vorschau der Änderungen, Reparatur und vollständiger Deinstallation, Ersteinrichtung.

## 0.9 Beta

⬜ Leistung, Kompatibilitätstests, Fehlerbehebung, Barrierefreiheit.

## 1.0 Stable

⬜ Stabile Desktopumgebung, vollständige Dokumentation, geprüfte Installation und Deinstallation, Veröffentlichung der eigenen Komponenten als Open Source. Dafür muss vorher eine Lizenz festgelegt werden.
