; NovaOS Bootloader, Stufe 1 (Bootsektor)
; Lädt Stufe 2 von der Festplatte nach 0x8000

bits 16
org 0x7C00

    jmp short start
    nop
    times 62 - ($ - $$) db 0        ; reserviert für BIOS-Parameterblock

start:
    cli
    xor ax, ax
    mov ds, ax
    mov es, ax
    mov ss, ax
    mov sp, 0x7C00
    sti
    cld
    jmp 0x0000:main

main:
    mov [boot_drive], dl
    mov ax, 0x0003                  ; Textmodus 80x25
    int 0x10

    call disk_init

    mov eax, 1
    mov cx, STAGE2_SECTORS
    mov bx, STAGE2_ADDRESS >> 4
.load:
    mov es, bx
    call disk_read_sector
    jc disk_error
    inc eax
    add bx, 0x20
    loop .load

    cmp dword [STAGE2_ADDRESS], STAGE2_MAGIC
    jne stage2_error
    mov dl, [boot_drive]
    jmp 0x0000:STAGE2_ADDRESS + 4

disk_error:
    mov si, text_disk
    jmp fail
stage2_error:
    mov si, text_stage2
fail:
    lodsb
    test al, al
    jz .halt
    mov ah, 0x0E
    mov bx, 0x0007
    int 0x10
    jmp fail
.halt:
    cli
    hlt
    jmp .halt

%include "boot/disk.inc"

text_disk:      db "NovaOS: Lesefehler beim Starten", 0
text_stage2:    db "NovaOS: Stufe 2 nicht gefunden", 0

    times 446 - ($ - $$) db 0
    times 64 db 0                   ; Partitionstabelle
    dw 0xAA55
