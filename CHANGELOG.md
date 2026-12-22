# Änderungen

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
