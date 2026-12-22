; Kernel-Header und Einsprungpunkt

bits 32

extern kernel_main
extern __image_size
extern __bss_start
extern __bss_end

global kernel_entry
global kernel_stack_bottom
global kernel_stack_top

section .header progbits alloc noexec nowrite align=4
    dd 0x4B564F4E                   ; "NOVK"
    dd 0                            ; Prüfsumme, setzt tools/mkimage
    dd __image_size
    dd kernel_entry

section .text
kernel_entry:
    cli
    cld
    mov esp, kernel_stack_top
    mov edx, eax
    mov edi, __bss_start
    mov ecx, __bss_end
    sub ecx, edi
    shr ecx, 2
    xor eax, eax
    rep stosd
    xor ebp, ebp
    mov esp, kernel_stack_top
    push ebx
    push edx
    call kernel_main
.halt:
    cli
    hlt
    jmp .halt

section .bss align=16
kernel_stack_bottom:
    resb 32768
kernel_stack_top:
