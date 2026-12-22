# Architektur

## Überblick

```
NovaOS.Desktop   Programm, Desktop, Start und Ende
 ├─ NovaOS.Dock       Dock und Einblendungen
 ├─ NovaOS.Launcher   Startmenü und Suche
 ├─ NovaOS.Settings   Einstellungsfenster
 └─ NovaOS.UI         Designsystem, Steuerelemente, gemeinsame Dienste
     └─ NovaOS.Native Windows-Schnittstellen
         └─ NovaOS.Core   Logik ohne Windows und ohne Oberfläche
```

Abhängigkeiten zeigen nur nach unten. `NovaOS.Core` läuft auch unter Linux, deshalb ist die gesamte Logik dort ohne Windows testbar. Weitere Module (Explorer, Monitor, Store und andere) kommen als eigene Projekte dazu, sobald sie Code enthalten. Leere Projekte gibt es absichtlich nicht.

| Ordner | Inhalt |
| --- | --- |
| `src` | Quellcode |
| `tests/UnitTests` | Tests für `NovaOS.Core` und die Sprachdateien |
| `tests/IntegrationTests` | Tests gegen Windows-Schnittstellen, die ganze Oberfläche und das fertige Programm |
| `assets` | Logo und Hintergründe, eigene Arbeit |
| `scripts` | Bauen, Starten, Bildschirmfotos |

## Entscheidungen

**WPF statt WinUI 3.** Dock und Desktop brauchen rahmenlose Fenster, eigene Fensterstile, Transparenz und genaue Kontrolle über die Reihenfolge der Fenster. Das unterstützt WPF direkt. WPF lässt sich außerdem unter Linux bauen und unter Wine starten, der XAML-Compiler von WinUI 3 braucht Windows. Mica und Acrylic nutzt NovaOS trotzdem, über die dokumentierte DWM-Schnittstelle.

**Kein C++.** Alle nötigen Windows-Funktionen sind aus C# erreichbar. `NovaOS.Native` ist deshalb ein C#-Projekt.

**JSON statt SQLite.** Einstellungen und Startverlauf sind wenige Kilobyte groß. SQLite kommt, sobald ein Modul größere Datenmengen speichert.

**Keine fremden Pakete im Programm.** Nur die Tests nutzen xUnit.

**Ordner statt einzelner EXE.** Die Ein-Datei-Variante startet unter Wine nicht und wäre damit ungeprüft.

## Fenster

| Fenster | Eigenschaften |
| --- | --- |
| Desktop | eines je Bildschirm, bleibt über `WM_WINDOWPOSCHANGING` immer ganz unten, liegt über dem Windows-Desktop |
| Dock | immer oben, nimmt keinen Fokus, reserviert Platz als AppBar, geht bei Vollbildprogrammen nach hinten |
| Startmenü | bleibt geladen und wird nur ein- und ausgeblendet |
| Einblendungen | schließen, sobald sie den Fokus verlieren |

Offene Fenster anderer Programme liest NovaOS über `EnumWindows` und `SetWinEventHook` im Modus „out of context“. Dabei wird kein Code in andere Prozesse geladen. Prozesse werden nur mit `PROCESS_QUERY_LIMITED_INFORMATION` geöffnet, um den Programmpfad zu lesen. Die Tastenkombination läuft über `RegisterHotKey`, es gibt keinen Tastatur-Hook.

## Verwendete Windows-Schnittstellen

- Programme: Ordner `shell:AppsFolder`, ersatzweise das Startmenü-Verzeichnis
- Symbole: `IShellItemImageFactory`, ersatzweise `SHGetFileInfo`
- Dateien: `SHFileOperation`, damit Windows Rechte prüft, nachfragt und den Papierkorb nutzt
- Randplatz: `SHAppBarMessage`
- Glas: `DwmSetWindowAttribute`
- Lautstärke: Core Audio
- Nicht selbst änderbare Einstellungen: `ms-settings:`-Seiten von Windows

## Daten

Alles liegt in `%LOCALAPPDATA%\NovaOS`. Die Umgebungsvariable `NOVAOS_DATA` legt einen anderen Ordner fest.

| Datei | Inhalt |
| --- | --- |
| `settings.json` | Einstellungen, dazu `.bak` mit dem vorigen Stand |
| `history.json` | zuletzt gestartete Programme, abschaltbar |
| `session.json` | Zähler für Abstürze und reservierter Randplatz |
| `logs/novaos.log` | Protokoll, höchstens 1 MB plus eine ältere Datei |

Geschrieben wird zuerst in eine temporäre Datei, dann wird ausgetauscht. Ist `settings.json` beschädigt, lädt NovaOS die Sicherung und hebt die beschädigte Datei als `.damaged` auf. Ungültige Werte werden auf erlaubte zurückgesetzt.

## Verhalten bei Fehlern

- Ein Fehler in der Oberfläche wird protokolliert, nach fünf Fehlern beendet sich NovaOS.
- Der Explorer läuft immer weiter, darunter liegt also stets ein nutzbares Windows.
- Nach zwei Abstürzen in Folge startet der Notfallmodus ohne Desktop, Glas und Animationen.
- Bleibt nach einem Absturz reservierter Randplatz zurück, gibt ihn der nächste Start frei.

## Was aus dem alten NovaOS bleibt

Bootloader, Kernel, Treiber, NovaFS und Terminal sprechen direkt mit der Hardware und lassen sich in einer Windows-Anwendung nicht verwenden. Kein Code wurde übernommen. Weitergeführt werden der Name, das Farbschema, deutsche Texte und Dokumentation sowie die Arbeitsweise mit automatischen Tests für jede Funktion. Der alte Stand liegt im Branch `legacy/novaos-core`.
