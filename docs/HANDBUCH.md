# Handbuch

NovaOS legt eine eigene Oberfläche über Windows 11. Windows selbst bleibt darunter vollständig erhalten. Installieren, Starten und Entfernen beschreibt [INSTALLATION.md](INSTALLATION.md).

- [Tastenkombinationen](#tastenkombinationen)
- [Desktop](#desktop)
- [Dock](#dock)
- [Startmenü und Suche](#startmenü-und-suche)
- [Fenster](#fenster)
- [Nova Explorer](#nova-explorer)
- [Nova Monitor](#nova-monitor)
- [Nova Store](#nova-store)
- [Nova Update](#nova-update)
- [Nova Gaming Hub](#nova-gaming-hub)
- [Darstellung und Designs](#darstellung-und-designs)
- [Barrierefreiheit](#barrierefreiheit)
- [Datenschutz, Energie, Aufräumen](#datenschutz-energie-aufräumen)
- [Sicherung und Rückkehr](#sicherung-und-rückkehr)
- [Bestandteile](#bestandteile)
- [Häufige Fragen](#häufige-fragen)

## Tastenkombinationen

| Tasten | Wirkung |
| --- | --- |
| Strg+Alt+Leertaste | Startmenü öffnen und schließen |
| Strg+Alt+W | Übersicht aller offenen Fenster |
| Strg+Alt+D | Dock mit der Tastatur bedienen |
| Pfeiltasten, Eingabe, Esc | in Dock, Startmenü und Übersicht auswählen, öffnen, zurück |

Die ersten drei lassen sich unter Einstellungen → Startmenü und Einstellungen → Fenster ändern oder abschalten. Meldet NovaOS eine Kombination als belegt, benutzt sie schon ein anderes Programm. Alle Tastenkombinationen von Windows funktionieren weiter.

## Desktop

Der Desktop zeigt die Dateien aus deinem echten Desktop-Ordner. Was du hier verschiebst, umbenennst oder löschst, ändert sich auch in Windows. Gelöschtes landet im Papierkorb.

- **Anordnen:** Rechtsklick → „Automatisch anordnen“ ausschalten, dann lassen sich Symbole frei verschieben.
- **Widgets:** Uhr, Systemstatus, Kalender, Netzwerk und Notizen schaltest du unter Einstellungen → Desktop ein. Mit der Maus ziehst du sie an ihren Platz.
- **Hintergrund:** Er gilt nur für NovaOS. Bei mehreren Bildschirmen kann jeder einen eigenen haben: Rechtsklick auf den Desktop.

Tasten: Eingabe öffnet, F2 benennt um, Entf löscht, F5 aktualisiert, Strg+C, Strg+X und Strg+V wie gewohnt.

## Dock

Links liegen Startmenü und Übersicht, in der Mitte deine Programme, rechts Schnellzugriff und Uhr.

- **Anheften und lösen:** Rechtsklick auf ein Programm. Angeheftete lassen sich durch Ziehen sortieren.
- **Vorschau:** Ruht die Maus auf einem Programm, zeigt NovaOS dessen Fenster.
- **Weiteres Fenster:** Klick mit der mittleren Maustaste.
- **Schnellzugriff:** Klick auf die Symbole neben der Uhr. Dort liegen WLAN, Bluetooth, Lautstärke, dunkler Modus und virtuelle Desktops. Das Mausrad über den Symbolen ändert die Lautstärke.
- **Desktop anzeigen:** schmale Schaltfläche ganz am Ende.
- **Benachrichtigungen:** Einstellungen → Benachrichtigungen. Windows muss einmal zustimmen, danach erscheint eine Glocke. Ob Windows das einem Programm wie NovaOS erlaubt, ist noch nicht getestet.

Position, Größe, Ausrichtung und automatisches Ausblenden stehen unter Einstellungen → Dock. „Platz freihalten“ sorgt dafür, dass maximierte Fenster am Dock enden. Bei Vollbildprogrammen verschwindet das Dock.

Die Windows-Taskleiste blendet NovaOS nicht selbst aus. Das geht in Windows unter Einstellungen → Personalisierung → Taskleiste → Verhalten der Taskleiste.

## Startmenü und Suche

Öffnen und lostippen genügt. Gefunden werden Programme, Dateien, offene Fenster und Einstellungen von NovaOS und Windows. Rechenaufgaben wie `12*(3+4)` löst die Suche sofort, Eingabe kopiert das Ergebnis.

- **Ordner:** ein angeheftetes Programm auf ein anderes ziehen.
- **Kategorien:** unter „Alle Apps“, Rechtsklick auf ein Programm → „Kategorien“.
- **Zuletzt verwendet:** merkt sich nur auf diesem PC, was du über NovaOS startest. Abschalten und löschen unter Einstellungen → Startmenü.

Dateien sucht NovaOS über den Suchindex von Windows. Fehlt er, durchsucht es deine persönlichen Ordner selbst, das dauert etwas länger.

## Fenster

Rechtsklick auf ein Programm im Dock → „Anordnen“ legt das Fenster in eine Hälfte, ein Viertel oder ein Drittel oder auf einen anderen Bildschirm. Rechtsklick auf eine freie Stelle im Dock ordnet alle Fenster nebeneinander an. In der Übersicht schließt Entf das gewählte Fenster.

Fenster von Programmen mit Administratorrechten kann NovaOS nicht bewegen, das verhindert Windows. Fenster zwischen virtuellen Desktops zu verschieben erlaubt Windows anderen Programmen ebenfalls nicht.

## Nova Explorer

| Tasten | Wirkung |
| --- | --- |
| Strg+T, Strg+W, Strg+Tab | Tab öffnen, schließen, wechseln |
| Alt+Links, Alt+Rechts, Alt+Oben | zurück, vorwärts, übergeordneter Ordner |
| Strg+L | Pfad eintippen |
| Strg+F | filtern, Eingabe sucht auch in Unterordnern |
| Strg+Umschalt+N | neuer Ordner |
| Strg+Z | letzte Dateiaktion rückgängig |

Geteilte Ansicht, Vorschau und Kacheln schaltest du oben rechts um. ZIP-Dateien packst und entpackst du über Rechtsklick. Ordner fügst du auf demselben Weg zur Seitenleiste hinzu.

Rückgängig machen lassen sich Verschieben, Kopieren, Umbenennen, neue Ordner und ZIP-Aktionen, solange das Fenster offen ist. Gelöschtes holst du aus dem Papierkorb zurück.

## Nova Monitor

Zeigt Prozesse, Verläufe für Prozessor, Speicher, Datenträger, Netzwerk und Grafik, Autostart-Einträge und Dienste. Prozesse, die Windows braucht, beendet NovaOS nicht. Dienste zu starten oder zu beenden braucht Administratorrechte, Windows fragt dann nach. Sicherheitsdienste sind gesperrt.

Ausgeschaltete Autostart-Einträge merkt sich NovaOS und stellt sie auf Wunsch wieder her.

**Nutzung:** fasst alle Prozesse eines Programms zusammen und zeigt, wie viel Speicher es braucht und ob es von selbst startet. Schaltest du „Nutzung mitzählen“ ein, merkt sich NovaOS 30 Tage lang, welches Programm wie lange vorn war. Gespeichert werden nur Programmname und Zeit, nur auf diesem PC. Nach fünf Minuten ohne Eingabe zählt NovaOS nicht weiter.

Nach drei Tagen erscheint „Prüfen: nicht benutzt“ bei Programmen, die von selbst starten und in den letzten sieben Tagen nie vorn waren. Das ist ein Hinweis, kein Urteil: Treiber, Virenschutz und Programme für Maus oder Tastatur haben oft kein Fenster und werden trotzdem gebraucht. Apps aus dem Microsoft Store erkennt die Zählung nicht einzeln.

**Leistungsmodus:** macht Arbeitsspeicher frei, solange du spielst oder ein KI-Programm auf deinem PC rechnen lässt. Kreuze für „Spielen“ und „KI“ getrennt an, was NovaOS dann schließen soll. Am Anfang ist nichts angekreuzt.

- „Zum Spielen“ ist derselbe Schalter wie der Gaming-Modus und geht auch von selbst an, wenn du ein Spiel startest.
- „Für lokale KI“ schaltest du von Hand ein. Der PC geht dann nicht in den Standby. KI im Browser wird dadurch nicht schneller.
- Programme werden geschlossen wie mit dem X. Fragt eines nach dem Speichern, bleibt es offen. Programme ohne Fenster laufen weiter, außer du erlaubst das harte Beenden.
- Nach dem Ausschalten öffnet NovaOS die Programme wieder. Tabs und Dateien stellt das Programm selbst wieder her, wenn es das kann. Stelle deinen Browser dafür so ein, dass er beim Start die letzte Sitzung öffnet. Bei mehreren Browserfenstern kommt je nach Browser nur das zuletzt geschlossene zurück.

Windows-Teile, Dienste und Spiele aus deiner Bibliothek schließt der Leistungsmodus nie. Mehr Bilder pro Sekunde bringt er vor allem dann, wenn vorher der Speicher knapp war.

## Nova Store

Der Store benutzt WinGet von Microsoft. Mehrere Programme lassen sich ankreuzen und nacheinander installieren, aktualisieren oder entfernen. Vorher siehst du immer eine Liste mit den Bedingungen der Hersteller. WinGet prüft jede Datei gegen eine Prüfsumme.

Antwortet WinGet nicht, fehlt meist der App-Installer von Microsoft. NovaOS bietet dann an, ihn im Microsoft Store zu öffnen.

## Nova Update

Zeigt Updates von Windows, getrennt nach Sicherheit, Treibern und optionalen Updates. Installiert werden sie weiter in den Windows-Einstellungen.

Unter „Regeln“ kannst du Updates pausieren, aufschieben, Treiber ausnehmen und eine Nutzungszeit festlegen. Windows fragt dafür einmal nach Administratorrechten. Ganz abschalten lässt sich Windows Update nicht, denn ohne Sicherheitsupdates wäre dein PC angreifbar.

## Nova Gaming Hub

Findet Spiele von Steam, Epic Games, Xbox und Battle.net. Andere fügst du selbst hinzu, am besten über die EXE-Datei, sonst lässt sich die Spielzeit nicht messen.

Der Gaming-Modus wechselt den Energiesparplan, lässt den Bildschirm an und hält Benachrichtigungen in NovaOS an. Programme schließt er nur, wenn du sie im [Leistungsmodus](#nova-monitor) ausgewählt hast. Danach stellt er alles zurück. Jedes Spiel kann ein eigenes Profil haben.

NovaOS greift nicht in Spiele ein: kein Overlay, keine Änderung an Prozessen, kein Lesen von Spielspeicher. **Mit Spielen und Anti-Cheat wurde es noch nicht getestet.** Wer sichergehen will, beendet NovaOS vor dem Spielen.

## Darstellung und Designs

Ein Klick auf ein Design ändert Modus, Akzentfarbe, Transparenz und Hintergrund auf einmal. Darunter stellst du alles einzeln ein. „Aktuelles Design speichern“ legt dein eigenes an, exportiert als `.novadesign` lässt es sich weitergeben. Fremde Design-Dateien können nur Farben, Transparenz und ein Bild ändern.

## Barrierefreiheit

- **Textgröße:** wie in Windows oder von 100 bis 150 %. Das Dock hat unter Einstellungen → Dock eine eigene Größe.
- **Kontrastdesigns:** NovaOS übernimmt die Farben von Windows und zeigt dann kein Hintergrundbild.
- **Tastatur:** Startmenü, Dock, Übersicht und alle Fenster lassen sich ohne Maus bedienen.
- **Bildschirmleser:** Alle Bedienelemente haben Namen. Ein Test mit Narrator oder NVDA steht noch aus.
- **Animationen:** Sind sie in Windows abgeschaltet, bleiben sie auch in NovaOS aus.

## Datenschutz, Energie, Aufräumen

**Datenschutz:** acht Schalter für dokumentierte Windows-Einstellungen, zum Beispiel die Werbe-ID. Sie gelten nur für deinen Benutzer und lassen sich einzeln zurücknehmen. „Keine Online-Spracherkennung“ schaltet auch das Diktieren mit Win+H ab.

**Energie:** Energiesparplan und Zeiten für Bildschirm und Standby.

**Aufräumen:** NovaOS sucht zuerst und zeigt, was es findet. Gelöscht wird nur, was du auswählst und bestätigst, dann aber endgültig. Bei „Große Dateien“ löscht NovaOS nichts selbst.

## Sicherung und Rückkehr

- **Sicherungen:** NovaOS sichert seine Einstellungen einmal am Tag und vor jedem Import oder Zurücksetzen. Die letzten 15 bleiben erhalten.
- **Änderungsprotokoll:** Hier steht alles, was NovaOS an Windows geändert hat. Jeden Eintrag kannst du einzeln zurücknehmen, oder alle auf einmal.
- **Wiederherstellungspunkt:** legt einen Punkt in Windows an, wenn der Computerschutz eingeschaltet ist.
- **Notfallmodus:** Nach zwei Abstürzen kurz hintereinander startet NovaOS ohne Desktop, Glas und Animationen. Stürzt es dann noch einmal ab, bleibt es aus.

## Bestandteile

Unter Einstellungen → Bestandteile schaltest du ab, was du nicht brauchst. Desktop, Dock oder Startmenü muss eingeschaltet bleiben. Das spart keinen Speicherplatz auf dem Datenträger.

## Häufige Fragen

**Ist NovaOS ein eigenes Betriebssystem?** Nein. Es ist eine Oberfläche für Windows 11. Kernel, Treiber und Sicherheit kommen von Windows.

**Verändert es mein Windows?** Nur, was du anklickst, und jede dieser Änderungen lässt sich zurücknehmen. Systemdateien bleiben unberührt.

**Sendet es Daten?** Nein. NovaOS verbindet sich nur mit GitHub, wenn du nach einer neuen Version suchst, und WinGet lädt Programme, wenn du den Store benutzt.

**Warum sehe ich zwei Leisten?** Die Windows-Taskleiste bleibt eingeschaltet, bis du sie in Windows ausblendest.

**Etwas ist schwarz oder flackert.** Mit `NovaOS.exe --no-glass` ohne Glaseffekte starten. Hilft das, melde es bitte mit dem Bericht der Selbstprüfung.

**NovaOS startet nicht.** `NovaOS.exe --check` prüft die Windows-Funktionen einzeln, `NovaOS.exe --reset` startet mit Standardeinstellungen. Beides steht in [INSTALLATION.md](INSTALLATION.md#wenn-etwas-nicht-stimmt).
