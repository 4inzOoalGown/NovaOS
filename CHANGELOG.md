# Änderungen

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
