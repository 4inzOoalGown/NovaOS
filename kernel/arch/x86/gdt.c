/* Global Descriptor Table: flaches Speichermodell */
#include <nova/gdt.h>

void gdt_load(const struct descriptor_table *table);

static const uint64_t gdt[] = {
    0,
    0x00CF9A000000FFFFull,  /* Kernel-Code */
    0x00CF92000000FFFFull,  /* Kernel-Daten */
};

void gdt_init(void)
{
    const struct descriptor_table table = { sizeof(gdt) - 1, (uint32_t)gdt };
    gdt_load(&table);
}
