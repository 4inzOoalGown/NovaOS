/* Physische Speicherverwaltung: ein Bit pro Seitenrahmen, 1 = belegt */
#include <nova/memory.h>
#include <nova/panic.h>
#include <string.h>

#define FRAMES_MAX    0x100000u     /* 4 GiB */
#define FRAME_LOW_END 0x20000u      /* 512 MiB */
#define FIRST_MIB     0x100u
#define EARLY_LIMIT   0x400000u     /* Reichweite der ersten Seitentabelle */

static uint32_t *bitmap;
static uint32_t frame_count, total, available;
static uint32_t low_hint, high_hint;

static bool is_used(uint32_t frame)
{
    return bitmap[frame / 32] >> frame % 32 & 1;
}

static void mark(uint32_t first, uint32_t end, bool used)
{
    for (uint32_t frame = first; frame < end && frame < frame_count; frame++) {
        if (is_used(frame) == used)
            continue;
        bitmap[frame / 32] ^= 1u << frame % 32;
        available += used ? -1u : 1u;
    }
}

static uint32_t round_down(uint64_t address)
{
    uint64_t frame = address / PAGE_SIZE;
    return frame < FRAMES_MAX ? (uint32_t)frame : FRAMES_MAX;
}

static uint32_t round_up(uint64_t address)
{
    return round_down(address + PAGE_SIZE - 1);
}

/* Bitmap direkt hinter den Kernel legen */
static uint32_t place_bitmap(void)
{
    uint32_t start = (memory_kernel_end() + PAGE_SIZE - 1) & ~(PAGE_SIZE - 1);
    uint32_t end = start + (frame_count + 31) / 32 * 4;
    for (size_t i = 0; i < memory_region_count(); i++) {
        const struct memory_region *region = memory_region_at(i);
        if (region->type == MEMORY_USABLE && region->base <= memory_kernel_start()
            && region->base + region->length >= end && end <= EARLY_LIMIT) {
            bitmap = physical_to_virtual(start);
            memset(bitmap, 0xFF, end - start);
            return end;
        }
    }
    panic("Zu wenig Arbeitsspeicher ab 1 MiB");
}

void frames_init(void)
{
    for (size_t i = 0; i < memory_region_count(); i++) {
        const struct memory_region *region = memory_region_at(i);
        uint32_t end = round_down(region->base + region->length);
        if (region->type == MEMORY_USABLE && end > frame_count)
            frame_count = end;
    }
    uint32_t reserved_end = place_bitmap();

    /* Überlappen sich Bereiche, gilt der gesperrte */
    for (size_t i = 0; i < memory_region_count(); i++) {
        const struct memory_region *region = memory_region_at(i);
        if (region->type == MEMORY_USABLE)
            mark(round_up(region->base), round_down(region->base + region->length), false);
    }
    for (size_t i = 0; i < memory_region_count(); i++) {
        const struct memory_region *region = memory_region_at(i);
        if (region->type != MEMORY_USABLE)
            mark(round_down(region->base), round_up(region->base + region->length), true);
    }
    total = available;

    mark(0, FIRST_MIB, true);
    mark(round_down(memory_kernel_start()), round_up(reserved_end), true);
    high_hint = FRAME_LOW_END / 32;
}

/* Freien Rahmen im Bereich [first, end) suchen, ab dem Wort *hint */
static uint32_t find(uint32_t first, uint32_t end, uint32_t *hint)
{
    if (end > frame_count)
        end = frame_count;
    for (uint32_t word = *hint; word * 32 < end; word++) {
        if (bitmap[word] == 0xFFFFFFFF)
            continue;
        uint32_t frame = word * 32 + (uint32_t)__builtin_ctz(~bitmap[word]);
        if (frame >= end)
            break;
        *hint = word;
        return frame;
    }
    *hint = end > first ? end / 32 : first / 32;
    return 0;
}

uint32_t frame_alloc(enum frame_zone zone)
{
    uint32_t frame = 0;
    if (zone == FRAME_ANY)
        frame = find(FRAME_LOW_END, FRAMES_MAX, &high_hint);
    if (!frame)
        frame = find(0, FRAME_LOW_END, &low_hint);
    if (!frame)
        return 0;
    mark(frame, frame + 1, true);
    return frame * PAGE_SIZE;
}

void frame_free(uint32_t physical)
{
    uint32_t frame = physical / PAGE_SIZE;
    ASSERT(physical % PAGE_SIZE == 0 && frame >= FIRST_MIB && frame < frame_count);
    ASSERT(is_used(frame));
    mark(frame, frame + 1, false);

    uint32_t *hint = frame < FRAME_LOW_END ? &low_hint : &high_hint;
    if (frame / 32 < *hint)
        *hint = frame / 32;
}

uint32_t frames_total(void)
{
    return total;
}

uint32_t frames_available(void)
{
    return available;
}

uint32_t frames_end(void)
{
    return frame_count < FRAMES_MAX ? frame_count * PAGE_SIZE : 0xFFFFF000u;
}
