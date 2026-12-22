#pragma once
#include <nova/vga.h>
#include <stdarg.h>
#include <stdint.h>

/* Textkonsole: UTF-8, Farben, Scrollen; Ausgabe wird auf COM1 gespiegelt */
void console_init(void);
void console_clear(void);
void console_set_color(enum color foreground);
void console_write(const char *text);
void console_get_position(int *row, int *column);
void console_set_position(int row, int column);
void console_scroll(void);

/* Einzelne Zelle zeichnen, ohne Cursor und ohne COM1 */
void console_put_cell(int row, int column, uint32_t codepoint, enum color foreground);

void kprintf(const char *format, ...) __attribute__((format(printf, 1, 2)));
void kprintf_color(enum color foreground, const char *format, ...)
    __attribute__((format(printf, 2, 3)));

/* Kernelprotokoll mit Zeitstempel, nur auf COM1 */
void klog(const char *format, ...) __attribute__((format(printf, 1, 2)));
