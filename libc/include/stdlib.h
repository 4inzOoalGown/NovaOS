#pragma once
#include <stdbool.h>
#include <stddef.h>
#include <stdint.h>

/* Zahl lesen, Basis 10 oder 0x für 16; false bei ungültiger Eingabe */
bool parse_u32(const char *text, uint32_t *value);

/* Heap, Ergebnisse auf 16 Bytes ausgerichtet, NULL bei Speichermangel */
void *malloc(size_t size);
void *calloc(size_t count, size_t size);
void *realloc(void *memory, size_t size);
void free(void *memory);

/* Sortiert an Ort und Stelle (Heapsort) */
void qsort(void *base, size_t count, size_t size, int (*compare)(const void *, const void *));
