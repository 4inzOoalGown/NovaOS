; Kernel-Header und Einsprungpunkt
; Läuft an physischen Adressen, bis Paging aktiv ist

bits 32

KERNEL_BASE     equ 0xC0000000
PAGE_FLAGS      equ 0x03            ; vorhanden, beschreibbar
CR0_PAGING      equ 0x80010000      ; Paging und Schreibschutz im Kernel

%define PHYSICAL(address) ((address) - KERNEL_BASE)

extern kernel_main
extern __image_size
extern __bss_start
extern __bss_end

global kernel_entry
global kernel_page_directory
global kernel_page_table
global kernel_stack_guard
global kernel_stack_bottom
global kernel_stack_top

section .header progbits alloc noexec nowrite align=4
    dd 0x4B564F4E                   ; "NOVK"
    dd 0                            ; Prüfsumme, setzt tools/mkimage
    dd __image_size
    dd PHYSICAL(kernel_entry)

section .text
kernel_entry:
    cli
    cld
    mov edx, eax
    mov edi, PHYSICAL(__bss_start)
    mov ecx, PHYSICAL(__bss_end)
    sub ecx, edi
    shr ecx, 2
    xor eax, eax
    rep stosd

    mov edi, PHYSICAL(kernel_page_table)    ; erste 4 MiB
    mov eax, PAGE_FLAGS
    mov ecx, 1024
.map:
    stosd
    add eax, 4096
    loop .map

    mov eax, PHYSICAL(kernel_page_table) + PAGE_FLAGS
    mov [PHYSICAL(kernel_page_directory)], eax
    mov [PHYSICAL(kernel_page_directory) + (KERNEL_BASE >> 22) * 4], eax
    mov eax, PHYSICAL(kernel_page_directory)
    mov cr3, eax
    mov eax, cr0
    or eax, CR0_PAGING
    mov cr0, eax
    mov eax, .high
    jmp eax

.high:
    mov esp, kernel_stack_top
    xor ebp, ebp
    push ebx
    push edx
    call kernel_main
.halt:
    cli
    hlt
    jmp .halt

section .bss align=4096
kernel_page_directory:
    resb 4096
kernel_page_table:
    resb 4096
kernel_stack_guard:                 ; wird ausgeblendet, fängt Stacküberlauf ab
    resb 4096
kernel_stack_bottom:
    resb 32768
kernel_stack_top:
