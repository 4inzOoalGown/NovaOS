/* Interruptcontroller 8259A */
#include <nova/io.h>
#include <nova/pic.h>

#define MASTER_COMMAND 0x20
#define MASTER_DATA    0x21
#define SLAVE_COMMAND  0xA0
#define SLAVE_DATA     0xA1

#define COMMAND_EOI      0x20
#define COMMAND_READ_ISR 0x0B

static void write(uint16_t port, uint8_t value)
{
    outb(port, value);
    io_wait();
}

void pic_init(void)
{
    write(MASTER_COMMAND, 0x11);
    write(SLAVE_COMMAND, 0x11);
    write(MASTER_DATA, PIC_VECTOR_BASE);
    write(SLAVE_DATA, PIC_VECTOR_BASE + 8);
    write(MASTER_DATA, 1 << 2);
    write(SLAVE_DATA, 2);
    write(MASTER_DATA, 0x01);
    write(SLAVE_DATA, 0x01);

    write(MASTER_DATA, 0xFF & ~(1 << 2));
    write(SLAVE_DATA, 0xFF);
}

void pic_unmask(uint8_t irq)
{
    uint16_t port = irq < 8 ? MASTER_DATA : SLAVE_DATA;
    outb(port, inb(port) & (uint8_t)~(1 << (irq & 7)));
}

void pic_acknowledge(uint8_t irq)
{
    if (irq >= 8)
        outb(SLAVE_COMMAND, COMMAND_EOI);
    outb(MASTER_COMMAND, COMMAND_EOI);
}

bool pic_is_spurious(uint8_t irq)
{
    if (irq != 7 && irq != 15)
        return false;
    uint16_t port = irq == 7 ? MASTER_COMMAND : SLAVE_COMMAND;
    outb(port, COMMAND_READ_ISR);
    if (inb(port) & 0x80)
        return false;
    if (irq == 15)
        outb(MASTER_COMMAND, COMMAND_EOI);
    return true;
}
