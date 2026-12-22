#pragma once
#include <stdint.h>

#define SELECTOR_CODE         0x08
#define SELECTOR_DATA         0x10
#define SELECTOR_TASK         0x18
#define SELECTOR_DOUBLE_FAULT 0x20

struct descriptor_table {
    uint16_t limit;
    uint32_t base;
} __attribute__((packed));

/* Task State Segment */
struct task_state {
    uint32_t link, esp0, ss0, esp1, ss1, esp2, ss2;
    uint32_t cr3, eip, eflags, eax, ecx, edx, ebx, esp, ebp, esi, edi;
    uint32_t es, cs, ss, ds, fs, gs, ldt;
    uint16_t trap, io_map;
} __attribute__((packed));

void gdt_init(void);

/* Zustand vor einem Doppelfehler */
const struct task_state *gdt_interrupted_task(void);
