"""Systemtests: startet NovaOS in QEMU, tippt Befehle und prüft den Bildschirm
Aufruf: test_boot.py <image> [Testname ...]"""
import os
import re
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
        equal(screen.count("[  OK  ]"), 7)
        assert "FEHL" not in screen
        colors = {attribute & 15 for _, attribute in vm.cells()[:15 * 80]}
        assert {9, 11, 13, 15} <= colors, f"Logofarben fehlen: {colors}"
        vm.wait_prompt()
        contains(vm.screen(), f"Willkommen bei NovaOS {VERSION}")


def test_commands():
    with Machine(IMAGE, extra=CLOCK) as vm:
        vm.boot()
        contains(vm.run("help"), "help", "clear", "echo", "info", "version", "shutdown")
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


def test_memory_sizes():
    for memory, low, high in (("16", 15, 16), ("512", 511, 512), ("3G", 3071, 3072)):
        with Machine(IMAGE, memory=memory) as vm:
            vm.boot()
            match = re.search(r"Nutzbar\s+(\d+),\d MiB", vm.run("memory"))
            assert match and low <= int(match[1]) <= high, vm.screen()
            contains(vm.run("memory karte"), "nutzbar", "reserviert")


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
        vm.wait_screen("nova> version^C")
        vm.wait_prompt()
        # Historie
        vm.run("echo eins")
        vm.run("echo zwei")
        vm.press("ctrl", "l")
        vm.type("entwurf")
        vm.press("up")
        vm.wait_screen("nova> echo zwei")
        vm.press("up")
        vm.wait_screen("nova> echo eins")
        vm.press("down")
        vm.press("down")
        vm.wait_screen("nova> entwurf")
        vm.press("ctrl", "u")
        contains(vm.run("history"), "echo abcd", "echo eins", "echo zwei")
        vm.run("history clear")
        equal(vm.run("history"), "   1  history")


def test_completion():
    with Machine(IMAGE) as vm:
        vm.boot()
        vm.type("ver\t")
        vm.wait_screen("nova> version")
        vm.press("ctrl", "u")
        vm.type("re\t\n")
        vm.wait_screen("Neustart")
        vm.boot()
        vm.type("h\t")
        vm.wait(lambda: "help  history" in vm.rows(), "Vorschlagsliste")
        vm.type("i\t")
        vm.wait_screen("nova> history")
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
        vm.wait(lambda: ("nova> echo " + text) in "".join(row.ljust(80) for row in vm.rows()),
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
        vm.wait_screen("nova> züèç@é")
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
        vm.wait_screen("nova> yz@Ab7+")


def test_panic():
    for argument, message in (("", "Testweise vom Terminal ausgelöst"),
                              (" div", "Ausnahme 0: Division durch Null"),
                              (" gpf", "Ausnahme 13: Allgemeine Schutzverletzung (Fehlercode 00001234)")):
        with Machine(IMAGE) as vm:
            vm.boot()
            vm.type("panic" + argument + "\n")
            vm.wait_screen("Das System wurde angehalten")
            contains(vm.screen(), "KERNEL-PANIC", message, "Aufrufkette: 0010")
            contains(vm.serial(), message)
            vm.type("a")
            assert "nova>" not in vm.screen()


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
            contains(vm.run("info"), "BIOS-Laufwerk 0x00")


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
    with ThreadPoolExecutor(os.cpu_count() or 2) as pool:
        for name, error, seconds in pool.map(run, tests):
            print(f"{'FEHLER' if error else 'ok':7}{name} ({seconds:.1f} s)", flush=True)
            if error:
                failed += 1
                print(error)
    print(f"{len(tests) - failed} von {len(tests)} Systemtests bestanden")
    return 1 if failed else 0


if __name__ == "__main__":
    sys.exit(main())
