/* Heap: Blöcke mit Kopf, freie Blöcke in Listen nach Größenklassen */
#include <heap.h>
#include <stdbool.h>
#include <stdint.h>
#include <stdlib.h>
#include <string.h>

#define PAGE           4096u
#define GROW_BYTES     (16 * PAGE)
#define TRIM_BYTES     (64 * PAGE)
#define ALIGNMENT      16u
#define BIN_COUNT      32
#define MAGIC_USED     0x4C455A42u
#define MAGIC_FREE     0x49455246u

struct block {
    size_t size;            /* inklusive Kopf */
    size_t previous_size;   /* Block davor, 0 = erster */
    uint32_t magic;
} __attribute__((aligned(ALIGNMENT)));

struct free_block {
    struct block head;
    struct free_block *next, *previous;
};

#define MIN_BLOCK ((sizeof(struct free_block) + ALIGNMENT - 1) & ~(size_t)(ALIGNMENT - 1))

static struct free_block *bins[BIN_COUNT];
static struct block *last;
static char *heap_start, *heap_end;
static struct heap_statistics statistics;

struct heap_statistics heap_statistics(void)
{
    return statistics;
}

static int bin_index(size_t size)
{
    int index = (int)(8 * sizeof(unsigned long)) - 1 - __builtin_clzl(size);
    return index < BIN_COUNT ? index : BIN_COUNT - 1;
}

static void bin_insert(struct block *block)
{
    struct free_block *entry = (struct free_block *)block;
    struct free_block **bin = &bins[bin_index(block->size)];
    block->magic = MAGIC_FREE;
    entry->previous = NULL;
    entry->next = *bin;
    if (*bin)
        (*bin)->previous = entry;
    *bin = entry;
}

static void bin_remove(struct block *block)
{
    struct free_block *entry = (struct free_block *)block;
    if (entry->next)
        entry->next->previous = entry->previous;
    if (entry->previous)
        entry->previous->next = entry->next;
    else
        bins[bin_index(block->size)] = entry->next;
}

static struct block *block_after(struct block *block)
{
    return block == last ? NULL : (struct block *)((char *)block + block->size);
}

static struct block *block_before(struct block *block)
{
    return block->previous_size ? (struct block *)((char *)block - block->previous_size) : NULL;
}

static void set_size(struct block *block, size_t size)
{
    block->size = size;
    struct block *next = block_after(block);
    if (next)
        next->previous_size = size;
}

/* block nimmt seinen Nachfolger auf */
static void absorb_next(struct block *block)
{
    struct block *next = block_after(block);
    size_t size = block->size + next->size;
    if (next == last)
        last = block;
    next->magic = 0;
    set_size(block, size);
}

static struct block *merge_free(struct block *block)
{
    struct block *next = block_after(block);
    if (next && next->magic == MAGIC_FREE) {
        bin_remove(next);
        absorb_next(block);
    }
    struct block *before = block_before(block);
    if (before && before->magic == MAGIC_FREE) {
        bin_remove(before);
        absorb_next(before);
        block = before;
    }
    return block;
}

/* Überschuss als freien Block abtrennen */
static void split(struct block *block, size_t size)
{
    size_t rest = block->size - size;
    if (rest < MIN_BLOCK)
        return;
    struct block *remainder = (struct block *)((char *)block + size);
    remainder->previous_size = size;
    if (block == last)
        last = remainder;
    block->size = size;
    set_size(remainder, rest);
    bin_insert(merge_free(remainder));
}

static struct block *find(size_t size)
{
    for (int i = bin_index(size); i < BIN_COUNT; i++)
        for (struct free_block *entry = bins[i]; entry; entry = entry->next)
            if (entry->head.size >= size) {
                bin_remove(&entry->head);
                return &entry->head;
            }
    return NULL;
}

static struct block *grow(size_t size)
{
    size_t missing = size;
    if (last && last->magic == MAGIC_FREE)
        missing -= last->size;
    missing = (missing + PAGE - 1) & ~(size_t)(PAGE - 1);

    size_t bytes = missing > GROW_BYTES ? missing : GROW_BYTES;
    struct block *block = heap_extend(bytes);
    if (!block && bytes > missing) {
        bytes = missing;
        block = heap_extend(bytes);
    }
    if (!block)
        return NULL;

    if (!heap_start)
        heap_start = (char *)block;
    heap_end = (char *)block + bytes;
    statistics.size += bytes;
    block->size = bytes;
    block->previous_size = last ? last->size : 0;
    last = block;
    return merge_free(block);
}

/* Freies Ende des Heaps an den Kernel zurückgeben */
static void trim(struct block *block)
{
    if (block != last || block->size < TRIM_BYTES)
        return;
    size_t bytes = (block->size - GROW_BYTES) & ~(size_t)(PAGE - 1);
    block->size -= bytes;
    heap_end -= bytes;
    statistics.size -= bytes;
    heap_release(bytes);
}

static size_t block_size(size_t size)
{
    size = (size + sizeof(struct block) + ALIGNMENT - 1) & ~(size_t)(ALIGNMENT - 1);
    return size < MIN_BLOCK ? MIN_BLOCK : size;
}

/* Block zu einem Zeiger, NULL nach gemeldetem Fehler */
static struct block *checked_block(void *memory)
{
    struct block *block = (struct block *)((char *)memory - sizeof(struct block));
    const char *reason = NULL;
    if ((uintptr_t)memory % ALIGNMENT || (char *)memory <= heap_start || (char *)memory >= heap_end)
        reason = "Ungültiger Zeiger";
    else if (block->magic == MAGIC_FREE)
        reason = "Speicher doppelt freigegeben";
    else if (block->magic != MAGIC_USED)
        reason = "Ungültiger Zeiger oder überschriebener Block";
    else if (block != last && ((char *)block + block->size >= heap_end
                               || block_after(block)->previous_size != block->size))
        reason = "Über das Ende des Blocks geschrieben";
    if (!reason)
        return block;
    heap_error(reason, memory);
    return NULL;
}

void *malloc(size_t size)
{
    if (size > SIZE_MAX / 2)
        return NULL;
    size = block_size(size);
    struct block *block = find(size);
    if (!block)
        block = grow(size);
    if (!block)
        return NULL;
    block->magic = MAGIC_USED;
    split(block, size);
    statistics.used += block->size;
    statistics.blocks++;
    return block + 1;
}

void free(void *memory)
{
    if (!memory)
        return;
    struct block *block = checked_block(memory);
    if (!block)
        return;
    statistics.used -= block->size;
    statistics.blocks--;
    block = merge_free(block);
    trim(block);
    bin_insert(block);
}

void *calloc(size_t count, size_t size)
{
    size_t bytes;
    if (__builtin_mul_overflow(count, size, &bytes))
        return NULL;
    void *memory = malloc(bytes);
    if (memory)
        memset(memory, 0, bytes);
    return memory;
}

void *realloc(void *memory, size_t size)
{
    if (!memory)
        return malloc(size);
    struct block *block = checked_block(memory);
    if (!block || size > SIZE_MAX / 2)
        return NULL;

    size_t needed = block_size(size);
    size_t old = block->size;
    struct block *next = block_after(block);
    if (block->size < needed && next && next->magic == MAGIC_FREE
        && block->size + next->size >= needed) {
        bin_remove(next);
        absorb_next(block);
    }
    if (block->size >= needed) {
        split(block, needed);
        statistics.used += block->size - old;
        return memory;
    }

    void *copy = malloc(size);
    if (!copy)
        return NULL;
    memcpy(copy, memory, old - sizeof(struct block));
    free(memory);
    return copy;
}
