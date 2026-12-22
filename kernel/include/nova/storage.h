#pragma once
#include <nova/disk.h>
#include <nova/novafs.h>
#include <stdbool.h>

/* Erste Festplatte mit NovaFS suchen und einbinden */
enum novafs_result storage_init(void);

/* Ergebnis der Prüfung beim Einbinden */
const struct novafs_check *storage_check(void);

/* Festplatte des eingebundenen Dateisystems, NULL = keine */
const struct disk *storage_disk(void);
