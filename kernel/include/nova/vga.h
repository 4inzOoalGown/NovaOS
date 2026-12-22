#pragma once
#include <stdint.h>

#define VGA_COLUMNS 80
#define VGA_ROWS    25

/* NovaOS-Farbpalette */
enum color {
    COLOR_NIGHT, COLOR_BLUE, COLOR_GREEN, COLOR_TEAL,
    COLOR_RED, COLOR_PURPLE, COLOR_ORANGE, COLOR_TEXT,
    COLOR_MUTED, COLOR_LIGHT_BLUE, COLOR_LIGHT_GREEN, COLOR_CYAN,
    COLOR_LIGHT_RED, COLOR_VIOLET, COLOR_YELLOW, COLOR_WHITE,
};

#define VGA_ATTRIBUTE(foreground, background) ((uint8_t)((background) << 4 | (foreground)))

void vga_init(void);
void vga_put(int row, int column, uint8_t glyph, uint8_t attribute);
void vga_fill(int row, int rows, uint8_t attribute);
void vga_scroll(uint8_t attribute);
void vga_set_cursor(int row, int column);
void vga_show_cursor(int visible);
