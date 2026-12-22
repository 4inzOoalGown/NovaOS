/* VGA-Textmodus 80x25 */
#include <nova/io.h>
#include <nova/memory.h>
#include <nova/vga.h>
#include <string.h>

#define CRTC_INDEX       0x3D4
#define CRTC_DATA        0x3D5
#define ATTRIBUTE_PORT   0x3C0
#define ATTRIBUTE_READ   0x3C1
#define INPUT_STATUS     0x3DA
#define DAC_WRITE_INDEX  0x3C8
#define DAC_DATA         0x3C9

static volatile uint16_t *const cells = (volatile uint16_t *)(KERNEL_BASE + 0xB8000);

/* RGB, 0 bis 255 */
static const uint8_t palette[16][3] = {
    {  10,  14,  39 }, {  48,  74, 168 }, {  46, 160, 103 }, {  20, 148, 160 },
    { 176,  38,  62 }, { 122,  72, 214 }, { 214, 130,  52 }, { 200, 206, 226 },
    {  96, 106, 146 }, {  92, 142, 255 }, {  96, 224, 150 }, {  64, 224, 224 },
    { 255, 104, 124 }, { 180, 136, 255 }, { 255, 212, 102 }, { 255, 255, 255 },
};

static uint8_t attribute_read(uint8_t index)
{
    inb(INPUT_STATUS);
    outb(ATTRIBUTE_PORT, index);
    uint8_t value = inb(ATTRIBUTE_READ);
    inb(INPUT_STATUS);
    outb(ATTRIBUTE_PORT, 0x20);
    return value;
}

static void attribute_write(uint8_t index, uint8_t value)
{
    inb(INPUT_STATUS);
    outb(ATTRIBUTE_PORT, index);
    outb(ATTRIBUTE_PORT, value);
    outb(ATTRIBUTE_PORT, 0x20);
}

void vga_init(void)
{
    /* 16 Hintergrundfarben statt Blinken */
    attribute_write(0x10, attribute_read(0x10) & (uint8_t)~0x08);

    for (uint8_t i = 0; i < 16; i++) {
        outb(DAC_WRITE_INDEX, attribute_read(i) & 0x3F);
        for (int channel = 0; channel < 3; channel++)
            outb(DAC_DATA, palette[i][channel] >> 2);
    }
}

void vga_put(int row, int column, uint8_t glyph, uint8_t attribute)
{
    cells[row * VGA_COLUMNS + column] = (uint16_t)(attribute << 8 | glyph);
}

void vga_fill(int row, int rows, uint8_t attribute)
{
    for (int i = row * VGA_COLUMNS; i < (row + rows) * VGA_COLUMNS; i++)
        cells[i] = (uint16_t)(attribute << 8 | ' ');
}

void vga_scroll(uint8_t attribute)
{
    memmove((void *)cells, (const void *)(cells + VGA_COLUMNS),
            (VGA_ROWS - 1) * VGA_COLUMNS * sizeof(uint16_t));
    vga_fill(VGA_ROWS - 1, 1, attribute);
}

void vga_set_cursor(int row, int column)
{
    uint16_t position = (uint16_t)(row * VGA_COLUMNS + column);
    outb(CRTC_INDEX, 0x0E);
    outb(CRTC_DATA, (uint8_t)(position >> 8));
    outb(CRTC_INDEX, 0x0F);
    outb(CRTC_DATA, (uint8_t)position);
}

void vga_show_cursor(int visible)
{
    outb(CRTC_INDEX, 0x0A);
    outb(CRTC_DATA, visible ? 0x0D : 0x20);
    outb(CRTC_INDEX, 0x0B);
    outb(CRTC_DATA, 0x0F);
}
