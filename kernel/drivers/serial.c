/* Serielle Schnittstelle (UART 16550) */
#include <nova/io.h>
#include <nova/serial.h>
#include <stdbool.h>

#define COM1 0x3F8

static bool present;

void serial_init(void)
{
    outb(COM1 + 1, 0x00);
    outb(COM1 + 3, 0x80);
    outb(COM1 + 0, 0x01);
    outb(COM1 + 1, 0x00);
    outb(COM1 + 3, 0x03);
    outb(COM1 + 2, 0xC7);

    /* Selbsttest per Loopback */
    outb(COM1 + 4, 0x1E);
    outb(COM1, 0xAE);
    for (int i = 0; i < 1000 && !(inb(COM1 + 5) & 0x01); i++)
        io_wait();
    present = inb(COM1) == 0xAE;
    outb(COM1 + 4, 0x0F);
}

static void put(char c)
{
    for (int i = 0; i < 100000; i++) {
        if (inb(COM1 + 5) & 0x20) {
            outb(COM1, (uint8_t)c);
            return;
        }
    }
    present = false;
}

void serial_write(const char *text)
{
    for (; present && *text; text++) {
        if (*text == '\n')
            put('\r');
        put(*text);
    }
}
