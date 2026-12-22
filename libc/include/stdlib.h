#pragma once
#include <stdbool.h>
#include <stdint.h>

/* Zahl lesen, Basis 10 oder 0x für 16; false bei ungültiger Eingabe */
bool parse_u32(const char *text, uint32_t *value);
