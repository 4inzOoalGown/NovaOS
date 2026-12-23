# Architektur

## Überblick

```
NovaOS.Desktop   Programm, Desktop, Start und Ende
 ├─ NovaOS.Dock       Dock und Einblendungen
 ├─ NovaOS.Launcher   Startmenü und Suche
 ├─ NovaOS.Overview   Fensterübersicht
 ├─ NovaOS.Explorer   Dateimanager
 ├─ NovaOS.Gaming     Spielebibliothek und Gaming-Modus
 ├─ NovaOS.Store      Softwareverwaltung
 ├─ NovaOS.Update     Windows Update und eigene Versionen
 ├─ NovaOS.Monitor    Prozesse, Leistung, Autostart, Dienste
 ├─ NovaOS.Settings   Einstellungsfenster
 ├─ NovaOS.Installer  NovaOS-Setup.exe, eigenes Programm
 └─ NovaOS.UI         Designsystem, Steuerelemente, gemeinsame Dienste
     └─ NovaOS.Native Windows-Schnittstellen
         └─ NovaOS.Core   Logik ohne Windows und ohne Oberfläche
```

Abhängigkeiten zeigen nur nach unten. `NovaOS.Core` läuft auch unter Linux, deshalb ist die gesamte Logik dort ohne Windows testbar. Weitere Module kommen als eigene Projekte dazu, sobald sie Code enthalten. Leere Projekte gibt es absichtlich nicht.

| Ordner | Inhalt |
| --- | --- |
| `src` | Quellcode |
| `tests/UnitTests` | Tests für `NovaOS.Core` und die Sprachdateien |
| `tests/IntegrationTests` | Tests gegen Windows-Schnittstellen, die ganze Oberfläche und das fertige Programm |
| `assets` | Logo und Hintergründe, eigene Arbeit |
| `scripts` | Bauen, Starten, Bildschirmfotos |

## Entscheidungen

**WPF statt WinUI 3.** Dock und Desktop brauchen rahmenlose Fenster, eigene Fensterstile, Transparenz und genaue Kontrolle über die Reihenfolge der Fenster. Das unterstützt WPF direkt. WPF lässt sich außerdem unter Linux bauen und unter Wine starten, der XAML-Compiler von WinUI 3 braucht Windows. Mica und Acrylic nutzt NovaOS trotzdem, über die dokumentierte DWM-Schnittstelle.

**Kein C++.** Alle nötigen Windows-Funktionen sind aus C# erreichbar. `NovaOS.Native` ist deshalb ein C#-Projekt.

**JSON statt SQLite.** Einstellungen und Startverlauf sind wenige Kilobyte groß. SQLite kommt, sobald ein Modul größere Datenmengen speichert.

**Möglichst keine fremden Pakete.** Im Programm steckt nur `Microsoft.WindowsPackageManager.ComInterop`, die Beschreibung der WinGet-Schnittstelle von Microsoft. Die Tests nutzen xUnit.

**Ordner statt einzelner EXE.** Die Ein-Datei-Variante startet unter Wine nicht und wäre damit ungeprüft.

## Fenster

| Fenster | Eigenschaften |
| --- | --- |
| Desktop | eines je Bildschirm, bleibt über `WM_WINDOWPOSCHANGING` immer ganz unten, liegt über dem Windows-Desktop |
| Dock | immer oben, nimmt keinen Fokus, reserviert Platz als AppBar, geht bei Vollbildprogrammen nach hinten |
| Startmenü | bleibt geladen und wird nur ein- und ausgeblendet |
| Einblendungen | schließen, sobald sie den Fokus verlieren |
| Fenstervorschau | nimmt keinen Fokus, schließt, wenn die Maus sie verlässt; per Klick geöffnet bleibt sie bis zum nächsten Fensterwechsel |
| Übersicht | eines je Bildschirm, schließt nach der Auswahl oder beim Verlust des Fokus |

Offene Fenster anderer Programme liest NovaOS über `EnumWindows` und `SetWinEventHook` im Modus „out of context“. Dabei wird kein Code in andere Prozesse geladen. Prozesse werden nur mit `PROCESS_QUERY_LIMITED_INFORMATION` geöffnet, um den Programmpfad zu lesen. Die Tastenkombinationen laufen über `RegisterHotKey`, es gibt keinen Tastatur-Hook.

### Anordnen

`SnapLayout` in `NovaOS.Core` berechnet die Zielflächen, `WindowActions` setzt sie mit `SetWindowPos` um.

- Windows-Fenster haben unsichtbare Ränder zum Ziehen. Ihre Breite ergibt sich aus dem Unterschied zwischen `GetWindowRect` und `DWMWA_EXTENDED_FRAME_BOUNDS` und wird ausgeglichen.
- Gesetzt wird zweimal, weil ein Wechsel auf einen Bildschirm mit anderer Skalierung die Größe verändert.
- Fenster mit fester Größe kommen in die Mitte der Zielfläche.
- Alles läuft außerhalb des Oberflächen-Threads. Programme, die nicht reagieren, werden übersprungen.
- Fenster von Programmen mit Administratorrechten kann NovaOS ohne diese Rechte nicht bewegen. Windows lehnt das ab, NovaOS zeigt einen Hinweis.

### Live-Bilder

Vorschau und Übersicht nutzen `DwmRegisterThumbnail`. Windows zeichnet das Bild selbst in das Fenster von NovaOS, das fremde Programm bekommt davon nichts mit. `PrintWindow` wäre einfacher, lässt aber das fremde Programm zeichnen. Das kommt für Spiele nicht infrage.

Die Bilder liegen immer über dem übrigen Inhalt, deshalb steht die Schaltfläche zum Schließen daneben. In durchscheinende WPF-Fenster zeichnet Windows sie nicht zuverlässig, darum sind Vorschau und Übersicht ohne Glaseffekt undurchsichtig und eckig. Liefert Windows kein Bild oder ist das Fenster minimiert, erscheinen Symbol und Titel.

### Virtuelle Desktops

Windows hat keine öffentliche Schnittstelle zum Wechseln oder Anlegen virtueller Desktops und erlaubt es nicht, Fenster anderer Programme zu verschieben. NovaOS löst deshalb auf Klick die Tastenkombinationen von Windows aus (`SendInput`), etwa Win+Tab. Undokumentierte Schnittstellen, wie sie andere Werkzeuge nutzen, ändern sich mit Windows-Updates und werden nicht verwendet.

## Leistung

- Die eigenen Bibliotheken und .NET sind vorübersetzt (ReadyToRun). `Microsoft.Windows.SDK.NET.dll` bleibt ausgenommen, sie würde das Paket um 30 MB vergrößern. Desktop und Setup liegen im selben Ordner und müssen deshalb gleich veröffentlicht werden.
- Dock und Desktop erscheinen zuerst. Das Startmenü und die WinRT-Meldung zur Textgröße folgen, sobald die Oberfläche nichts mehr zu tun hat.
- Hintergrundbilder werden in einem eigenen Thread dekodiert und nur neu geladen, wenn sich Bild, Größe oder Modus ändern.
- `StatusService` weckt den Prozessor nur zum Wechsel der Minute und alle zwei Sekunden, mit Sekundenanzeige jede Sekunde. Bei Vollbildprogrammen und gesperrter Sitzung ruht er.

## Barrierefreiheit

- Ist ein Kontrastdesign aktiv, baut `Palette.Contrast` alle Farben aus den fünf Systemfarben. Glas und Hintergrundbild entfallen.
- Die Textgröße vergrößert den Inhalt der Fenster als Ganzes, damit nichts abgeschnitten wird. Passt ein Fenster nicht mehr auf den Bildschirm, wächst es weniger. Das Dock hat eine eigene Größe.
- Den Startwert liest NovaOS aus `HKCU\Software\Microsoft\Accessibility`, weil die dokumentierte Klasse `UISettings` den Start spürbar verlangsamt. Fehlt der Wert, gilt 100 %. Änderungen meldet `UISettings`.
- Das Dock nimmt im Alltag keinen Fokus. Erst die Tastenkombination macht seine Schaltflächen erreichbar, beim Verlassen endet das wieder.
- Listenzeilen liefern ihren vorgelesenen Text über `ToString`.

## Selbstprüfung

`SystemCheck` ruft jede genutzte Windows-Schnittstelle einmal lesend auf, höchstens 20 Sekunden je Punkt. `--check` läuft vor allem anderen und braucht weder Dock noch Desktop. Der Bericht enthält nur Anzahlen, Bildschirmgrößen und Fehlernummern.

## Verwendete Windows-Schnittstellen

- Programme: Ordner `shell:AppsFolder`, ersatzweise das Startmenü-Verzeichnis
- Symbole: `IShellItemImageFactory`, ersatzweise `SHGetFileInfo`
- Dateien: `SHFileOperation`, damit Windows Rechte prüft, nachfragt und den Papierkorb nutzt
- Randplatz: `SHAppBarMessage`
- Sperren der Sitzung: `WTSRegisterSessionNotification`
- Glas: `DwmSetWindowAttribute`
- Lautstärke und Name des Ausgabegeräts: Core Audio
- WLAN und Bluetooth: `Windows.Devices.Radios` und `Windows.Networking.Connectivity`
- Benachrichtigungen: `Windows.UI.Notifications.Management.UserNotificationListener`
- Dateisuche: Suchindex von Windows über `Search.CollatorDSO`
- Nicht selbst änderbare Einstellungen: `ms-settings:`-Seiten von Windows

## Suche

Programme, offene Fenster, Einstellungen und Rechnungen durchsucht `SearchEngine` sofort, Dateien folgen im Hintergrund. In die Abfrage an den Suchindex gelangen nur Buchstaben und Ziffern, damit Eingaben sie nicht verändern können. Gesucht wird im Benutzerprofil und in persönlichen Ordnern, die auf einem anderen Laufwerk liegen. Fehlt der Index, durchsucht NovaOS Desktop, Dokumente, Downloads, Bilder, Musik und Videos selbst, begrenzt auf 50.000 Einträge und fünf Ebenen.

## Benachrichtigungen

Die Anzeige ist ausgeschaltet, bis der Benutzer sie einschaltet. Dann fragt Windows um Erlaubnis. Gelesen wird alle vier Sekunden. Das Änderungsereignis von Windows nutzt NovaOS nicht, weil Entwickler aus Programmen ohne Paket von Fehlern dabei berichten. NovaOS speichert nichts davon. Laut Microsoft braucht die Schnittstelle eine Angabe im Paketmanifest. Ob Windows 11 sie einem Programm ohne Paket trotzdem öffnet, muss der erste Test zeigen. Lehnt Windows ab, sagt NovaOS das an der Glocke und in den Einstellungen.

## Designs

Ein Design besteht aus Modus, Akzentfarbe, Transparenz und Hintergrund. Als `.novadesign` ist es ein ZIP mit `design.json` und höchstens einem Bild. Beim Einlesen gilt:

- Es wird nur ein Bild mit festem Namen gelesen, nie ein Pfad aus dem Paket.
- Größen werden beim Entpacken gezählt, nicht aus den Angaben im Paket übernommen: 64 KB für `design.json`, 40 MB für das Bild.
- Das Bild muss mit der Kennung eines bekannten Bildformats beginnen und wird unter seinem Prüfwert abgelegt.

## Nova Explorer

Kopieren, Verschieben, Umbenennen und Löschen führt Windows aus (`SHFileOperation`), samt Rechteprüfung, Rückfragen und Papierkorb. Das läuft in einem eigenen Thread, damit die Oberfläche bedienbar bleibt.

Rückgängig merkt sich nur Ziele, die durch die Aktion neu entstanden sind. Ersetzte Dateien gehören nicht dazu, denn ihr alter Inhalt ist weg. Neu Entstandenes wandert beim Rückgängigmachen in den Papierkorb und wird nie endgültig gelöscht. Ist der alte Platz inzwischen belegt, bleibt die Datei liegen und NovaOS sagt es.

ZIP-Dateien werden immer in einen neuen Ordner entpackt. Zeigt auch nur ein Eintrag nach außerhalb, wird nichts entpackt. Nach Abbruch oder Fehler bleibt nichts Halbes zurück. Ordnerverknüpfungen werden beim Packen und Suchen nicht verfolgt.

## Nova Monitor

Prozesse werden nur mit `PROCESS_QUERY_LIMITED_INFORMATION` geöffnet und nur, solange das Fenster offen ist. Was Windows nicht freigibt, erscheint als „–“. Datenträger und Grafik kommen aus den Leistungsindikatoren (PDH).

Die Seite „Nutzung“ zählt alle fünf Sekunden das Programm des vorderen Fensters (`GetForegroundWindow`, Pausen über `GetLastInputInfo`), aber nur, wenn der Benutzer es einschaltet. `usage.json` enthält Programmname, Tag und Sekunden. Die Startliste von Windows (`UserAssist`) wäre sofort gefüllt, ist aber nicht dokumentiert, deshalb liest NovaOS sie nicht. Der Speicher ist der nicht geteilte Teil (`PrivateWorkingSetSize`), auf älteren Windows-Versionen der gesamte Arbeitssatz. „Schließen“ schickt zuerst den Fenstern den Befehl dazu und fragt nach, bevor es einen Prozess beendet. Windows-Teile, Dienste und geschützte Prozesse sind ausgenommen. Bei Store-Apps gehört das vordere Fenster einem Windows-Prozess, ihre Zeit wird daher nicht einzeln gezählt.

Der Leistungsmodus (`BoostService`) folgt dem `GamingService`, der auch den Energiesparplan wechselt. Welche Art gilt, entscheidet nur `GamingService.Kind`: Ein laufendes Spiel geht vor lokaler KI, danach gilt wieder der Schalter. Programme merkt er sich über den Pfad, Versionsnummern darin zählen nicht, weil Programme wie Discord mit jedem Update den Ordner wechseln. Ein Programm mit offenem Fenster wird nie hart beendet, denn dort wartet vielleicht die Frage nach dem Speichern. Die Liste der geschlossenen Programme steht nur im Arbeitsspeicher, damit nach einem Absturz oder Neustart nichts ungefragt startet. Als frei geworden zählt der Speicher der geschlossenen Programme. Der Vergleich des ganzen PCs steht daneben, ist aber ungenau, weil ein startendes Spiel gleichzeitig Speicher belegt.

NovaOS schaltet sich dabei selbst auf sparsames Rechnen (`SetProcessInformation`, `ProcessPowerThrottling`). Den eigenen Arbeitssatz auszulagern sähe nur in der Anzeige besser aus, deshalb macht es das nicht.

Dienste startet und beendet `sc.exe` über die Benutzerkontensteuerung. Prozesse und Dienste für Systemkern, Anmeldung, Defender, Firewall, Windows Update und BitLocker sind gesperrt.

## Änderungen an Windows

Jede Änderung läuft über `WindowsChanges`. Der alte Wert steht in `changes.json`, bevor der neue geschrieben wird. Lässt sich die Datei nicht schreiben, ändert NovaOS nichts. Beim Zurücknehmen gilt: Hat inzwischen jemand anderes den Wert geändert, bleibt er stehen.

NovaOS schreibt fast alles in den Bereich des angemeldeten Benutzers (`HKCU`) und braucht dafür keine Administratorrechte. Die einzige Ausnahme sind die Regeln für Windows Update, siehe [Nova Update](#nova-update). Richtlinien meidet es sonst, denn mit ihnen zeigt Windows „Einige Einstellungen werden von Ihrer Organisation verwaltet“. Die Datenschutz-Werte beschreibt Microsoft in [Manage connections from Windows operating system components to Microsoft services](https://learn.microsoft.com/windows/privacy/manage-connections-from-windows-operating-system-components-to-microsoft-services). Die Diagnosedaten selbst lassen sich nur über Windows oder Richtlinien einstellen, deshalb öffnet NovaOS dafür die Seite von Windows.

Ausgeschaltete Autostart-Einträge nimmt NovaOS aus dem Autostart und bewahrt sie in `startup.json` und im Ordner `startup` auf. Windows selbst merkt sich den Schalter aus dem Task-Manager in einem undokumentierten Format, das NovaOS weder liest noch schreibt.

Mehrere Werte lassen sich gebündelt schreiben. Bricht das ab, etwa weil die Rechteabfrage abgelehnt wird, liest NovaOS jeden Wert nach und behält nur die Einträge, die wirklich gelten.

`changes.json` enthält, was gerade geändert ist. `journal.json` ist der Verlauf mit den letzten 300 Änderungen und Rücknahmen.

Die Energieeinstellungen nutzen die Power-Funktionen von Windows (`powrprof.dll`).

## Nova Gaming Hub

Installierte Spiele liest NovaOS aus lokalen Dateien der Plattformen: Steam aus `libraryfolders.vdf` und den Manifesten, Epic Games aus dessen Manifesten, Xbox aus `MicrosoftGame.config`, Battle.net aus der Liste installierter Programme. Diese Dateien kann jedes Programm verändern. Deshalb prüft NovaOS Kennungen und Pfade, bevor daraus eine Startadresse wird, und lädt Bilder nur aus dem Ordner des Spiels oder von Steam. Gestartet wird immer über die Plattform, damit deren Schutz und Anti-Cheat wie gewohnt laufen.

Laufende Spiele erkennt NovaOS nur am Programmpfad. Dafür reicht `PROCESS_QUERY_LIMITED_INFORMATION`, wie im Task-Manager. Es gibt kein Overlay, keine geänderten Prioritäten und keinen Zugriff auf Speicher oder Fenster des Spiels. Bildrate und Temperatur fehlen deshalb bewusst.

Den alten Energiesparplan sichert der Gaming-Modus in `gaming.json`, bevor er ihn wechselt. Nach einem Absturz stellt der nächste Start ihn wieder her. Hast du den Plan inzwischen selbst geändert, bleibt deine Wahl. Zeiten im Standby zählen nicht als Spielzeit.

„Nicht stören“ schaltet NovaOS nicht um, weil Windows dafür keine dokumentierte Schnittstelle hat. Es öffnet die passende Seite von Windows.

## Nova Store

NovaOS spricht mit WinGet über dessen COM-Schnittstelle, nicht über die Textausgabe von `winget.exe`. Die Textausgabe ist übersetzt und gekürzt, die Schnittstelle liefert echte Fortschrittswerte, Herausgeber und Fehlercodes. Die Installation läuft im Dienst von WinGet, die Rechteabfrage kommt von Windows.

Die Pakete von Microsoft setzen das Windows-SDK 26100 beim Bauen voraus. NovaOS selbst läuft weiter ab Build 19041.

- WinGet vergleicht jede Datei mit der hinterlegten Prüfsumme. NovaOS schaltet diese Prüfung nie ab.
- Quellen mit eigenen Bedingungen, etwa der Microsoft Store, bleiben aus, bis der Benutzer zustimmt. Gemerkt wird ein Fingerabdruck des Wortlauts, bei neuen Bedingungen fragt NovaOS erneut. Sind die Bedingungen nicht abrufbar, bleibt die Quelle aus.
- Fällt eine Quelle aus, arbeiten die übrigen weiter, und NovaOS nennt die ausgefallene.
- Teile von Windows und gemeinsame Laufzeiten stehen auf einer Sperrliste und lassen sich nicht entfernen.
- Links aus Paketquellen öffnet NovaOS nur, wenn es Webadressen sind.
- Aufträge laufen nacheinander, weil der Windows Installer nur eine Installation zugleich zulässt.
- Die Signatur prüft NovaOS erst am installierten Programm. Vorher müsste es jede Datei doppelt herunterladen.
- Die Kategorien sind eine feste Liste im Quellcode, weil WinGet keine Kategorien kennt. Bilder lädt NovaOS nicht nach.

## Nova Update

NovaOS liest Windows Update über den Windows Update Agent (`Microsoft.Update.Session`). Suchen, Verlauf und Neustartstatus gehen ohne Administratorrechte. Installiert wird in den Windows-Einstellungen: Dort greifen Neustartlogik, Fehlerbehandlung und Rücknahme von Windows, eine zweite Installationslogik daneben wäre nur eine Fehlerquelle.

Die Regeln sind Richtlinien unter `HKLM\SOFTWARE\Policies\Microsoft\Windows\WindowsUpdate`, beschrieben in [Configure Windows Update client policies](https://learn.microsoft.com/windows/deployment/update/waas-configure-wufb) und [Manage device restarts after updates](https://learn.microsoft.com/windows/deployment/update/waas-restart). Für die Pause nennt Microsoft an einer Stelle ein Datum und an einer anderen eine Zahl. NovaOS schreibt das Datum, wie es die Richtlinienreferenz beschreibt.

- Alle Änderungen einer Wahl gehen mit einem Aufruf von `NovaOS.exe --policies=…` über die Benutzerkontensteuerung. Der Prozess mit Rechten kennt nur eine feste Liste von Namen und Bereichen, schreibt keine Dateien und endet sofort.
- `NoAutoUpdate`, der Schalter zum Abschalten von Windows Update, steht nicht auf dieser Liste.
- Regeln fremder Herkunft zeigt NovaOS an und ändert sie nur auf Klick. Beim Zurücknehmen kommen sie wieder.
- Der geplante Neustart ist kein Auftrag an Windows, sondern läuft in NovaOS. Er erzwingt nichts: Programme mit ungespeicherten Daten können ihn aufhalten.

Ein Wiederherstellungspunkt entsteht über die WMI-Klasse `SystemRestore`. Windows legt höchstens einen in 24 Stunden an und meldet trotzdem Erfolg. NovaOS vergleicht deshalb die laufenden Nummern vorher und nachher und sagt, wenn keiner dazukam. Den Wert, der diese Grenze aufhebt, ändert es nicht.

## Nova Installer

`NovaOS-Setup.exe` liegt im selben Paket wie `NovaOS.exe` und nutzt dieselben Bibliotheken. Installiert wird nach `%LOCALAPPDATA%\Programs\NovaOS`, eingetragen unter `HKCU\…\Uninstall\NovaOS`. Beides braucht keine Administratorrechte. MSI und MSIX wurden verworfen: MSI bringt für einen reinen Benutzerordner keinen Vorteil, MSIX verlangt eine Signatur und würde Registry-Zugriffe umleiten.

- `NovaOS.files.json` führt jede Datei mit Größe und SHA-256. Das Bauskript erzeugt sie. Pfade außerhalb des Programmordners machen die Liste ungültig.
- Neue Dateien kommen zuerst nach `.setup` im Zielordner und werden dort geprüft. Erst dann tauscht das Setup sie durch Umbenennen aus. Die alten Dateien bleiben liegen, bis auch Verknüpfungen, Registry und Einstellungen geschrieben sind. Bis dahin lässt sich alles zurücknehmen.
- Eine Reparatur ist dieselbe Installation: Kopiert wird nur, was nicht zur Prüfsumme passt.
- Abgewählte Bestandteile werden mitkopiert und nur ausgeschaltet. Sie machen wenige MB von etwa 160 MB aus, und das Einschalten braucht später kein Setup. Der Schalter steht in `settings.json`, `NovaModules` fragt ihn ab.
- Einstellungen und Wiederherstellung gehören immer dazu, sonst gäbe es keinen Weg zurück. Desktop, Dock oder Startmenü muss an bleiben.
- Vor dem Entfernen stellt `NovaOS.exe --undo` Windows zurück. Gelingt das nicht, fragt das Setup nach und behält auf jeden Fall die Daten mit den alten Werten.
- Windows löscht laufende Programme nicht. Zum Entfernen startet das Setup deshalb aus einer Kopie im Temp-Ordner, die sich nach dem Schließen über einen kurzen `cmd`-Aufruf selbst löscht.

## Aufräumen

Suchen und Löschen sind getrennt. Vor dem Löschen prüft NovaOS jede Datei erneut: Sie muss im erlaubten Ordner liegen, darf über keine Verknüpfung erreicht werden und muss älter als 24 Stunden sein. Dabei zählt auch das Erstelldatum, weil entpackte Dateien oft ein altes Änderungsdatum tragen. Laufwerke, das Benutzerprofil, persönliche Ordner und alles darüber sind als Ziel gesperrt. Alte Windows-Updates räumt nur Windows selbst auf.

## Widgets

Der Platz eines Widgets wird als Abstand vom rechten und oberen Rand gespeichert. So bleibt er bei einer anderen Auflösung sinnvoll. Symbole meiden die Zellen unter Widgets, ihre eigenen Plätze bleiben gespeichert.

## Daten

Alles liegt in `%LOCALAPPDATA%\NovaOS`. Die Umgebungsvariable `NOVAOS_DATA` legt einen anderen Ordner fest.

| Datei | Inhalt |
| --- | --- |
| `settings.json` | Einstellungen, dazu `.bak` mit dem vorigen Stand |
| `history.json` | zuletzt gestartete Programme, abschaltbar |
| `changes.json`, `journal.json` | geänderte Windows-Werte mit Original, Verlauf |
| `startup.json`, `startup` | ausgeschaltete Autostart-Einträge |
| `games.json`, `gaming.json`, `store.json` | Spiele und Spielzeit, Gaming-Modus, Favoriten im Store |
| `backups` | die letzten 15 Sicherungen der Einstellungen |
| `session.json` | Zähler für Abstürze und reservierter Randplatz |
| `logs/novaos.log` | Protokoll, höchstens 1 MB plus eine ältere Datei |
| `logs/check.txt` | Bericht von `--check=quiet` |
| `designs` | eigene Designs und ihre Bilder |

Geschrieben wird zuerst in eine temporäre Datei, dann wird ausgetauscht. Ist `settings.json` beschädigt, lädt NovaOS die Sicherung und hebt die beschädigte Datei als `.damaged` auf. Ungültige Werte werden auf erlaubte zurückgesetzt.

## Verhalten bei Fehlern

- Ein Fehler in der Oberfläche wird protokolliert, nach fünf Fehlern innerhalb von fünf Minuten beendet sich NovaOS.
- Der Explorer läuft immer weiter, darunter liegt also stets ein nutzbares Windows.
- Nach einem Absturz startet NovaOS sich selbst neu. Der neue Prozess wartet, bis der alte beendet ist. Bei Hängern und Abstürzen außerhalb von .NET bietet Windows den Neustart an (`RegisterApplicationRestart`).
- Nach zwei Abstürzen in Folge startet der Notfallmodus ohne Desktop, Glas und Animationen. Stürzt auch er ab, bleibt NovaOS aus und zeigt, wo das Protokoll liegt. Nach zehn Minuten ohne Absturz beginnt die Zählung neu, sonst führten auch weit auseinander liegende Stromausfälle in den Notfallmodus.
- Bleibt nach einem Absturz reservierter Randplatz zurück, gibt ihn der nächste Start frei.
- Die Zwischenablage kann ein anderes Programm sperren. Jeder Zugriff läuft über `NovaClipboard`, das den Fehler abfängt und meldet.
- Lassen sich Einstellungen nicht speichern, versucht NovaOS es nach 30 Sekunden erneut.

## Was aus dem alten NovaOS bleibt

Bootloader, Kernel, Treiber, NovaFS und Terminal sprechen direkt mit der Hardware und lassen sich in einer Windows-Anwendung nicht verwenden. Kein Code wurde übernommen. Weitergeführt werden der Name, das Farbschema, deutsche Texte und Dokumentation sowie die Arbeitsweise mit automatischen Tests für jede Funktion. Der alte Stand liegt im Branch `legacy/novaos-core`.
