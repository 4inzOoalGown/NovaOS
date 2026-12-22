#pragma once
#include <nova/disk.h>
#include <stddef.h>

/* ATA-Festplatten an den beiden klassischen IDE-Kanälen */
void ata_init(void);
size_t ata_disk_count(void);
const struct disk *ata_disk_at(size_t index);
