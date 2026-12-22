#pragma once
#include <stdbool.h>
#include <stddef.h>

/* Eingabe relativ zu base in einen absoluten Pfad ohne "." und ".." umwandeln */
bool path_resolve(const char *base, const char *input, char *out, size_t size);

/* Letzter Teil eines Pfads */
const char *path_name(const char *path);
