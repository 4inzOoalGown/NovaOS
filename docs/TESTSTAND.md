# Teststand 0.8.0-alpha

Stand: 22.12.2026

**Unter echtem Windows 11 wurde noch nichts ausgeführt.** Entwickelt wird unter Linux. Dort läuft das fertige Windows-Programm in Wine 9.0, einer Nachbildung der Windows-Schnittstellen. Das zeigt viele Fehler, ersetzt aber keinen Test unter Windows. Der Windows-Workflow auf GitHub ist eingerichtet, aber noch nicht gelaufen, weil GitHub Actions wegen der Abrechnung des Kontos gesperrt ist.

## Automatische Tests

| Testreihe | Umgebung | Ergebnis |
| --- | --- | --- |
| 379 Unit-Tests | Linux | alle bestanden |
| 49 Integrationstests | Wine 9.0, ein Bildschirm | 42 bestanden, 7 übersprungen |
| 49 Integrationstests | Wine 9.0, zwei Bildschirme | 43 bestanden, 6 übersprungen |
| Alle Tests | Windows | noch nicht ausgeführt |

Übersprungen wird, was Wine nicht abbilden kann: Wine verkleinert den Arbeitsbereich neben dem Dock nicht, vergibt beim Kopieren in denselben Ordner keinen neuen Namen und kennt weder Live-Bilder von Fenstern noch Energiesparpläne. Der Test zum Verschieben zwischen Bildschirmen braucht zwei Bildschirme.

Der Nova Store wird mit einer Testquelle geprüft, die nichts installiert. Der Test mit dem echten WinGet läuft nur, wo es vorhanden ist, in Wine wird er übersprungen. Für Windows Update gilt dasselbe: Die Einträge der Testquelle sind als Testeintrag beschriftet.

Die Tests für Benachrichtigungen arbeiten mit einer Testquelle, deren Einträge als Testdaten beschriftet sind. Im Programm selbst gibt es keine erfundenen Benachrichtigungen.

## Von Hand unter Wine geprüft

- Start, Willkommensfenster, Beenden, zweite Instanz, `--safe`, `--reset`, `--settings`, `--exit`
- Notfallmodus nach zwei erzwungenen Abstürzen, Freigabe des Randplatzes nach einem Absturz
- Dock an allen vier Rändern, automatisches Ausblenden, Sortieren, Kalender
- Fenstervorschau beim Überfahren und per Klick, Wechsel per Klick, Fenstermenü mit „Anordnen“
- Fenster nebeneinander anordnen, Fensterübersicht mit Maus, Pfeiltasten, Eingabe und Esc, „Desktop anzeigen“ hin und zurück
- Zwei Bildschirme: Dock auf beiden, je Dock nur die eigenen Fenster, Fenster auf den zweiten Bildschirm verschieben, eigener Hintergrund für den zweiten Bildschirm
- Skalierung 150 %: Desktop, Dock, Widgets, Schnellzugriff, Benachrichtigungen, Vorschau, Übersicht
- Schnellzugriff: dunkler Modus hin und zurück, Anzeige ohne Funkmodule und ohne Audiogerät
- Benachrichtigungen: Glocke und Hinweis, dass Windows nichts herausgibt
- Startmenü mit Suche, Rechner, Programmstart, allen Apps, Ein/Aus-Menü und Tastenkombination
- Suche nach einer Datei auf dem Desktop und nach einem offenen Fenster
- Startmenü: App auf App ziehen ergibt einen Ordner
- Desktop mit Auswahlrahmen, Umbenennen, freiem Verschieben, Ablegen auf Ordnern und Papierkorb
- Widgets: alle fünf anzeigen, eines verschieben, im Notiz-Widget schreiben
- Nova Explorer: Ordner vom Desktop öffnen, Datei zwischen zwei Ansichten ziehen, Strg+Z, Vorschau, Kontextmenü, neuer Tab
- Nova Monitor: Prozess auswählen und beenden
- Werbe-ID umschalten, Autostart-Eintrag ausschalten, NovaOS ein- und austragen, alles zurücknehmen, jeweils mit Blick in die Registry von Wine
- Aufräumen: eine alte Testdatei gefunden und gelöscht, eine neue blieb liegen
- Nova Gaming Hub: nachgebaute Bibliothek von Steam und Epic Games, ein Testprogramm als laufendes Spiel erkannt, Gaming-Modus an und wieder aus, Spielrunde gemessen
- Nova Store ohne WinGet: Hinweis statt Fehler
- WinGet-Bibliothek 1.30.320 von Microsoft, für Wine angepasst, mit einem getrennten Testprogramm: Verbindung, Version und die Liste der Paketquellen. Suchen und Installieren scheitern dort, weil Wine die App-Paket-Verwaltung von Windows fehlt
- Regeln für Windows Update übernommen und zurückgenommen, mit Blick in die Registry von Wine; unerlaubte Werte lehnt der Prozess mit Rechten ab
- Absturz beim Start: zwei Neustarts, der letzte im Notfallmodus, danach nur noch ein Hinweis
- Notfallmodus aus den Einstellungen gestartet und wieder verlassen
- NovaOS entfernt: Regeln und Autostart waren weg, eigene Dateien gelöscht, eine fremde Datei im selben Ordner blieb liegen
- Setup mit dem fertigen Paket: installieren mit Vorschau und Fortschritt, NovaOS daraus starten, erster Start mit der Ersteinrichtung
- Reparatur bei laufendem NovaOS: eine beschädigte und eine fehlende Datei ersetzt, sonst nichts kopiert
- Entfernen aus den Einstellungen und ohne Fenster: Programm, Verknüpfungen, Autostart, Registry-Eintrag, Daten und die Setup-Kopie im Temp-Ordner waren weg, eine fremde Datei im Programmordner blieb liegen
- Setup mit unvollständigem Paket und mit unbekanntem Parameter: abgelehnt, nichts geändert
- Alle Einstellungsseiten, Design per Klick, heller und dunkler Modus, Deutsch und Englisch, Akzentfarbe

## Noch ungeprüft

Diese Funktionen sind programmiert, ließen sich aber nicht ausprobieren:

| Funktion | Grund |
| --- | --- |
| Glaseffekte Mica und Acrylic, abgerundete Fenster | gibt es in Wine nicht |
| Live-Bilder der Fenster in Vorschau und Übersicht | Wine kennt die DWM-Schnittstelle dafür nicht |
| Reservierter Platz neben der Windows-Taskleiste | Wine hat keine Taskleiste |
| Verhalten bei Win+D und nach Neustart des Explorers | Wine hat keinen vergleichbaren Explorer |
| Anordnen von Fenstern mit unsichtbarem Rand | Wine-Fenster haben keinen, der Ausgleich ist nur als Rechnung getestet |
| Fenster von Programmen mit Administratorrechten | Wine kennt keine Benutzerkontensteuerung |
| Unterschiedliche Skalierung je Bildschirm, 4K | in Wine nur eine Skalierung für alle Bildschirme |
| WLAN und Bluetooth schalten, Namen von Netzwerk und Geräten | keine Funkmodule, die WinRT-Schnittstellen fehlen in Wine |
| Benachrichtigungen von Windows lesen und entfernen | Schnittstelle fehlt in Wine; Windows gibt sie Programmen ohne Paket möglicherweise nicht heraus |
| Virtuelle Desktops zeigen, wechseln, anlegen | Wine hat keine, NovaOS löst nur die Tastenkombinationen von Windows aus |
| Suche über den Windows-Suchindex | in Wine nicht vorhanden, geprüft ist die Suche in den Ordnern |
| Bildschirmfoto aus dem Schnellzugriff | öffnet ein Werkzeug von Windows |
| Datenmengen im Netzwerk-Widget | die Testumgebung hat kein Netzwerk |
| CPU und Ein-/Ausgabe fremder Prozesse | Wine liefert für alle Prozesse dieselben Zeiten |
| Verläufe für Datenträger, Netzwerk und Grafik | keine Messwerte in der Testumgebung |
| Wirkung der Datenschutz-Schalter | geprüft ist nur, dass die Werte richtig geschrieben und zurückgenommen werden |
| Energiesparplan und Zeiten | Wine kennt keine Energiesparpläne |
| Papierkorb leeren | bewusst nicht ausgelöst |
| Start von NovaOS bei der Anmeldung | Wine hat keine Anmeldung |
| Dienste starten und beenden | braucht die Benutzerkontensteuerung |
| Nova Explorer mit Netzlaufwerken, OneDrive und sehr großen Ordnern | nicht vorhanden |
| Store-Apps und Symbole aus dem Windows-Anwendungsordner | in Wine nicht vorhanden |
| Lautstärke, Gerätename und Akku | keine Geräte vorhanden |
| Sperren, Abmelden, Energie sparen, Neustart, Herunterfahren | bewusst nicht ausgelöst |
| „Als Administrator ausführen“ | Wine kennt keine Benutzerkontensteuerung |
| Dateiauswahl für Hintergrundbild, Export und Import | Fenster von Windows, nur die Verarbeitung der Dateien ist automatisch getestet |
| Ausschneiden, Kopieren und Einfügen von Dateien | kein Windows-Explorer, Wine vergibt keine neuen Namen |
| Bildschirmleser und hoher Kontrast | keine Hilfsmittel vorhanden |
| Echte Installationen von Steam, Epic Games, Xbox und Battle.net, Start über die Plattform | nicht vorhanden, geprüft sind nachgebaute Dateien |
| Controller | keiner vorhanden, die Steuerung ist nur automatisch getestet |
| Bildschirm anlassen und Energiesparplan beim Spielen | Wine schaltet keinen Bildschirm ab und kennt keine Energiesparpläne |
| Nova Store: Suchen, Installieren, Aktualisieren und Entfernen mit WinGet | WinGet gibt es in Wine nicht, geprüft ist nur der Ablauf mit der Testquelle |
| Windows Update durchsuchen, Verlauf, ausstehender Neustart | die Schnittstelle fehlt in Wine |
| Wirkung der Update-Regeln, besonders Pause und „Vor dem Herunterladen fragen“ | geprüft ist nur, dass die Werte richtig geschrieben und zurückgenommen werden. Microsofts Angaben dazu sind nicht einheitlich |
| Wiederherstellungspunkt anlegen | Wine hat keine Systemwiederherstellung, geprüft ist nur die Fehlermeldung |
| Rechteabfrage bestätigen und ablehnen | Wine fragt nicht nach, das Ablehnen ist nur automatisch getestet |
| Neustart durch Windows nach einem Hänger | nicht ausgelöst |
| Gültige Signaturen und Namen der Unterzeichner | nur eine fehlende Signatur ist geprüft |
| Eintrag unter „Installierte Apps“ und Verknüpfung im Startmenü von Windows | geprüft sind nur Registry und Datei, Wine zeigt beides nicht wie Windows |
| Warnung von SmartScreen beim Setup | gibt es in Wine nicht, die Dateien sind nicht signiert |
| Setup mit einem normalen Benutzerkonto | Wine läuft immer mit Administratorrechten |
| Ordnerauswahl im Setup | Fenster von Windows, nur die Prüfung des Ordners ist automatisch getestet |
| Vollbildspiele, Spieleplattformen und Anti-Cheat | keine Spiele vorhanden, **keine Aussage zur Kompatibilität** |
