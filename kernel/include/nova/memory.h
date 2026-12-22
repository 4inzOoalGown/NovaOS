#pragma once
#include <nova/bootinfo.h>
#include <stdbool.h>
#include <stddef.h>
#include <stdint.h>

#define PAGE_SIZE 4096u

/* Virtueller Adressraum des Kernels */
#define KERNEL_BASE   0xC0000000u   /* erste 512 MiB des Arbeitsspeichers */
#define HEAP_START    0xE0000000u
#define HEAP_LIMIT    0xF0000000u
#define DEVICE_START  0xF0000000u
#define DEVICE_LIMIT  0xFFC00000u

/* Speicherkarte des BIOS (E820) */
#define MEMORY_USABLE 1

void memory_init(const struct boot_info *boot);
size_t memory_region_count(void);
const struct memory_region *memory_region_at(size_t index);
const char *memory_type_name(uint32_t type);
uint32_t memory_unreachable_pages(void);     /* über 4 GiB, für den 32-Bit-Kernel unerreichbar */

/* Vom Kernel belegter Speicher: Code, Daten und Stack (physisch) */
uint32_t memory_kernel_start(void);
uint32_t memory_kernel_end(void);

/* Seitenrahmen: physischer Speicher in 4-KiB-Einheiten */
enum frame_zone {
    FRAME_LOW,      /* unter 512 MiB, über physical_to_virtual erreichbar */
    FRAME_ANY,
};

void frames_init(void);
uint32_t frame_alloc(enum frame_zone zone);     /* 0 = kein Speicher frei */
void frame_free(uint32_t physical);
uint32_t frames_total(void);
uint32_t frames_available(void);
uint32_t frames_end(void);                      /* Ende des nutzbaren Speichers */

/* Paging */
#define PAGE_PRESENT  0x001u
#define PAGE_WRITE    0x002u
#define PAGE_USER     0x004u
#define PAGE_UNCACHED 0x018u

void paging_init(void);
bool page_map(uint32_t virtual, uint32_t physical, uint32_t flags);
uint32_t page_unmap(uint32_t virtual);          /* liefert den Seitenrahmen, 0 = keiner */
uint32_t page_lookup(uint32_t virtual);         /* Tabelleneintrag, 0 = nicht vorhanden */

/* Beliebigen physischen Bereich einblenden (ACPI, Geräte), NULL bei Fehler */
void *device_map(uint32_t physical, size_t size);

static inline void *physical_to_virtual(uint32_t physical)
{
    return (void *)(physical + KERNEL_BASE);
}

/* Selbsttest für Seitenrahmen, Paging und Heap; NULL = bestanden, sonst der Fehler */
const char *memory_self_test(void);
