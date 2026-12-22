/* Textkonsole */
#include <nova/console.h>
#include <nova/cp437.h>
#include <nova/serial.h>
#include <nova/timer.h>
#include <stdio.h>
#include <utf8.h>

#define TAB_WIDTH 8

static int cursor_row;
static int cursor_column;
static uint8_t attribute = VGA_ATTRIBUTE(COLOR_TEXT, COLOR_NIGHT);

void console_init(void)
{
    vga_init();
    vga_show_cursor(1);
    console_clear();
}

void console_clear(void)
{
    vga_fill(0, VGA_ROWS, attribute);
    console_set_position(0, 0);
}

void console_set_color(enum color foreground)
{
    attribute = VGA_ATTRIBUTE(foreground, COLOR_NIGHT);
}

void console_get_position(int *row, int *column)
{
    *row = cursor_row;
    *column = cursor_column;
}

void console_set_position(int row, int column)
{
    cursor_row = row;
    cursor_column = column;
    vga_set_cursor(row, column);
}

void console_scroll(void)
{
    vga_scroll(attribute);
}

void console_put_cell(int row, int column, uint32_t codepoint, enum color foreground)
{
    vga_put(row, column, cp437_from_unicode(codepoint), VGA_ATTRIBUTE(foreground, COLOR_NIGHT));
}

static void new_line(void)
{
    cursor_column = 0;
    if (++cursor_row >= VGA_ROWS) {
        cursor_row = VGA_ROWS - 1;
        console_scroll();
    }
}

static void put(uint32_t codepoint)
{
    switch (codepoint) {
    case '\n':
        new_line();
        return;
    case '\r':
        cursor_column = 0;
        return;
    case '\t':
        do {
            put(' ');
        } while (cursor_column % TAB_WIDTH);
        return;
    }
    if (cursor_column >= VGA_COLUMNS)
        new_line();
    vga_put(cursor_row, cursor_column++, cp437_from_unicode(codepoint), attribute);
}

void console_write(const char *text)
{
    serial_write(text);
    uint32_t codepoint;
    while ((codepoint = utf8_next(&text)))
        put(codepoint);
    if (cursor_column < VGA_COLUMNS)
        vga_set_cursor(cursor_row, cursor_column);
}

static void write_formatted(const char *format, va_list args)
{
    char buffer[512];
    vsnprintf(buffer, sizeof(buffer), format, args);
    console_write(buffer);
}

void kprintf(const char *format, ...)
{
    va_list args;
    va_start(args, format);
    write_formatted(format, args);
    va_end(args);
}

void kprintf_color(enum color foreground, const char *format, ...)
{
    uint8_t previous = attribute;
    console_set_color(foreground);
    va_list args;
    va_start(args, format);
    write_formatted(format, args);
    va_end(args);
    attribute = previous;
}

void klog(const char *format, ...)
{
    char buffer[256];
    uint32_t now = timer_milliseconds();
    snprintf(buffer, sizeof(buffer), "[%5u.%03u] ", now / 1000, now % 1000);
    serial_write(buffer);

    va_list args;
    va_start(args, format);
    vsnprintf(buffer, sizeof(buffer), format, args);
    va_end(args);
    serial_write(buffer);
    serial_write("\n");
}
