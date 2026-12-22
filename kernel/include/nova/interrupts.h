#pragma once
#include <stdint.h>

struct interrupt_frame {
    uint32_t gs, fs, es, ds;
    uint32_t edi, esi, ebp, esp, ebx, edx, ecx, eax;
    uint32_t vector, error;
    uint32_t eip, cs, eflags;
};

#define VECTOR_DOUBLE_FAULT 8
#define VECTOR_PAGE_FAULT   14

/* Von vector bis eflags, also bis zum Stack vor dem Interrupt */
#define INTERRUPT_FRAME_TAIL 20

typedef void (*irq_handler)(void);

void interrupts_init(void);
void irq_register(uint8_t irq, irq_handler handler);

/* Läuft als eigener Task mit eigenem Stack */
__attribute__((noreturn)) void interrupts_double_fault(void);
