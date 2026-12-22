/* Selbsttest der Speicherverwaltung */
#include <heap.h>
#include <nova/memory.h>
#include <stdlib.h>
#include <string.h>

#define FRAME_COUNT 256
#define BLOCK_COUNT 400
#define LARGE_BLOCK 0x100000u

static uint32_t next_random(uint32_t *state)
{
    *state = *state * 1664525u + 1013904223u;
    return *state >> 16;
}

/* Rahmen sind verschieden und behalten ihren Inhalt */
static const char *test_frames(void)
{
    static uint32_t frames[FRAME_COUNT];
    uint32_t before = frames_available();
    uint32_t count = 0;
    for (; count < FRAME_COUNT; count++) {
        uint32_t i = count;
        frames[i] = frame_alloc(FRAME_LOW);
        if (!frames[i])
            break;
        uint32_t *words = physical_to_virtual(frames[i]);
        for (uint32_t j = 0; j < PAGE_SIZE / 4; j++)
            words[j] = frames[i] ^ j;
    }
    bool intact = frames_available() == before - count;
    for (uint32_t i = 0; i < count; i++) {
        const uint32_t *words = physical_to_virtual(frames[i]);
        for (uint32_t j = 0; j < PAGE_SIZE / 4; j++)
            intact = intact && words[j] == (frames[i] ^ j);
        frame_free(frames[i]);
    }
    if (count < FRAME_COUNT)
        return "Seitenrahmen: zu wenig freier Speicher";
    return intact && frames_available() == before ? NULL : "Seitenrahmen: Inhalt verändert";
}

/* Ein Rahmen an zwei Adressen zeigt denselben Inhalt */
static const char *test_paging(void)
{
    const uint32_t address = DEVICE_LIMIT - PAGE_SIZE;
    uint32_t frame = frame_alloc(FRAME_LOW);
    if (!frame)
        return "Paging: kein Speicher";
    if (!page_map(address, frame, PAGE_WRITE)) {
        frame_free(frame);
        return "Paging: Seite nicht einblendbar";
    }
    volatile uint32_t *mapped = (volatile uint32_t *)address;
    volatile uint32_t *direct = physical_to_virtual(frame);
    *mapped = 0x4E4F5641;
    bool same = *direct == 0x4E4F5641;
    *direct = 0x12345678;
    same = same && *mapped == 0x12345678;
    bool removed = page_unmap(address) == frame && !page_lookup(address);
    frame_free(frame);
    return same && removed ? NULL : "Paging: falsche Zuordnung";
}

/* Zufällige Größen, Freigabe in gemischter Reihenfolge */
static const char *test_heap(void)
{
    static uint8_t *blocks[BLOCK_COUNT];
    static uint32_t sizes[BLOCK_COUNT];
    struct heap_statistics before = heap_statistics();
    uint32_t random = 1;
    bool intact = true, enough = true;

    for (uint32_t round = 0; round < 3; round++) {
        for (uint32_t i = round; i < BLOCK_COUNT; i += round + 1) {
            for (uint32_t j = 0; blocks[i] && j < sizes[i]; j++)
                intact = intact && blocks[i][j] == (uint8_t)(i + j);
            free(blocks[i]);
            sizes[i] = next_random(&random) % (i % 10 ? 500 : 20000) + 1;
            blocks[i] = malloc(sizes[i]);
            if (!blocks[i]) {
                sizes[i] = 0;
                enough = false;
            }
            for (uint32_t j = 0; j < sizes[i]; j++)
                blocks[i][j] = (uint8_t)(i + j);
        }
    }
    for (uint32_t i = 0; i < BLOCK_COUNT; i++) {
        uint32_t index = i * 7 % BLOCK_COUNT;
        for (uint32_t j = 0; j < sizes[index]; j++)
            intact = intact && blocks[index][j] == (uint8_t)(index + j);
        free(blocks[index]);
        blocks[index] = NULL;
    }
    if (!enough)
        return "Heap: zu wenig freier Speicher";
    struct heap_statistics after = heap_statistics();
    return intact && after.used == before.used && after.blocks == before.blocks
        ? NULL : "Heap: Inhalt verändert";
}

/* Heap bis zur Grenze füllen, danach ist alles wieder frei */
static uint32_t fill_heap(void)
{
    uint32_t count = 0;
    void **list = NULL;
    for (void **block; (block = malloc(LARGE_BLOCK)); count++) {
        *block = list;
        list = block;
    }
    while (list) {
        void **next = *list;
        free(list);
        list = next;
    }
    return count;
}

static const char *test_exhaustion(void)
{
    uint32_t first = fill_heap();       /* legt auch die Seitentabellen an */
    uint32_t available = frames_available();
    uint32_t second = fill_heap();
    return first && first == second && frames_available() == available
        ? NULL : "Heap: Speicher nicht vollständig zurückgegeben";
}

const char *memory_self_test(void)
{
    const char *error = test_frames();
    if (!error)
        error = test_paging();
    if (!error)
        error = test_heap();
    if (!error)
        error = test_exhaustion();
    return error;
}
