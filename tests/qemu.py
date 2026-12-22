"""NovaOS in QEMU steuern: Tasten senden, Bildschirm auslesen"""
import json
import os
import re
import shutil
import socket
import subprocess
import tempfile
import time

QEMU = os.environ.get("QEMU", "qemu-system-i386")
COLUMNS, ROWS = 80, 25
PROMPT = re.compile(r"nova:(/.*)>")

SPECIAL = {
    "\n": ["ret"], "\t": ["tab"], "\b": ["backspace"], " ": ["spc"],
    "ß": ["minus"], "ü": ["bracket_left"], "ö": ["semicolon"], "ä": ["apostrophe"],
    "y": ["z"], "z": ["y"], "-": ["slash"], ".": ["dot"], ",": ["comma"], "+": ["bracket_right"],
    "#": ["backslash"], "<": ["less"], "\"": ["shift", "2"], "!": ["shift", "1"],
    "/": ["shift", "7"], "=": ["shift", "0"], "?": ["shift", "minus"], ":": ["shift", "dot"],
    "@": ["alt_r", "q"], "{": ["alt_r", "7"], "}": ["alt_r", "0"], "\\": ["alt_r", "minus"],
    "|": ["alt_r", "less"], "€": ["alt_r", "e"], ">": ["shift", "less"], "_": ["shift", "slash"],
}


def keys_for(char):
    """Tastenkombination auf einer deutschen Tastatur"""
    if char in SPECIAL:
        return SPECIAL[char]
    lower = char.lower()
    keys = SPECIAL.get(lower, [lower])
    return ["shift"] + keys if char != lower else keys


class Machine:
    def __init__(self, image, memory="128", drive="ide", extra=(), snapshot=True):
        self.folder = tempfile.mkdtemp(prefix="novaos-")
        self.serial_path = os.path.join(self.folder, "serial.log")
        monitor = os.path.join(self.folder, "qmp.sock")
        interface = "floppy" if drive == "floppy" else "ide"
        self.process = subprocess.Popen(
            [QEMU, "-m", str(memory), "-display", "none", *(["-snapshot"] if snapshot else []),
             "-drive", f"format=raw,file.driver=file,file.filename={image},file.locking=off,if={interface}",
             "-serial", f"file:{self.serial_path}",
             "-qmp", f"unix:{monitor},server=on,wait=off", *extra],
            stdin=subprocess.DEVNULL, stdout=subprocess.DEVNULL, stderr=subprocess.PIPE, text=True)
        self.socket = socket.socket(socket.AF_UNIX)
        deadline = time.time() + 20
        while True:
            try:
                self.socket.connect(monitor)
                self.reader = self.socket.makefile("r")
                self.reader.readline()
                self.command("qmp_capabilities")
                return
            except (FileNotFoundError, ConnectionError, RuntimeError) as error:
                if self.process.poll() is None and time.time() < deadline:
                    time.sleep(0.02)
                    self.socket.close()
                    self.socket = socket.socket(socket.AF_UNIX)
                    continue
                self.process.kill()
                message = self.process.stderr.read()
                self.__exit__()
                raise RuntimeError(f"QEMU startet nicht: {message}") from error

    def __enter__(self):
        return self

    def __exit__(self, *_):
        self.socket.close()
        if self.process.poll() is None:
            self.process.kill()
        self.process.wait()
        self.process.stderr.close()
        shutil.rmtree(self.folder, ignore_errors=True)

    def command(self, name, **arguments):
        self.socket.sendall(json.dumps({"execute": name, "arguments": arguments}).encode() + b"\n")
        while True:
            line = self.reader.readline()
            if not line:
                raise RuntimeError("QEMU hat die Verbindung beendet")
            answer = json.loads(line)
            if "error" in answer:
                raise RuntimeError(answer["error"]["desc"])
            if "return" in answer:
                return answer["return"]

    def press(self, *keys):
        self.command("send-key", keys=[{"type": "qcode", "data": key} for key in keys],
                     **{"hold-time": 8})
        time.sleep(0.02)

    def type(self, text):
        for char in text:
            self.press(*keys_for(char))

    def cells(self):
        """Bildschirmzellen als (Zeichen, Attribut)"""
        path = os.path.join(self.folder, "vga.bin")
        self.command("pmemsave", val=0xB8000, size=COLUMNS * ROWS * 2, filename=path)
        with open(path, "rb") as file:
            data = file.read()
        return [(bytes([data[i]]).decode("cp437"), data[i + 1]) for i in range(0, len(data), 2)]

    def rows(self):
        text = "".join(char for char, _ in self.cells())
        return [text[i:i + COLUMNS].rstrip() for i in range(0, len(text), COLUMNS)]

    def screen(self):
        return "\n".join(self.rows())

    def serial(self):
        with open(self.serial_path, encoding="utf-8", errors="replace") as file:
            return file.read().replace("\r", "")

    def screenshot(self, path):
        self.command("screendump", filename=os.path.abspath(path), format="png")

    def wait(self, condition, what, timeout=20):
        deadline = time.time() + timeout
        while time.time() < deadline:
            if condition():
                return
            time.sleep(0.03)
        raise AssertionError(f"Zeitüberschreitung: {what}\n--- Bildschirm ---\n{self.screen()}"
                             f"\n--- COM1 ---\n{self.serial()[-1500:]}")

    def wait_screen(self, text, timeout=20):
        self.wait(lambda: text in self.screen(), repr(text), timeout)

    def wait_prompt(self):
        """Wartet auf eine leere Eingabezeile"""
        def ready():
            rows = [row for row in self.rows() if row]
            return bool(rows) and PROMPT.fullmatch(rows[-1]) is not None
        self.wait(ready, "Eingabezeile")

    def boot(self):
        self.wait_screen("Weiter mit beliebiger Taste")
        self.press("spc")
        self.wait_prompt()

    def run(self, line):
        """Befehl ausführen und seine Bildschirmausgabe liefern"""
        self.press("ctrl", "l")
        self.wait(lambda: self.rows()[0].endswith(">") and not any(self.rows()[1:]),
                  "leerer Bildschirm")
        prompt = self.rows()[0]
        self.type(line)
        self.wait(lambda: self.rows()[0] == f"{prompt} {line}".rstrip(), f"Eingabe {line!r}")
        self.press("ret")
        self.wait_prompt()
        rows = [row for row in self.rows()[1:]]
        while rows and not PROMPT.fullmatch(rows[-1]):
            rows.pop()
        return "\n".join(rows[:-1]).rstrip()
