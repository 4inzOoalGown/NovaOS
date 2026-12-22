#pragma once
#include <stddef.h>
#include <stdint.h>

/* Nächstes Zeichen lesen und Zeiger weiterschieben, 0 am Textende */
uint32_t utf8_next(const char **text);

/* Zeichen schreiben, liefert Anzahl der Bytes (1 bis 4) */
size_t utf8_encode(uint32_t codepoint, char out[4]);

/* Anzahl der Zeichen */
size_t utf8_length(const char *text);
