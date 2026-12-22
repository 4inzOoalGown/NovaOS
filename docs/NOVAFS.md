# NovaFS

NovaFS ist das Dateisystem von NovaOS. Der Code steht in `kernel/fs/novafs.c` und läuft unverändert an drei Stellen: im Kernel, in `tools/mkimage` (legt das Dateisystem beim Bauen an) und in `tests/test_novafs.c`.

## Aufbau

Das Dateisystem beginnt bei Sektor 2048 der Festplatte und reicht bis zu ihrem Ende. Es ist in Blöcke zu 4 KiB geteilt, alle Zahlen sind Little Endian.

| Bereich | Inhalt |
| --- | --- |
| Block 0 | Superblock: Kennung `NovaFS`, Version, Größen, Lage der Bereiche, Änderungsvermerk, CRC32 |
| Block-Bitmap | ein Bit pro Block, 1 = belegt |
| Inode-Bitmap | ein Bit pro Inode |
| Inode-Tabelle | 128 Bytes pro Inode, ein Inode auf vier Blöcke |
| Daten | Inhalt der Dateien und Ordner |

**Inode** (`struct inode`): Art, Größe, Zeit der Erstellung und Änderung, 12 direkte Blocknummern, ein einfacher und ein doppelter Zeigerblock, CRC32. Inode 1 ist der Wurzelordner, 0 ist ungültig.

**Ordner** bestehen aus Einträgen zu 64 Bytes: Inode-Nummer (0 = frei), Art, Länge und Name.

| Grenze | Wert |
| --- | --- |
| Name | 57 Bytes in UTF-8, Umlaute zählen doppelt |
| Pfad | 255 Bytes |
| Datei | rund 4 GiB; Lesen und Schreiben geht am Stück, darum begrenzt der Heap (256 MiB) |
| Ordner | 66304 Einträge |

Zeiten sind Sekunden seit 1970 in der Zeit der Echtzeituhr, ohne Zeitzone.

## Schutz vor Datenverlust

Fällt mitten in einer Änderung der Strom aus, bleibt entweder der alte oder der neue Stand übrig. Dafür sorgt die Reihenfolge. Zwischen den Schritten leert der Treiber den Schreibcache der Festplatte.

- **Datei ersetzen:** neuer Inhalt in freie Blöcke, dann der Inode, dann alte Blöcke freigeben
- **Neu anlegen:** Inhalt und Inode, dann der Eintrag im Ordner
- **Löschen:** erst der Eintrag im Ordner, dann die Blöcke

Vor der ersten Änderung setzt NovaFS den Änderungsvermerk im Superblock, `novafs_sync` löscht ihn beim Neustart und Herunterfahren. Ist er beim Einbinden noch gesetzt, geht NovaFS den ganzen Ordnerbaum durch, baut die Bitmaps neu auf und entfernt Einträge, deren Inode beschädigt ist.

Bei einem Lesefehler bricht diese Prüfung ab, ohne etwas zu ändern. Das Dateisystem wird dann nicht eingebunden.

Prüfsummen gibt es für Superblock und Inodes, nicht für den Inhalt der Dateien.

## Welche Festplatten NovaOS beschreibt

Nur solche, auf denen bei Sektor 2048 schon ein gültiger NovaFS-Superblock steht. Der Kernel kann nicht formatieren; das macht allein `mkimage`, und das schreibt nur in normale Dateien. Der Test `test_other_disks` prüft, dass eine fremde Festplatte Byte für Byte gleich bleibt.

## Tests

`tests/test_novafs.c` läuft auf dem Entwicklungsrechner mit einer Festplatte im Arbeitsspeicher:

- zufällige Änderungen im Vergleich mit einem einfachen Modell
- Dateigrößen rund um die Grenzen der Zeigerblöcke, volle Festplatte, tiefe Ordner
- Stromausfall nach jedem geschriebenen Sektor, auch mit verlorenem Schreibcache
- beschädigte Inodes, Zugriffsfehler, fremde Daten
