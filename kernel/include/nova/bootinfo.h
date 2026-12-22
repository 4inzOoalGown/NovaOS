#pragma once
#include <stdint.h>

#define BOOTINFO_MAGIC 0x41564F4E   /* "NOVA" */

struct memory_region {
    uint64_t base, length;
    uint32_t type, attributes;
};

/* Übergabe von Stufe 2, siehe boot/stage2.asm */
struct boot_info {
    uint32_t magic;
    uint32_t drive;
    uint32_t region_count;
    uint32_t reserved;
    struct memory_region regions[];
};
