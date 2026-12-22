#pragma once
#include <stddef.h>

#define LINE_MAX_CHARS 240
#define LINE_MAX_BYTES (LINE_MAX_CHARS * 3 + 1)
#define HISTORY_SIZE   32

/* Vorschlag Nummer index für word, das hinter before steht; NULL am Ende der Liste.
 * Vorschläge mit "/" am Ende sind Ordner und werden nicht abgeschlossen */
typedef const char *(*completion_source)(const char *before, const char *word, size_t index);

/* Eingabezeile mit Cursor, Historie und Autovervollständigung */
void lineedit_read(void (*print_prompt)(void), completion_source source,
                   char *out, size_t size);

/* Historie, index 0 = ältester Eintrag */
size_t history_count(void);
const char *history_at(size_t index);
void history_clear(void);
