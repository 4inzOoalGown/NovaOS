# Roadmap

Stand: Version 1.1.0-alpha

- ✅ umgesetzt und unter Wine geprüft
- 🔵 umgesetzt, aber noch ungeprüft
- 🟡 teilweise vorhanden
- ⬜ geplant, noch kein Code

Die automatischen Tests bestehen auch unter Windows Server 2025. Unter Windows 11 ist noch nichts geprüft, Einzelheiten im [Teststand](docs/TESTSTAND.md).

## 0.1 Desktop Alpha

| Funktion | Stand | Hinweis |
| --- | --- | --- |
| Projektmigration, eigener Kernel gesichert | ✅ | Branch `legacy/novaos-core` |
| Technische Grundarchitektur | ✅ | [ARCHITECTURE.md](ARCHITECTURE.md) |
| NovaUI-Designsystem | ✅ | hell, dunkel, Akzentfarbe, Transparenz |
| Glaseffekte Mica und Acrylic | 🔵 | Windows 11 ab 22H2 |
| Desktop mit Symbolen, Ziehen und Ablegen, Kontextmenüs | ✅ | |
| Eigenes Hintergrundbild | ✅ | Dateiauswahl noch ungeprüft |
| Dock mit angehefteten und laufenden Programmen | ✅ | |
| Reservierter Platz am Bildschirmrand | 🔵 | |
| Netzwerk, Lautstärke, Akku im Dock | 🔵 | Geräte fehlen in der Testumgebung, seit 0.2 im Schnellzugriff |
| Uhr, Datum, Kalender | ✅ | |
| Startmenü, Programmstart, Suche, Rechner | ✅ | |
| Sperren, Benutzerwechsel, Abmelden, Neustart, Herunterfahren | 🔵 | |
| Einstellungen dauerhaft speichern, Export, Import | ✅ | Export und Import automatisch getestet, Dateiauswahl noch nicht |
| Prozessor, Arbeitsspeicher, Laufwerk | ✅ | echte Messwerte |
| Test unter Windows 11 | ⬜ | nächster Schritt |

## 0.2 Desktop Experience

| Funktion | Stand | Hinweis |
| --- | --- | --- |
| Fenster anordnen in Hälften, Vierteln, Dritteln und nebeneinander | ✅ | Fenster von Programmen mit Administratorrechten lehnt Windows ab |
| Fensterübersicht mit Maus und Tastatur | ✅ | Strg+Alt+W oder Schaltfläche im Dock |
| „Desktop anzeigen“ | ✅ | |
| Fenstervorschau im Dock | ✅ | |
| Live-Bilder der Fenster in Vorschau und Übersicht | 🔵 | Wine kennt die Schnittstelle nicht, dort erscheint Symbol und Titel |
| Mehrere Bildschirme | ✅ | Dock je Bildschirm, nur eigene Fenster je Dock, Fenster verschieben, eigener Hintergrund |
| Unterschiedliche Skalierung je Bildschirm | 🔵 | geprüft sind 100 % und 150 % auf allen Bildschirmen zugleich |
| Schnellzugriff | ✅ | |
| WLAN und Bluetooth schalten, verbundene Geräte | 🔵 | keine Funkmodule in der Testumgebung |
| Virtuelle Desktops zeigen, wechseln, anlegen | 🔵 | über die Tastenkombinationen von Windows, andere Wege bietet Windows nicht |
| Benachrichtigungen | 🔵 | Anzeige mit Testdaten geprüft; ob Windows sie einem Programm ohne Paket herausgibt, ist offen |
| Suche nach Dateien, Ordnern und offenen Fenstern | ✅ | |
| Suche über den Windows-Suchindex | 🔵 | ohne Index durchsucht NovaOS die eigenen Ordner des Benutzers |
| Startmenü mit Ordnern, Sortieren und eigenen Kategorien | ✅ | |
| Designs mit Galerie, Speichern, Export und Import | ✅ | Dateiauswahl noch ungeprüft |
| Widgets für Kalender, Netzwerk und Notizen, frei verschiebbar | ✅ | Datenmengen im Netzwerk-Widget ungeprüft, die Testumgebung hat kein Netzwerk |
| Fenster zwischen virtuellen Desktops verschieben | ⬜ | Windows bietet dafür keine öffentliche Schnittstelle |
| Standard-Audiogerät wechseln, Helligkeit | ⬜ | |

## 0.3 Anwendungen

| Funktion | Stand | Hinweis |
| --- | --- | --- |
| Nova Explorer mit Tabs, geteilter Ansicht und Vorschau | ✅ | |
| Kopieren, Verschieben, Umbenennen, Papierkorb | ✅ | Rückfragen und Fortschritt zeigt Windows |
| Rückgängig | ✅ | für Verschieben, Umbenennen, Kopieren und neue Dateien; Gelöschtes stellst du im Papierkorb wieder her |
| ZIP packen und entpacken | ✅ | |
| Netzlaufwerke, OneDrive, „Öffnen mit“ | 🔵 | in der Testumgebung nicht vorhanden |
| Nova Monitor: Prozesse, Leistung | ✅ | |
| CPU und Ein-/Ausgabe fremder Prozesse, Datenträger, Grafikkarte | 🔵 | Wine liefert dafür keine brauchbaren Werte |
| Autostart anzeigen | ✅ | |
| Speicher und Nutzung je Programm | ✅ | seit 1.0.0-rc2, Zählen ist zuerst ausgeschaltet; Store-Apps erkennt es nicht einzeln |
| Dienste anzeigen | ✅ | |
| Dienste starten und beenden | 🔵 | über die Benutzerkontensteuerung |
| Windows-Einstellungen in Nova Settings | ✅ | öffnet die Seiten von Windows |

## 0.4 Systemverwaltung

| Funktion | Stand | Hinweis |
| --- | --- | --- |
| Änderungsprotokoll mit Zurücknehmen | ✅ | sichert den alten Wert vor jeder Änderung |
| Datenschutz-Schalter | 🔵 | Werte werden richtig geschrieben und zurückgenommen, die Wirkung zeigt erst Windows |
| Autostart ein- und ausschalten | ✅ | nur Einträge des angemeldeten Benutzers |
| NovaOS mit Windows starten | 🔵 | Eintrag geprüft, Start bei der Anmeldung nicht |
| Aufräumen mit Ansicht vor dem Löschen | ✅ | |
| Papierkorb leeren | 🔵 | nur die Größe geprüft |
| Große Dateien finden | ✅ | löscht nichts |
| Energiesparplan und Zeiten | 🔵 | Wine kennt keine Energiesparpläne |

## 0.5 Gaming

| Funktion | Stand | Hinweis |
| --- | --- | --- |
| Spiele von Steam, Epic Games, Xbox und Battle.net erkennen | 🔵 | mit nachgebauten Dateien geprüft, nicht mit echten Installationen |
| Spiele über die Plattform starten | 🔵 | keine Plattform in der Testumgebung |
| Eigene Spiele, Favoriten, Ausblenden | ✅ | |
| Spielzeit und Spielrunden | ✅ | Steam liefert die eigene Spielzeit, sonst misst NovaOS |
| Gaming-Modus mit Automatik und Profilen je Spiel | ✅ | |
| Energiesparplan beim Spielen, Bildschirm anlassen | 🔵 | Ablauf automatisch geprüft, Wirkung erst unter Windows |
| Auslastung von Prozessor, Speicher und Grafik | 🔵 | Grafikwerte fehlen in Wine |
| Bedienung mit Controller | 🔵 | Steuerung geprüft, kein Controller vorhanden |
| Bildrate und Temperatur | – | nicht vorgesehen, bräuchte Eingriffe in Spiele oder eigene Treiber |

Kompatibilität mit Spielen und Anti-Cheat wird erst nach echten Tests genannt.

## 0.6 Softwareverwaltung

| Funktion | Stand | Hinweis |
| --- | --- | --- |
| Oberfläche mit Kategorien, Favoriten, Mehrfachauswahl und Bestätigung | ✅ | mit einer Testquelle geprüft |
| Aufträge nacheinander, Fortschritt, Abbrechen | ✅ | mit einer Testquelle geprüft |
| Anbindung an WinGet: Quellen lesen | 🔵 | gleiche Aufrufe mit der echten WinGet-Bibliothek in Wine geprüft, nicht mit dem Dienst von Windows |
| Suchen, installieren, aktualisieren, entfernen über WinGet | 🔵 | in Wine nicht möglich |
| Signatur installierter Programme | 🔵 | erkannt wird eine fehlende Signatur, eine gültige ist ungeprüft |

## 0.7 Updates und Wiederherstellung

| Funktion | Stand | Hinweis |
| --- | --- | --- |
| Updates suchen, einordnen, Verlauf, ausstehender Neustart | 🔵 | Oberfläche mit einer Testquelle geprüft, die Schnittstelle fehlt in Wine |
| Regeln: Pause, Aufschub, Treiber, Nachfrage, Nutzungszeit | 🔵 | Schreiben und Zurücknehmen geprüft, die Wirkung in Windows nicht |
| Neustart planen | 🔵 | Nachfrage geprüft, der Neustart selbst nicht ausgelöst |
| Neue Versionen von NovaOS suchen | 🔵 | mit Testantworten geprüft; es gibt noch keine veröffentlichte Version |
| Updates direkt in NovaOS installieren | – | nicht vorgesehen, das bleibt in den Windows-Einstellungen |
| Tägliche Sicherungen, Export, Import, Wiederherstellen | ✅ | |
| Änderungsprotokoll, einzeln und ganz zurücknehmen | ✅ | |
| Wiederherstellungspunkt anlegen | 🔵 | in Wine nicht möglich, geprüft ist nur die Fehlermeldung |
| Neustart nach Absturz, Notfallmodus | ✅ | nach dem dritten Absturz bleibt NovaOS aus und Windows allein |
| NovaOS vollständig entfernen | ✅ | ohne Installation löschst du den entpackten Ordner selbst |

## 0.8 Installation

| Funktion | Stand | Hinweis |
| --- | --- | --- |
| Installieren, aktualisieren, reparieren, Bestandteile ändern | ✅ | mit dem fertigen Paket geprüft |
| Rücknahme bei Fehlern und Abbruch | ✅ | |
| Prüfung von Windows-Version, Prozessor, Speicherplatz und Paket | ✅ | |
| Profile und zwölf Bestandteile, auch später umschaltbar | ✅ | alle Dateien werden kopiert, Abgewähltes bleibt ausgeschaltet |
| Vollständige Deinstallation | ✅ | |
| Eintrag unter „Installierte Apps“ | 🔵 | geprüft ist nur der Registry-Eintrag |
| Ersteinrichtung | ✅ | |
| Installation für alle Benutzer | – | nicht vorgesehen, bräuchte dauerhaft mehr Rechte |
| Signierte Programmdateien | ⬜ | braucht ein Zertifikat |

## 0.9 Beta

| Funktion | Stand | Hinweis |
| --- | --- | --- |
| Weniger Last im Leerlauf, etwas schnellerer Start | ✅ | nur in Wine gemessen, Zahlen im Teststand |
| Abfragen ruhen bei gesperrter Sitzung | 🔵 | geprüft mit nachgestellten Meldungen |
| Kontrastdesigns von Windows | 🔵 | Farben geprüft, die Erkennung nicht, weil Wine den Schalter nicht weitergibt |
| Textgröße | ✅ | auch der Wert aus Windows; Dock und Titelzeilen wachsen nicht mit |
| Dock mit der Tastatur | ✅ | |
| Namen für Bildschirmleser | 🔵 | automatische Prüfung aller Bereiche, kein Test mit einem Bildschirmleser |
| Selbstprüfung mit Bericht | ✅ | |
| Kompatibilitätstest unter Windows 11 | ⬜ | braucht einen PC mit Windows 11 |
| Test mit Spielen und Anti-Cheat | ⬜ | keine Aussage zur Kompatibilität |

## 1.0 Stable

| Funktion | Stand | Hinweis |
| --- | --- | --- |
| Korrekturen für den Dauerbetrieb | ✅ | Dauertest mit 200 Durchgängen |
| Handbuch, Testplan, Vorlagen für Meldungen | ✅ | |
| Automatische Prüfung des fertigen Pakets | ✅ | installieren, starten, reparieren, entfernen |
| Dieselbe Prüfung in der Windows-Sandbox | 🔵 | braucht Windows 11 Pro |
| Veröffentlichung über GitHub Actions | 🟡 | baut und prüft das Paket, den Entwurf veröffentlicht der Inhaber |
| Bestandener Test unter Windows 11 | ⬜ | Voraussetzung für 1.0.0 |
| Quellcode öffentlich einsehbar | ✅ | alle Rechte vorbehalten, keine Open-Source-Lizenz |
| Signierte Programmdateien | ⬜ | braucht ein Zertifikat |

## 1.1

| Funktion | Stand | Hinweis |
| --- | --- | --- |
| Leistungsmodus: gewählte Programme schließen und wieder öffnen | ✅ | Store-Apps und Programme mit Administratorrechten lassen sich nicht immer schließen oder öffnen |
| Eigener Schalter für lokale KI | ✅ | nur von Hand, KI-Programme erkennt NovaOS nicht |
| Gewinn beim Spielen und bei lokaler KI messen | ⬜ | braucht einen PC mit Windows 11 und Grafikkarte |
