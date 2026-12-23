# Änderungen

NovaOS ist seit Dezember 2026 eine Desktopumgebung für Windows 11. Die Versionsnummern beginnen dafür neu bei 0.1.0.

## 1.1.0-alpha (2026-12-23)

- Leistungsmodus im Nova Monitor: schließt beim Spielen oder für lokale KI die Programme, die du ausgewählt hast, und öffnet sie danach wieder. Zeigt, wie viel Speicher sie belegt hatten
- Lokale KI: eigener Schalter mit eigener Programmliste und dem Energiesparplan des Gaming-Modus, der PC bleibt dabei wach
- NovaOS rechnet im Leistungsmodus sparsam und gibt das Startmenü aus dem Speicher frei

Noch nie unter Windows 11 ausgeführt, siehe [Teststand](docs/TESTSTAND.md).

## 1.0.0-rc2 (2026-12-23)

- Nova Monitor: neue Seite „Nutzung“. Sie zeigt den Arbeitsspeicher je Programm, was von selbst startet und auf Wunsch, wie lange du ein Programm benutzt hast. Programme lassen sich dort schließen, ihr Autostart lässt sich aus- und wieder einschalten

Noch nie unter Windows 11 ausgeführt, siehe [Teststand](docs/TESTSTAND.md).

## 1.0.0-rc1 (2026-12-22)

Vorabversion von 1.0. Schwerpunkt ist der Dauerbetrieb.

- [Handbuch](docs/HANDBUCH.md) und [Testplan für Windows 11](docs/WINDOWS-TEST.md)
- `scripts/verify.ps1` prüft ein fertiges Paket von der Installation bis zum Entfernen, `scripts/sandbox.ps1` tut das in der Windows-Sandbox
- Behoben: Weit auseinander liegende Abstürze oder Stromausfälle führten in den Notfallmodus
- Behoben: Fünf Fehler über beliebig lange Zeit beendeten NovaOS, jetzt zählen nur fünf innerhalb von fünf Minuten
- Behoben: War die Zwischenablage von einem anderen Programm belegt, kam es zu einem Fehler
- Behoben: Das Protokoll konnte im laufenden Betrieb über 1 MB wachsen
- Behoben: Beim Entfernen mit Daten blieb der Bericht der Selbstprüfung liegen
- Behoben: Konnten Einstellungen nicht gespeichert werden, gab es keinen neuen Versuch
- Behoben: Einmal nicht lesbare Symbole fehlten bis zum Neustart
- Behoben: Gesperrte oder entfernte Laufwerke störten den Nova Explorer
- Behoben: Fehler, wenn kurzzeitig kein Bildschirm angeschlossen ist
- Behoben: Auf kleinen Bildschirmen öffneten sich Fenster breiter als der Bildschirm

Noch nie unter Windows 11 ausgeführt, siehe [Teststand](docs/TESTSTAND.md).

## 0.9.0-beta (2026-12-22)

Leistung und Barrierefreiheit.

- Im Leerlauf weniger als halb so viel Prozessorlast, Start etwas schneller, gemessen in Wine
- Ist der PC gesperrt, ruhen die Abfragen
- Kontrastdesigns von Windows: NovaOS übernimmt deren Farben und zeigt kein Hintergrundbild
- Textgröße wie in Windows oder von 100 bis 150 %
- Dock mit der Tastatur bedienen: Strg+Alt+D, Pfeiltasten, Eingabe, Esc
- Selbstprüfung unter „Über NovaOS“ und mit `NovaOS.exe --check`, mit Bericht ohne persönliche Daten
- Behoben: Prozesse, Autostart-Einträge, Dienste, Programme im Store, der Verlauf von Windows Update und Suchtreffer hatten für Bildschirmleser keinen brauchbaren Namen
- Behoben: Einträge in Listen zeigten den Tastaturfokus nicht
- Behoben: Das Hintergrundbild wurde bei jeder Farbänderung neu geladen
- Behoben: Das Willkommensfenster blieb beim Beenden offen

Noch nie unter Windows 11 ausgeführt, siehe [Teststand](docs/TESTSTAND.md).

## 0.8.0-alpha (2026-12-22)

Nova Installer und Ersteinrichtung.

- `NovaOS-Setup.exe` installiert NovaOS für deinen Benutzer, ohne Administratorrechte
- Profile „Vollständig“, „Nur Desktop“ und „Gaming“ oder eigene Auswahl aus zwölf Bestandteilen
- Prüfung von Windows-Version, Prozessor, Speicherplatz und Prüfsummen, danach eine Vorschau aller Änderungen
- Reparatur ersetzt nur fehlende, beschädigte und veraltete Dateien
- Schlägt etwas fehl oder brichst du ab, kommt der vorherige Stand zurück
- Entfernen aus NovaOS, aus dem Setup oder über „Installierte Apps“ in Windows
- Bestandteile lassen sich jederzeit in den Einstellungen ein- und ausschalten
- Ersteinrichtung in vier Schritten, später erneut aufrufbar unter „Über NovaOS“
- Setup ohne Fenster mit `--install --quiet` und `--uninstall --quiet`

Noch nie unter Windows 11 ausgeführt, siehe [Teststand](docs/TESTSTAND.md).

## 0.7.0-alpha (2026-12-22)

Nova Update und Wiederherstellung.

- Nova Update zeigt Sicherheitsupdates, Treiber und optionale Updates getrennt an, dazu den Verlauf und ausstehende Neustarts
- Regeln für Windows Update: Pause, Aufschub, keine Treiber, Nachfrage vor dem Herunterladen, Nutzungszeit. Übernommen wird alles mit einer einzigen Rechteabfrage
- Neustart zu einer Uhrzeit planen, mit zwei Minuten Bedenkzeit und Rücksicht auf Spiele
- Auf Knopfdruck nach neuen Versionen von NovaOS suchen
- Tägliche Sicherungen der Einstellungen, zusätzlich vor jedem Import, Zurücksetzen und Wiederherstellen
- Änderungsprotokoll: alles, was NovaOS an Windows geändert oder zurückgenommen hat, auch einzeln umkehrbar
- Wiederherstellungspunkt von Windows anlegen
- NovaOS startet nach einem Absturz selbst neu, zuletzt im Notfallmodus, und bleibt danach aus
- NovaOS entfernen: Windows zurückstellen, Autostart austragen, auf Wunsch die eigenen Daten löschen
- `NovaOS.exe --undo` nimmt alle Änderungen zurück, ohne NovaOS zu öffnen
- Behoben: Schlug eine Änderung an Windows fehl, konnte ein falscher Eintrag im Protokoll bleiben

Noch nie mit Windows Update unter Windows 11 ausgeführt, siehe [Teststand](docs/TESTSTAND.md).

## 0.6.0-alpha (2026-12-22)

Nova Store.

- Programme suchen, installieren, aktualisieren und entfernen mit WinGet
- Auswahl nach Kategorien, Favoriten, mehrere Programme auf einmal
- Vor jeder Änderung eine Bestätigung mit Liste und Bedingungen des Herstellers
- Aufträge laufen nacheinander, mit Fortschritt und Abbrechen
- Herausgeber, Lizenz, Links und Signatur des installierten Programms
- Übersicht der Paketquellen; Quellen mit eigenen Bedingungen bleiben aus, bis du zustimmst
- Teile von Windows und gemeinsame Laufzeiten lassen sich nicht entfernen

Noch nie mit WinGet unter Windows 11 ausgeführt, siehe [Teststand](docs/TESTSTAND.md).

## 0.5.0-alpha (2026-12-22)

Nova Gaming Hub.

- Gemeinsame Bibliothek für Steam, Epic Games, Xbox und Battle.net, dazu eigene Spiele
- Favoriten, Ausblenden, Suche, Bilder aus dem Zwischenspeicher von Steam
- Spielzeit und Spielrunden mit durchschnittlicher Auslastung
- Gaming-Modus: Energiesparplan, Bildschirm anlassen, Benachrichtigungen in NovaOS anhalten; automatisch beim Spielen oder von Hand
- Profile je Spiel mit Gaming-Modus, Energiesparplan und Begleitprogramm
- Bedienung mit Controller

Noch nicht unter Windows 11 und mit keinem echten Spiel getestet, siehe [Teststand](docs/TESTSTAND.md).

## 0.4.0-alpha (2026-12-22)

Erste Änderungen an Windows, alle freiwillig und umkehrbar.

- Datenschutz: Werbe-ID, Vorschläge, zugeschnittene Empfehlungen, Sprachliste, App-Starts, Online-Spracherkennung, Eingaben und Feedback-Anfragen
- Änderungsprotokoll: NovaOS sichert jeden alten Wert vorher und stellt ihn auf Knopfdruck wieder her
- Nova Monitor schaltet Autostart-Einträge deines Benutzers aus und wieder ein
- NovaOS kann auf Wunsch mit Windows starten
- Aufräumen: suchen, ansehen, auswählen, bestätigen, löschen
- Große Dateien in den persönlichen Ordnern finden
- Energie: Energiesparplan, Zeiten für Bildschirm und Standby

Noch nicht unter Windows 11 getestet, siehe [Teststand](docs/TESTSTAND.md).

## 0.3.0-alpha (2026-12-22)

Erste eigene Anwendungen.

- Nova Explorer: Tabs, geteilte Ansicht, Liste und Kacheln, Vorschau für Bilder und Texte, Favoriten, Filter und Suche in Unterordnern, Ziehen und Ablegen, ZIP packen und entpacken, Rückgängig
- Desktop, Startmenü und Suche öffnen Ordner in Nova Explorer, abschaltbar
- Nova Monitor: Prozesse sortieren, filtern und beenden, Leistungsverläufe, Autostart-Einträge, Dienste
- Prozesse und Dienste, die Windows oder seine Sicherheit braucht, beendet NovaOS nicht
- Übersicht der Windows-Einstellungen in Nova Settings
- Behoben: Verschieben mehrerer Dateien auf einmal, Suche übersprang Dateien in OneDrive-Ordnern möglicherweise

Noch nicht unter Windows 11 getestet, siehe [Teststand](docs/TESTSTAND.md).

## 0.2.0-alpha (2026-12-22)

Desktop Experience: Fensterverwaltung, Suche, Benachrichtigungen, mehrere Bildschirme und Personalisierung.

- Fenster anordnen in Hälften, Vierteln und Dritteln, mehrere Fenster nebeneinander, Fenster auf einen anderen Bildschirm verschieben
- Fensterübersicht mit Strg+Alt+W oder über das Dock, bedienbar mit Maus und Tastatur
- Fenstervorschau im Dock mit Live-Bildern von Windows, „Desktop anzeigen“ am Ende des Docks
- Schnellzugriff mit WLAN, Bluetooth, dunklem Modus, Bildschirmfoto, virtuellen Desktops und Lautstärke samt Gerätename
- Benachrichtigungen anderer Programme hinter einer Glocke im Dock, erst nach Zustimmung in Windows, ausgeschaltet bis du sie einschaltest
- Suche findet Dateien, Ordner und offene Fenster, über den Suchindex von Windows oder ersatzweise in den eigenen Ordnern
- Startmenü mit Ordnern, Sortieren per Ziehen und eigenen Kategorien
- Sechs Designs, eigene Designs speichern und als `.novadesign` weitergeben, drei neue Hintergründe
- Widgets für Kalender, Netzwerk und Notizen, alle Widgets frei verschiebbar, Symbole weichen aus
- Mehrere Bildschirme: jedes Dock zeigt auf Wunsch nur die Fenster seines Bildschirms, eigener Hintergrund je Bildschirm
- Untermenüs und Häkchen in Kontextmenüs
- Ohne Glaseffekt von Windows scheint der Hintergrund nur noch leicht durch, damit Text lesbar bleibt
- Einstellungen aus 0.1 werden übernommen

Geprüft unter Wine mit einem und mit zwei Bildschirmen sowie bei 150 % Skalierung. Noch nicht unter Windows 11 getestet, siehe [Teststand](docs/TESTSTAND.md).

## 0.1.0-alpha (2026-12-22)

Erste Version der Desktopumgebung, läuft im Vorschau-Modus neben der Windows-Oberfläche.

- Nova Desktop mit echten Dateien, Mehrfachauswahl, Ziehen und Ablegen, Umbenennen, Papierkorb, Kontextmenüs, Uhr und Auslastung
- Nova Dock mit angehefteten und laufenden Programmen, Fensterliste, Sortieren, vier Bildschirmrändern, automatischem Ausblenden, Netzwerk, Lautstärke, Akku und Kalender
- Nova Launcher mit installierten Programmen, Suche, Rechner, Angeheftetem, zuletzt Verwendetem und Ein/Aus-Menü
- Nova Settings für Darstellung, Desktop, Dock, Startmenü, Systeminformationen und Sicherung
- NovaUI-Designsystem mit hellem und dunklem Modus, freier Akzentfarbe, Transparenz und eigenen Symbolen
- Deutsch und Englisch, umschaltbar im Betrieb
- Notfallmodus nach wiederholten Abstürzen, Sicherungskopie der Einstellungen, lokales Protokoll
- Unit-Tests, Integrationstests, Bauskript und Workflow für Windows
- Der eigene Kernel liegt jetzt im Branch `legacy/novaos-core`

Noch nicht unter Windows 11 getestet, siehe [Teststand](docs/TESTSTAND.md).

## Früheres NovaOS mit eigenem Kernel

Dieser Stand liegt im Branch `legacy/novaos-core`.

### 0.3.0 (2026-12-22)

Dateisystem und Dateibefehle.

- Treiber für IDE-Festplatten (ATA, LBA28 und LBA48)
- Dateisystem NovaFS: Dateien und Ordner bleiben nach einem Neustart erhalten und überstehen einen Stromausfall
- Neue Befehle `ls`, `cd`, `mkdir`, `touch`, `cat`, `rm` und `nano`
- Texteditor mit Ausschneiden, Einfügen und Suchen
- Autovervollständigung für Dateinamen, auch mit Leerzeichen und Umlauten
- Die Eingabezeile zeigt den aktuellen Ordner, `info` zeigt Festplatte und freien Platz
- `make` behält die Dateien in einem vorhandenen Abbild
- `help` ist zweispaltig
- Behoben: Strg mit Buchstaben wirkte bei aktiver Feststelltaste nicht

### 0.2.0 (2026-12-22)

Speicherverwaltung.

- Physische Speicherverwaltung mit 4-KiB-Seitenrahmen bis 4 GiB
- Paging: Der Kernel liegt jetzt ab 3 GiB, Code und Konstanten sind schreibgeschützt, Adresse 0 ist ungültig
- Heap mit `malloc`, `calloc`, `realloc` und `free`; erkennt doppelte Freigabe und überschriebene Blöcke
- Stacküberlauf und Doppelfehler führen zu einer lesbaren Kernel-Panic statt zum Neustart
- `memory` zeigt die echte Auslastung, `memory test` prüft die Speicherverwaltung
- `panic` kennt die neuen Arten `null`, `code`, `stack` und `heap`
- Befehlshistorie liegt auf dem Heap
- Behoben: Ungültige Selektoren konnten über eine nie gesetzte LDT gelesen werden

### 0.1.0 (2026-12-22)

Erster bootfähiger Prototyp.

- Zweistufiger Bootloader: A20, Speicherkarte, Kernel laden und prüfen, Protected Mode
- Kernel mit GDT, IDT, PIC, Systemtimer und Kernel-Panic
- Treiber für VGA-Text, PS/2-Tastatur, Echtzeituhr, serielle Schnittstelle und ACPI
- Startbildschirm mit NovaOS-Logo
- Terminal mit 15 Befehlen, Historie und Autovervollständigung
- Tastaturbelegungen Deutsch, Schweizerdeutsch und US-Englisch
- Eigene Standardbibliothek mit UTF-8
- Unit-Tests, Systemtests in QEMU und GitHub Actions
