#pragma once
#include <nova/interrupts.h>

__attribute__((noreturn, format(printf, 3, 4)))
void panic_at(const char *file, int line, const char *format, ...);

__attribute__((noreturn))
void panic_exception(const struct interrupt_frame *frame);

#define panic(...) panic_at(__FILE__, __LINE__, __VA_ARGS__)
#define ASSERT(condition) \
    do { if (!(condition)) panic("Bedingung verletzt: %s", #condition); } while (0)
