/* NovaFS */
#include <nova/novafs.h>
#include <stdlib.h>
#include <string.h>

#define VERSION             1
#define BLOCK_SIZE          4096u
#define SECTORS_PER_BLOCK   (BLOCK_SIZE / SECTOR_SIZE)
#define BITS_PER_BLOCK      (BLOCK_SIZE * 8)
#define POINTERS_PER_BLOCK  (BLOCK_SIZE / 4)
#define INODES_PER_BLOCK    (BLOCK_SIZE / sizeof(struct inode))
#define ENTRIES_PER_BLOCK   (BLOCK_SIZE / sizeof(struct directory_entry))
#define DIRECT_BLOCKS       12u
#define MIN_BLOCKS          64u
#define MAX_FILE_BLOCKS     (DIRECT_BLOCKS + POINTERS_PER_BLOCK \
                             + POINTERS_PER_BLOCK * POINTERS_PER_BLOCK)
#define ROOT_INODE          1u
#define CACHE_SLOTS         32u
#define MAX_DEPTH           (NOVAFS_PATH_SIZE / 2)

static const char magic[8] = { 'N', 'o', 'v', 'a', 'F', 'S', 0, 0 };

struct superblock {
    char magic[8];
    uint32_t version, block_size, block_count, inode_count;
    uint32_t block_bitmap, inode_bitmap, inode_table, data_start;
    uint32_t dirty;
    uint32_t checksum;
};

struct inode {
    uint32_t type, reserved;
    uint64_t size, created, modified;
    uint32_t direct[DIRECT_BLOCKS];
    uint32_t indirect, double_indirect;
    uint32_t unused[9];
    uint32_t checksum;
};

struct directory_entry {
    uint32_t inode;         /* 0 = frei */
    uint8_t type, length;
    char name[NOVAFS_NAME_SIZE];
};

_Static_assert(sizeof(struct superblock) == 48, "Superblock");
_Static_assert(sizeof(struct inode) == 128, "Inode");
_Static_assert(sizeof(struct directory_entry) == 64, "Ordnereintrag");

/* Belegung, im Speicher und auf der Festplatte */
struct bitmap {
    uint8_t *bits;
    uint32_t start, count, available, hint;
    uint32_t dirty_first, dirty_end;    /* geänderte Blöcke der Bitmap */
};

static struct {
    bool mounted;
    bool failed;                        /* Zugriffsfehler, nicht mehr als sauber markieren */
    const struct disk *disk;
    uint64_t first_sector;
    struct superblock super;
    struct bitmap blocks, inodes;
    uint8_t *cache;
    uint32_t cached[CACHE_SLOTS];       /* Blocknummer + 1, 0 = leer */
} volume;

static uint8_t inode_buffer[BLOCK_SIZE];
static uint32_t pointer_buffer[POINTERS_PER_BLOCK];
static struct directory_entry entry_buffer[ENTRIES_PER_BLOCK];
static uint8_t data_buffer[BLOCK_SIZE];

static uint32_t crc32(const void *data, size_t size)
{
    const uint8_t *bytes = data;
    uint32_t crc = 0xFFFFFFFF;
    while (size--) {
        crc ^= *bytes++;
        for (int bit = 0; bit < 8; bit++)
            crc = crc >> 1 ^ (crc & 1 ? 0xEDB88320 : 0);
    }
    return ~crc;
}

/* Blöcke, Schreiben geht immer direkt auf die Festplatte */

static bool read_block(uint32_t block, void *data)
{
    uint32_t slot = block % CACHE_SLOTS;
    if (volume.cache && volume.cached[slot] == block + 1) {
        memcpy(data, volume.cache + slot * BLOCK_SIZE, BLOCK_SIZE);
        return true;
    }
    if (!disk_read(volume.disk, volume.first_sector + (uint64_t)block * SECTORS_PER_BLOCK,
                   SECTORS_PER_BLOCK, data)) {
        volume.failed = true;
        return false;
    }
    if (volume.cache) {
        memcpy(volume.cache + slot * BLOCK_SIZE, data, BLOCK_SIZE);
        volume.cached[slot] = block + 1;
    }
    return true;
}

static bool write_block(uint32_t block, const void *data)
{
    uint32_t slot = block % CACHE_SLOTS;
    volume.cached[slot] = 0;
    if (!disk_write(volume.disk, volume.first_sector + (uint64_t)block * SECTORS_PER_BLOCK,
                    SECTORS_PER_BLOCK, data)) {
        volume.failed = true;
        return false;
    }
    if (volume.cache) {
        memcpy(volume.cache + slot * BLOCK_SIZE, data, BLOCK_SIZE);
        volume.cached[slot] = block + 1;
    }
    return true;
}

static bool flush(void)
{
    if (disk_flush(volume.disk))
        return true;
    volume.failed = true;
    return false;
}

static bool write_superblock(void)
{
    volume.super.checksum = crc32(&volume.super, offsetof(struct superblock, checksum));
    memset(data_buffer, 0, BLOCK_SIZE);
    memcpy(data_buffer, &volume.super, sizeof(volume.super));
    return write_block(0, data_buffer) && flush();
}

/* Vor der ersten Änderung vermerken, dass geschrieben wird */
static bool begin_change(void)
{
    if (volume.super.dirty)
        return true;
    volume.super.dirty = 1;
    if (write_superblock())
        return true;
    volume.super.dirty = 0;
    return false;
}

/* Bitmaps */

static uint32_t blocks_for(uint32_t count, uint32_t per_block)
{
    return count / per_block + (count % per_block != 0);
}

static bool bitmap_test(const struct bitmap *map, uint32_t index)
{
    return map->bits[index / 8] >> index % 8 & 1;
}

static void bitmap_set(struct bitmap *map, uint32_t index, bool used)
{
    if (bitmap_test(map, index) == used)
        return;
    map->bits[index / 8] ^= (uint8_t)(1u << index % 8);
    if (used) {
        map->available--;
    } else {
        map->available++;
        if (index < map->hint)
            map->hint = index;
    }
    uint32_t block = index / BITS_PER_BLOCK;
    if (block < map->dirty_first)
        map->dirty_first = block;
    if (block + 1 > map->dirty_end)
        map->dirty_end = block + 1;
}

/* 0 = nichts frei */
static uint32_t bitmap_alloc(struct bitmap *map)
{
    for (uint32_t index = map->hint; index < map->count; index++) {
        if (index % 8 == 0 && map->bits[index / 8] == 0xFF) {
            index += 7;
            continue;
        }
        if (!bitmap_test(map, index)) {
            bitmap_set(map, index, true);
            map->hint = index + 1;
            return index;
        }
    }
    map->hint = map->count;
    return 0;
}

static bool bitmap_write(struct bitmap *map)
{
    for (; map->dirty_first < map->dirty_end; map->dirty_first++)
        if (!write_block(map->start + map->dirty_first,
                         map->bits + (size_t)map->dirty_first * BLOCK_SIZE))
            return false;
    map->dirty_first = UINT32_MAX;
    map->dirty_end = 0;
    return true;
}

static bool bitmap_create(struct bitmap *map, uint32_t start, uint32_t count)
{
    size_t bytes = (size_t)blocks_for(count, BITS_PER_BLOCK) * BLOCK_SIZE;
    *map = (struct bitmap) { malloc(bytes), start, count, count, 0, UINT32_MAX, 0 };
    if (map->bits)
        memset(map->bits, 0, bytes);
    return map->bits != NULL;
}

static bool bitmap_load(struct bitmap *map)
{
    for (uint32_t i = 0; i < blocks_for(map->count, BITS_PER_BLOCK); i++)
        if (!read_block(map->start + i, map->bits + (size_t)i * BLOCK_SIZE))
            return false;
    map->available = 0;
    for (uint32_t index = 0; index < map->count; index++)
        map->available += !bitmap_test(map, index);
    return true;
}

/* Verwaltungsbereich und ungültige Nummer 0 belegen */
static void reserve_fixed(void)
{
    for (uint32_t block = 0; block < volume.super.data_start; block++)
        bitmap_set(&volume.blocks, block, true);
    bitmap_set(&volume.inodes, 0, true);
}

static bool write_bitmaps(void)
{
    return bitmap_write(&volume.blocks) && bitmap_write(&volume.inodes);
}

/* Inodes */

static enum novafs_result read_inode(uint32_t number, struct inode *inode)
{
    if (number == 0 || number >= volume.super.inode_count)
        return NOVAFS_DAMAGED;
    if (!read_block(volume.super.inode_table + number / INODES_PER_BLOCK, inode_buffer))
        return NOVAFS_IO_ERROR;
    memcpy(inode, inode_buffer + number % INODES_PER_BLOCK * sizeof(*inode), sizeof(*inode));
    bool valid = inode->checksum == crc32(inode, offsetof(struct inode, checksum))
        && (inode->type == NOVAFS_FILE || inode->type == NOVAFS_DIRECTORY)
        && inode->size <= (uint64_t)MAX_FILE_BLOCKS * BLOCK_SIZE;
    return valid ? NOVAFS_OK : NOVAFS_DAMAGED;
}

static bool write_inode(uint32_t number, struct inode *inode)
{
    uint32_t block = volume.super.inode_table + number / INODES_PER_BLOCK;
    if (!read_block(block, inode_buffer))
        return false;
    inode->checksum = crc32(inode, offsetof(struct inode, checksum));
    memcpy(inode_buffer + number % INODES_PER_BLOCK * sizeof(*inode), inode, sizeof(*inode));
    return write_block(block, inode_buffer);
}

static uint32_t data_blocks(const struct inode *inode)
{
    return (uint32_t)((inode->size + BLOCK_SIZE - 1) / BLOCK_SIZE);
}

static bool read_pointer(uint32_t block, uint32_t index, uint32_t *pointer)
{
    if (!read_block(block, pointer_buffer))
        return false;
    *pointer = pointer_buffer[index];
    return true;
}

/* Datenblock Nummer index einer Datei */
static bool find_block(const struct inode *inode, uint32_t index, uint32_t *block)
{
    if (index < DIRECT_BLOCKS) {
        *block = inode->direct[index];
        return true;
    }
    index -= DIRECT_BLOCKS;
    if (index < POINTERS_PER_BLOCK)
        return read_pointer(inode->indirect, index, block);
    index -= POINTERS_PER_BLOCK;
    uint32_t middle;
    return read_pointer(inode->double_indirect, index / POINTERS_PER_BLOCK, &middle)
        && read_pointer(middle, index % POINTERS_PER_BLOCK, block);
}

/* Alle Blöcke einer Datei besuchen, Zeigerblöcke vor den Daten, höchstens limit;
 * liefert die Anzahl der erfolgreichen Besuche */
static uint32_t visit_blocks(const struct inode *inode, bool (*visit)(uint32_t block),
                             uint32_t limit, bool *complete)
{
    uint32_t visited = 0;
    uint32_t count = data_blocks(inode);
    *complete = false;
    for (uint32_t i = 0; i < count; i++) {
        uint32_t chain[4];
        int length = 0;
        if (i == DIRECT_BLOCKS)
            chain[length++] = inode->indirect;
        if (i == DIRECT_BLOCKS + POINTERS_PER_BLOCK)
            chain[length++] = inode->double_indirect;
        for (int j = 0; j < length; j++, visited++)
            if (visited == limit || !visit(chain[j]))
                return visited;

        uint32_t block;
        if (i >= DIRECT_BLOCKS + POINTERS_PER_BLOCK) {
            uint32_t rest = i - DIRECT_BLOCKS - POINTERS_PER_BLOCK;
            if (rest % POINTERS_PER_BLOCK == 0) {
                if (visited == limit
                    || !read_pointer(inode->double_indirect, rest / POINTERS_PER_BLOCK, &block)
                    || !visit(block))
                    return visited;
                visited++;
            }
        }
        if (visited == limit || !find_block(inode, i, &block) || !visit(block))
            return visited;
        visited++;
    }
    *complete = true;
    return visited;
}

static bool release_block(uint32_t block)
{
    if (block >= volume.super.data_start && block < volume.super.block_count)
        bitmap_set(&volume.blocks, block, false);
    return true;
}

static bool claim_block(uint32_t block)
{
    if (block < volume.super.data_start || block >= volume.super.block_count
        || bitmap_test(&volume.blocks, block))
        return false;
    bitmap_set(&volume.blocks, block, true);
    return true;
}

static void release_inode_blocks(const struct inode *inode)
{
    bool complete;
    visit_blocks(inode, release_block, UINT32_MAX, &complete);
}

/* Inhalt in neue Blöcke schreiben und Zeiger im Inode eintragen */
static enum novafs_result store_data(struct inode *inode, const uint8_t *data, size_t size)
{
    inode->size = size;
    memset(inode->direct, 0, sizeof(inode->direct));
    inode->indirect = inode->double_indirect = 0;
    if (size == 0)
        return NOVAFS_OK;
    if (inode->size > (uint64_t)MAX_FILE_BLOCKS * BLOCK_SIZE)
        return NOVAFS_NO_SPACE;

    uint32_t count = data_blocks(inode);
    uint32_t total = count + (count > DIRECT_BLOCKS);
    if (count > DIRECT_BLOCKS + POINTERS_PER_BLOCK)
        total += 1 + blocks_for(count - DIRECT_BLOCKS - POINTERS_PER_BLOCK, POINTERS_PER_BLOCK);
    if (total > volume.blocks.available)
        return NOVAFS_NO_SPACE;

    /* Zuerst alle Datenblöcke, dahinter die Zeigerblöcke */
    uint32_t *list = malloc((size_t)total * sizeof(*list));
    if (!list)
        return NOVAFS_NO_MEMORY;
    for (uint32_t i = 0; i < total; i++)
        list[i] = bitmap_alloc(&volume.blocks);

    bool ok = true;
    for (uint32_t i = 0; ok && i < count; i++) {
        size_t offset = (size_t)i * BLOCK_SIZE;
        const uint8_t *source = data + offset;
        if (size - offset < BLOCK_SIZE) {
            memset(data_buffer, 0, BLOCK_SIZE);
            memcpy(data_buffer, source, size - offset);
            source = data_buffer;
        }
        ok = write_block(list[i], source);
    }

    for (uint32_t i = 0; i < count && i < DIRECT_BLOCKS; i++)
        inode->direct[i] = list[i];
    uint32_t next_pointer_block = count;
    uint32_t *middle_blocks = list + total;
    for (uint32_t i = DIRECT_BLOCKS; ok && i < count; i += POINTERS_PER_BLOCK) {
        uint32_t used = count - i < POINTERS_PER_BLOCK ? count - i : POINTERS_PER_BLOCK;
        uint32_t block = list[next_pointer_block++];
        memset(pointer_buffer, 0, BLOCK_SIZE);
        memcpy(pointer_buffer, list + i, used * sizeof(*list));
        ok = write_block(block, pointer_buffer);
        if (i == DIRECT_BLOCKS) {
            inode->indirect = block;
            middle_blocks = list + next_pointer_block;
        }
    }
    if (ok && count > DIRECT_BLOCKS + POINTERS_PER_BLOCK) {
        inode->double_indirect = list[total - 1];
        memset(pointer_buffer, 0, BLOCK_SIZE);
        memcpy(pointer_buffer, middle_blocks,
               (size_t)(list + total - 1 - middle_blocks) * sizeof(*list));
        ok = write_block(inode->double_indirect, pointer_buffer);
    }

    if (!ok)
        for (uint32_t i = 0; i < total; i++)
            bitmap_set(&volume.blocks, list[i], false);
    free(list);
    return ok ? NOVAFS_OK : NOVAFS_IO_ERROR;
}

/* Ordner */

static bool name_valid(const char *name, size_t length)
{
    if (length == 0 || length >= NOVAFS_NAME_SIZE || (length == 1 && name[0] == '.')
        || (length == 2 && name[0] == '.' && name[1] == '.'))
        return false;
    for (size_t i = 0; i < length; i++)
        if ((unsigned char)name[i] < 0x20 || name[i] == 0x7F || name[i] == '/')
            return false;
    return true;
}

static bool entry_valid(const struct directory_entry *entry)
{
    return entry->length < NOVAFS_NAME_SIZE && entry->name[entry->length] == '\0'
        && name_valid(entry->name, entry->length);
}

/* Eintrag suchen; danach steht der Block in entry_buffer */
static enum novafs_result find_entry(const struct inode *directory, const char *name,
                                     uint32_t *block, uint32_t *slot)
{
    size_t length = strlen(name);
    for (uint32_t i = 0; i < data_blocks(directory); i++) {
        if (!find_block(directory, i, block) || !read_block(*block, entry_buffer))
            return NOVAFS_IO_ERROR;
        for (*slot = 0; *slot < ENTRIES_PER_BLOCK; ++*slot) {
            const struct directory_entry *entry = &entry_buffer[*slot];
            if (entry->inode && entry->length == length
                && memcmp(entry->name, name, length) == 0)
                return NOVAFS_OK;
        }
    }
    return NOVAFS_NOT_FOUND;
}

/* Nächsten Pfadteil lesen; false am Ende */
static bool next_part(const char **path, char name[NOVAFS_NAME_SIZE], bool *valid)
{
    while (**path == '/')
        ++*path;
    size_t length = 0;
    while ((*path)[length] && (*path)[length] != '/')
        length++;
    if (length == 0)
        return false;
    *valid = name_valid(*path, length);
    if (*valid) {
        memcpy(name, *path, length);
        name[length] = '\0';
    }
    *path += length;
    while (**path == '/')
        ++*path;
    return true;
}

struct location {
    uint32_t parent, number;            /* number = 0: Eintrag fehlt noch */
    struct inode parent_inode, inode;
    char name[NOVAFS_NAME_SIZE];        /* leer beim Wurzelordner */
};

/* Pfad auflösen; NOT_FOUND mit number = 0 heißt: nur der letzte Teil fehlt */
static enum novafs_result locate(const char *path, struct location *location)
{
    if (!volume.mounted)
        return NOVAFS_NOT_MOUNTED;
    if (strlen(path) >= NOVAFS_PATH_SIZE)
        return NOVAFS_BAD_NAME;
    memset(location, 0, sizeof(*location));
    enum novafs_result result = read_inode(ROOT_INODE, &location->inode);
    if (result != NOVAFS_OK)
        return result;
    location->number = ROOT_INODE;

    bool valid;
    while (next_part(&path, location->name, &valid)) {
        if (!valid)
            return NOVAFS_BAD_NAME;
        if (location->inode.type != NOVAFS_DIRECTORY)
            return NOVAFS_NOT_DIRECTORY;
        location->parent = location->number;
        location->parent_inode = location->inode;
        location->number = 0;
        uint32_t block, slot;
        result = find_entry(&location->parent_inode, location->name, &block, &slot);
        if (result == NOVAFS_NOT_FOUND && *path)
            location->parent = 0;
        if (result != NOVAFS_OK)
            return result;
        uint32_t number = entry_buffer[slot].inode;
        result = read_inode(number, &location->inode);
        if (result != NOVAFS_OK)
            return result;
        location->number = number;
    }
    return NOVAFS_OK;
}

/* Neuen Block mit einem Eintrag an den Ordner anhängen */
static enum novafs_result append_entry(uint32_t number, struct inode *directory,
                                       const struct directory_entry *entry)
{
    uint32_t index = data_blocks(directory);
    bool first_pointer = index == DIRECT_BLOCKS;
    if (index >= DIRECT_BLOCKS + POINTERS_PER_BLOCK
        || volume.blocks.available < 1u + first_pointer)
        return NOVAFS_NO_SPACE;

    uint32_t block = bitmap_alloc(&volume.blocks);
    uint32_t pointers = directory->indirect;
    if (first_pointer)
        pointers = bitmap_alloc(&volume.blocks);

    memset(entry_buffer, 0, BLOCK_SIZE);
    entry_buffer[0] = *entry;
    bool ok = write_block(block, entry_buffer);
    if (ok && index >= DIRECT_BLOCKS) {
        if (first_pointer)
            memset(pointer_buffer, 0, BLOCK_SIZE);
        else
            ok = read_block(pointers, pointer_buffer);
        pointer_buffer[index - DIRECT_BLOCKS] = block;
        ok = ok && write_block(pointers, pointer_buffer);
    }

    struct inode changed = *directory;
    if (index < DIRECT_BLOCKS)
        changed.direct[index] = block;
    changed.indirect = pointers;
    changed.size += BLOCK_SIZE;
    changed.modified = novafs_time();
    if (ok && write_bitmaps() && flush() && write_inode(number, &changed) && flush()) {
        *directory = changed;
        return NOVAFS_OK;
    }
    bitmap_set(&volume.blocks, block, false);
    if (first_pointer)
        bitmap_set(&volume.blocks, pointers, false);
    return NOVAFS_IO_ERROR;
}

static enum novafs_result add_entry(uint32_t number, struct inode *directory, const char *name,
                                    uint32_t target, uint32_t type)
{
    struct directory_entry entry = { .inode = target, .type = (uint8_t)type,
                                     .length = (uint8_t)strlen(name) };
    memcpy(entry.name, name, entry.length);

    for (uint32_t i = 0; i < data_blocks(directory); i++) {
        uint32_t block;
        if (!find_block(directory, i, &block) || !read_block(block, entry_buffer))
            return NOVAFS_IO_ERROR;
        for (uint32_t slot = 0; slot < ENTRIES_PER_BLOCK; slot++) {
            if (entry_buffer[slot].inode)
                continue;
            entry_buffer[slot] = entry;
            directory->modified = novafs_time();
            return write_block(block, entry_buffer) && flush() && write_inode(number, directory)
                    && flush() ? NOVAFS_OK : NOVAFS_IO_ERROR;
        }
    }
    return append_entry(number, directory, &entry);
}

/* Neue Datei oder neuen Ordner anlegen */
static enum novafs_result create(struct location *location, uint32_t type,
                                 const void *data, size_t size)
{
    if (!begin_change())
        return NOVAFS_IO_ERROR;
    uint32_t number = bitmap_alloc(&volume.inodes);
    if (!number)
        return NOVAFS_NO_SPACE;

    struct inode inode = { .type = type };
    inode.created = inode.modified = novafs_time();
    enum novafs_result result = store_data(&inode, data, size);
    if (result == NOVAFS_OK) {
        result = write_bitmaps() && write_inode(number, &inode) && flush()
            ? add_entry(location->parent, &location->parent_inode, location->name, number, type)
            : NOVAFS_IO_ERROR;
        if (result != NOVAFS_OK)
            release_inode_blocks(&inode);
    }
    if (result != NOVAFS_OK) {
        bitmap_set(&volume.inodes, number, false);
        write_bitmaps();
    }
    return result;
}

/* Eine Ebene beim Durchlaufen des Ordnerbaums, liegt auf dem Heap */
struct walk {
    struct inode inode;
    struct directory_entry entries[ENTRIES_PER_BLOCK];
};

/* Belegung eines gelöschten Baums freigeben */
static enum novafs_result release_tree(uint32_t number)
{
    struct walk *walk = malloc(sizeof(*walk));
    if (!walk)
        return NOVAFS_NO_MEMORY;
    enum novafs_result result = read_inode(number, &walk->inode);
    if (result == NOVAFS_OK && walk->inode.type == NOVAFS_DIRECTORY) {
        for (uint32_t i = 0; result == NOVAFS_OK && i < data_blocks(&walk->inode); i++) {
            uint32_t block;
            if (!find_block(&walk->inode, i, &block) || !read_block(block, walk->entries))
                result = NOVAFS_IO_ERROR;
            for (uint32_t slot = 0; result == NOVAFS_OK && slot < ENTRIES_PER_BLOCK; slot++)
                if (walk->entries[slot].inode)
                    result = release_tree(walk->entries[slot].inode);
        }
    }
    if (result == NOVAFS_OK) {
        release_inode_blocks(&walk->inode);
        bitmap_set(&volume.inodes, number, false);
    }
    free(walk);
    return result;
}

/* Prüfung nach einem Absturz: Belegung aus dem Ordnerbaum neu aufbauen
 * DAMAGED = nur dieser Eintrag ist unbrauchbar, alles andere bricht die Prüfung ab */

static enum novafs_result check_inode(uint32_t number, uint32_t type, uint32_t depth,
                                      uint32_t *removed);

static enum novafs_result check_directory(struct walk *walk, uint32_t depth, uint32_t *removed)
{
    for (uint32_t i = 0; i < data_blocks(&walk->inode); i++) {
        uint32_t block;
        bool changed = false;
        if (!find_block(&walk->inode, i, &block) || !read_block(block, walk->entries))
            return NOVAFS_IO_ERROR;
        for (uint32_t slot = 0; slot < ENTRIES_PER_BLOCK; slot++) {
            struct directory_entry *entry = &walk->entries[slot];
            if (!entry->inode)
                continue;
            enum novafs_result result = entry_valid(entry)
                ? check_inode(entry->inode, entry->type, depth + 1, removed) : NOVAFS_DAMAGED;
            if (result == NOVAFS_OK)
                continue;
            if (result != NOVAFS_DAMAGED)
                return result;
            memset(entry, 0, sizeof(*entry));
            changed = true;
            ++*removed;
        }
        if (changed && !write_block(block, walk->entries))
            return NOVAFS_IO_ERROR;
    }
    return NOVAFS_OK;
}

static enum novafs_result check_inode(uint32_t number, uint32_t type, uint32_t depth,
                                      uint32_t *removed)
{
    if (depth > MAX_DEPTH)
        return NOVAFS_NO_MEMORY;
    struct walk *walk = malloc(sizeof(*walk));
    if (!walk)
        return NOVAFS_NO_MEMORY;

    enum novafs_result result = read_inode(number, &walk->inode);
    if (result == NOVAFS_OK
        && (walk->inode.type != type || bitmap_test(&volume.inodes, number)
            || (type == NOVAFS_DIRECTORY && walk->inode.size % BLOCK_SIZE)))
        result = NOVAFS_DAMAGED;
    if (result == NOVAFS_OK) {
        bool complete;
        uint32_t claimed = visit_blocks(&walk->inode, claim_block, UINT32_MAX, &complete);
        if (!complete) {
            visit_blocks(&walk->inode, release_block, claimed, &complete);
            result = volume.failed ? NOVAFS_IO_ERROR : NOVAFS_DAMAGED;
        }
    }
    if (result == NOVAFS_OK) {
        bitmap_set(&volume.inodes, number, true);
        if (type == NOVAFS_DIRECTORY)
            result = check_directory(walk, depth, removed);
    }
    free(walk);
    return result;
}

static enum novafs_result check_volume(uint32_t *removed)
{
    reserve_fixed();
    enum novafs_result result = check_inode(ROOT_INODE, NOVAFS_DIRECTORY, 0, removed);
    if (result != NOVAFS_OK)
        return result;
    volume.blocks.dirty_first = volume.inodes.dirty_first = 0;
    volume.blocks.dirty_end = blocks_for(volume.blocks.count, BITS_PER_BLOCK);
    volume.inodes.dirty_end = blocks_for(volume.inodes.count, BITS_PER_BLOCK);
    if (!write_bitmaps() || !flush())
        return NOVAFS_IO_ERROR;
    volume.super.dirty = 0;
    return write_superblock() ? NOVAFS_OK : NOVAFS_IO_ERROR;
}

/* Datenträger */

static void open_volume(const struct disk *disk, uint64_t first_sector)
{
    free(volume.blocks.bits);
    free(volume.inodes.bits);
    free(volume.cache);
    memset(&volume, 0, sizeof(volume));
    volume.disk = disk;
    volume.first_sector = first_sector;
}

static bool create_bitmaps(void)
{
    const struct superblock *super = &volume.super;
    return bitmap_create(&volume.blocks, super->block_bitmap, super->block_count)
        && bitmap_create(&volume.inodes, super->inode_bitmap, super->inode_count);
}

static void set_layout(struct superblock *super)
{
    super->block_bitmap = 1;
    super->inode_bitmap = super->block_bitmap + blocks_for(super->block_count, BITS_PER_BLOCK);
    super->inode_table = super->inode_bitmap + blocks_for(super->inode_count, BITS_PER_BLOCK);
    super->data_start = super->inode_table + blocks_for(super->inode_count, INODES_PER_BLOCK);
}

enum novafs_result novafs_format(const struct disk *disk, uint64_t first_sector)
{
    uint64_t blocks = disk->sectors > first_sector
        ? (disk->sectors - first_sector) / SECTORS_PER_BLOCK : 0;
    if (blocks < MIN_BLOCKS)
        return NOVAFS_NO_SPACE;
    if (blocks > UINT32_MAX)
        blocks = UINT32_MAX;

    open_volume(disk, first_sector);
    struct superblock *super = &volume.super;
    memcpy(super->magic, magic, sizeof(magic));
    super->version = VERSION;
    super->block_size = BLOCK_SIZE;
    super->block_count = (uint32_t)blocks;
    super->inode_count = blocks_for((uint32_t)(blocks / 4), INODES_PER_BLOCK) * INODES_PER_BLOCK;
    set_layout(super);
    if (!create_bitmaps())
        return NOVAFS_NO_MEMORY;

    memset(data_buffer, 0, BLOCK_SIZE);
    for (uint32_t block = 0; block < super->data_start; block++)
        if (!write_block(block, data_buffer))
            return NOVAFS_IO_ERROR;
    reserve_fixed();
    bitmap_set(&volume.inodes, ROOT_INODE, true);
    struct inode root = { .type = NOVAFS_DIRECTORY };
    root.created = root.modified = novafs_time();
    return write_bitmaps() && write_inode(ROOT_INODE, &root) && flush() && write_superblock()
        ? NOVAFS_OK : NOVAFS_IO_ERROR;
}

static bool superblock_valid(const struct superblock *super)
{
    struct superblock expected = *super;
    set_layout(&expected);
    return memcmp(super->magic, magic, sizeof(magic)) == 0
        && super->checksum == crc32(super, offsetof(struct superblock, checksum))
        && super->version == VERSION && super->block_size == BLOCK_SIZE
        && super->inode_count > ROOT_INODE && super->block_count >= MIN_BLOCKS
        && super->inode_count <= super->block_count
        && memcmp(super, &expected, sizeof(expected)) == 0
        && super->data_start < super->block_count
        && volume.first_sector + (uint64_t)super->block_count * SECTORS_PER_BLOCK
            <= volume.disk->sectors;
}

enum novafs_result novafs_mount(const struct disk *disk, uint64_t first_sector,
                                struct novafs_check *check)
{
    *check = (struct novafs_check) { false, 0 };
    if (disk->sectors < first_sector + MIN_BLOCKS * SECTORS_PER_BLOCK)
        return NOVAFS_NOT_FORMATTED;
    open_volume(disk, first_sector);
    if (!read_block(0, data_buffer))
        return NOVAFS_IO_ERROR;
    memcpy(&volume.super, data_buffer, sizeof(volume.super));
    if (!superblock_valid(&volume.super))
        return NOVAFS_NOT_FORMATTED;
    if (!create_bitmaps())
        return NOVAFS_NO_MEMORY;
    volume.cache = malloc(CACHE_SLOTS * BLOCK_SIZE);    /* ohne Cache geht es auch, nur langsamer */

    if (volume.super.dirty) {
        check->performed = true;
        enum novafs_result result = check_volume(&check->removed);
        if (result != NOVAFS_OK)
            return result;
    } else if (!bitmap_load(&volume.blocks) || !bitmap_load(&volume.inodes)) {
        return NOVAFS_IO_ERROR;
    }
    struct inode root;
    enum novafs_result result = read_inode(ROOT_INODE, &root);
    volume.mounted = result == NOVAFS_OK;
    return result;
}

bool novafs_mounted(void)
{
    return volume.mounted;
}

enum novafs_result novafs_sync(void)
{
    if (!volume.mounted)
        return NOVAFS_NOT_MOUNTED;
    if (!volume.super.dirty)
        return NOVAFS_OK;
    if (volume.failed || !write_bitmaps() || !flush())
        return NOVAFS_IO_ERROR;
    volume.super.dirty = 0;
    if (write_superblock())
        return NOVAFS_OK;
    volume.super.dirty = 1;
    return NOVAFS_IO_ERROR;
}

/* Dateien und Ordner */

static void describe(struct novafs_entry *entry, const char *name, const struct inode *inode)
{
    memset(entry, 0, sizeof(*entry));
    memcpy(entry->name, name, strlen(name) + 1);
    entry->type = inode->type;
    entry->size = inode->type == NOVAFS_FILE ? inode->size : 0;
    entry->modified = inode->modified;
}

enum novafs_result novafs_stat(const char *path, struct novafs_entry *entry)
{
    struct location location;
    enum novafs_result result = locate(path, &location);
    if (result == NOVAFS_OK)
        describe(entry, location.name, &location.inode);
    return result;
}

enum novafs_result novafs_list(const char *path, struct novafs_entry **entries, size_t *count)
{
    struct location location;
    enum novafs_result result = locate(path, &location);
    if (result != NOVAFS_OK)
        return result;
    if (location.inode.type != NOVAFS_DIRECTORY)
        return NOVAFS_NOT_DIRECTORY;

    struct novafs_entry *list = NULL;
    size_t used = 0, capacity = 0;
    for (uint32_t i = 0; result == NOVAFS_OK && i < data_blocks(&location.inode); i++) {
        uint32_t block;
        if (!find_block(&location.inode, i, &block) || !read_block(block, entry_buffer))
            result = NOVAFS_IO_ERROR;
        for (uint32_t slot = 0; result == NOVAFS_OK && slot < ENTRIES_PER_BLOCK; slot++) {
            if (!entry_buffer[slot].inode)
                continue;
            if (used == capacity) {
                capacity = capacity ? capacity * 2 : 16;
                struct novafs_entry *larger = realloc(list, capacity * sizeof(*list));
                if (!larger) {
                    result = NOVAFS_NO_MEMORY;
                    break;
                }
                list = larger;
            }
            struct inode inode;
            result = read_inode(entry_buffer[slot].inode, &inode);
            if (result == NOVAFS_OK)
                describe(&list[used++], entry_buffer[slot].name, &inode);
        }
    }
    if (result != NOVAFS_OK) {
        free(list);
        return result;
    }
    *entries = list;
    *count = used;
    return NOVAFS_OK;
}

enum novafs_result novafs_read(const char *path, void **data, size_t *size)
{
    struct location location;
    enum novafs_result result = locate(path, &location);
    if (result != NOVAFS_OK)
        return result;
    if (location.inode.type != NOVAFS_FILE)
        return NOVAFS_IS_DIRECTORY;
    if (location.inode.size >= SIZE_MAX / 2)
        return NOVAFS_NO_MEMORY;

    size_t bytes = (size_t)location.inode.size;
    uint8_t *content = malloc(bytes + 1);
    if (!content)
        return NOVAFS_NO_MEMORY;
    for (size_t offset = 0; offset < bytes; offset += BLOCK_SIZE) {
        uint32_t block;
        if (!find_block(&location.inode, (uint32_t)(offset / BLOCK_SIZE), &block)
            || !read_block(block, data_buffer)) {
            free(content);
            return NOVAFS_IO_ERROR;
        }
        memcpy(content + offset, data_buffer,
               bytes - offset < BLOCK_SIZE ? bytes - offset : BLOCK_SIZE);
    }
    content[bytes] = 0;
    *data = content;
    *size = bytes;
    return NOVAFS_OK;
}

enum novafs_result novafs_write(const char *path, const void *data, size_t size)
{
    struct location location;
    enum novafs_result result = locate(path, &location);
    if (result == NOVAFS_NOT_FOUND && location.parent)
        return create(&location, NOVAFS_FILE, data, size);
    if (result != NOVAFS_OK)
        return result;
    if (location.inode.type != NOVAFS_FILE)
        return NOVAFS_IS_DIRECTORY;
    if (!begin_change())
        return NOVAFS_IO_ERROR;

    struct inode inode = location.inode;
    inode.modified = novafs_time();
    result = store_data(&inode, data, size);
    if (result != NOVAFS_OK)
        return result;
    if (!write_bitmaps() || !flush() || !write_inode(location.number, &inode) || !flush())
        return NOVAFS_IO_ERROR;
    release_inode_blocks(&location.inode);
    return write_bitmaps() ? NOVAFS_OK : NOVAFS_IO_ERROR;
}

enum novafs_result novafs_touch(const char *path)
{
    struct location location;
    enum novafs_result result = locate(path, &location);
    if (result == NOVAFS_NOT_FOUND && location.parent)
        return create(&location, NOVAFS_FILE, NULL, 0);
    if (result != NOVAFS_OK)
        return result;
    location.inode.modified = novafs_time();
    return begin_change() && write_inode(location.number, &location.inode) && flush()
        ? NOVAFS_OK : NOVAFS_IO_ERROR;
}

enum novafs_result novafs_make_directory(const char *path)
{
    struct location location;
    enum novafs_result result = locate(path, &location);
    if (result == NOVAFS_OK)
        return NOVAFS_EXISTS;
    if (result == NOVAFS_NOT_FOUND && location.parent)
        return create(&location, NOVAFS_DIRECTORY, NULL, 0);
    return result;
}

enum novafs_result novafs_remove(const char *path)
{
    struct location location;
    enum novafs_result result = locate(path, &location);
    if (result != NOVAFS_OK)
        return result;
    if (!location.parent)
        return NOVAFS_BAD_NAME;
    if (!begin_change())
        return NOVAFS_IO_ERROR;

    uint32_t block, slot;
    result = find_entry(&location.parent_inode, location.name, &block, &slot);
    if (result != NOVAFS_OK)
        return result;
    memset(&entry_buffer[slot], 0, sizeof(entry_buffer[slot]));
    location.parent_inode.modified = novafs_time();
    if (!write_block(block, entry_buffer) || !write_inode(location.parent, &location.parent_inode)
        || !flush())
        return NOVAFS_IO_ERROR;
    result = release_tree(location.number);
    if (result != NOVAFS_OK)
        volume.failed = true;   /* Rest wird beim nächsten Einbinden freigegeben */
    return write_bitmaps() ? result : NOVAFS_IO_ERROR;
}

void novafs_get_usage(struct novafs_usage *usage)
{
    memset(usage, 0, sizeof(*usage));
    if (!volume.mounted)
        return;
    usage->total = (uint64_t)(volume.super.block_count - volume.super.data_start) * BLOCK_SIZE;
    usage->available = (uint64_t)volume.blocks.available * BLOCK_SIZE;
    usage->inodes = volume.super.inode_count - 1;
    usage->inodes_available = volume.inodes.available;
}

const char *novafs_error_text(enum novafs_result result)
{
    switch (result) {
    case NOVAFS_OK: return "In Ordnung";
    case NOVAFS_NOT_MOUNTED: return "Keine Festplatte mit NovaFS vorhanden";
    case NOVAFS_NOT_FORMATTED: return "Kein gültiges NovaFS";
    case NOVAFS_NOT_FOUND: return "Nicht gefunden";
    case NOVAFS_EXISTS: return "Gibt es schon";
    case NOVAFS_NOT_DIRECTORY: return "Das ist kein Ordner";
    case NOVAFS_IS_DIRECTORY: return "Das ist ein Ordner";
    case NOVAFS_BAD_NAME: return "Ungültiger Name";
    case NOVAFS_NO_SPACE: return "Kein Platz mehr auf der Festplatte";
    case NOVAFS_NO_MEMORY: return "Zu wenig Arbeitsspeicher";
    case NOVAFS_IO_ERROR: return "Fehler beim Zugriff auf die Festplatte";
    case NOVAFS_DAMAGED: return "Daten auf der Festplatte sind beschädigt";
    }
    return "Unbekannter Fehler";
}
