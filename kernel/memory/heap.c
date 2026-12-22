/* Speicher für den Kernel-Heap (Verwaltung in libc/src/malloc.c) */
#include <heap.h>
#include <nova/memory.h>
#include <nova/panic.h>

static uint32_t heap_top = HEAP_START;

void *heap_extend(size_t bytes)
{
    if (bytes > HEAP_LIMIT - heap_top)
        return NULL;
    uint32_t start = heap_top;
    uint32_t end = start + bytes;
    for (; heap_top < end; heap_top += PAGE_SIZE) {
        uint32_t frame = frame_alloc(FRAME_ANY);
        if (frame && page_map(heap_top, frame, PAGE_WRITE))
            continue;
        if (frame)
            frame_free(frame);
        heap_release(heap_top - start);
        return NULL;
    }
    return (void *)start;
}

void heap_release(size_t bytes)
{
    uint32_t end = heap_top - bytes;
    while (heap_top > end) {
        heap_top -= PAGE_SIZE;
        frame_free(page_unmap(heap_top));
    }
}

void heap_error(const char *reason, const void *address)
{
    panic("Heap: %s (%p)", reason, address);
}
