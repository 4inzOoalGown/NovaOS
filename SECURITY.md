# Sicherheit

## Grundsätze

- NovaOS läuft mit normalen Benutzerrechten.
- Es verändert keine Systemdateien. Richtlinien setzt es nur für Windows Update, nur auf Klick und nur mit deiner Zustimmung in der Benutzerkontensteuerung.
- Einstellungen von Windows ändert es nur auf Klick und erst, nachdem der alte Wert gesichert ist. Außer den Regeln für Windows Update gelten sie nur für den angemeldeten Benutzer.
- Beim Aufräumen löscht es nur, was du auswählst und bestätigst.
- Das Setup schreibt nur in dein Benutzerprofil und in deinen Teil der Registry. Es prüft jede Datei gegen die Prüfsummen im Paket. Das schützt vor beschädigten Downloads, nicht vor einem gefälschten Paket: Lade NovaOS nur aus diesem Projekt.
- Beim Entfernen löscht es nur Dateien aus seiner eigenen Liste.
- Defender, Firewall, Secure Boot, TPM, BitLocker und Benutzerkontensteuerung bleiben unberührt. Windows Update schaltet es nie ab, es kann Updates nur so weit aufschieben, wie Microsoft es vorsieht.
- Für Update-Regeln und Wiederherstellungspunkte startet NovaOS sich kurz selbst mit Administratorrechten. Dieser Prozess nimmt nur eine feste Liste von Werten an, prüft jeden Bereich und endet sofort. Lege NovaOS in einen Ordner, in den nur du schreiben kannst, denn die Programmdateien sind noch nicht signiert.
- Es lädt keinen Code in andere Prozesse und liest deren Speicher nicht.
- Es überträgt keine Daten über dich. Eine eigene Verbindung baut es nur auf, wenn du nach einer neuen Version von NovaOS suchst: eine Anfrage an GitHub, das dabei deine IP-Adresse sieht. Windows Update fragt es nur auf Knopfdruck ab. Im Nova Store fragt WinGet seine Paketquellen ab, aber nur, solange du ihn benutzt. Gelesen werden nur Name und Art der Verbindung und die Datenmenge.
- Es verschiebt, minimiert und schließt Fenster anderer Programme nur auf Klick oder Tastendruck.
- WLAN und Bluetooth schaltet es nur auf Klick, Tastenkombinationen für virtuelle Desktops sendet es nur auf Klick.
- Benachrichtigungen liest es erst nach dem Einschalten und mit Zustimmung in Windows. Es speichert sie nicht.
- Die Selbstprüfung liest nur. Ihr Bericht bleibt auf dem PC und enthält keine Namen, Konten oder Pfade.
- Design-Dateien aus fremder Quelle können nur Farben, Transparenz und ein Bild ändern.
- Dateioperationen laufen über Windows, das Rechte prüft und bei Bedarf nachfragt.
- Programme installiert, aktualisiert und entfernt es nur nach Bestätigung und nur über WinGet mit Prüfsumme.
- In Spiele und Anti-Cheat greift es nicht ein. Laufende Spiele erkennt es nur am Programmpfad.
- Prozesse und Dienste beendet es nur nach Rückfrage. Dienste brauchen zusätzlich die Zustimmung in der Benutzerkontensteuerung, die Sicherheitsdienste von Windows sind gesperrt.

Diese Grundsätze gelten für 1.1.0-alpha.

## Unterstützte Versionen

NovaOS ist eine Vorabversion. Korrekturen gibt es nur für den neuesten Stand. Die Programmdateien sind noch nicht signiert.

## Lücke melden

Bitte vertraulich an den Inhaber des Repositorys melden und kein öffentliches Issue anlegen. Hilfreich sind Version, Windows-Build, Schritte zum Nachstellen und die Auswirkung.
