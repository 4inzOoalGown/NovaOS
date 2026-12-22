# Sicherheit

## Grundsätze

- NovaOS läuft mit normalen Benutzerrechten.
- Es verändert keine Systemdateien, Registry-Einträge, Dienste oder Richtlinien.
- Defender, Firewall, Secure Boot, TPM, BitLocker, Benutzerkontensteuerung und Windows Update bleiben unberührt.
- Es lädt keinen Code in andere Prozesse und liest deren Speicher nicht.
- Es baut keine Netzwerkverbindungen auf und überträgt keine Daten. Gelesen werden nur Name und Art der Verbindung und die Datenmenge.
- Es verschiebt, minimiert und schließt Fenster anderer Programme nur auf Klick oder Tastendruck.
- WLAN und Bluetooth schaltet es nur auf Klick, Tastenkombinationen für virtuelle Desktops sendet es nur auf Klick.
- Benachrichtigungen liest es erst nach dem Einschalten und mit Zustimmung in Windows. Es speichert sie nicht.
- Design-Dateien aus fremder Quelle können nur Farben, Transparenz und ein Bild ändern.
- Dateioperationen laufen über Windows, das Rechte prüft und bei Bedarf nachfragt.

- Prozesse und Dienste beendet es nur nach Rückfrage. Dienste brauchen zusätzlich die Zustimmung in der Benutzerkontensteuerung, die Sicherheitsdienste von Windows sind gesperrt.

Diese Grundsätze gelten für 0.3.0-alpha. Spätere Module wie Nova Update oder Nova Privacy werden Einstellungen ändern können, dann nur auf ausdrücklichen Wunsch, mit Vorschau und umkehrbar.

## Unterstützte Versionen

NovaOS ist eine Alpha. Korrekturen gibt es nur für den neuesten Stand. Die Programmdateien sind noch nicht signiert.

## Lücke melden

Bitte vertraulich an den Inhaber des Repositorys melden und kein öffentliches Issue anlegen. Hilfreich sind Version, Windows-Build, Schritte zum Nachstellen und die Auswirkung.
