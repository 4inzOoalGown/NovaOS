/* Kernel-Panic: Fehler anzeigen und System anhalten */
#include <nova/cp437.h>
#include <nova/io.h>
#include <nova/panic.h>
#include <nova/serial.h>
#include <nova/version.h>
#include <nova/vga.h>
#include <stdio.h>
#include <string.h>
#include <utf8.h>

#define BACKGROUND COLOR_RED
#define MARGIN     4

extern const char __kernel_start[], __image_end[];
extern const char kernel_stack_guard[], kernel_stack_bottom[], kernel_stack_top[];

static const char *const exception_names[32] = {
    "Division durch Null", "Debug", "Nicht maskierbarer Interrupt", "Breakpoint",
    "Überlauf", "Bereichsüberschreitung", "Ungültiger Befehl", "Gerät nicht verfügbar",
    "Doppelfehler", "Coprozessor-Überlauf", "Ungültiges TSS", "Segment nicht vorhanden",
    "Stacksegment-Fehler", "Allgemeine Schutzverletzung", "Seitenfehler", NULL,
    "Gleitkommafehler", "Ausrichtungsfehler", "Hardwarefehler (Machine Check)",
    "SIMD-Gleitkommafehler", "Virtualisierungsfehler", "Kontrollflussfehler",
    [28] = "Hypervisor-Injektion", "VMM-Kommunikation", "Sicherheitsfehler",
};

static int row;

static void print_line(enum color foreground, const char *text)
{
    serial_write(text);
    serial_write("\n");
    int column = MARGIN;
    uint32_t codepoint;
    while ((codepoint = utf8_next(&text)) && column < VGA_COLUMNS && row < VGA_ROWS)
        vga_put(row, column++, cp437_from_unicode(codepoint),
                VGA_ATTRIBUTE(foreground, BACKGROUND));
    row++;
}

static void begin(const char *reason)
{
    interrupts_disable();
    vga_show_cursor(0);
    vga_fill(0, VGA_ROWS, VGA_ATTRIBUTE(COLOR_WHITE, BACKGROUND));
    serial_write("\n");
    row = 2;
    print_line(COLOR_YELLOW, "KERNEL-PANIC");
    row++;
    print_line(COLOR_WHITE, reason);
    row++;
}

/* Aufrufkette über EBP, nur innerhalb des Kernelstacks */
static void print_backtrace(uint32_t eip, uint32_t ebp)
{
    char text[80];
    size_t used = (size_t)snprintf(text, sizeof(text), "Aufrufkette: %08x", eip);
    for (int depth = 0; depth < 5; depth++) {
        if (ebp < (uint32_t)kernel_stack_bottom || ebp + 8 > (uint32_t)kernel_stack_top || ebp & 3)
            break;
        const uint32_t *stack = (const uint32_t *)ebp;
        if (stack[1] < (uint32_t)__kernel_start || stack[1] >= (uint32_t)__image_end)
            break;
        used += (size_t)snprintf(text + used, sizeof(text) - used, " %08x", stack[1]);
        ebp = stack[0];
    }
    print_line(COLOR_WHITE, text);
}

__attribute__((noreturn)) static void finish(void)
{
    row++;
    print_line(COLOR_WHITE, "NovaOS " NOVA_VERSION " (" NOVA_BUILD ")");
    row++;
    print_line(COLOR_YELLOW, "Das System wurde angehalten. Bitte den Computer neu starten.");
    cpu_halt();
}

void panic_at(const char *file, int line, const char *format, ...)
{
    char text[160];
    va_list args;
    va_start(args, format);
    vsnprintf(text, sizeof(text), format, args);
    va_end(args);

    begin(text);
    snprintf(text, sizeof(text), "Ort: %s:%d", file, line);
    print_line(COLOR_WHITE, text);
    print_backtrace((uint32_t)__builtin_return_address(0),
                    *(const uint32_t *)__builtin_frame_address(0));
    finish();
}

void panic_exception(const struct interrupt_frame *frame)
{
    const char *name = frame->vector < 32 ? exception_names[frame->vector] : NULL;
    uint32_t cr0, cr2, cr3;
    __asm__ volatile("mov %%cr0, %0" : "=r"(cr0));
    __asm__ volatile("mov %%cr2, %0" : "=r"(cr2));
    __asm__ volatile("mov %%cr3, %0" : "=r"(cr3));

    char text[80];
    snprintf(text, sizeof(text), "Ausnahme %u: %s (Fehlercode %08x)", frame->vector,
             name ? name : "Reserviert", frame->error);
    begin(text);
    if (frame->vector == VECTOR_PAGE_FAULT) {
        snprintf(text, sizeof(text), "%s an Adresse %08x, Seite %s",
                 frame->error & 2 ? "Schreiben" : "Lesen", cr2,
                 frame->error & 1 ? "ist geschützt" : "ist nicht vorhanden");
        row--;
        print_line(COLOR_WHITE, text);
        row++;
    } else if (frame->vector == VECTOR_DOUBLE_FAULT && cr2 >= (uint32_t)kernel_stack_guard
               && cr2 < (uint32_t)kernel_stack_bottom) {
        row--;
        print_line(COLOR_WHITE, "Der Kernelstack ist übergelaufen");
        row++;
    }

    snprintf(text, sizeof(text), "EAX %08x  EBX %08x  ECX %08x  EDX %08x",
             frame->eax, frame->ebx, frame->ecx, frame->edx);
    print_line(COLOR_WHITE, text);
    snprintf(text, sizeof(text), "ESI %08x  EDI %08x  EBP %08x  ESP %08x",
             frame->esi, frame->edi, frame->ebp, frame->esp + INTERRUPT_FRAME_TAIL);
    print_line(COLOR_WHITE, text);
    snprintf(text, sizeof(text), "EIP %08x  EFL %08x  CS  %04x      DS  %04x",
             frame->eip, frame->eflags, frame->cs & 0xFFFF, frame->ds & 0xFFFF);
    print_line(COLOR_WHITE, text);
    snprintf(text, sizeof(text), "CR0 %08x  CR2 %08x  CR3 %08x", cr0, cr2, cr3);
    print_line(COLOR_WHITE, text);
    row++;
    print_backtrace(frame->eip, frame->ebp);
    finish();
}
