# NovaOS 0.7.0-alpha ausprobieren

NovaOS wird nicht installiert. Es ist ein Ordner mit einem Programm, das neben Windows läuft.

**Diese Version wurde noch nicht unter Windows 11 getestet.** Speichere offene Arbeiten, bevor du sie zum ersten Mal startest.

## Voraussetzungen

- Windows 11, 64 Bit
- etwa 160 MB Speicherplatz
- .NET ist enthalten und muss nicht installiert werden

## Starten

1. ZIP-Datei mit Rechtsklick → „Alle extrahieren“ entpacken, zum Beispiel nach `Dokumente\NovaOS`.
2. `NovaOS.exe` im entpackten Ordner doppelklicken.
3. Zeigt Windows „Der Computer wurde durch Windows geschützt“, liegt das an der fehlenden Signatur. „Weitere Informationen“ → „Trotzdem ausführen“ startet NovaOS. Tu das nur, wenn die Datei direkt aus diesem Projekt stammt.

Die Prüfsumme der ZIP-Datei lässt sich mit der mitgelieferten `.sha256`-Datei vergleichen:

```powershell
Get-FileHash .\NovaOS-0.7.0-alpha-win-x64.zip
```

Eine ältere Version vorher beenden. Der neue Ordner kann danebenliegen, die Einstellungen werden übernommen.

## Bedienen

| Aktion | Weg |
| --- | --- |
| Startmenü | Stern im Dock oder Strg+Alt+Leertaste |
| Dateien, Programme und Fenster suchen oder rechnen | Startmenü öffnen und tippen |
| Einstellungen | Reglersymbol im Startmenü oder Rechtsklick auf den Desktop → „Anpassen“ |
| Programm anheften | Rechtsklick auf das Programm |
| Weiteres Fenster | Mittlere Maustaste auf das Symbol im Dock |
| Ordner im Startmenü | Ein angeheftetes Programm auf ein anderes ziehen |
| Alle Fenster sehen | Schaltfläche neben dem Stern oder Strg+Alt+W |
| Fenster anordnen | Rechtsklick auf das Symbol im Dock oder auf die Vorschau → „Anordnen“ |
| Desktop anzeigen | Schmale Schaltfläche am Ende des Docks, zweiter Klick holt die Fenster zurück |
| WLAN, Bluetooth, Lautstärke, virtuelle Desktops | Klick auf die Symbole neben der Uhr |
| Benachrichtigungen | Einstellungen → Benachrichtigungen → einschalten, dann die Glocke im Dock |
| Programme installieren | Rechtsklick auf das Dock → „Nova Store“ |
| Windows Update ansehen und regeln | Rechtsklick auf das Dock → „Nova Update“ |
| Sicherungen und Änderungen an Windows | Einstellungen → Sicherung und Rückkehr |
| Spiele | Rechtsklick auf das Dock → „Nova Gaming Hub“ |
| Datenschutz, Energie, Aufräumen | Einstellungen von NovaOS öffnen |
| Dateimanager | Ordner auf dem Desktop öffnen oder im Startmenü „Nova Explorer“ tippen |
| Prozesse und Leistung | Rechtsklick auf das Dock → „Nova Monitor“ |
| Design wechseln | Einstellungen → Darstellung |
| Widgets | Einstellungen → Desktop, verschieben mit der Maus |

Die Windows-Taskleiste bleibt sichtbar, das Dock liegt darüber. Mehr Platz gibt es, wenn du sie in Windows ausblendest: Einstellungen → Personalisierung → Taskleiste → Verhalten der Taskleiste → „Taskleiste automatisch ausblenden“. NovaOS ändert das nicht selbst.

## Beenden

- Rechtsklick auf Dock oder Desktop → „NovaOS beenden“
- oder im Startmenü über das Ein/Aus-Symbol
- oder im Task-Manager den Prozess „NovaOS“ beenden

Der Windows-Desktop liegt immer darunter und ist sofort wieder da. Wurde NovaOS über den Task-Manager beendet, kann am Bildschirmrand ein freier Streifen bleiben. Er verschwindet beim nächsten Start von NovaOS oder nach einem Neustart des Explorers.

## Wenn etwas nicht stimmt

Im Ordner von NovaOS in die Adresszeile `cmd` eingeben, dann:

| Befehl | Wirkung |
| --- | --- |
| `NovaOS.exe --exit` | beendet eine laufende Instanz |
| `NovaOS.exe --safe` | Notfallmodus: ohne Desktop, Glaseffekte und Animationen |
| `NovaOS.exe --undo` | nimmt alle Änderungen an Windows zurück, ohne NovaOS zu öffnen. NovaOS muss dafür beendet sein |
| `NovaOS.exe --no-glass` | nur ohne Glaseffekte, zum Beispiel bei schwarzen Flächen |
| `NovaOS.exe --reset` | Startet mit Standardeinstellungen, die alten bleiben als `settings.json.reset` erhalten |

Nach einem Absturz startet NovaOS von selbst neu, nach dem zweiten in Folge im Notfallmodus. Stürzt auch der ab, bleibt NovaOS aus. Das Protokoll liegt in `%LOCALAPPDATA%\NovaOS\logs\novaos.log`. Es bleibt auf dem PC, kann aber Namen von Dateien und Programmen enthalten.

## Entfernen

1. Einstellungen → Sicherung und Rückkehr → „NovaOS entfernen“. NovaOS stellt alle geänderten Windows-Werte zurück, trägt sich aus dem Autostart aus und beendet sich. Es fragt, ob deine NovaOS-Daten gelöscht werden sollen.
2. Den entpackten Ordner löschen.

Startet NovaOS nicht mehr, geht dasselbe mit `NovaOS.exe --undo`. Danach den entpackten Ordner und `%LOCALAPPDATA%\NovaOS` löschen. Lösche `%LOCALAPPDATA%\NovaOS` nie vorher, dort liegen die alten Windows-Werte.

Programme aus dem Nova Store und Wiederherstellungspunkte bleiben erhalten. Weitere Spuren legt NovaOS nicht an.
