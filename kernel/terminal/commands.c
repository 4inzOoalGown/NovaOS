/* Terminalbefehle */
#include "commands.h"
#include "lineedit.h"
#include <nova/console.h>
#include <nova/cpu.h>
#include <nova/keyboard.h>
#include <nova/memory.h>
#include <nova/panic.h>
#include <nova/power.h>
#include <nova/rtc.h>
#include <nova/system.h>
#include <nova/timer.h>
#include <nova/version.h>
#include <stdio.h>
#include <string.h>

static void print_error(const char *text)
{
    kprintf_color(COLOR_LIGHT_RED, "%s\n", text);
}

static void print_field(const char *name, const char *value)
{
    kprintf_color(COLOR_VIOLET, "  %-16s", name);
    kprintf("%s\n", value);
}

static void format_uptime(char *out, size_t size)
{
    uint32_t seconds = timer_milliseconds() / 1000;
    snprintf(out, size, "%u:%02u:%02u", seconds / 3600, seconds / 60 % 60, seconds % 60);
}

static void format_mebibytes(char *out, size_t size, uint64_t bytes)
{
    uint64_t tenths = bytes * 10 / (1024 * 1024);
    snprintf(out, size, "%llu,%llu MiB", tenths / 10, tenths % 10);
}

/* help */
static void run_help(int argc, char **argv)
{
    if (argc > 1) {
        const struct command *command = command_find(argv[1]);
        if (!command) {
            print_error("Diesen Befehl gibt es nicht.");
            return;
        }
        kprintf_color(COLOR_CYAN, "%s", command->usage);
        kprintf("\n%s\n", command->description);
        return;
    }
    for (size_t i = 0; i < command_count; i++) {
        kprintf_color(COLOR_CYAN, "  %-10s", commands[i].name);
        kprintf("%s\n", commands[i].description);
    }
    kprintf_color(COLOR_MUTED, "\n  Tab vervollständigt, Pfeil hoch/runter blättert in der Historie.\n");
}

/* clear */
static void run_clear(int argc, char **argv)
{
    (void)argc;
    (void)argv;
    console_clear();
}

/* echo */
static void run_echo(int argc, char **argv)
{
    for (int i = 1; i < argc; i++) {
        console_write(argv[i]);
        if (i + 1 < argc)
            console_write(" ");
    }
    console_write("\n");
}

/* info */
static void run_info(int argc, char **argv)
{
    (void)argc;
    (void)argv;
    const struct cpu_info *cpu = cpu_get();
    char text[80];

    kprintf_color(COLOR_CYAN, "  NovaOS " NOVA_VERSION "\n");
    print_field("Kernel", "NovaOS-Kernel, eigenständig, C und Assembly");
    print_field("Architektur", "x86, 32-Bit Protected Mode");
    print_field("Prozessor", cpu->name[0] ? cpu->name : cpu->has_cpuid ? cpu->vendor : "unbekannt");
    format_mebibytes(text, sizeof(text), memory_usable_bytes());
    print_field("Arbeitsspeicher", text);
    snprintf(text, sizeof(text), "VGA-Text, %dx%d Zeichen", VGA_COLUMNS, VGA_ROWS);
    print_field("Anzeige", text);
    print_field("Tastatur", keyboard_layout_description());
    snprintf(text, sizeof(text), "BIOS-Laufwerk 0x%02X", system_boot_drive());
    print_field("Gestartet von", text);
    format_uptime(text, sizeof(text));
    print_field("Laufzeit", text);
}

/* version */
static void run_version(int argc, char **argv)
{
    (void)argc;
    (void)argv;
    kprintf("NovaOS %s (Build %s)\n", NOVA_VERSION, NOVA_BUILD);
}

/* time */
static void run_time(int argc, char **argv)
{
    (void)argc;
    (void)argv;
    struct date_time now;
    rtc_read(&now);
    kprintf("%02u:%02u:%02u\n", now.hour, now.minute, now.second);
}

/* date */
static void run_date(int argc, char **argv)
{
    static const char *const weekdays[] = {
        "Sonntag", "Montag", "Dienstag", "Mittwoch", "Donnerstag", "Freitag", "Samstag",
    };
    static const char *const months[] = {
        "Januar", "Februar", "März", "April", "Mai", "Juni", "Juli",
        "August", "September", "Oktober", "November", "Dezember",
    };
    (void)argc;
    (void)argv;
    struct date_time now;
    rtc_read(&now);
    kprintf("%s, %u. %s %u\n", weekdays[now.weekday], now.day, months[now.month - 1], now.year);
}

/* memory */
static void run_memory(int argc, char **argv)
{
    if (argc > 1 && strcmp(argv[1], "karte") == 0) {
        for (size_t i = 0; i < memory_region_count(); i++) {
            const struct memory_region *region = memory_region_at(i);
            kprintf_color(COLOR_MUTED, "  %010llx - %010llx", region->base,
                          region->base + region->length - 1);
            kprintf("  %10llu KiB  ", region->length / 1024);
            kprintf_color(region->type == MEMORY_USABLE ? COLOR_CYAN : COLOR_ORANGE, "%s\n",
                          memory_type_name(region->type));
        }
        return;
    }
    if (argc > 1) {
        print_error("Verwendung: memory [karte]");
        return;
    }

    char text[80];
    uint64_t usable = memory_usable_bytes();
    uint32_t kernel = memory_kernel_bytes();
    format_mebibytes(text, sizeof(text), usable);
    print_field("Nutzbar", text);
    snprintf(text, sizeof(text), "%u KiB ab 0x%08x", (kernel + 1023) / 1024, memory_kernel_start());
    print_field("Kernel", text);
    format_mebibytes(text, sizeof(text), usable > kernel ? usable - kernel : 0);
    print_field("Unbenutzt", text);
    kprintf_color(COLOR_MUTED, "  Die dynamische Speicherverwaltung folgt in Phase 3.\n");
}

/* cpu */
static void run_cpu(int argc, char **argv)
{
    static const struct {
        const char *name;
        uint8_t bit;
        bool in_ecx;
    } features[] = {
        { "FPU", 0, false }, { "TSC", 4, false }, { "PAE", 6, false }, { "APIC", 9, false },
        { "MMX", 23, false }, { "SSE", 25, false }, { "SSE2", 26, false }, { "SSE3", 0, true },
        { "SSSE3", 9, true }, { "SSE4.1", 19, true }, { "SSE4.2", 20, true }, { "AES", 25, true },
        { "AVX", 28, true },
    };
    (void)argc;
    (void)argv;
    const struct cpu_info *cpu = cpu_get();
    if (!cpu->has_cpuid) {
        print_error("Dieser Prozessor unterstützt CPUID nicht.");
        return;
    }

    char text[80];
    print_field("Name", cpu->name[0] ? cpu->name : "nicht angegeben");
    print_field("Hersteller", cpu->vendor);
    snprintf(text, sizeof(text), "Familie %u, Modell %u, Stepping %u", cpu->family, cpu->model,
             cpu->stepping);
    print_field("Typ", text);
    snprintf(text, sizeof(text), "%u, NovaOS nutzt davon 1", cpu->logical_processors);
    print_field("Log. Kerne", text);
    uint32_t khz = cpu_measure_khz();
    if (khz)
        snprintf(text, sizeof(text), "%u MHz (gemessen am Zeitstempelzähler)", (khz + 500) / 1000);
    print_field("Takt", khz ? text : "nicht messbar");
    print_field("64-Bit-fähig", cpu->long_mode ? "ja" : "nein");

    text[0] = '\0';
    for (size_t i = 0; i < sizeof(features) / sizeof(features[0]); i++) {
        uint32_t bits = features[i].in_ecx ? cpu->features_ecx : cpu->features_edx;
        if (bits >> features[i].bit & 1) {
            strlcat(text, features[i].name, sizeof(text));
            strlcat(text, " ", sizeof(text));
        }
    }
    print_field("Erweiterungen", text);
}

/* uptime */
static void run_uptime(int argc, char **argv)
{
    (void)argc;
    (void)argv;
    char text[32];
    format_uptime(text, sizeof(text));
    kprintf("%s\n", text);
}

/* keymap */
static void run_keymap(int argc, char **argv)
{
    if (argc > 1) {
        if (keyboard_set_layout(argv[1]))
            kprintf("Tastaturbelegung: %s\n", keyboard_layout_description());
        else
            print_error("Diese Tastaturbelegung gibt es nicht.");
        return;
    }
    const char *name, *description;
    for (size_t i = 0; (name = keyboard_layout_at(i, &description)); i++) {
        bool active = strcmp(name, keyboard_layout_name()) == 0;
        kprintf_color(active ? COLOR_CYAN : COLOR_TEXT, "%s %-4s%s\n", active ? " *" : "  ",
                      name, description);
    }
}

/* history */
static void run_history(int argc, char **argv)
{
    if (argc > 1 && strcmp(argv[1], "clear") == 0) {
        history_clear();
        return;
    }
    for (size_t i = 0; i < history_count(); i++) {
        kprintf_color(COLOR_MUTED, "%4u  ", i + 1);
        kprintf("%s\n", history_at(i));
    }
}

/* reboot */
static void run_reboot(int argc, char **argv)
{
    (void)argc;
    (void)argv;
    kprintf("Neustart ...\n");
    power_reboot();
}

/* shutdown */
static void run_shutdown(int argc, char **argv)
{
    (void)argc;
    (void)argv;
    kprintf("NovaOS wird heruntergefahren ...\n");
    power_off();
    print_error("Ausschalten über ACPI ist auf diesem Computer nicht möglich.");
    kprintf("Du kannst den Computer jetzt von Hand ausschalten.\n");
}

/* panic */
static void run_panic(int argc, char **argv)
{
    if (argc > 1 && strcmp(argv[1], "div") == 0) {
        __asm__ volatile("xorl %%ecx, %%ecx; movl $1, %%eax; cltd; idivl %%ecx"
                         : : : "eax", "ecx", "edx");
    } else if (argc > 1 && strcmp(argv[1], "gpf") == 0) {
        __asm__ volatile("movw $0x1234, %%ax; movw %%ax, %%gs" : : : "eax");
    }
    panic("Testweise vom Terminal ausgelöst");
}

const struct command commands[] = {
    { "help", "help [Befehl]", "Alle Befehle anzeigen", run_help },
    { "clear", "clear", "Bildschirm leeren", run_clear },
    { "echo", "echo [Text ...]", "Text ausgeben", run_echo },
    { "info", "info", "Systeminformationen anzeigen", run_info },
    { "version", "version", "Betriebssystemversion anzeigen", run_version },
    { "time", "time", "Uhrzeit anzeigen", run_time },
    { "date", "date", "Datum anzeigen", run_date },
    { "uptime", "uptime", "Laufzeit seit dem Start anzeigen", run_uptime },
    { "memory", "memory [karte]", "Arbeitsspeicher anzeigen", run_memory },
    { "cpu", "cpu", "Prozessorinformationen anzeigen", run_cpu },
    { "keymap", "keymap [de|ch|us]", "Tastaturbelegung anzeigen oder ändern", run_keymap },
    { "history", "history [clear]", "Befehlshistorie anzeigen oder löschen", run_history },
    { "reboot", "reboot", "Computer neu starten", run_reboot },
    { "shutdown", "shutdown", "Computer herunterfahren", run_shutdown },
    { "panic", "panic [div|gpf]", "Kernel-Panic zum Testen auslösen", run_panic },
};
const size_t command_count = sizeof(commands) / sizeof(commands[0]);

const struct command *command_find(const char *name)
{
    for (size_t i = 0; i < command_count; i++)
        if (strcmp(commands[i].name, name) == 0)
            return &commands[i];
    return NULL;
}
