#pragma once
#include <stdint.h>

#define SELECTOR_CODE 0x08
#define SELECTOR_DATA 0x10

struct descriptor_table {
    uint16_t limit;
    uint32_t base;
} __attribute__((packed));

void gdt_init(void);
