# Test unter Windows 11

Version 1.0.0 erscheint erst, wenn dieser Test bestanden ist. Bisher lief NovaOS nur unter Linux mit Wine. Der automatische Teil dauert etwa fünf Minuten, der Teil von Hand etwa eine halbe Stunde.

## 1. Automatisch in der Windows-Sandbox

Die Sandbox ist ein frisches Windows in einem Fenster. Beim Schließen verschwindet alles darin, dein PC bleibt unverändert. Sie ist in Windows 11 Pro enthalten.

1. Einmalig einschalten: In der Windows-Suche „Windows-Features aktivieren oder deaktivieren“ öffnen, „Windows-Sandbox“ ankreuzen, neu starten. Fehlt der Eintrag oder ist er grau, ist die Virtualisierung im BIOS ausgeschaltet.
2. Im Ordner des Projekts ausführen, der Pfad zur ZIP-Datei ist anzupassen:

```powershell
powershell -ExecutionPolicy Bypass -File scripts\sandbox.ps1 -Zip "$HOME\Downloads\NovaOS-1.1.0-alpha-win-x64.zip"
```

NovaOS wird darin geprüft, installiert, gestartet, repariert und entfernt. Ergebnis, Protokolle und zwei Bildschirmfotos liegen danach unter „Dokumente“ im Ordner `NovaOS-Prüfung`. In `ergebnis.txt` sollte am Ende „Alle Schritte bestanden“ stehen. Die Bildschirmfotos zeigen nur die Sandbox.

In der Sandbox fehlen Suche, Store, WLAN und Energiesparpläne ganz oder teilweise. Dass die Selbstprüfung dort einiges als eingeschränkt meldet, ist normal.

## 2. Auf dem PC

Vorher offene Arbeiten speichern. NovaOS installieren, starten und Einstellungen → Über NovaOS → „Prüfen“ ausführen. Den Bericht speichern.

| Prüfen | Erwartet | Ergebnis |
| --- | --- | --- |
| Start | Desktop und Dock erscheinen, nichts ist schwarz oder flackert | |
| Glaseffekt | Dock und Startmenü sind durchscheinend und abgerundet | |
| Programm maximieren | endet am Dock, verdeckt die Taskleiste nicht | |
| Win+D | danach sind Desktop und Dock wieder da | |
| Dock, Vorschau | zeigt Live-Bilder der Fenster | |
| Anordnen in Hälften | Fenster schließen ohne Lücke ab | |
| Zweiter Bildschirm mit anderer Skalierung | nichts ist zu groß oder unscharf | |
| Startmenü | Programme mit richtigen Symbolen, auch Store-Apps | |
| Dateisuche | findet eine Datei aus „Dokumente“ | |
| WLAN und Bluetooth im Schnellzugriff | Name stimmt, Schalten wirkt | |
| Lautstärke | Regler und Mausrad wirken | |
| Benachrichtigungen einschalten | Windows fragt, danach erscheinen sie | |
| Virtuelle Desktops | anlegen und wechseln | |
| Kopieren und Einfügen | zwischen Nova Explorer und Windows-Explorer, in beide Richtungen | |
| Nova Store | ein kleines Programm installieren und entfernen | |
| Nova Update | zeigt den Verlauf von Windows Update | |
| Energiesparplan wechseln | wirkt in Windows, lässt sich zurücknehmen | |
| Kontrastdesign in Windows einschalten | NovaOS übernimmt die Farben sofort | |
| PC sperren und entsperren, Standby | NovaOS läuft danach normal weiter | |
| Explorer im Task-Manager neu starten | Dock behält seinen Platz | |
| Autostart einschalten, neu anmelden | NovaOS startet von selbst | |
| Narrator (Win+Strg+Eingabe) | liest Dock, Startmenü und Einstellungen vor | |
| Leistungsmodus mit Browser und Discord | beide schließen sich, danach sind sie samt Tabs wieder da | |
| Ein Spiel im Vollbild | Dock verschwindet, das Spiel läuft wie sonst | |
| Entfernen | Programm, Autostart und Änderungen sind weg | |

Mit Anti-Cheat nur testen, wenn du das Risiko selbst tragen willst. NovaOS greift nicht in Spiele ein, über das Verhalten der Hersteller lässt sich aber nichts zusagen.

## 3. Melden

Nützlich sind `check.txt`, `%LOCALAPPDATA%\NovaOS\logs\novaos.log`, `%TEMP%\NovaOS-Setup.log` und Bildschirmfotos. Die Protokolle können Namen von Dateien und Programmen enthalten, vor dem Weitergeben also kurz durchsehen.
