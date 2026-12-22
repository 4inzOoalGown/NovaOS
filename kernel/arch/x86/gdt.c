/* Global Descriptor Table: flaches Speichermodell, eigener Task für Doppelfehler */
#include <nova/gdt.h>
#include <nova/interrupts.h>

#define TYPE_TASK 0x89

_Static_assert(sizeof(struct task_state) == 104, "TSS");

void gdt_load(const struct descriptor_table *table);

static uint64_t gdt[] = {
    0,
    0x00CF9A000000FFFFull,  /* Kernel-Code */
    0x00CF92000000FFFFull,  /* Kernel-Daten */
    0,                      /* laufender Task */
    0,                      /* Doppelfehler */
};

static struct task_state main_task, double_fault_task;
static uint8_t double_fault_stack[4096] __attribute__((aligned(16)));

static uint64_t task_descriptor(const struct task_state *task)
{
    uint32_t base = (uint32_t)task;
    return (sizeof(*task) - 1)
        | (uint64_t)(base & 0xFFFFFF) << 16
        | (uint64_t)TYPE_TASK << 40
        | (uint64_t)(base >> 24) << 56;
}

void gdt_init(void)
{
    uint32_t cr3;
    __asm__ volatile("mov %%cr3, %0" : "=r"(cr3));

    main_task.io_map = sizeof(main_task);
    double_fault_task = (struct task_state) {
        .cr3 = cr3,
        .eip = (uint32_t)interrupts_double_fault,
        .eflags = 0x2,
        .esp = (uint32_t)(double_fault_stack + sizeof(double_fault_stack)),
        .cs = SELECTOR_CODE,
        .ss = SELECTOR_DATA, .ds = SELECTOR_DATA, .es = SELECTOR_DATA,
        .fs = SELECTOR_DATA, .gs = SELECTOR_DATA,
        .io_map = sizeof(double_fault_task),
    };
    gdt[SELECTOR_TASK / 8] = task_descriptor(&main_task);
    gdt[SELECTOR_DOUBLE_FAULT / 8] = task_descriptor(&double_fault_task);

    const struct descriptor_table table = { sizeof(gdt) - 1, (uint32_t)gdt };
    gdt_load(&table);
    __asm__ volatile("ltr %0" : : "r"((uint16_t)SELECTOR_TASK));
    __asm__ volatile("lldt %0" : : "r"((uint16_t)0));   /* keine LDT */
}

const struct task_state *gdt_interrupted_task(void)
{
    return &main_task;
}
