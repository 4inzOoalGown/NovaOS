; Einsprungpunkte für alle 256 Interrupts und GDT-Wechsel

bits 32
section .text

extern interrupt_dispatch
global interrupt_stubs
global gdt_load

%macro INTERRUPT_STUB 1
interrupt_stub_%1:
%if !(%1 == 8 || (%1 >= 10 && %1 <= 14) || %1 == 17 || %1 == 21 || %1 == 29 || %1 == 30)
    push dword 0
%endif
    push dword %1
    jmp interrupt_common
%endmacro

%assign vector 0
%rep 256
    INTERRUPT_STUB %[vector]
%assign vector vector + 1
%endrep

interrupt_common:
    pushad
    push ds
    push es
    push fs
    push gs
    mov ax, 0x10
    mov ds, ax
    mov es, ax
    mov fs, ax
    mov gs, ax
    cld
    push esp
    call interrupt_dispatch
    add esp, 4
    pop gs
    pop fs
    pop es
    pop ds
    popad
    add esp, 8
    iretd

; void gdt_load(const struct descriptor_table *table)
gdt_load:
    mov eax, [esp + 4]
    lgdt [eax]
    mov ax, 0x10
    mov ds, ax
    mov es, ax
    mov fs, ax
    mov gs, ax
    mov ss, ax
    jmp 0x08:.done
.done:
    ret

section .rodata
interrupt_stubs:
%assign vector 0
%rep 256
    dd interrupt_stub_%[vector]
%assign vector vector + 1
%endrep
