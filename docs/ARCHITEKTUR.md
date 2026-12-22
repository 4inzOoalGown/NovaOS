# Architektur

Diese Seite erklärt, wie NovaOS startet und wie die Teile zusammenspielen. Im Quellcode stehen nur kurze Hinweise.

## Startablauf

1. **BIOS** lädt den ersten Sektor des Laufwerks nach `0x7C00`.
2. **Stufe 1** (`boot/stage1.asm`, 512 Bytes) lädt Stufe 2 nach `0x8000`. Gelesen wird über LBA (INT 13h, AH=42h); kann das Laufwerk das nicht, über Zylinder, Kopf und Sektor.
3. **Stufe 2** (`boot/stage2.asm`)
   - schaltet die A20-Leitung frei, damit Speicher über 1 MiB erreichbar ist,
   - fragt die Speicherkarte ab (INT 15h, E820),
   - liest den Kernel in 32-KiB-Blöcken unter 1 MiB und kopiert sie im Unreal Mode nach `0x100000`,
   - wechselt in den Protected Mode, prüft die Prüfsumme und springt in den Kernel.
4. **Kernel** (`kernel/arch/x86/entry.asm`) löscht den BSS-Bereich, setzt den Stack und ruft `kernel_main` auf.
5. **`kernel_main`** (`kernel/core/main.c`) richtet die Komponenten ein und startet das Terminal.

## Abbild

| Sektor | Inhalt |
| --- | --- |
| 0 | Stufe 1 |
| 1 bis 16 | Stufe 2 |
| ab 17 | Kernel |
| ab 2048 | frei, vorgesehen für NovaFS |

Die Lage von Stufe 2 und Kernel ist nur im `Makefile` festgelegt und gilt für Bootloader und `tools/mkimage.c`.

### Kernel-Header

Die ersten 16 Bytes des Kernels:

| Offset | Inhalt |
| --- | --- |
| 0 | Kennung `NOVK` |
| 4 | Prüfsumme, damit die Summe aller 32-Bit-Wörter 0 ergibt |
| 8 | Größe in Bytes |
| 12 | Einsprungadresse |

## Speicher

| Adresse | Inhalt |
| --- | --- |
| `0x00005000` | Startdaten für den Kernel (`struct boot_info`) |
| `0x00007C00` | Stufe 1, darunter der Stack des Bootloaders |
| `0x00008000` | Stufe 2 |
| `0x00010000` | Lesepuffer, 32 KiB |
| `0x000B8000` | VGA-Textspeicher |
| `0x00100000` | Kernel, danach BSS mit 32 KiB Stack |

Es gibt noch kein Paging: Alle Adressen sind physische Adressen, und Segmente decken die vollen 4 GiB ab.

## Interrupts

`interrupts.asm` erzeugt für alle 256 Vektoren einen Einsprung. Jeder sichert die Register in `struct interrupt_frame` und ruft `interrupt_dispatch` auf.

| Vektoren | Bedeutung |
| --- | --- |
| 0 bis 31 | Ausnahmen des Prozessors, führen zur Kernel-Panic |
| 32 bis 47 | Hardware (IRQ 0 bis 15), Anmeldung mit `irq_register` |

## Text

Intern ist alles UTF-8. Die Konsole setzt jedes Zeichen in die Codepage 437 der Grafikkarte um. Zeichen, die es dort nicht gibt (etwa €), erscheinen als `?`.

Alles, was `kprintf` ausgibt, geht zusätzlich an COM1. `klog` schreibt nur dorthin. Mit `make run` erscheint das im Terminal des Entwicklungsrechners.

## Tastatur

Der Interrupt übersetzt Scancodes und legt Ereignisse in eine Warteschlange, das Terminal holt sie mit `keyboard_wait` ab. Eine neue Belegung ist ein weiterer Eintrag in `kernel/drivers/keymaps.h`.

## Neuer Terminalbefehl

In `kernel/terminal/commands.c` eine Funktion `run_name(int argc, char **argv)` schreiben und in die Tabelle `commands` eintragen. Hilfe und Autovervollständigung übernehmen ihn automatisch.

## Fehlersuche

Die Adressen der Aufrufkette einer Kernel-Panic lassen sich in Quellzeilen übersetzen:

```bash
addr2line -fe build/kernel.elf 0x00102d4c
```

Schritt für Schritt mit GDB: `make debug` starten, dann in einem zweiten Terminal:

```bash
gdb build/kernel.elf -ex "target remote :1234" -ex "break kernel_main" -ex continue
```

## Tests

- `tests/test_libc.c` prüft die Standardbibliothek direkt auf dem Entwicklungsrechner.
- `tests/test_boot.py` startet das Abbild in QEMU, drückt Tasten und vergleicht den Inhalt des VGA-Speichers. QEMU läuft dabei mit `-snapshot`, das Abbild bleibt unverändert.
