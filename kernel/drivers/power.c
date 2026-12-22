/* Neustart und Ausschalten */
#include <nova/acpi.h>
#include <nova/gdt.h>
#include <nova/io.h>
#include <nova/power.h>
#include <nova/timer.h>

void power_reboot(void)
{
    acpi_reset();
    timer_sleep(50);

    /* Tastaturcontroller */
    for (int i = 0; i < 100000 && (inb(0x64) & 0x02); i++)
        io_wait();
    outb(0x64, 0xFE);
    timer_sleep(200);

    /* Letzter Ausweg: Triple Fault */
    const struct descriptor_table empty = { 0, 0 };
    interrupts_disable();
    __asm__ volatile("lidt %0; int3" : : "m"(empty));
    cpu_halt();
}

void power_off(void)
{
    acpi_power_off();
}
