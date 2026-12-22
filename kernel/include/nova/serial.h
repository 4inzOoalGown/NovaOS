#pragma once

/* Serielle Schnittstelle COM1, 115200 Baud, 8N1 */
void serial_init(void);
void serial_write(const char *text);
