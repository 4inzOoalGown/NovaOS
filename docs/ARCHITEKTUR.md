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
4. **Kernel** (`kernel/arch/x86/entry.asm`) löscht den BSS-Bereich, schaltet Paging ein, springt an seine virtuelle Adresse, setzt den Stack und ruft `kernel_main` auf.
5. **`kernel_main`** (`kernel/core/main.c`) richtet die Komponenten ein und startet das Terminal.

## Abbild

| Sektor | Inhalt |
| --- | --- |
| 0 | Stufe 1 |
| 1 bis 16 | Stufe 2 |
| ab 17 | Kernel |
| ab 2048 | Dateisystem, siehe [NOVAFS.md](NOVAFS.md) |

Die Lage von Stufe 2 und Kernel ist nur im `Makefile` festgelegt und gilt für Bootloader und `tools/mkimage.c`.

Gibt es das Abbild schon, ersetzt `mkimage` nur Bootloader und Kernel und übernimmt das Dateisystem. Ist es beschädigt oder hat das Abbild eine andere Größe, bricht `mkimage` ab, statt Dateien zu verwerfen. Ein neues Dateisystem enthält die Dateien aus `rootfs/`.

### Kernel-Header

Die ersten 16 Bytes des Kernels:

| Offset | Inhalt |
| --- | --- |
| 0 | Kennung `NOVK` |
| 4 | Prüfsumme, damit die Summe aller 32-Bit-Wörter 0 ergibt |
| 8 | Größe in Bytes |
| 12 | Einsprungadresse (physisch) |

## Physischer Speicher

| Adresse | Inhalt |
| --- | --- |
| `0x00005000` | Startdaten für den Kernel (`struct boot_info`) |
| `0x00007C00` | Stufe 1, darunter der Stack des Bootloaders |
| `0x00008000` | Stufe 2 |
| `0x00010000` | Lesepuffer, 32 KiB |
| `0x000B8000` | VGA-Textspeicher |
| `0x00100000` | Kernel, danach BSS mit 32 KiB Stack und die Bitmap der Seitenrahmen |

Alles darüber vergibt `kernel/memory/frames.c` in Seitenrahmen zu 4 KiB. Eine Bitmap hält fest, welche belegt sind. Welche Bereiche es gibt, steht in der Speicherkarte des BIOS; das erste MiB und der Kernel bleiben gesperrt.

`frame_alloc` kennt zwei Zonen: `FRAME_LOW` liefert Speicher unter 512 MiB, den der Kernel direkt erreicht (nötig für Seitentabellen). `FRAME_ANY` nimmt zuerst höheren Speicher, damit der untere frei bleibt.

## Virtueller Speicher

| Adresse | Inhalt |
| --- | --- |
| `0x00000000` | nicht eingeblendet, vorgesehen für Programme (ab 0.4) |
| `0xC0000000` | die ersten 512 MiB des Arbeitsspeichers, darin ab `0xC0100000` der Kernel |
| `0xE0000000` | Heap, höchstens 256 MiB |
| `0xF0000000` | ACPI-Tabellen und Geräte (`device_map`) |

Umrechnen im direkten Bereich geht mit `physical_to_virtual`. Einzelne Seiten verwalten `page_map` und `page_unmap` in `kernel/arch/x86/paging.c`.

Schutz:

- Kernelcode und Konstanten sind nur lesbar.
- Zugriffe auf Adresse 0 lösen einen Seitenfehler aus.
- Unter dem Kernelstack liegt eine nicht eingeblendete Seite. Läuft er über, entsteht ein Doppelfehler, der als eigener Task mit eigenem Stack läuft und so noch eine Panic anzeigen kann.

## Heap

`libc/src/malloc.c` verwaltet den Heap und ist vom Kernel unabhängig, damit spätere Programme denselben Code nutzen können. Der Kernel liefert nur drei Funktionen: `heap_extend`, `heap_release` und `heap_error` (`kernel/memory/heap.c`).

Jeder Block hat einen Kopf von 16 Bytes mit Größe, Größe des Vorgängers und Kennung. Freie Blöcke hängen in Listen nach Größenklassen, benachbarte freie Blöcke werden zusammengelegt. Ist am Ende genug frei, geht der Speicher an den Kernel zurück.

`malloc` und `free` dürfen nicht in Interrupts aufgerufen werden.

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

## Festplatten

`kernel/drivers/ata.c` sucht an den beiden klassischen IDE-Kanälen nach bis zu vier Festplatten. Übertragen wird mit PIO: Der Prozessor kopiert jedes Wort selbst und wartet auf das Laufwerk. Das ist einfach, aber langsam; während eines Zugriffs läuft nichts anderes. Antwortet ein Laufwerk fünf Sekunden nicht, meldet der Treiber einen Fehler.

`kernel/fs/storage.c` bindet die erste Festplatte mit gültigem NovaFS ein. Pfade wandelt `path_resolve` in absolute Pfade um, `novafs_*` kennt keinen aktuellen Ordner. Welche Festplatten beschrieben werden und wie das Dateisystem aufgebaut ist, steht in [NOVAFS.md](NOVAFS.md).

## Neuer Terminalbefehl

In `kernel/terminal/commands.c` eine Funktion `run_name(int argc, char **argv)` schreiben und in die Tabelle `commands` eintragen. Dateibefehle stehen in `commands_files.c`; damit Tab bei ihnen Dateinamen vorschlägt, gehören sie auch in die Liste `file_commands` in `terminal.c`. Hilfe und Autovervollständigung übernehmen ihn automatisch.

## Fehlersuche

Die Adressen der Aufrufkette einer Kernel-Panic lassen sich in Quellzeilen übersetzen:

```bash
addr2line -fe build/kernel.elf 0xc0104005
```

Schritt für Schritt mit GDB: `make debug` starten, dann in einem zweiten Terminal:

```bash
gdb build/kernel.elf -ex "target remote :1234" -ex "break kernel_main" -ex continue
```

## Tests

- `tests/test_libc.c` prüft die Standardbibliothek direkt auf dem Entwicklungsrechner, den Heap mit zufälliger Last.
- `tests/test_novafs.c` prüft das Dateisystem, auch mit Stromausfällen, siehe [NOVAFS.md](NOVAFS.md).
- `tests/test_boot.py` startet das Abbild in QEMU, drückt Tasten und vergleicht den Inhalt des VGA-Speichers. QEMU läuft dabei mit `-snapshot` oder mit einer Kopie, das Abbild bleibt unverändert.
