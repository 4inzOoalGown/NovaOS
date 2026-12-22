#pragma once
#include <nova/bootinfo.h>
#include <stddef.h>
#include <stdint.h>

#define MEMORY_USABLE 1

/* Speicherkarte des BIOS (E820) */
void memory_init(const struct boot_info *boot);
size_t memory_region_count(void);
const struct memory_region *memory_region_at(size_t index);
const char *memory_type_name(uint32_t type);
uint64_t memory_usable_bytes(void);

/* Vom Kernel belegter Speicher: Code, Daten und Stack */
uint32_t memory_kernel_start(void);
uint32_t memory_kernel_bytes(void);
