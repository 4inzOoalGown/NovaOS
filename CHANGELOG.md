# Änderungen

## 0.3.0 (2026-12-22)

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

## 0.2.0 (2026-12-22)

Speicherverwaltung.

- Physische Speicherverwaltung mit 4-KiB-Seitenrahmen bis 4 GiB
- Paging: Der Kernel liegt jetzt ab 3 GiB, Code und Konstanten sind schreibgeschützt, Adresse 0 ist ungültig
- Heap mit `malloc`, `calloc`, `realloc` und `free`; erkennt doppelte Freigabe und überschriebene Blöcke
- Stacküberlauf und Doppelfehler führen zu einer lesbaren Kernel-Panic statt zum Neustart
- `memory` zeigt die echte Auslastung, `memory test` prüft die Speicherverwaltung
- `panic` kennt die neuen Arten `null`, `code`, `stack` und `heap`
- Befehlshistorie liegt auf dem Heap
- Behoben: Ungültige Selektoren konnten über eine nie gesetzte LDT gelesen werden

## 0.1.0 (2026-12-22)

Erster bootfähiger Prototyp.

- Zweistufiger Bootloader: A20, Speicherkarte, Kernel laden und prüfen, Protected Mode
- Kernel mit GDT, IDT, PIC, Systemtimer und Kernel-Panic
- Treiber für VGA-Text, PS/2-Tastatur, Echtzeituhr, serielle Schnittstelle und ACPI
- Startbildschirm mit NovaOS-Logo
- Terminal mit 15 Befehlen, Historie und Autovervollständigung
- Tastaturbelegungen Deutsch, Schweizerdeutsch und US-Englisch
- Eigene Standardbibliothek mit UTF-8
- Unit-Tests, Systemtests in QEMU und GitHub Actions
