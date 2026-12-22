# Sicherheit

## Grundsätze

- NovaOS läuft mit normalen Benutzerrechten.
- Es verändert keine Systemdateien und keine Richtlinien.
- Einstellungen von Windows ändert es nur auf Klick, nur für den angemeldeten Benutzer und erst, nachdem der alte Wert gesichert ist.
- Beim Aufräumen löscht es nur, was du auswählst und bestätigst.
- Defender, Firewall, Secure Boot, TPM, BitLocker, Benutzerkontensteuerung und Windows Update bleiben unberührt.
- Es lädt keinen Code in andere Prozesse und liest deren Speicher nicht.
- Es baut selbst keine Netzwerkverbindungen auf und überträgt keine Daten. Im Nova Store fragt WinGet seine Paketquellen ab, aber nur, solange du ihn benutzt. Gelesen werden nur Name und Art der Verbindung und die Datenmenge.
- Es verschiebt, minimiert und schließt Fenster anderer Programme nur auf Klick oder Tastendruck.
- WLAN und Bluetooth schaltet es nur auf Klick, Tastenkombinationen für virtuelle Desktops sendet es nur auf Klick.
- Benachrichtigungen liest es erst nach dem Einschalten und mit Zustimmung in Windows. Es speichert sie nicht.
- Design-Dateien aus fremder Quelle können nur Farben, Transparenz und ein Bild ändern.
- Dateioperationen laufen über Windows, das Rechte prüft und bei Bedarf nachfragt.
- Programme installiert, aktualisiert und entfernt es nur nach Bestätigung und nur über WinGet mit Prüfsumme.
- In Spiele und Anti-Cheat greift es nicht ein. Laufende Spiele erkennt es nur am Programmpfad.
- Prozesse und Dienste beendet es nur nach Rückfrage. Dienste brauchen zusätzlich die Zustimmung in der Benutzerkontensteuerung, die Sicherheitsdienste von Windows sind gesperrt.

Diese Grundsätze gelten für 0.6.0-alpha.

## Unterstützte Versionen

NovaOS ist eine Alpha. Korrekturen gibt es nur für den neuesten Stand. Die Programmdateien sind noch nicht signiert.

## Lücke melden

Bitte vertraulich an den Inhaber des Repositorys melden und kein öffentliches Issue anlegen. Hilfreich sind Version, Windows-Build, Schritte zum Nachstellen und die Auswirkung.
