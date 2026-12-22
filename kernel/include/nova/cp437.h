#pragma once
#include <stdint.h>

/* Unicode-Zeichen in die VGA-Codepage 437 umsetzen, '?' falls nicht vorhanden */
uint8_t cp437_from_unicode(uint32_t codepoint);
