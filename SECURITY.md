# Sicherheit

## Grundsätze

- NovaOS läuft mit normalen Benutzerrechten.
- Es verändert keine Systemdateien, Registry-Einträge, Dienste oder Richtlinien.
- Defender, Firewall, Secure Boot, TPM, BitLocker, Benutzerkontensteuerung und Windows Update bleiben unberührt.
- Es lädt keinen Code in andere Prozesse und liest deren Speicher nicht.
- Es baut keine Netzwerkverbindungen auf und überträgt keine Daten. Gelesen wird nur, ob eine Verbindung besteht.
- Dateioperationen laufen über Windows, das Rechte prüft und bei Bedarf nachfragt.

Diese Grundsätze gelten für 0.1.0-alpha. Spätere Module wie Nova Update oder Nova Privacy werden Einstellungen ändern können, dann nur auf ausdrücklichen Wunsch, mit Vorschau und umkehrbar.

## Unterstützte Versionen

NovaOS ist eine Alpha. Korrekturen gibt es nur für den neuesten Stand. Die Programmdateien sind noch nicht signiert.

## Lücke melden

Bitte vertraulich an den Inhaber des Repositorys melden und kein öffentliches Issue anlegen. Hilfreich sind Version, Windows-Build, Schritte zum Nachstellen und die Auswirkung.
