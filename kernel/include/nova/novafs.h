#pragma once
#include <nova/disk.h>
#include <stdbool.h>
#include <stddef.h>
#include <stdint.h>

/* NovaFS, Aufbau siehe docs/NOVAFS.md
 * Läuft im Kernel, in tools/mkimage und in tests/test_novafs.c
 * Alle Pfade sind absolut */

#define NOVAFS_FIRST_SECTOR 2048u   /* Lage auf der NovaOS-Festplatte */
#define NOVAFS_NAME_SIZE    58      /* Bytes inklusive Nullzeichen */
#define NOVAFS_PATH_SIZE    256

enum novafs_result {
    NOVAFS_OK,
    NOVAFS_NOT_MOUNTED,
    NOVAFS_NOT_FORMATTED,
    NOVAFS_NOT_FOUND,
    NOVAFS_EXISTS,
    NOVAFS_NOT_DIRECTORY,
    NOVAFS_IS_DIRECTORY,
    NOVAFS_BAD_NAME,
    NOVAFS_NO_SPACE,
    NOVAFS_NO_MEMORY,
    NOVAFS_IO_ERROR,
    NOVAFS_DAMAGED,
};

enum novafs_type { NOVAFS_FILE = 1, NOVAFS_DIRECTORY = 2 };

struct novafs_entry {
    char name[NOVAFS_NAME_SIZE];
    enum novafs_type type;
    uint64_t size;
    uint64_t modified;      /* Sekunden seit 1970 */
};

struct novafs_usage {
    uint64_t total, available;      /* Bytes */
    uint32_t inodes, inodes_available;
};

struct novafs_check {
    bool performed;         /* war nicht sauber beendet */
    uint32_t removed;       /* unlesbare Einträge */
};

enum novafs_result novafs_format(const struct disk *disk, uint64_t first_sector);
enum novafs_result novafs_mount(const struct disk *disk, uint64_t first_sector,
                                struct novafs_check *check);
bool novafs_mounted(void);

/* Als sauber beendet markieren, vor Neustart und Ausschalten */
enum novafs_result novafs_sync(void);

enum novafs_result novafs_stat(const char *path, struct novafs_entry *entry);

/* Ordnerinhalt und Dateiinhalt werden mit malloc angelegt */
enum novafs_result novafs_list(const char *path, struct novafs_entry **entries, size_t *count);
enum novafs_result novafs_read(const char *path, void **data, size_t *size);

/* Datei anlegen oder ersetzen; nach einem Absturz gilt der alte oder der neue Inhalt */
enum novafs_result novafs_write(const char *path, const void *data, size_t size);

/* Leere Datei anlegen oder Änderungszeit setzen */
enum novafs_result novafs_touch(const char *path);
enum novafs_result novafs_make_directory(const char *path);

/* Löscht Dateien und Ordner samt Inhalt */
enum novafs_result novafs_remove(const char *path);

void novafs_get_usage(struct novafs_usage *usage);
const char *novafs_error_text(enum novafs_result result);

/* Stellt die Umgebung bereit: Sekunden seit 1970 */
uint64_t novafs_time(void);
