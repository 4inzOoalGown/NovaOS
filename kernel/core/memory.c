/* Speicherkarte; Verwaltung folgt in Phase 3 */
#include <nova/memory.h>
#include <string.h>

#define MAX_REGIONS 64

extern const char __kernel_start[], __kernel_end[];

static struct memory_region regions[MAX_REGIONS];
static size_t region_count;

void memory_init(const struct boot_info *boot)
{
    region_count = boot->region_count < MAX_REGIONS ? boot->region_count : MAX_REGIONS;
    memcpy(regions, boot->regions, region_count * sizeof(regions[0]));

    for (size_t i = 1; i < region_count; i++) {
        struct memory_region current = regions[i];
        size_t j = i;
        for (; j > 0 && regions[j - 1].base > current.base; j--)
            regions[j] = regions[j - 1];
        regions[j] = current;
    }
}

size_t memory_region_count(void)
{
    return region_count;
}

const struct memory_region *memory_region_at(size_t index)
{
    return &regions[index];
}

const char *memory_type_name(uint32_t type)
{
    switch (type) {
    case MEMORY_USABLE: return "nutzbar";
    case 2: return "reserviert";
    case 3: return "ACPI-Tabellen";
    case 4: return "ACPI-NVS";
    case 5: return "defekt";
    }
    return "unbekannt";
}

uint64_t memory_usable_bytes(void)
{
    uint64_t total = 0;
    for (size_t i = 0; i < region_count; i++)
        if (regions[i].type == MEMORY_USABLE)
            total += regions[i].length;
    return total;
}

uint32_t memory_kernel_start(void)
{
    return (uint32_t)__kernel_start;
}

uint32_t memory_kernel_bytes(void)
{
    return (uint32_t)(__kernel_end - __kernel_start);
}
