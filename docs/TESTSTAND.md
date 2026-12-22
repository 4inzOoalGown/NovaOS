# Teststand 0.1.0-alpha

Stand: 22.12.2026

**Unter echtem Windows 11 wurde noch nichts ausgeführt.** Entwickelt wird unter Linux. Dort läuft das fertige Windows-Programm in Wine 9.0, einer Nachbildung der Windows-Schnittstellen. Das zeigt viele Fehler, ersetzt aber keinen Test unter Windows. Der Windows-Workflow auf GitHub ist eingerichtet, aber noch nicht gelaufen, weil GitHub Actions wegen der Abrechnung des Kontos gesperrt ist.

## Automatische Tests

| Testreihe | Umgebung | Ergebnis |
| --- | --- | --- |
| 135 Unit-Tests | Linux | alle bestanden |
| 15 Integrationstests | Wine 9.0 | 13 bestanden, 2 übersprungen |
| Alle Tests | Windows | noch nicht ausgeführt |

Übersprungen werden zwei Tests, die Wine nicht abbilden kann: Wine verkleinert den Arbeitsbereich neben dem Dock nicht und vergibt beim Kopieren in denselben Ordner keinen neuen Namen.

## Von Hand unter Wine geprüft

- Start, Willkommensfenster, Beenden, zweite Instanz, `--safe`, `--reset`, `--settings`, `--exit`
- Notfallmodus nach zwei erzwungenen Abstürzen, Freigabe des Randplatzes nach einem Absturz
- Dock an allen vier Rändern, automatisches Ausblenden, Sortieren, Fensterliste, Kalender
- Startmenü mit Suche, Rechner, Programmstart, allen Apps, Ein/Aus-Menü und Tastenkombination
- Desktop mit Auswahlrahmen, Umbenennen, freiem Verschieben, Ablegen auf Ordnern und Papierkorb
- Alle Einstellungsseiten, heller und dunkler Modus, Deutsch und Englisch, Akzentfarbe, eigenes Hintergrundbild

## Noch ungeprüft

Diese Funktionen sind programmiert, ließen sich aber nicht ausprobieren:

| Funktion | Grund |
| --- | --- |
| Glaseffekte Mica und Acrylic, abgerundete Fenster | gibt es in Wine nicht |
| Reservierter Platz neben der Windows-Taskleiste | Wine hat keine Taskleiste |
| Verhalten bei Win+D und nach Neustart des Explorers | Wine hat keinen vergleichbaren Explorer |
| Mehrere Bildschirme, Skalierung über 100 %, 4K | nur ein virtueller Bildschirm |
| Store-Apps und Symbole aus dem Windows-Anwendungsordner | in Wine nicht vorhanden |
| Lautstärke und Akku | keine Geräte vorhanden |
| Sperren, Abmelden, Energie sparen, Neustart, Herunterfahren | bewusst nicht ausgelöst |
| „Als Administrator ausführen“ | Wine kennt keine Benutzerkontensteuerung |
| Deinstallieren aus dem Startmenü | öffnet eine Seite der Windows-Einstellungen |
| Ausschneiden, Kopieren und Einfügen von Dateien | kein Windows-Explorer, Wine vergibt keine neuen Namen |
| Bildschirmleser und hoher Kontrast | keine Hilfsmittel vorhanden |
| Vollbildspiele, Spieleplattformen und Anti-Cheat | keine Spiele vorhanden, **keine Aussage zur Kompatibilität** |
