/* Virtuelle Speicherverwaltung: Seitenverzeichnis des Kernels */
#include <nova/memory.h>
#include <nova/panic.h>
#include <string.h>

#define TABLE_SPAN  0x400000u       /* 4 MiB pro Seitentabelle */
#define LOW_MEMORY  0x20000000u     /* 512 MiB */
#define FRAME_MASK  0xFFFFF000u

/* aus entry.asm */
extern uint32_t kernel_page_directory[1024];
extern uint32_t kernel_page_table[1024];
extern const char kernel_stack_guard[];

extern const char __kernel_start[], __data_start[];

static uint32_t direct_end = TABLE_SPAN;    /* Ende des direkt eingeblendeten Speichers */
static uint32_t device_next = DEVICE_START;

static void flush_page(uint32_t virtual)
{
    __asm__ volatile("invlpg (%0)" : : "r"(virtual) : "memory");
}

static void flush_all(void)
{
    uint32_t cr3;
    __asm__ volatile("mov %%cr3, %0; mov %0, %%cr3" : "=r"(cr3) : : "memory");
}

static uint32_t *find_entry(uint32_t virtual, bool create)
{
    uint32_t *directory_entry = &kernel_page_directory[virtual / TABLE_SPAN];
    if (!(*directory_entry & PAGE_PRESENT)) {
        if (!create)
            return NULL;
        uint32_t table = frame_alloc(FRAME_LOW);
        if (!table)
            return NULL;
        ASSERT(table < direct_end);
        memset(physical_to_virtual(table), 0, PAGE_SIZE);
        *directory_entry = table | PAGE_PRESENT | PAGE_WRITE;
    }
    uint32_t *table = physical_to_virtual(*directory_entry & FRAME_MASK);
    return &table[virtual / PAGE_SIZE % 1024];
}

bool page_map(uint32_t virtual, uint32_t physical, uint32_t flags)
{
    uint32_t *entry = find_entry(virtual, true);
    if (!entry)
        return false;
    ASSERT(!(*entry & PAGE_PRESENT));
    *entry = (physical & FRAME_MASK) | flags | PAGE_PRESENT;
    return true;
}

uint32_t page_unmap(uint32_t virtual)
{
    uint32_t *entry = find_entry(virtual, false);
    if (!entry || !(*entry & PAGE_PRESENT))
        return 0;
    uint32_t physical = *entry & FRAME_MASK;
    *entry = 0;
    flush_page(virtual);
    return physical;
}

uint32_t page_lookup(uint32_t virtual)
{
    const uint32_t *entry = find_entry(virtual, false);
    return entry && *entry & PAGE_PRESENT ? *entry : 0;
}

void paging_init(void)
{
    /* Code und Konstanten nur lesbar */
    for (uint32_t address = (uint32_t)__kernel_start; address < (uint32_t)__data_start;
         address += PAGE_SIZE)
        kernel_page_table[(address - KERNEL_BASE) / PAGE_SIZE] &= ~PAGE_WRITE;

    kernel_page_table[((uint32_t)kernel_stack_guard - KERNEL_BASE) / PAGE_SIZE] = 0;

    /* Untere Hälfte ausblenden, Adresse 0 ist damit ungültig */
    kernel_page_directory[0] = 0;
    flush_all();

    uint32_t end = frames_end() < LOW_MEMORY ? frames_end() : LOW_MEMORY;
    for (; direct_end < end; direct_end += PAGE_SIZE)
        if (!page_map(KERNEL_BASE + direct_end, direct_end, PAGE_WRITE))
            panic("Kein Speicher für Seitentabellen");
}

void *device_map(uint32_t physical, size_t size)
{
    uint32_t last = physical + size - 1;
    if (!size || last < physical)
        return NULL;
    if (last < direct_end)
        return physical_to_virtual(physical);

    uint32_t offset = physical % PAGE_SIZE;
    uint32_t pages = (last / PAGE_SIZE) - (physical / PAGE_SIZE) + 1;
    if (pages > (DEVICE_LIMIT - device_next) / PAGE_SIZE)
        return NULL;
    uint32_t start = device_next;
    for (uint32_t i = 0; i < pages; i++) {
        if (page_map(start + i * PAGE_SIZE, physical - offset + i * PAGE_SIZE,
                     PAGE_WRITE | PAGE_UNCACHED))
            continue;
        while (i--)
            page_unmap(start + i * PAGE_SIZE);
        return NULL;
    }
    device_next = start + pages * PAGE_SIZE;
    return (void *)(start + offset);
}
