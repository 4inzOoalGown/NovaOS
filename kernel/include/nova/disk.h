#pragma once
#include <stdbool.h>
#include <stdint.h>

#define SECTOR_SIZE 512u

struct disk {
    char model[41];
    uint64_t sectors;
    void *driver;       /* Daten des Treibers */
};

bool disk_read(const struct disk *disk, uint64_t sector, uint32_t count, void *data);
bool disk_write(const struct disk *disk, uint64_t sector, uint32_t count, const void *data);

/* Schreibcache des Laufwerks leeren */
bool disk_flush(const struct disk *disk);
