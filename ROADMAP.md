# Roadmap

Stand: Version 0.2.0

- ✅ fertig und automatisch in QEMU getestet
- 🟡 teilweise vorhanden
- ⬜ geplant, noch kein Code

## Phase 1: Bootloader und Kernel

| Funktion | Stand | Hinweis |
| --- | --- | --- |
| Eigener Bootloader | ✅ | zwei Stufen, nur BIOS |
| Protected Mode | ✅ | |
| Kernel laden | ✅ | mit Prüfsumme, bis knapp 1 MiB |
| GDT und IDT | ✅ | |
| Interrupt-Handling | ✅ | PIC 8259A |
| VGA-Textausgabe | ✅ | 80x25, eigene Farbpalette |
| Tastaturtreiber | ✅ | PS/2; de, ch, us; Akzenttasten setzen keine Akzente auf Buchstaben |
| Systemtimer | ✅ | PIT mit 1000 Hz |
| Kernel-Panic | ✅ | Register und Aufrufkette, auch bei Stacküberlauf |
| Bootscreen mit Logo | ✅ | |

## Phase 2: Terminal

| Funktion | Stand | Hinweis |
| --- | --- | --- |
| help, clear, echo, info, version | ✅ | |
| time, date | ✅ | zeigt die Zeit der Echtzeituhr, keine Zeitzonen |
| reboot, shutdown | ✅ | Ausschalten über ACPI |
| cpu | ✅ | |
| memory | ✅ | echte Auslastung, Speicherkarte und Speichertest |
| Historie, Autovervollständigung, Farben | ✅ | Historie geht beim Neustart verloren |
| ls, cd, mkdir, touch, cat, rm | ⬜ | brauchen NovaFS |
| nano | ⬜ | braucht NovaFS |

## Phase 3: Systemfunktionen

| Funktion | Stand | Hinweis |
| --- | --- | --- |
| Physische Speicherverwaltung | ✅ | bis 4 GiB |
| Virtuelle Speicherverwaltung, Paging | 🟡 | Kernelbereich fertig; eigene Adressräume pro Prozess mit 0.4 |
| Heap mit malloc und free | ✅ | bis 256 MiB; noch ohne Sperren für Multitasking |
| Festplattentreiber (ATA) | ⬜ | 0.3 |
| NovaFS, persistente Daten | ⬜ | 0.3 |
| Dateibefehle und Editor | ⬜ | 0.3 |
| Multitasking, Prozesse, Scheduler | ⬜ | 0.4 |
| Benutzermodus, System Calls | ⬜ | 0.4 |
| Maustreiber | ⬜ | 0.5 |

## Phase 4: NovaUI

⬜ Geplant ab 0.5: Grafikmodus, Fenster, Taskleiste, Startmenü, Design in Dunkelblau mit Lila und Türkis.

## Phase 5: Programme

⬜ Geplant nach NovaUI: Explorer, Terminal, Notes, Calculator, Settings, Monitor, Paint, Player, Browser, Store.

## Phase 6: Erweiterte Funktionen

⬜ Geplant: Netzwerk (Ethernet, TCP/IP, DNS), USB, Audio, Benutzerkonten und Rechte, ELF-Programme, Updates, Installationsassistent, echte Hardware.

## Außerhalb der Phasen

| Thema | Stand |
| --- | --- |
| GitHub Actions | 🟡 eingerichtet, noch kein erfolgreicher Lauf |
| Bootfähige ISO-Datei | ⬜ |
| x86_64 | ⬜ |
| Start über UEFI | ⬜ |
| Test auf echter Hardware | ⬜ |
