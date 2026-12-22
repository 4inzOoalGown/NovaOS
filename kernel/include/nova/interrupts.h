#pragma once
#include <stdint.h>

struct interrupt_frame {
    uint32_t gs, fs, es, ds;
    uint32_t edi, esi, ebp, esp, ebx, edx, ecx, eax;
    uint32_t vector, error;
    uint32_t eip, cs, eflags;
};

typedef void (*irq_handler)(void);

void interrupts_init(void);
void irq_register(uint8_t irq, irq_handler handler);
