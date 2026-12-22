# NovaOS 1.0.0-rc1 ausprobieren

NovaOS läuft als normales Programm neben Windows. Du kannst es installieren oder ohne Installation direkt aus dem entpackten Ordner starten.

**Diese Version wurde noch nicht unter Windows 11 getestet.** Speichere offene Arbeiten, bevor du sie zum ersten Mal startest.

## Voraussetzungen

- Windows 11, 64 Bit
- etwa 270 MB freier Speicherplatz, belegt werden 164 MB
- .NET ist enthalten und muss nicht installiert werden

## Installieren oder starten

1. ZIP-Datei mit Rechtsklick → „Alle extrahieren“ entpacken, zum Beispiel nach `Dokumente\NovaOS`.
2. `NovaOS-Setup.exe` doppelklicken und den Schritten folgen. Bevor sich etwas ändert, zeigt das Setup eine Vorschau. Ohne Installation: stattdessen `NovaOS.exe` doppelklicken.
3. Zeigt Windows „Der Computer wurde durch Windows geschützt“, liegt das an der fehlenden Signatur. „Weitere Informationen“ → „Trotzdem ausführen“ startet NovaOS. Tu das nur, wenn die Datei direkt aus diesem Projekt stammt.

Die Prüfsumme der ZIP-Datei lässt sich mit der mitgelieferten `.sha256`-Datei vergleichen:

```powershell
Get-FileHash .\NovaOS-1.0.0-rc1-win-x64.zip
```

Nach der Installation kannst du den entpackten Ordner löschen. NovaOS steht im Startmenü von Windows.

## Aktualisieren, reparieren, ändern

Das Setup aus dem neuen oder demselben Paket noch einmal starten. Es beendet NovaOS, ersetzt fehlende, beschädigte und veraltete Dateien und behält deine Einstellungen. Bestandteile schaltest du auch ohne Setup um: Einstellungen → Bestandteile.

Für Skripte: `NovaOS-Setup.exe --install --quiet`, dazu bei Bedarf `--profile=full`, `desktop` oder `gaming`, `--folder=…`, `--autostart` und `--desktop-link`. Der Rückgabewert 0 heißt gelungen.

## Bedienen

Ausführlich im [Handbuch](https://github.com/4inzOoalGown/NovaOS/blob/feature/windows-desktop/docs/HANDBUCH.md).

| Aktion | Weg |
| --- | --- |
| Startmenü | Stern im Dock oder Strg+Alt+Leertaste |
| Dateien, Programme und Fenster suchen oder rechnen | Startmenü öffnen und tippen |
| Einstellungen | Reglersymbol im Startmenü oder Rechtsklick auf den Desktop → „Anpassen“ |
| Programm anheften | Rechtsklick auf das Programm |
| Weiteres Fenster | Mittlere Maustaste auf das Symbol im Dock |
| Ordner im Startmenü | Ein angeheftetes Programm auf ein anderes ziehen |
| Alle Fenster sehen | Schaltfläche neben dem Stern oder Strg+Alt+W |
| Dock ohne Maus | Strg+Alt+D, dann Pfeiltasten, Eingabe zum Öffnen, Menütaste für das Menü, Esc zurück |
| Größere Schrift | Einstellungen → Darstellung → Textgröße |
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
| `NovaOS.exe --check` | Selbstprüfung: zeigt, welche Windows-Funktionen antworten. Läuft auch, wenn NovaOS sonst nicht startet. `--check=quiet` schreibt nur `logs\check.txt` in den Datenordner |
| `NovaOS.exe --undo` | nimmt alle Änderungen an Windows zurück, ohne NovaOS zu öffnen. NovaOS muss dafür beendet sein |
| `NovaOS.exe --no-glass` | nur ohne Glaseffekte, zum Beispiel bei schwarzen Flächen |
| `NovaOS.exe --reset` | Startet mit Standardeinstellungen, die alten bleiben als `settings.json.reset` erhalten |

Nach einem Absturz startet NovaOS von selbst neu, nach dem zweiten in Folge im Notfallmodus. Läuft es zehn Minuten ohne Absturz, zählen frühere nicht mehr. Stürzt auch der ab, bleibt NovaOS aus. Das Protokoll liegt in `%LOCALAPPDATA%\NovaOS\logs\novaos.log`. Es bleibt auf dem PC, kann aber Namen von Dateien und Programmen enthalten.

Für eine Fehlermeldung hilft der Bericht der Selbstprüfung. Er enthält Windows-Version, Bildschirmgrößen und Ergebnisse, aber keine Namen, Konten oder Dateien. NovaOS sendet ihn nirgendwohin.

## Entfernen

Installiert: Windows-Einstellungen → Apps → Installierte Apps → NovaOS → Deinstallieren. Derselbe Weg liegt in NovaOS unter Einstellungen → Sicherung und Rückkehr → „NovaOS entfernen“. Das Setup stellt alle geänderten Windows-Werte zurück und löscht Programm, Verknüpfungen und Autostart. Ob auch deine NovaOS-Daten verschwinden, entscheidest du.

Ohne Installation: In NovaOS unter Sicherung und Rückkehr „NovaOS entfernen“ wählen, danach den entpackten Ordner löschen.

Startet NovaOS nicht mehr, stellt `NovaOS.exe --undo` Windows zurück. Lösche `%LOCALAPPDATA%\NovaOS` nie vorher, dort liegen die alten Windows-Werte.

Programme aus dem Nova Store und Wiederherstellungspunkte bleiben erhalten. Das Protokoll des Setups liegt unter `%TEMP%\NovaOS-Setup.log`. Weitere Spuren legt NovaOS nicht an.
