/* Baut das bootfähige Festplattenabbild (läuft auf dem Entwicklungsrechner)
 * Aufruf: mkimage <image> <MiB> <stage1> <stage2> <kernel> [Datei ...]
 * Gibt es das Abbild schon, bleibt sein NovaFS mit allen Dateien erhalten */
#include <nova/novafs.h>
#include <stdint.h>
#include <stdio.h>
#include <stdlib.h>
#include <string.h>
#include <sys/stat.h>
#include <time.h>

#define SECTOR        SECTOR_SIZE
#define KERNEL_MAGIC  0x4B564F4E
#define RESERVED_AREA NOVAFS_FIRST_SECTOR

static uint8_t *image;

static void die(const char *message, const char *path)
{
    fprintf(stderr, "mkimage: %s: %s\n", path, message);
    exit(1);
}

static uint8_t *read_file(const char *path, size_t *size)
{
    FILE *file = fopen(path, "rb");
    if (!file)
        die("nicht lesbar", path);
    fseek(file, 0, SEEK_END);
    long length = ftell(file);
    rewind(file);
    if (length < 0)
        die("Größe nicht lesbar", path);
    uint8_t *data = calloc(1, (size_t)length + 1);
    if (!data || fread(data, 1, (size_t)length, file) != (size_t)length)
        die("Lesefehler", path);
    fclose(file);
    *size = (size_t)length;
    return data;
}

static uint32_t get_u32(const uint8_t *p)
{
    return (uint32_t)p[0] | (uint32_t)p[1] << 8 | (uint32_t)p[2] << 16 | (uint32_t)p[3] << 24;
}

static void put_u32(uint8_t *p, uint32_t value)
{
    for (int i = 0; i < 4; i++)
        p[i] = (uint8_t)(value >> i * 8);
}

/* Umgebung für NovaFS: das Abbild im Arbeitsspeicher */

bool disk_read(const struct disk *disk, uint64_t sector, uint32_t count, void *data)
{
    if (sector + count > disk->sectors)
        return false;
    memcpy(data, image + sector * SECTOR, (size_t)count * SECTOR);
    return true;
}

bool disk_write(const struct disk *disk, uint64_t sector, uint32_t count, const void *data)
{
    if (sector + count > disk->sectors)
        return false;
    memcpy(image + sector * SECTOR, data, (size_t)count * SECTOR);
    return true;
}

bool disk_flush(const struct disk *disk)
{
    (void)disk;
    return true;
}

/* Ortszeit, wie sie auch die Echtzeituhr liefert */
uint64_t novafs_time(void)
{
    time_t now = time(NULL);
    struct tm local = *localtime(&now);
    return (uint64_t)(now + local.tm_gmtoff);
}

static void check(enum novafs_result result, const char *path)
{
    if (result != NOVAFS_OK)
        die(novafs_error_text(result), path);
}

/* Neues Dateisystem mit den mitgelieferten Dateien */
static void create_filesystem(const struct disk *disk, char **files, int count)
{
    struct novafs_check state;
    check(novafs_format(disk, NOVAFS_FIRST_SECTOR), "NovaFS");
    check(novafs_mount(disk, NOVAFS_FIRST_SECTOR, &state), "NovaFS");
    for (int i = 0; i < count; i++) {
        size_t size;
        uint8_t *data = read_file(files[i], &size);
        const char *slash = strrchr(files[i], '/');
        char path[NOVAFS_PATH_SIZE];
        snprintf(path, sizeof(path), "/%s", slash ? slash + 1 : files[i]);
        check(novafs_write(path, data, size), files[i]);
        free(data);
    }
    check(novafs_sync(), "NovaFS");
}

/* Dateisystem aus dem vorhandenen Abbild übernehmen; bricht ab, statt Dateien zu verlieren */
static bool keep_filesystem(const char *path, const struct disk *disk, size_t image_size)
{
    struct stat info;
    if (stat(path, &info) != 0)
        return false;
    size_t size;
    uint8_t *old = read_file(path, &size);
    uint8_t *new_image = image;
    struct disk old_disk = { "Altes Abbild", size / SECTOR, NULL };
    struct novafs_check state;

    /* Kopie einbinden, Prüfen und Reparieren bleibt dem Kernel überlassen */
    image = malloc(size + 1);
    if (!image)
        die("zu wenig Speicher", path);
    memcpy(image, old, size);
    enum novafs_result result = novafs_mount(&old_disk, NOVAFS_FIRST_SECTOR, &state);
    free(image);
    image = new_image;
    if (result == NOVAFS_NOT_FORMATTED) {
        free(old);
        return false;
    }
    if (result != NOVAFS_OK)
        die("NovaFS ist beschädigt, Abbild bleibt unverändert (\"make clean\" verwirft es)", path);
    if (size != image_size || old_disk.sectors != disk->sectors)
        die("andere Größe, Abbild bleibt unverändert (\"make clean\" verwirft es)", path);
    size_t offset = (size_t)RESERVED_AREA * SECTOR;
    memcpy(image + offset, old + offset, image_size - offset);
    free(old);
    return true;
}

int main(int argc, char **argv)
{
    if (argc < 6) {
        fprintf(stderr, "Aufruf: mkimage <image> <MiB> <stage1> <stage2> <kernel> [Datei ...]\n");
        return 1;
    }
    const char *output = argv[1];
    size_t image_size = (size_t)strtoul(argv[2], NULL, 10) * 1024 * 1024;
    if (image_size <= RESERVED_AREA * SECTOR)
        die("Abbild ist zu klein", output);

    /* Niemals auf echte Laufwerke schreiben */
    struct stat info;
    if (stat(output, &info) == 0 && !S_ISREG(info.st_mode))
        die("Ziel ist keine normale Datei", output);

    size_t stage1_size, stage2_size, kernel_size;
    uint8_t *stage1 = read_file(argv[3], &stage1_size);
    uint8_t *stage2 = read_file(argv[4], &stage2_size);
    uint8_t *kernel = read_file(argv[5], &kernel_size);

    if (stage1_size != SECTOR || stage1[510] != 0x55 || stage1[511] != 0xAA)
        die("kein gültiger Bootsektor", argv[3]);
    if (stage2_size != STAGE2_SECTORS * SECTOR)
        die("falsche Größe", argv[4]);
    if (kernel_size < 16 || get_u32(kernel) != KERNEL_MAGIC)
        die("kein NovaOS-Kernel", argv[5]);
    if (get_u32(kernel + 8) != kernel_size || kernel_size % 4)
        die("Größe stimmt nicht mit dem Header überein", argv[5]);
    if (KERNEL_LBA * SECTOR + kernel_size > RESERVED_AREA * SECTOR)
        die("Kernel ist zu groß", argv[5]);

    put_u32(kernel + 4, 0);
    uint32_t sum = 0;
    for (size_t i = 0; i < kernel_size; i += 4)
        sum += get_u32(kernel + i);
    put_u32(kernel + 4, 0 - sum);

    image = calloc(1, image_size);
    if (!image)
        die("zu wenig Speicher", output);
    const struct disk disk = { "Abbild", image_size / SECTOR, NULL };
    bool kept = keep_filesystem(output, &disk, image_size);
    if (!kept)
        create_filesystem(&disk, argv + 6, argc - 6);
    memcpy(image, stage1, stage1_size);
    memcpy(image + SECTOR, stage2, stage2_size);
    memcpy(image + KERNEL_LBA * SECTOR, kernel, kernel_size);

    /* Erst vollständig schreiben, dann ersetzen */
    char temporary[4096];
    snprintf(temporary, sizeof(temporary), "%s.neu", output);
    FILE *file = fopen(temporary, "wb");
    if (!file || fwrite(image, 1, image_size, file) != image_size || fclose(file) != 0
        || rename(temporary, output) != 0)
        die("Schreibfehler", output);

    printf("%s: %zu MiB, Kernel %zu KiB, NovaFS %s\n", output, image_size >> 20,
           (kernel_size + 1023) / 1024, kept ? "übernommen" : "neu angelegt");
    return 0;
}
