"""Systemtests: startet NovaOS in QEMU, tippt Befehle und prüft den Bildschirm
Aufruf: test_boot.py <image> [Testname ...]"""
import os
import random
import re
import shutil
import subprocess
import sys
import tempfile
import time
import traceback
from concurrent.futures import ThreadPoolExecutor

from qemu import Machine

IMAGE = sys.argv[1]
ROOT = os.path.dirname(os.path.dirname(os.path.abspath(__file__)))
with open(os.path.join(ROOT, "VERSION"), encoding="utf-8") as version_file:
    VERSION = version_file.read().strip()
CLOCK = ("-rtc", "base=2024-02-29T23:59:30")


def equal(actual, expected):
    assert actual == expected, f"erwartet {expected!r}, erhalten {actual!r}"


def contains(text, *parts):
    for part in parts:
        assert part in text, f"{part!r} fehlt in:\n{text}"


def patched_image(folder, offset, data):
    """Kopie des Abbilds mit veränderten Bytes"""
    path = os.path.join(folder, "patched.img")
    with open(IMAGE, "rb") as source, open(path, "wb") as target:
        content = bytearray(source.read())
        content[offset:offset + len(data)] = data
        target.write(content)
    return path


def test_bootscreen():
    with Machine(IMAGE) as vm:
        vm.wait_screen("Weiter mit beliebiger Taste")
        screen = vm.screen()
        contains(screen, f"Version {VERSION}", "Segmente und Interrupts", "Systemtimer (1000 Hz)")
        equal(screen.count("[  OK  ]"), 10)
        assert "FEHL" not in screen
        colors = {attribute & 15 for _, attribute in vm.cells()[:15 * 80]}
        assert {9, 11, 13, 15} <= colors, f"Logofarben fehlen: {colors}"
        vm.wait_prompt()
        contains(vm.screen(), f"Willkommen bei NovaOS {VERSION}")


def test_commands():
    with Machine(IMAGE, extra=CLOCK) as vm:
        vm.boot()
        contains(vm.run("help"), "help", "clear", "echo", "info", "version", "shutdown")
        assert max(len(row) for row in vm.rows()) < 80, vm.screen()
        contains(vm.run("help echo"), "echo [Text ...]")
        contains(vm.run("help quatsch"), "Diesen Befehl gibt es nicht.")
        equal(vm.run("echo Hallo Welt"), "Hallo Welt")
        equal(vm.run("echo \"zwei  Leerzeichen\"  Äpfel, Öl & Übergröße".replace("& ", "")),
              "zwei  Leerzeichen Äpfel, Öl Übergröße")
        equal(vm.run("echo @{}\\|#<>"), "@{}\\|#<>")
        equal(vm.run("echo \"offen"), "Es fehlt ein schließendes Anführungszeichen.")
        contains(vm.run("quatsch"), "Unbekannter Befehl: quatsch")
        assert re.fullmatch(re.escape(f"NovaOS {VERSION} (Build ") + r"\S+\)", vm.run("version"))
        contains(vm.run("info"), "x86, 32-Bit Protected Mode", "QEMU", "BIOS-Laufwerk 0x80")
        contains(vm.run("cpu"), "Familie", "MHz", "SSE2")
        assert re.fullmatch(r"\d:\d\d:\d\d", vm.run("uptime"))
        assert re.fullmatch(r"(23:59|00:0\d):\d\d", vm.run("time")), vm.screen()
        date = vm.run("date")
        assert date in ("Donnerstag, 29. Februar 2024", "Freitag, 1. März 2024"), date


def mebibytes(text, name):
    match = re.search(name + r"\s+(\d+),(\d) MiB", text)
    assert match, f"{name!r} fehlt in:\n{text}"
    return int(match[1]) + int(match[2]) / 10


def check_memory(memory, low, high):
    with Machine(IMAGE, memory=memory) as vm:
        vm.boot()
        before = vm.run("memory")
        total, used, free = (mebibytes(before, name) for name in ("Nutzbar", "Belegt", "Frei"))
        assert low <= total <= high, before
        assert abs(total - used - free) < 0.21 and 0.5 < used < 5, before
        contains(vm.run("memory karte"), "nutzbar", "reserviert")
        equal(vm.run("memory test"), "Speichertest bestanden.")
        # Bis auf Seitentabellen ist alles wieder frei
        assert mebibytes(vm.run("memory"), "Frei") > free - 0.6, vm.screen()


def test_memory_small():
    check_memory("16", 15, 16)
    check_memory("128", 127, 128)


def test_memory_medium():
    check_memory("512", 511, 512)
    check_memory("600", 599, 600)


def test_memory_large():
    check_memory("3G", 3071, 3072)
    with Machine(IMAGE, memory="3G", extra=("-M", "q35")) as vm:
        vm.boot()
        contains(vm.run("memory"), "Über 4 GiB", "1024,0 MiB, mit 32 Bit nicht nutzbar")


def test_low_memory():
    with Machine(IMAGE, memory="2") as vm:
        vm.boot()
        free = mebibytes(vm.run("memory"), "Frei")
        contains(vm.run("memory test"), "zu wenig freier Speicher")
        equal(mebibytes(vm.run("memory"), "Frei"), free)


def test_heap_usage():
    """Historie liegt auf dem Heap und wird wieder freigegeben"""
    def blocks():
        return int(re.search(r"in (\d+) Blöcken", vm.run("memory"))[1])

    with Machine(IMAGE) as vm:
        vm.boot()
        base = blocks() - 1
        vm.run("echo a")
        equal(blocks(), base + 3)
        for i in range(35):
            vm.type(f"x{i}\n")
        vm.wait_prompt()
        equal(blocks(), base + 32)
        vm.run("history clear")
        equal(blocks(), base + 1)
        # Dateibefehle, Vervollständigung und Editor geben alles frei
        for command in ("ls -l", "cat willkommen.txt", "mkdir a a/b", "touch a/b/c", "rm -r a"):
            vm.run(command)
        vm.type("nano wi\t\n")
        wait_cursor(vm, "1:1")
        vm.press("ctrl", "k")
        vm.press("ctrl", "u")
        vm.press("ret")
        vm.press("ctrl", "x")
        vm.type("j")
        vm.wait_prompt()
        vm.run("history clear")
        equal(blocks(), base + 1)


def test_editing():
    with Machine(IMAGE) as vm:
        vm.boot()
        # Cursor, Einfügen, Löschen
        vm.type("echo ac")
        vm.press("left")
        vm.type("b")
        vm.press("home")
        vm.type("xx")
        vm.press("backspace")
        vm.press("left")
        vm.press("delete")
        vm.press("end")
        vm.type("d\n")
        vm.wait_screen("\nabcd")
        # Strg+C verwirft die Zeile
        vm.type("version")
        vm.press("ctrl", "c")
        vm.wait_screen("nova:/> version^C")
        vm.wait_prompt()
        # Historie
        vm.run("echo eins")
        vm.run("echo zwei")
        vm.press("ctrl", "l")
        vm.type("entwurf")
        vm.press("up")
        vm.wait_screen("nova:/> echo zwei")
        vm.press("up")
        vm.wait_screen("nova:/> echo eins")
        vm.press("down")
        vm.press("down")
        vm.wait_screen("nova:/> entwurf")
        vm.press("ctrl", "u")
        contains(vm.run("history"), "echo abcd", "echo eins", "echo zwei")
        vm.run("history clear")
        equal(vm.run("history"), "   1  history")


def test_completion():
    with Machine(IMAGE) as vm:
        vm.boot()
        vm.type("ver\t")
        vm.wait_screen("nova:/> version")
        vm.press("ctrl", "u")
        vm.type("re\t\n")
        vm.wait_screen("Neustart")
        vm.boot()
        vm.type("h\t")
        vm.wait(lambda: "help  history" in vm.rows(), "Vorschlagsliste")
        vm.type("i\t")
        vm.wait_screen("nova:/> history")
        vm.press("ctrl", "u")
        vm.type("help sh\t\n")
        vm.wait_screen("Computer herunterfahren")
        vm.wait_prompt()
        vm.type("keymap u\t\n")
        vm.wait_screen("Tastaturbelegung: US-Englisch")


def test_long_lines():
    with Machine(IMAGE) as vm:
        vm.boot()
        vm.run("help")
        vm.type("help\n")
        vm.wait_prompt()
        # Umbruch über mehrere Zeilen am unteren Bildschirmrand
        text = "".join(chr(ord("a") + i % 26) for i in range(200))
        vm.type("echo " + text)
        vm.wait(lambda: ("nova:/> echo " + text) in "".join(row.ljust(80) for row in vm.rows()),
                "umgebrochene Eingabe")
        vm.press("home")
        vm.press("end")
        vm.press("ret")
        vm.wait_prompt()
        joined = "".join(row.ljust(80) for row in vm.rows())
        assert joined.count(text) == 2, vm.screen()
        # Längenbegrenzung
        vm.press("ctrl", "l")
        vm.type("x" * 260)
        vm.wait(lambda: vm.screen().count("x") == 240, "240 Zeichen")


def test_keymaps():
    with Machine(IMAGE) as vm:
        vm.boot()
        contains(vm.run("keymap"), "* de", "ch", "us")
        contains(vm.run("keymap xx"), "Diese Tastaturbelegung gibt es nicht.")
        vm.run("keymap ch")
        vm.press("ctrl", "l")
        for keys in (["y"], ["bracket_left"], ["shift", "bracket_left"], ["shift", "4"],
                     ["alt_r", "2"], ["shift", "semicolon"]):
            vm.press(*keys)
        vm.wait_screen("nova:/> züèç@é")
        vm.press("ctrl", "c")
        vm.type("kezmap us\n".replace("z", "y"))
        vm.wait_screen("US-Englisch")
        vm.press("ctrl", "l")
        vm.press("y")
        vm.press("z")
        vm.press("shift", "2")
        vm.press("caps_lock")
        vm.press("a")
        vm.press("shift", "b")
        vm.press("caps_lock")
        vm.press("kp_7")
        vm.press("kp_add")
        vm.wait_screen("nova:/> yz@Ab7+")


def test_panic():
    for argument, message in (("", "Testweise vom Terminal ausgelöst"),
                              (" div", "Ausnahme 0: Division durch Null"),
                              (" gpf", "Ausnahme 13: Allgemeine Schutzverletzung (Fehlercode 00001234)"),
                              (" heap", "Heap: Speicher doppelt freigegeben (0xe0")):
        with Machine(IMAGE) as vm:
            vm.boot()
            vm.type("panic" + argument + "\n")
            vm.wait_screen("Das System wurde angehalten")
            contains(vm.screen(), "KERNEL-PANIC", message, "Aufrufkette: c010")
            contains(vm.serial(), message)
            vm.type("a")
            assert "nova:/>" not in vm.screen()


def test_page_faults():
    for argument, messages in (
            ("null", ("Ausnahme 14: Seitenfehler", "Lesen an Adresse 00000000, Seite ist nicht vorhanden")),
            ("code", ("Ausnahme 14: Seitenfehler", "Schreiben an Adresse c010", "Seite ist geschützt")),
            ("stack", ("Ausnahme 8: Doppelfehler", "Der Kernelstack ist übergelaufen"))):
        with Machine(IMAGE) as vm:
            vm.boot()
            vm.type(f"panic {argument}\n")
            vm.wait_screen("Das System wurde angehalten")
            contains(vm.screen(), *messages, "Aufrufkette: c010")


def test_reboot_and_shutdown():
    with Machine(IMAGE) as vm:
        vm.boot()
        vm.type("reboot\n")
        vm.wait(lambda: vm.serial().count(f"NovaOS {VERSION} (") == 2, "zweiter Start")
        vm.boot()
        vm.type("shutdown\n")
        deadline = time.time() + 10
        while vm.process.poll() is None and time.time() < deadline:
            time.sleep(0.05)
        equal(vm.process.poll(), 0)


def test_without_acpi():
    with Machine(IMAGE, extra=("-M", "pc,acpi=off")) as vm:
        vm.wait_screen("[ FEHLT] ACPI")
        vm.boot()
        contains(vm.run("shutdown"), "Ausschalten über ACPI ist auf diesem Computer nicht möglich.")
        vm.type("reboot\n")
        vm.wait(lambda: vm.serial().count(f"NovaOS {VERSION} (") == 2, "zweiter Start")


def test_floppy_chs():
    with tempfile.TemporaryDirectory() as folder:
        path = os.path.join(folder, "floppy.img")
        with open(IMAGE, "rb") as source, open(path, "wb") as target:
            target.write(source.read(1474560))
        with Machine(path, drive="floppy") as vm:
            vm.boot()
            contains(vm.run("info"), "BIOS-Laufwerk 0x00", "Keine Festplatte mit NovaFS")
            equal(vm.run("ls"), ".: Keine Festplatte mit NovaFS vorhanden")
            equal(vm.run("mkdir a"), "a: Keine Festplatte mit NovaFS vorhanden")
            equal(vm.run("nano a"), "Keine Festplatte mit NovaFS vorhanden")


def image_copy(folder):
    path = os.path.join(folder, "festplatte.img")
    shutil.copyfile(IMAGE, path)
    return path


def make_image(path, *files):
    """Abbild mit dem Werkzeug des Builds erzeugen"""
    build = os.path.dirname(os.path.abspath(IMAGE))
    parts = [os.path.join(build, name) for name in ("stage1.bin", "stage2.bin", "kernel.bin")]
    return subprocess.run([os.path.join(build, "mkimage"), path, "16", *parts, *files],
                          capture_output=True, text=True, check=False)


def fresh_image(folder, **files):
    """Neues Abbild, das genau diese Dateien enthält"""
    paths = []
    for name, content in files.items():
        paths.append(os.path.join(folder, name))
        with open(paths[-1], "wb") as file:
            file.write(content)
    path = os.path.join(folder, "neu.img")
    result = make_image(path, *paths)
    assert result.returncode == 0, result.stderr
    return path


def wait_cursor(vm, position):
    """Cursorposition in der Statuszeile des Editors"""
    vm.wait(lambda: vm.rows()[23].endswith(" " + position), f"Cursor bei {position}")


def test_files():
    with tempfile.TemporaryDirectory() as folder:
        with Machine(fresh_image(folder), extra=CLOCK) as vm:
            vm.boot()
            equal(vm.run("ls"), "")
            equal(vm.run("mkdir Bücher \"Neuer Ordner\" a"), "")
            equal(vm.run("touch b.txt Zettel"), "")
            assert re.fullmatch(r"Bücher/ +Neuer Ordner/ +a/ +Zettel +b.txt", vm.run("ls")), vm.screen()
            equal(vm.run("mkdir a"), "a: Gibt es schon")
            equal(vm.run("cd nichts"), "nichts: Nicht gefunden")
            equal(vm.run("cd b.txt"), "b.txt: Das ist kein Ordner")
            vm.run("cd \"Neuer Ordner\"")
            vm.wait_screen("nova:/Neuer Ordner>")
            equal(vm.run("mkdir x/y"), "x/y: Nicht gefunden")
            vm.run("mkdir x x/y x/y/z")
            vm.run("cd x/y")
            vm.wait_screen("nova:/Neuer Ordner/x/y>")
            equal(vm.run("ls"), "z/")
            equal(vm.run("ls ../../../a/.."), vm.run("ls /"))
            contains(vm.run("rm -r /"), "können nicht gelöscht werden")
            contains(vm.run("rm -r \"/Neuer Ordner/x\""), "können nicht gelöscht werden")
            contains(vm.run("rm -r ."), "können nicht gelöscht werden")
            vm.run("cd")
            equal(vm.run("rm a"), 'a: Das ist ein Ordner, zum Löschen "rm -r" verwenden')
            equal(vm.run("rm -r \"Neuer Ordner\" a Zettel"), "")
            assert re.fullmatch(r"Bücher/ +b.txt", vm.run("ls")), vm.screen()
            rows = vm.run("ls -l").split("\n")
            assert re.fullmatch(r" +Ordner  (29.02|01.03).2024 (23:59|00:0\d)  Bücher/", rows[0]), rows
            assert re.fullmatch(r" +0  (29.02|01.03).2024 (23:59|00:0\d)  b.txt", rows[1]), rows
            equal(vm.run("cat b.txt"), "")
            equal(vm.run("cat Bücher"), "Bücher: Das ist ein Ordner")
            equal(vm.run("cat"), "Verwendung: cat <Datei ...>")
            contains(vm.run("mkdir " + "n" * 58), "Ungültiger Name")
            contains(vm.run("info"), "QEMU HARDDISK", "NovaFS", "frei: ")


def test_cat():
    long_text = "".join(f"Zeile {i}\n" for i in range(2000)).encode()
    with tempfile.TemporaryDirectory() as folder:
        image = fresh_image(folder, text="Grüße\r\n\tTab\nohne Ende".encode(), lang=long_text,
                            binaer=bytes(range(256)))
        with Machine(image) as vm:
            vm.boot()
            equal(vm.run("cat text"), "Grüße\n        Tab\nohne Ende")
            vm.type("cat lang\n")
            vm.wait_screen("Zeile 1999")
            vm.wait_prompt()
            # Binärdaten bringen das Terminal nicht durcheinander
            vm.run("cat binaer")
            equal(vm.run("echo noch da"), "noch da")
            equal(vm.run("nano binaer"), "Das ist keine Textdatei.")


def test_file_completion():
    with tempfile.TemporaryDirectory() as folder:
        with Machine(fresh_image(folder)) as vm:
            vm.boot()
            vm.run("mkdir Bilder \"Mein Ordner\" Größe Grün")
            vm.run("touch \"Mein Ordner/Notiz eins\" Bilder/foto1 Bilder/foto2")
            vm.press("ctrl", "l")
            vm.type("ls Bi\t")
            vm.wait_screen("nova:/> ls Bilder/")
            vm.type("f\t")
            vm.wait_screen("nova:/> ls Bilder/foto")
            vm.type("\t")
            vm.wait(lambda: "Bilder/foto1  Bilder/foto2" in vm.rows(), "Vorschlagsliste")
            vm.press("ctrl", "u")
            vm.press("ctrl", "l")
            vm.type("cat M\t")
            vm.wait_screen('nova:/> cat "Mein Ordner/')
            vm.type("\t")
            vm.wait_screen('nova:/> cat "Mein Ordner/Notiz eins"')
            vm.press("ctrl", "u")
            vm.type("cd Gr\t")
            vm.wait(lambda: vm.rows()[0] == "nova:/> cd Gr", "gemeinsamer Anfang")
            vm.type("ö\t\n")
            vm.wait_screen("nova:/Größe>")


def test_editor():
    with tempfile.TemporaryDirectory() as folder:
        with Machine(fresh_image(folder)) as vm:
            vm.boot()
            vm.type("nano notiz.txt\n")
            vm.wait_screen("Neue Datei")
            contains(vm.rows()[0], "NovaOS-Editor  /notiz.txt")
            vm.type("Erste Zeile\nZweite Zeile\nüäöß €\n\tTab")
            vm.wait_screen("(geändert)")
            equal(vm.rows()[1:5], ["Erste Zeile", "Zweite Zeile", "üäöß ?", "        Tab"])
            vm.press("ctrl", "s")
            vm.wait_screen("Gespeichert: 4 Zeilen, 42 Bytes")
            assert "(geändert)" not in vm.screen()
            vm.press("ctrl", "x")
            vm.wait_prompt()
            equal(vm.run("cat notiz.txt"), "Erste Zeile\nZweite Zeile\nüäöß ?\n        Tab")

            # Ausschneiden, Einfügen, Suchen, Zeilen teilen und verbinden
            vm.type("nano notiz.txt\n")
            wait_cursor(vm, "1:1")
            vm.press("ctrl", "k")
            vm.press("down")
            vm.press("ctrl", "u")
            equal(vm.rows()[1:4], ["Zweite Zeile", "Erste Zeile", "üäöß ?"])
            vm.press("ctrl", "w")
            vm.type("weit\n")
            wait_cursor(vm, "1:2")
            vm.press("ret")
            equal(vm.rows()[1:4], ["Z", "weite Zeile", "Erste Zeile"])
            vm.press("backspace")
            vm.press("end")
            vm.press("delete")
            equal(vm.rows()[1:3], ["Zweite ZeileErste Zeile", "üäöß ?"])
            vm.press("ctrl", "w")
            for _ in "weit":
                vm.press("backspace")
            vm.type("fehlt\n")
            vm.wait_screen("Nicht gefunden")

            # Beenden: abbrechen, verwerfen, speichern
            vm.press("ctrl", "x")
            vm.wait_screen("Änderungen speichern?")
            vm.press("esc")
            vm.wait(lambda: "speichern?" not in vm.screen(), "Abbruch")
            vm.press("ctrl", "x")
            vm.type("n")
            vm.wait_prompt()
            contains(vm.run("cat notiz.txt"), "Erste Zeile\nZweite Zeile")
            vm.type("nano notiz.txt\n")
            wait_cursor(vm, "1:1")
            vm.type("Neu: ")
            vm.press("caps_lock")
            vm.press("ctrl", "x")
            vm.press("caps_lock")
            vm.type("j")
            vm.wait_prompt()
            contains(vm.run("cat notiz.txt"), "Neu: Erste Zeile")
            equal(vm.run("nano /"), "Das ist ein Ordner")


def test_editor_scrolling():
    text = "".join(f"Zeile {i}\n" for i in range(1, 101)) + "x" * 200 + "ENDE"
    with tempfile.TemporaryDirectory() as folder:
        with Machine(fresh_image(folder, lang=text.encode())) as vm:
            vm.boot()
            vm.type("nano lang\n")
            vm.wait_screen("Zeile 22")
            for _ in range(5):
                vm.press("pgdn")
            wait_cursor(vm, "101:1")
            contains(vm.screen(), "Zeile 100")
            vm.press("end")
            vm.wait_screen("ENDE")
            wait_cursor(vm, "101:205")
            vm.press("home")
            vm.wait_screen("Zeile 100")
            vm.type("a")
            vm.press("ctrl", "s")
            vm.wait_screen(f"Gespeichert: 101 Zeilen, {len(text) + 1} Bytes")
            for _ in range(5):
                vm.press("pgup")
            wait_cursor(vm, "1:2")
            equal(vm.rows()[1], "Zeile 1")


def test_persistence():
    with tempfile.TemporaryDirectory() as folder:
        image = image_copy(folder)
        with Machine(image, snapshot=False) as vm:
            vm.boot()
            contains(vm.run("cat willkommen.txt"), "Willkommen bei NovaOS!")
            vm.run("mkdir daten")
            vm.type("nano daten/text\n")
            vm.wait_screen("Neue Datei")
            vm.type("bleibt erhalten")
            vm.press("ctrl", "s")
            vm.wait_screen("Gespeichert")
            vm.press("ctrl", "x")
            vm.wait_prompt()
            vm.type("reboot\n")
            vm.wait(lambda: vm.serial().count(f"NovaOS {VERSION} (") == 2, "zweiter Start")
            vm.boot()
            assert "nicht sauber beendet" not in vm.screen()
            equal(vm.run("cat daten/text"), "bleibt erhalten")
            vm.run("rm willkommen.txt")
            vm.run("touch daten/danach")
            # Strom weg, ohne herunterzufahren
            vm.process.kill()
        with Machine(image, snapshot=False) as vm:
            vm.boot()
            contains(vm.screen(), "nicht sauber beendet", "Entfernte beschädigte Einträge: 0")
            equal(vm.run("cat daten/text"), "bleibt erhalten")
            assert re.fullmatch(r"danach +text", vm.run("ls daten")), vm.screen()
            contains(vm.run("cat willkommen.txt"), "Nicht gefunden")
            vm.type("shutdown\n")
            vm.process.wait(10)

        # Ein neuer Kernel im selben Abbild behält die Dateien
        result = make_image(image)
        contains(result.stdout, "NovaFS übernommen")
        with Machine(image) as vm:
            vm.boot()
            assert "nicht sauber beendet" not in vm.screen()
            equal(vm.run("cat daten/text"), "bleibt erhalten")

        # Beschädigtes Dateisystem: nichts überschreiben
        with open(image, "r+b") as file:
            file.seek(2048 * 512 + 4096 * 3)
            file.write(b"\x55" * 4096 * 40)
        with open(image, "rb") as file:
            before = file.read()
        result = make_image(image)
        assert result.returncode and "beschädigt" in result.stderr, result
        with open(image, "rb") as file:
            assert file.read() == before
        with Machine(image) as vm:
            vm.wait_screen("[FEHLER] NovaFS")
            vm.boot()
            contains(vm.run("ls"), "Keine Festplatte mit NovaFS vorhanden")


def test_other_disks():
    """Festplatten ohne NovaFS bleiben Byte für Byte unverändert"""
    noise = random.Random(1).randbytes(8 << 20)
    with tempfile.TemporaryDirectory() as folder:
        other = os.path.join(folder, "fremd.img")
        with open(other, "wb") as file:
            file.write(noise)
        floppy = os.path.join(folder, "floppy.img")
        with open(IMAGE, "rb") as source, open(floppy, "wb") as target:
            target.write(source.read(1474560))
        second = ("-drive", f"file={other},format=raw,if=ide,index={{}}")

        with Machine(image_copy(folder), snapshot=False,
                     extra=(second[0], second[1].format(1))) as vm:
            vm.boot()
            contains(vm.serial(), "Festplatte 0: In Ordnung")
            vm.run("mkdir a")
            vm.type("shutdown\n")
            vm.process.wait(10)
        # Fremde Festplatte ist die einzige
        with Machine(floppy, drive="floppy", snapshot=False,
                     extra=(second[0], second[1].format(0), "-boot", "a")) as vm:
            vm.wait_screen("[ FEHLT] NovaFS")
            vm.boot()
            contains(vm.serial(), "Festplatte 0: Kein gültiges NovaFS")
            contains(vm.run("mkdir a"), "Keine Festplatte mit NovaFS")
            contains(vm.run("touch a"), "Keine Festplatte mit NovaFS")
            vm.type("shutdown\n")
            vm.process.wait(10)
        with open(other, "rb") as file:
            assert file.read() == noise, "fremde Festplatte wurde verändert"

        # NovaFS auf der zweiten Festplatte wird gefunden
        with Machine(floppy, drive="floppy",
                     extra=(second[0], second[1].format(0), "-boot", "a", "-drive",
                            f"file={IMAGE},file.locking=off,format=raw,if=ide,index=3")) as vm:
            vm.boot()
            contains(vm.run("ls"), "willkommen.txt")


def test_damaged_images():
    kernel = 17 * 512
    cases = (
        (kernel + 20000, b"\xAA\x55\xAA\x55\x01", "Prüfsumme falsch"),
        (kernel, b"XXXX", "Kein NovaOS-Kernel gefunden"),
        (kernel + 8, b"\xFF\xFF\xFF\x00", "Kernel zu gross"),
        (512, b"XXXX", "Stufe 2 nicht gefunden"),
    )
    with tempfile.TemporaryDirectory() as folder:
        for offset, data, message in cases:
            with Machine(patched_image(folder, offset, data)) as vm:
                vm.wait_screen(message)


def run(test):
    start = time.time()
    try:
        test()
        return test.__name__, None, time.time() - start
    except Exception:
        return test.__name__, traceback.format_exc(), time.time() - start


def main():
    tests = [value for name, value in globals().items() if name.startswith("test_")]
    if sys.argv[2:]:
        tests = [test for test in tests if test.__name__ in sys.argv[2:]]
    failed = 0
    with ThreadPoolExecutor(2 * (os.cpu_count() or 1)) as pool:
        for name, error, seconds in pool.map(run, tests):
            print(f"{'FEHLER' if error else 'ok':7}{name} ({seconds:.1f} s)", flush=True)
            if error:
                failed += 1
                print(error)
    print(f"{len(tests) - failed} von {len(tests)} Systemtests bestanden")
    return 1 if failed else 0


if __name__ == "__main__":
    sys.exit(main())
