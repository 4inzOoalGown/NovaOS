# Teststand 1.1.0-alpha

Stand: 23.12.2026

**Unter Windows 11 wurde noch nichts ausgeführt.** Entwickelt wird unter Linux, dort läuft das fertige Windows-Programm in Wine 9.0, einer Nachbildung der Windows-Schnittstellen. Seit dem 23.12.2026 laufen die automatischen Tests und die Paketprüfung bei GitHub auch auf echtem Windows Server 2025, Build 26100, mit einem Bildschirm von 1024 × 768. Von Hand hat NovaOS dort niemand bedient. Das ersetzt den Test auf einem PC mit Windows 11 nicht.

## Automatische Tests

| Testreihe | Umgebung | Ergebnis |
| --- | --- | --- |
| 417 Unit-Tests | Linux | alle bestanden |
| 69 Integrationstests | Wine 9.0, ein Bildschirm | 62 bestanden, 7 übersprungen |
| 69 Integrationstests | Wine 9.0, zwei Bildschirme | 63 bestanden, 6 übersprungen |
| Paketprüfung `verify.ps1`, 11 Schritte | Wine 9.0, PowerShell 7 | alle bestanden |
| Paketprüfung in der Windows-Sandbox | Windows 11 | noch nicht ausgeführt |
| 410 Unit-Tests | Windows Server 2025, 1.0.0-rc2 | 409 bestanden, 1 übersprungen |
| 67 Integrationstests | Windows Server 2025, 1.0.0-rc2 | 64 bestanden, 3 übersprungen |
| Paketprüfung `verify.ps1`, 11 Schritte | Windows Server 2025, 1.0.0-rc2, Windows PowerShell | alle bestanden |

Übersprungen wird, was Wine nicht abbilden kann: Wine verkleinert den Arbeitsbereich neben dem Dock nicht, vergibt beim Kopieren in denselben Ordner keinen neuen Namen und kennt weder Live-Bilder von Fenstern noch Energiesparpläne. Der Test zum Verschieben zwischen Bildschirmen braucht zwei Bildschirme.

Unter Windows Server fehlten WinGet, der Suchindex, ein zweiter Bildschirm und das Recht, Verknüpfungen auf Ordner anzulegen. Die Tests dazu wurden übersprungen.

Beim Paket dauerte der Start dort 8,1 Sekunden bis zur Meldung „bereit“, einmal gemessen direkt nach der Installation und mit der Zeit für die Eingabe beim Start. Im Leerlauf waren es 1,4 % eines Kerns und 177 MB.

Der Nova Store wird mit einer Testquelle geprüft, die nichts installiert. Der Test mit dem echten WinGet läuft nur, wo es vorhanden ist, in Wine wird er übersprungen. Für Windows Update gilt dasselbe: Die Einträge der Testquelle sind als Testeintrag beschriftet.

Die Tests für Benachrichtigungen arbeiten mit einer Testquelle, deren Einträge als Testdaten beschriftet sind. Im Programm selbst gibt es keine erfundenen Benachrichtigungen.

Eine Testreihe öffnet alle Fenster und Seiten und meldet jedes Bedienelement, das für Bildschirmleser keinen Namen hat. Eine zweite prüft die Farben mit vier Beispielpaletten für Kontrastdesigns.

## Dauerbetrieb

Ein Test öffnet und schließt acht Fenster je viermal und prüft, dass nichts davon im Speicher bleibt. Ein zweiter baut die Bildschirme wiederholt neu auf.

Mit dem fertigen Programm wurde die Fensterübersicht 200-mal geöffnet und geschlossen. Es gab keinen Fehler im Protokoll. Der Arbeitsspeicher wuchs dabei um rund 90 MB. Mit einer häufigeren Speicherbereinigung von .NET blieb er dagegen bei 176 MB. Es ist also kein Leck, .NET gibt den Speicher nur spät frei. Wie früh das auf einem üblichen PC geschieht, ist nicht gemessen. Ein Lauf über mehrere Tage steht aus.

## Leistung

Diese Werte stammen von 0.9.0-beta und wurden für 1.1.0-alpha nicht neu verglichen.

Gemessen mit dem fertigen Programm in Wine auf vier Prozessorkernen, jeweils vier Starts, der erste nach dem Kopieren nicht gewertet. Unter Windows werden die Werte andere sein.

| Messung | 0.8.0-alpha | 0.9.0-beta |
| --- | --- | --- |
| Start bis zur Meldung „bereit“ | 1,87 bis 2,04 s | 1,84 bis 1,89 s |
| Prozessorlast im Leerlauf, Anteil eines Kerns | 3,9 % | 1,6 % |
| Arbeitsspeicher | 350 MB | 339 MB |
| Größe entpackt | 161 MB | 164 MB |

Beide Versionen wurden direkt nacheinander gemessen. Frühere Messungen schwankten beim Start zwischen 1,7 und 2,1 Sekunden und beim Arbeitsspeicher zwischen 335 und 354 MB. Sicher ist deshalb nur der Gewinn im Leerlauf, der beim Start ist klein.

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
- Leistungsmodus: zwei Editoren angekreuzt, der leere schließt sich und kommt zurück, der mit ungespeichertem Text fragt nach und bleibt offen, auch wenn hartes Beenden erlaubt ist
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
- Update mit dem fertigen Paket von 0.8.0 auf 0.9.0 und anschließend entfernt
- Dock mit Strg+Alt+D, Pfeiltasten, Ende und Eingabe bedient, Kalender damit geöffnet
- Textgröße 130 % aus dem Windows-Wert übernommen
- Selbstprüfung ohne Fenster: Bericht geschrieben, er nennt richtig, was in Wine fehlt
- Alle Einstellungsseiten, Design per Klick, heller und dunkler Modus, Deutsch und Englisch, Akzentfarbe

## Noch ungeprüft

Diese Funktionen sind programmiert, ließen sich aber in Wine nicht ausprobieren und wurden unter Windows noch nicht von Hand geprüft:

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
| Bildschirmleser | keiner vorhanden, geprüft sind nur die Namen der Bedienelemente |
| Kontrastdesign in Windows einschalten | Wine gibt den Schalter nicht an Programme weiter, geprüft ist die Darstellung mit eingesetzten Farben |
| Textgröße in Windows ändern, während NovaOS läuft | Wine meldet die Änderung nicht, beim Start wird sie übernommen |
| Sitzung sperren und entsperren | geprüft sind nur nachgestellte Meldungen |
| Echte Installationen von Steam, Epic Games, Xbox und Battle.net, Start über die Plattform | nicht vorhanden, geprüft sind nachgebaute Dateien |
| Leistungsmodus mit echten Programmen wie Vivaldi oder Discord, Store-Apps und Programmen mit Administratorrechten | nicht vorhanden, geprüft sind zwei Testprogramme |
| Gewinn durch den Leistungsmodus in Spielen und bei lokaler KI, sparsames Rechnen von NovaOS | keine Grafikkarte, Wine wertet die Einstellung nicht aus |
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
