#pragma once
#include <stdarg.h>
#include <stddef.h>

/* Formate: %d %i %u %x %X %p %c %s %% mit Flags - 0 +, Breite, .Genauigkeit, l, ll, z */
int vsnprintf(char *buffer, size_t size, const char *format, va_list args);
int snprintf(char *buffer, size_t size, const char *format, ...)
    __attribute__((format(printf, 3, 4)));
