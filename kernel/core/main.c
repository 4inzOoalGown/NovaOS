/* Kernelstart */
#include <nova/acpi.h>
#include <nova/bootinfo.h>
#include <nova/bootscreen.h>
#include <nova/console.h>
#include <nova/cpu.h>
#include <nova/gdt.h>
#include <nova/interrupts.h>
#include <nova/io.h>
#include <nova/keyboard.h>
#include <nova/memory.h>
#include <nova/panic.h>
#include <nova/rtc.h>
#include <nova/serial.h>
#include <nova/system.h>
#include <nova/terminal.h>
#include <nova/timer.h>
#include <nova/version.h>

void kernel_main(uint32_t magic, const struct boot_info *boot);

static uint32_t boot_drive;

uint32_t system_boot_drive(void)
{
    return boot_drive;
}

static bool timer_running(void)
{
    uint32_t start = timer_milliseconds();
    for (int i = 0; i < 1000000; i++) {
        if (timer_milliseconds() != start)
            return true;
        io_wait();
    }
    return false;
}

static bool clock_plausible(void)
{
    struct date_time now;
    rtc_read(&now);
    klog("Uhr: %04u-%02u-%02u %02u:%02u:%02u", now.year, now.month, now.day,
         now.hour, now.minute, now.second);
    return now.day >= 1 && now.day <= 31 && now.hour < 24 && now.minute < 60 && now.second < 60;
}

void kernel_main(uint32_t magic, const struct boot_info *boot)
{
    serial_init();
    console_init();
    klog("NovaOS %s (%s)", NOVA_VERSION, NOVA_BUILD);

    gdt_init();
    interrupts_init();
    if (magic != BOOTINFO_MAGIC || boot->magic != BOOTINFO_MAGIC)
        panic("Ungültige Startdaten vom Bootloader (%08x)", magic);
    boot_drive = boot->drive;

    bootscreen_begin();
    bootscreen_step("Segmente und Interrupts", STEP_OK);

    memory_init(boot);
    klog("Speicher: %llu KiB nutzbar, %u Bereiche", memory_usable_bytes() / 1024,
         memory_region_count());
    bootscreen_step("Speicherkarte", memory_region_count() ? STEP_OK : STEP_MISSING);

    cpu_init();
    bootscreen_step("Prozessorerkennung", cpu_get()->has_cpuid ? STEP_OK : STEP_MISSING);

    timer_init();
    interrupts_enable();
    if (!timer_running())
        panic("Systemtimer liefert keine Interrupts");
    bootscreen_step("Systemtimer (1000 Hz)", STEP_OK);

    bootscreen_step("PS/2-Tastatur", keyboard_init() ? STEP_OK : STEP_MISSING);
    bootscreen_step("ACPI", acpi_init() ? STEP_OK : STEP_MISSING);
    bootscreen_step("Echtzeituhr", clock_plausible() ? STEP_OK : STEP_FAILED);

    bootscreen_finish();
    console_clear();
    terminal_run();
}
