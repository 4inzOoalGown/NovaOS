/* Interrupt Descriptor Table und Verteilung der Interrupts */
#include <nova/gdt.h>
#include <nova/interrupts.h>
#include <nova/panic.h>
#include <nova/pic.h>

#define GATE_INTERRUPT 0x8E
#define GATE_TASK      0x85

struct gate {
    uint16_t offset_low;
    uint16_t selector;
    uint8_t zero;
    uint8_t type;
    uint16_t offset_high;
} __attribute__((packed));

extern const uint32_t interrupt_stubs[256];
void interrupt_dispatch(struct interrupt_frame *frame);

static struct gate idt[256];
static irq_handler irq_handlers[16];

void interrupts_init(void)
{
    for (int i = 0; i < 256; i++) {
        idt[i] = (struct gate) {
            .offset_low = interrupt_stubs[i] & 0xFFFF,
            .selector = SELECTOR_CODE,
            .type = GATE_INTERRUPT,
            .offset_high = (uint16_t)(interrupt_stubs[i] >> 16),
        };
    }
    idt[VECTOR_DOUBLE_FAULT] = (struct gate) {
        .selector = SELECTOR_DOUBLE_FAULT,
        .type = GATE_TASK,
    };
    const struct descriptor_table table = { sizeof(idt) - 1, (uint32_t)idt };
    __asm__ volatile("lidt %0" : : "m"(table));
    pic_init();
}

void irq_register(uint8_t irq, irq_handler handler)
{
    irq_handlers[irq] = handler;
    pic_unmask(irq);
}

void interrupts_double_fault(void)
{
    const struct task_state *task = gdt_interrupted_task();
    const struct interrupt_frame frame = {
        .gs = task->gs, .fs = task->fs, .es = task->es, .ds = task->ds,
        .edi = task->edi, .esi = task->esi, .ebp = task->ebp,
        .esp = task->esp - INTERRUPT_FRAME_TAIL,
        .ebx = task->ebx, .edx = task->edx, .ecx = task->ecx, .eax = task->eax,
        .vector = VECTOR_DOUBLE_FAULT,
        .eip = task->eip, .cs = task->cs, .eflags = task->eflags,
    };
    panic_exception(&frame);
}

void interrupt_dispatch(struct interrupt_frame *frame)
{
    if (frame->vector < PIC_VECTOR_BASE)
        panic_exception(frame);

    uint32_t irq = frame->vector - PIC_VECTOR_BASE;
    if (irq >= 16 || pic_is_spurious((uint8_t)irq))
        return;
    if (irq_handlers[irq])
        irq_handlers[irq]();
    pic_acknowledge((uint8_t)irq);
}
