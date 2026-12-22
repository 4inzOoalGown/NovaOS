# NovaOS

NovaOS ist ein eigenes Betriebssystem für x86-Computer, von Grund auf in C und Assembly geschrieben. Bootloader, Kernel, Treiber und Standardbibliothek sind selbst entwickelt; es steckt kein Linux, Windows oder GRUB darin.

**Aktuelle Version: 0.2.0** mit interaktivem Terminal und eigener Speicherverwaltung.

![Startbildschirm](docs/bilder/startbildschirm.png)

![Terminal](docs/bilder/terminal.png)

## Was funktioniert

- Zweistufiger Bootloader mit Prüfsumme für den Kernel
- 32-Bit-Kernel mit Interrupts, Systemtimer und Kernel-Panic
- Speicherverwaltung mit Paging, Schreibschutz für Kernelcode und `malloc`/`free`
- Startbildschirm mit Logo und dem echten Ergebnis jedes Startschritts
- Farbige Textausgabe mit Umlauten
- Tastatur mit deutscher, schweizerischer und US-Belegung
- Terminal mit Befehlshistorie und Autovervollständigung

Dateisystem, Multitasking und grafische Oberfläche gibt es noch nicht. Den genauen Stand zeigt die [ROADMAP](ROADMAP.md).

## Starten

### Windows

1. [QEMU für Windows](https://qemu.weilnetz.de/w64/) installieren.
2. `novaos.img` besorgen: auf GitHub unter **Actions** den neuesten Lauf öffnen, `novaos-image` herunterladen und entpacken.
3. In PowerShell im Ordner mit der Datei:

```powershell
& "C:\Program Files\qemu\qemu-system-i386.exe" -drive format=raw,file=novaos.img -m 128 -rtc base=localtime
```

Zum Selbstbauen unter Windows eignet sich WSL mit Ubuntu, dann weiter wie unter Linux.

### Linux und WSL (Ubuntu, Debian)

```bash
sudo apt install build-essential nasm qemu-system-x86 git
```

```bash
git clone https://github.com/4inzOoalGown/NovaOS.git
```

```bash
cd NovaOS && make run
```

Das Makefile nimmt einen Cross-Compiler `i686-elf-gcc`, wenn er installiert ist, und sonst das GCC des Systems.

### Make-Befehle

| Befehl | Wirkung |
| --- | --- |
| `make` | baut `build/novaos.img` |
| `make run` | baut und startet NovaOS in QEMU |
| `make debug` | startet QEMU und wartet auf GDB (`localhost:1234`) |
| `make test` | Unit-Tests der libc und Systemtests in QEMU (braucht Python 3) |
| `make clean` | löscht das Build-Verzeichnis |

Mehr Arbeitsspeicher: `make run QEMU_MEMORY=512`

## Befehle im Terminal

| Befehl | Wirkung |
| --- | --- |
| `help [Befehl]` | Befehle anzeigen |
| `clear` | Bildschirm leeren |
| `echo [Text ...]` | Text ausgeben |
| `info` | Systeminformationen |
| `version` | Version und Build |
| `time`, `date` | Uhrzeit und Datum aus der Echtzeituhr |
| `uptime` | Laufzeit seit dem Start |
| `memory [karte\|test]` | Speicherauslastung; `karte` zeigt die Speicherkarte des BIOS, `test` prüft die Speicherverwaltung |
| `cpu` | Prozessorinformationen |
| `keymap [de\|ch\|us]` | Tastaturbelegung |
| `history [clear]` | Befehlshistorie |
| `reboot`, `shutdown` | neu starten, herunterfahren |
| `panic [Art]` | Kernel-Panic zum Testen; Arten: `div`, `gpf`, `null`, `code`, `stack`, `heap` |

Tasten: Tab vervollständigt, Pfeil hoch/runter blättert in der Historie, Strg+C verwirft die Zeile, Strg+L leert den Bildschirm, Strg+U löscht die Eingabe.

## Aufbau

```
boot/       Bootloader, Stufe 1 und 2
kernel/     arch/x86, core, drivers, memory, terminal
libc/       eigene Standardbibliothek
tools/      Werkzeug zum Bauen des Abbilds
tests/      Unit- und Systemtests
docs/       Technische Dokumentation
```

Wie die Teile zusammenspielen, steht in [docs/ARCHITEKTUR.md](docs/ARCHITEKTUR.md).

## Echte Hardware

NovaOS wurde bisher nur in QEMU getestet, mit 2 MiB bis 6 GiB Arbeitsspeicher. Nutzbar sind höchstens die ersten 4 GiB. Es startet nur über BIOS (oder CSM), nicht über UEFI. Der Kernel hat noch keinen Festplattentreiber und kann deshalb nichts auf Laufwerke schreiben. Bitte das Abbild nicht auf eine echte Festplatte schreiben: Das würde deren Inhalt überschreiben.
