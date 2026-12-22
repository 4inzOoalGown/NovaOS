#pragma once
#include <stddef.h>

/* Wird vom Kernel bereitgestellt; bytes ist ein Vielfaches von 4096 */
void *heap_extend(size_t bytes);        /* wächst zusammenhängend, NULL bei Speichermangel */
void heap_release(size_t bytes);        /* gibt das Ende des Heaps zurück */
void heap_error(const char *reason, const void *address);

struct heap_statistics {
    size_t size;        /* vom Kernel angefordert */
    size_t used;        /* belegt, inklusive Verwaltung */
    size_t blocks;      /* belegte Blöcke */
};

struct heap_statistics heap_statistics(void);
