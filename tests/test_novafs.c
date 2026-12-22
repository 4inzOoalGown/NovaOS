/* Tests für NovaFS auf dem Entwicklungsrechner, mit Stromausfall an jeder Stelle */
#include "../kernel/fs/novafs.c"
#include "../kernel/fs/path.c"
#include <stdio.h>

static int checks, failures;

#define CHECK(condition) \
    do { \
        checks++; \
        if (!(condition)) { \
            failures++; \
            printf("FEHLER Zeile %d: %s\n", __LINE__, #condition); \
        } \
    } while (0)

/* Festplatte im Arbeitsspeicher, zeichnet Schreibzugriffe auf */
#define DISK_SECTORS 40960u

struct write_record {
    uint32_t sector;
    uint8_t data[SECTOR_SIZE];
};

static uint8_t storage[DISK_SECTORS * SECTOR_SIZE];
static struct disk disk = { "Test", DISK_SECTORS, NULL };
static struct write_record *records;
static size_t record_count, record_capacity;
static size_t *flushes, flush_count, flush_capacity;
static bool recording, disk_broken;
static uint32_t lowest_write = UINT32_MAX;
static uint64_t now = 1000;

uint64_t novafs_time(void)
{
    return now++;
}

bool disk_read(const struct disk *d, uint64_t sector, uint32_t count, void *data)
{
    if (disk_broken || sector + count > d->sectors)
        return false;
    memcpy(data, storage + sector * SECTOR_SIZE, count * SECTOR_SIZE);
    return true;
}

bool disk_write(const struct disk *d, uint64_t sector, uint32_t count, const void *data)
{
    if (disk_broken || sector + count > d->sectors)
        return false;
    if (sector < lowest_write)
        lowest_write = (uint32_t)sector;
    for (uint32_t i = 0; recording && i < count; i++) {
        if (record_count == record_capacity) {
            record_capacity = record_capacity * 2 + 1024;
            records = realloc(records, record_capacity * sizeof(*records));
        }
        records[record_count].sector = (uint32_t)sector + i;
        memcpy(records[record_count++].data, (const uint8_t *)data + i * SECTOR_SIZE, SECTOR_SIZE);
    }
    memcpy(storage + sector * SECTOR_SIZE, data, count * SECTOR_SIZE);
    return true;
}

bool disk_flush(const struct disk *d)
{
    (void)d;
    if (recording) {
        if (flush_count == flush_capacity) {
            flush_capacity = flush_capacity * 2 + 1024;
            flushes = realloc(flushes, flush_capacity * sizeof(*flushes));
        }
        flushes[flush_count++] = record_count;
    }
    return !disk_broken;
}

static uint32_t random_state = 7;

static uint32_t next_random(uint32_t limit)
{
    random_state = random_state * 1664525u + 1013904223u;
    return (random_state >> 12) % limit;
}

static void fill(uint8_t *data, size_t size, uint32_t seed)
{
    for (size_t i = 0; i < size; i++)
        data[i] = (uint8_t)(seed + i * 7 + i / 251);
}

static bool file_is(const char *path, const void *expected, size_t size)
{
    void *data = NULL;
    size_t actual = 0;
    bool same = novafs_read(path, &data, &actual) == NOVAFS_OK && actual == size
        && memcmp(data, expected, size) == 0;
    free(data);
    return same;
}

static size_t entry_count(const char *path)
{
    struct novafs_entry *entries = NULL;
    size_t count = 0;
    if (novafs_list(path, &entries, &count) != NOVAFS_OK)
        return SIZE_MAX;
    free(entries);
    return count;
}

/* Belegung auf der Festplatte stimmt mit dem Ordnerbaum überein */
static bool bitmaps_exact(void)
{
    size_t block_bytes = blocks_for(volume.blocks.count, BITS_PER_BLOCK) * BLOCK_SIZE;
    size_t inode_bytes = blocks_for(volume.inodes.count, BITS_PER_BLOCK) * BLOCK_SIZE;
    uint8_t *blocks = malloc(block_bytes), *inodes = malloc(inode_bytes);
    memcpy(blocks, volume.blocks.bits, block_bytes);
    memcpy(inodes, volume.inodes.bits, inode_bytes);
    uint32_t blocks_free = volume.blocks.available, inodes_free = volume.inodes.available;

    memset(volume.blocks.bits, 0, block_bytes);
    memset(volume.inodes.bits, 0, inode_bytes);
    uint32_t removed = 0;
    volume.blocks.available = volume.blocks.count;
    volume.inodes.available = volume.inodes.count;
    reserve_fixed();
    bool same = check_inode(ROOT_INODE, NOVAFS_DIRECTORY, 0, &removed) == NOVAFS_OK && !removed
        && memcmp(blocks, volume.blocks.bits, block_bytes) == 0
        && memcmp(inodes, volume.inodes.bits, inode_bytes) == 0
        && volume.blocks.available == blocks_free && volume.inodes.available == inodes_free;
    free(blocks);
    free(inodes);
    return same;
}

static void format_and_mount(uint64_t sectors)
{
    struct novafs_check check;
    disk.sectors = sectors;
    memset(storage, 0xEE, sizeof(storage));
    lowest_write = UINT32_MAX;
    CHECK(novafs_format(&disk, NOVAFS_FIRST_SECTOR) == NOVAFS_OK);
    CHECK(novafs_mount(&disk, NOVAFS_FIRST_SECTOR, &check) == NOVAFS_OK);
    CHECK(novafs_mounted() && !check.performed && lowest_write == NOVAFS_FIRST_SECTOR);
}

static void test_paths(void)
{
    static const char *const cases[][3] = {
        { "/", "", "/" }, { "/", "a", "/a" }, { "/a/b", "..", "/a" }, { "/a/b", "../../..", "/" },
        { "/a", "/x//y/./z/", "/x/y/z" }, { "/a", "./b/../c", "/a/c" }, { "/a", "...", "/a/..." },
        { "/", ".versteckt", "/.versteckt" }, { "/a", "/", "/" },
    };
    char out[NOVAFS_PATH_SIZE];
    for (size_t i = 0; i < sizeof(cases) / sizeof(cases[0]); i++)
        CHECK(path_resolve(cases[i][0], cases[i][1], out, sizeof(out))
              && strcmp(out, cases[i][2]) == 0);
    char small[6];
    CHECK(path_resolve("/", "abcd", small, sizeof(small)) && strcmp(small, "/abcd") == 0);
    CHECK(!path_resolve("/", "abcde", small, sizeof(small)));
    CHECK(strcmp(path_name("/a/b.txt"), "b.txt") == 0 && strcmp(path_name("/"), "") == 0);
}

static void test_basics(void)
{
    struct novafs_entry entry;
    struct novafs_check check;
    void *data;
    size_t size;

    CHECK(novafs_stat("/", &entry) == NOVAFS_NOT_MOUNTED);
    format_and_mount(DISK_SECTORS);
    CHECK(entry_count("/") == 0);
    CHECK(novafs_make_directory("/ordner") == NOVAFS_OK);
    CHECK(novafs_make_directory("/ordner") == NOVAFS_EXISTS);
    CHECK(novafs_make_directory("/") == NOVAFS_EXISTS);
    CHECK(novafs_make_directory("/fehlt/x") == NOVAFS_NOT_FOUND);
    CHECK(novafs_write("/ordner/Grüße.txt", "Hallo", 5) == NOVAFS_OK);
    CHECK(file_is("/ordner/Grüße.txt", "Hallo", 5));
    CHECK(novafs_write("/ordner/Grüße.txt", "Neu", 3) == NOVAFS_OK && file_is("/ordner/Grüße.txt", "Neu", 3));
    CHECK(novafs_write("/ordner", "x", 1) == NOVAFS_IS_DIRECTORY);
    CHECK(novafs_write("/ordner/Grüße.txt/x", "x", 1) == NOVAFS_NOT_DIRECTORY);
    CHECK(novafs_read("/ordner", &data, &size) == NOVAFS_IS_DIRECTORY);
    CHECK(novafs_read("/nichts", &data, &size) == NOVAFS_NOT_FOUND);
    CHECK(novafs_list("/ordner/Grüße.txt", &(struct novafs_entry *){ NULL }, &size) == NOVAFS_NOT_DIRECTORY);
    CHECK(novafs_touch("/leer") == NOVAFS_OK && file_is("/leer", "", 0));
    CHECK(novafs_stat("/leer", &entry) == NOVAFS_OK && entry.type == NOVAFS_FILE && entry.size == 0);
    uint64_t before = entry.modified;
    CHECK(novafs_touch("/leer") == NOVAFS_OK && novafs_stat("/leer", &entry) == NOVAFS_OK
          && entry.modified > before);

    CHECK(novafs_touch("/a\nb") == NOVAFS_BAD_NAME);
    char name[80] = "/";
    memset(name + 1, 'n', NOVAFS_NAME_SIZE - 1);
    CHECK(novafs_touch(name) == NOVAFS_OK && novafs_stat(name, &entry) == NOVAFS_OK
          && strcmp(entry.name, name + 1) == 0);
    name[NOVAFS_NAME_SIZE] = 'n';
    CHECK(novafs_touch(name) == NOVAFS_BAD_NAME);

    CHECK(bitmaps_exact());
    CHECK(novafs_sync() == NOVAFS_OK);
    CHECK(novafs_mount(&disk, NOVAFS_FIRST_SECTOR, &check) == NOVAFS_OK && !check.performed);
    CHECK(file_is("/ordner/Grüße.txt", "Neu", 3) && entry_count("/") == 3);
    CHECK(novafs_remove("/") == NOVAFS_BAD_NAME && novafs_remove("/fehlt") == NOVAFS_NOT_FOUND);
    CHECK(novafs_remove("/ordner") == NOVAFS_OK && novafs_stat("/ordner", &entry) == NOVAFS_NOT_FOUND);
    CHECK(bitmaps_exact());
}

/* Dateigrößen rund um die Grenzen der Zeigerblöcke */
static void test_sizes(void)
{
    static uint8_t content[1100 * BLOCK_SIZE];
    static const size_t sizes[] = {
        1, BLOCK_SIZE - 1, BLOCK_SIZE, BLOCK_SIZE + 1, 12 * BLOCK_SIZE, 12 * BLOCK_SIZE + 1,
        (12 + 1024) * BLOCK_SIZE, (12 + 1024) * BLOCK_SIZE + 1, 1100 * BLOCK_SIZE - 5,
    };
    struct novafs_usage empty, usage;
    format_and_mount(DISK_SECTORS);
    CHECK(novafs_touch("/datei") == NOVAFS_OK);
    novafs_get_usage(&empty);
    for (size_t i = 0; i < sizeof(sizes) / sizeof(sizes[0]); i++) {
        fill(content, sizes[i], (uint32_t)i);
        CHECK(novafs_write("/datei", content, sizes[i]) == NOVAFS_OK);
        CHECK(file_is("/datei", content, sizes[i]) && bitmaps_exact());
    }
    CHECK(novafs_write("/datei", "", 0) == NOVAFS_OK);
    novafs_get_usage(&usage);
    CHECK(usage.available == empty.available);

    /* Große Datei über die doppelte Indirektion hinaus: mehrere mittlere Blöcke */
    size_t huge = (size_t)2100 * BLOCK_SIZE + 17;
    uint8_t *large = malloc(huge);
    fill(large, huge, 99);
    CHECK(novafs_write("/datei", large, huge) == NOVAFS_OK && file_is("/datei", large, huge));
    CHECK(bitmaps_exact() && novafs_remove("/datei") == NOVAFS_OK && bitmaps_exact());
    free(large);
}

static void test_full_disk(void)
{
    static uint8_t content[64 * BLOCK_SIZE];
    char path[32];
    struct novafs_usage empty, usage;

    /* Festplatte voll: alter Inhalt bleibt */
    format_and_mount(NOVAFS_FIRST_SECTOR + 128 * SECTORS_PER_BLOCK);
    novafs_get_usage(&empty);
    CHECK(novafs_write("/a", "alt", 3) == NOVAFS_OK);
    int count = 0;
    enum novafs_result result;
    do {
        snprintf(path, sizeof(path), "/f%d", count++);
        result = novafs_write(path, content, 10 * BLOCK_SIZE);
    } while (result == NOVAFS_OK);
    CHECK(result == NOVAFS_NO_SPACE && count > 5 && entry_count("/") == (size_t)count);
    CHECK(novafs_write("/a", content, sizeof(content)) == NOVAFS_NO_SPACE && file_is("/a", "alt", 3));
    CHECK(bitmaps_exact());
    for (int i = 0; i < count - 1; i++) {
        snprintf(path, sizeof(path), "/f%d", i);
        CHECK(novafs_remove(path) == NOVAFS_OK);
    }
    CHECK(novafs_remove("/a") == NOVAFS_OK && bitmaps_exact());
    novafs_get_usage(&usage);
    CHECK(usage.available == empty.available - BLOCK_SIZE);     /* Block des Wurzelordners */

    /* Alle Inodes verbraucht */
    for (count = 0; (result = (snprintf(path, sizeof(path), "/i%d", count), novafs_touch(path)))
             == NOVAFS_OK; count++)
        ;
    CHECK(result == NOVAFS_NO_SPACE && (size_t)count == entry_count("/") && bitmaps_exact());

    /* Ordner mit Zeigerblock */
    format_and_mount(DISK_SECTORS);
    CHECK(novafs_make_directory("/viele") == NOVAFS_OK);
    for (int i = 0; i < 900; i++) {
        snprintf(path, sizeof(path), "/viele/%d", i);
        if (novafs_touch(path) != NOVAFS_OK)
            CHECK(!"touch");
    }
    CHECK(entry_count("/viele") == 900 && bitmaps_exact());
    CHECK(novafs_remove("/viele/450") == NOVAFS_OK && novafs_touch("/viele/neu") == NOVAFS_OK);
    CHECK(entry_count("/viele") == 900 && novafs_remove("/viele") == NOVAFS_OK && bitmaps_exact());

    /* Tiefster möglicher Baum */
    char deep[NOVAFS_PATH_SIZE + 4] = "";
    int depth = 0;
    for (; strcat(deep, "/d"), novafs_make_directory(deep) == NOVAFS_OK; depth++)
        ;
    CHECK(depth == NOVAFS_PATH_SIZE / 2 - 1 && bitmaps_exact());
    CHECK(novafs_remove("/d") == NOVAFS_OK && entry_count("/") == 0 && bitmaps_exact());
}

/* Zufällige Änderungen, verglichen mit einem einfachen Modell */
#define MODEL_FILES 24

struct model {
    bool exists[MODEL_FILES];
    uint32_t seed[MODEL_FILES];
    size_t size[MODEL_FILES];
};

static void model_path(int index, char *path, size_t size)
{
    if (index < 8)
        snprintf(path, size, "/datei%d", index);
    else
        snprintf(path, size, "/o%d/datei%d", index % 2, index);
}

static bool model_matches(const struct model *model, int skip)
{
    static uint8_t expected[80000];
    char path[32];
    size_t count = 0;
    for (int i = 0; i < MODEL_FILES; i++) {
        struct novafs_entry entry;
        model_path(i, path, sizeof(path));
        count += model->exists[i] && i != skip;
        if (i == skip) {
            count += novafs_stat(path, &entry) == NOVAFS_OK;
            continue;
        }
        fill(expected, model->size[i], model->seed[i]);
        if (model->exists[i] ? !file_is(path, expected, model->size[i])
                             : novafs_stat(path, &entry) != NOVAFS_NOT_FOUND)
            return false;
    }
    return entry_count("/") + entry_count("/o0") + entry_count("/o1") == count + 2;
}

/* Eine Änderung in Modell und Dateisystem; liefert die betroffene Datei */
static int random_step(struct model *model, size_t max_size)
{
    static uint8_t content[80000];
    char path[32];
    int i = (int)next_random(MODEL_FILES);
    model_path(i, path, sizeof(path));
    if (model->exists[i] && next_random(3) == 0) {
        CHECK(novafs_remove(path) == NOVAFS_OK);
        model->exists[i] = false;
        model->size[i] = 0;
    } else {
        model->exists[i] = true;
        model->seed[i] = next_random(100000);
        model->size[i] = next_random(4) ? next_random(6000) : next_random((uint32_t)max_size);
        fill(content, model->size[i], model->seed[i]);
        CHECK(novafs_write(path, content, model->size[i]) == NOVAFS_OK);
    }
    return i;
}

static void test_random(void)
{
    struct model model = { 0 };
    struct novafs_check check;
    format_and_mount(DISK_SECTORS);
    CHECK(novafs_make_directory("/o0") == NOVAFS_OK && novafs_make_directory("/o1") == NOVAFS_OK);
    for (int step = 0; step < 3000; step++) {
        random_step(&model, 80000);
        if (step % 100)
            continue;
        CHECK(model_matches(&model, -1) && bitmaps_exact());
        CHECK(novafs_sync() == NOVAFS_OK);
        CHECK(novafs_mount(&disk, NOVAFS_FIRST_SECTOR, &check) == NOVAFS_OK && !check.performed);
    }
}

/* Stromausfall nach jedem Sektor; Schreibzugriffe seit dem letzten Flush gehen teils verloren */
static void test_power_loss(void)
{
    enum { STEPS = 60, SMALL_SECTORS = NOVAFS_FIRST_SECTOR + 256 * SECTORS_PER_BLOCK };
    static uint8_t base[SMALL_SECTORS * SECTOR_SIZE], image[SMALL_SECTORS * SECTOR_SIZE];
    static struct model before[STEPS + 1];
    static size_t step_end[STEPS];
    static int touched[STEPS];

    format_and_mount(SMALL_SECTORS);
    CHECK(novafs_make_directory("/o0") == NOVAFS_OK && novafs_make_directory("/o1") == NOVAFS_OK);
    for (int i = 0; i < 10; i++)
        random_step(&before[0], 30000);
    CHECK(novafs_sync() == NOVAFS_OK);
    memcpy(base, storage, sizeof(base));

    recording = true;
    for (int step = 0; step < STEPS; step++) {
        before[step + 1] = before[step];
        touched[step] = random_step(&before[step + 1], 60000);
        step_end[step] = record_count;
    }
    recording = false;

    bool mounted = true, consistent = true, nothing_removed = true, checked = true;
    size_t next_flush = 0, applied = 0;
    int step = 0, points = 0;
    memcpy(image, base, sizeof(image));
    for (size_t cut = 0; cut <= record_count; cut++) {
        while (next_flush < flush_count && flushes[next_flush] <= cut)
            next_flush++;
        size_t durable = next_flush ? flushes[next_flush - 1] : 0;
        for (; applied < durable; applied++)
            memcpy(image + records[applied].sector * SECTOR_SIZE, records[applied].data, SECTOR_SIZE);
        while (step < STEPS && cut >= step_end[step])
            step++;

        for (int variant = 0; variant < 2; variant++) {
            memcpy(storage, image, sizeof(image));
            for (size_t i = durable; i < cut; i++)
                if (variant == 0 || next_random(2))
                    memcpy(storage + records[i].sector * SECTOR_SIZE, records[i].data, SECTOR_SIZE);
            struct novafs_check check;
            if (novafs_mount(&disk, NOVAFS_FIRST_SECTOR, &check) != NOVAFS_OK) {
                mounted = false;
                continue;
            }
            points++;
            nothing_removed = nothing_removed && check.removed == 0;
            checked = checked && (check.performed || durable == 0);
            bool same = step < STEPS
                ? (model_matches(&before[step], -1) || model_matches(&before[step + 1], -1))
                : model_matches(&before[STEPS], -1);
            /* Direkt nach einem Schritt kann der letzte Zugriff noch fehlen */
            if (!same && step > 0 && cut == step_end[step - 1])
                same = model_matches(&before[step - 1], touched[step - 1]);
            consistent = consistent && same && bitmaps_exact();
        }
    }
    CHECK(mounted && consistent && nothing_removed && checked);
    printf("%d Stromausfälle geprüft\n", points);
}

static void test_damage(void)
{
    struct novafs_check check;
    struct novafs_entry entry;
    format_and_mount(DISK_SECTORS);
    CHECK(novafs_write("/gut", "gut", 3) == NOVAFS_OK);
    CHECK(novafs_write("/schlecht", "schlecht", 8) == NOVAFS_OK);

    /* Zerstörter Inode wird erkannt und nach der Prüfung entfernt */
    uint8_t *table = storage + (NOVAFS_FIRST_SECTOR + volume.super.inode_table * SECTORS_PER_BLOCK) * SECTOR_SIZE;
    table[3 * sizeof(struct inode) + 9] ^= 1;
    CHECK(novafs_mount(&disk, NOVAFS_FIRST_SECTOR, &check) == NOVAFS_OK);
    CHECK(check.performed && check.removed == 1 && file_is("/gut", "gut", 3));
    CHECK(novafs_stat("/schlecht", &entry) == NOVAFS_NOT_FOUND && bitmaps_exact());

    /* Defekte Festplatte: Prüfung bricht ab und löscht nichts */
    CHECK(novafs_touch("/neu") == NOVAFS_OK);
    static uint8_t copy[sizeof(storage)];
    memcpy(copy, storage, sizeof(copy));
    disk_broken = true;
    CHECK(novafs_touch("/x") == NOVAFS_IO_ERROR && novafs_sync() == NOVAFS_IO_ERROR);
    CHECK(novafs_mount(&disk, NOVAFS_FIRST_SECTOR, &check) == NOVAFS_IO_ERROR && !novafs_mounted());
    disk_broken = false;
    CHECK(memcmp(copy, storage, sizeof(copy)) == 0);

    /* Fremde Daten werden nicht angefasst */
    memset(storage, 0x5A, sizeof(storage));
    memcpy(copy, storage, sizeof(copy));
    CHECK(novafs_mount(&disk, NOVAFS_FIRST_SECTOR, &check) == NOVAFS_NOT_FORMATTED);
    CHECK(novafs_touch("/x") == NOVAFS_NOT_MOUNTED && memcmp(copy, storage, sizeof(copy)) == 0);
}

int main(void)
{
    test_paths();
    test_basics();
    test_sizes();
    test_full_disk();
    test_random();
    test_power_loss();
    test_damage();
    printf("%d von %d NovaFS-Prüfungen bestanden\n", checks - failures, checks);
    return failures != 0;
}
