/* Systemtimer (PIT 8253/8254) */
#include <nova/interrupts.h>
#include <nova/io.h>
#include <nova/timer.h>

#define PIT_FREQUENCY 1193182
#define TIMER_HZ      1000

static volatile uint32_t ticks;

static void timer_interrupt(void)
{
    ticks++;
}

void timer_init(void)
{
    uint16_t divisor = (PIT_FREQUENCY + TIMER_HZ / 2) / TIMER_HZ;
    outb(0x43, 0x34);
    outb(0x40, (uint8_t)divisor);
    outb(0x40, (uint8_t)(divisor >> 8));
    irq_register(0, timer_interrupt);
}

uint32_t timer_milliseconds(void)
{
    return ticks;
}

void timer_sleep(uint32_t milliseconds)
{
    uint32_t start = ticks;
    while (ticks - start < milliseconds)
        cpu_idle();
}
