#pragma once
#include <stdbool.h>
#include <stdint.h>

#define PIC_VECTOR_BASE 32

void pic_init(void);
void pic_unmask(uint8_t irq);
void pic_acknowledge(uint8_t irq);
bool pic_is_spurious(uint8_t irq);
