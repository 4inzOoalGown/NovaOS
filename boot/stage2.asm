; NovaOS Bootloader, Stufe 2
; A20, Speicherkarte, Kernel laden, Protected Mode

BOOTINFO        equ 0x5000
BOOTINFO_MAGIC  equ 0x41564F4E      ; "NOVA"
KERNEL_MAGIC    equ 0x4B564F4E      ; "NOVK"
KERNEL_ADDRESS  equ 0x100000
BUFFER          equ 0x10000
BUFFER_SECTORS  equ 64
KERNEL_MAX      equ (2048 - KERNEL_LBA) * 512
E820_MAX        equ 64

bits 16
org STAGE2_ADDRESS

    dd STAGE2_MAGIC

entry:
    mov [boot_drive], dl
    mov si, text_banner
    call print

    call disk_init
    call enable_unreal
    call enable_a20
    call read_memory_map
    call load_kernel

    cli
    lgdt [gdt_descriptor]
    mov eax, cr0
    or eax, 1
    mov cr0, eax
    jmp 0x08:protected_entry

; Text ausgeben: SI = Zeichenkette
print:
    pushad
.next:
    lodsb
    test al, al
    jz .done
    mov ah, 0x0E
    mov bx, 0x0007
    int 0x10
    jmp .next
.done:
    popad
    ret

; Fehler anzeigen und anhalten: SI = Zeichenkette
fail:
    push si
    mov si, text_error
    call print
    pop si
    call print
.halt:
    cli
    hlt
    jmp .halt

; Unreal Mode: DS und ES mit 4-GiB-Limit
enable_unreal:
    pushad
    cli
    lgdt [gdt_descriptor]
    mov eax, cr0
    or al, 1
    mov cr0, eax
    jmp short .protected
.protected:
    mov bx, 0x10
    mov ds, bx
    mov es, bx
    and al, 0xFE
    mov cr0, eax
    jmp short .real
.real:
    xor ax, ax
    mov ds, ax
    mov es, ax
    sti
    popad
    ret

; A20-Leitung freischalten
enable_a20:
    call check_a20
    je .done
    mov ax, 0x2401                  ; BIOS
    int 0x15
    call enable_unreal
    call check_a20
    je .done
    in al, 0x92                     ; Fast A20
    or al, 2
    and al, 0xFE
    out 0x92, al
    call check_a20
    je .done
    call keyboard_a20               ; Tastaturcontroller
    mov cx, 0xFFFF
.wait:
    call check_a20
    je .done
    loop .wait
    mov si, text_a20
    jmp fail
.done:
    ret

; ZF = 1, wenn A20 aktiv ist
check_a20:
    push edi
    mov edi, 0x100500
    mov dword [0x500], 0x11223344
    mov dword [edi], 0x55667788
    cmp dword [0x500], 0x11223344
    pop edi
    ret

keyboard_a20:
    cli
    call .wait_input
    mov al, 0xAD
    out 0x64, al
    call .wait_input
    mov al, 0xD0
    out 0x64, al
    call .wait_output
    in al, 0x60
    push ax
    call .wait_input
    mov al, 0xD1
    out 0x64, al
    call .wait_input
    pop ax
    or al, 2
    out 0x60, al
    call .wait_input
    mov al, 0xAE
    out 0x64, al
    call .wait_input
    sti
    ret
.wait_input:
    push cx
    mov cx, 0xFFFF
.in_loop:
    in al, 0x64
    test al, 2
    loopnz .in_loop
    pop cx
    ret
.wait_output:
    push cx
    mov cx, 0xFFFF
.out_loop:
    in al, 0x64
    test al, 1
    loopz .out_loop
    pop cx
    ret

; Speicherkarte über INT 15h, EAX = E820h
read_memory_map:
    movzx eax, byte [boot_drive]
    mov dword [BOOTINFO], BOOTINFO_MAGIC
    mov [BOOTINFO + 4], eax
    mov dword [BOOTINFO + 8], 0
    mov dword [BOOTINFO + 12], 0
    xor ebx, ebx
    mov di, BOOTINFO + 16
.next:
    mov dword [di + 20], 1
    mov eax, 0xE820
    mov edx, 0x534D4150
    mov ecx, 24
    int 0x15
    jc .done
    cmp eax, 0x534D4150
    jne .done
    mov ecx, [di + 8]
    or ecx, [di + 12]
    jz .skip
    inc dword [BOOTINFO + 8]
    add di, 24
    cmp dword [BOOTINFO + 8], E820_MAX
    jae .done
.skip:
    test ebx, ebx
    jnz .next
.done:
    ret

; Kernel nach 1 MiB laden
load_kernel:
    mov si, text_kernel
    call print

    mov ax, BUFFER >> 4
    mov es, ax
    mov eax, KERNEL_LBA
    call disk_read_sector
    jc .disk_error
    mov eax, [es:0]
    mov ecx, [es:8]
    cmp eax, KERNEL_MAGIC
    jne .missing
    cmp ecx, KERNEL_MAX
    ja .too_big

    add ecx, 511
    shr ecx, 9
    mov [sectors_left], ecx
    mov dword [next_lba], KERNEL_LBA
    mov dword [target], KERNEL_ADDRESS

.chunk:
    mov ecx, [sectors_left]
    test ecx, ecx
    jz .done
    cmp ecx, BUFFER_SECTORS
    jbe .size_ok
    mov ecx, BUFFER_SECTORS
.size_ok:
    sub [sectors_left], ecx
    mov bp, cx
    mov eax, [next_lba]
    mov bx, BUFFER >> 4
.sector:
    mov es, bx
    call disk_read_sector
    jc .disk_error
    inc eax
    add bx, 0x20
    loop .sector
    mov [next_lba], eax

    call enable_unreal
    movzx ecx, bp
    shl ecx, 7
    mov esi, BUFFER
    mov edi, [target]
    a32 rep movsd
    mov [target], edi

    mov si, text_dot
    call print
    jmp .chunk
.done:
    xor ax, ax
    mov es, ax
    ret

.disk_error:
    mov si, text_disk
    jmp .fail
.missing:
    mov si, text_missing
    jmp .fail
.too_big:
    mov si, text_too_big
.fail:
    xor ax, ax
    mov es, ax
    jmp fail

%include "boot/disk.inc"

bits 32
protected_entry:
    mov ax, 0x10
    mov ds, ax
    mov es, ax
    mov fs, ax
    mov gs, ax
    mov ss, ax
    mov esp, 0x7C00
    cld

    mov esi, KERNEL_ADDRESS         ; Prüfsumme: Summe aller Wörter = 0
    mov ecx, [KERNEL_ADDRESS + 8]
    shr ecx, 2
    xor edx, edx
.sum:
    lodsd
    add edx, eax
    dec ecx
    jnz .sum
    test edx, edx
    jnz checksum_error

    mov eax, BOOTINFO_MAGIC
    mov ebx, BOOTINFO
    jmp [KERNEL_ADDRESS + 12]

checksum_error:
    mov esi, text_checksum
    mov edi, 0xB8000 + 10 * 160
    mov ah, 0x4F
.next:
    lodsb
    test al, al
    jz .halt
    stosw
    jmp .next
.halt:
    cli
    hlt
    jmp .halt

align 8
gdt:
    dq 0
    dq 0x00CF9A000000FFFF           ; Code
    dq 0x00CF92000000FFFF           ; Daten
gdt_descriptor:
    dw $ - gdt - 1
    dd gdt

sectors_left:   dd 0
next_lba:       dd 0
target:         dd 0

text_banner:    db "NovaOS Bootloader", 13, 10, 0
text_kernel:    db "Lade Kernel ", 0
text_dot:       db ".", 0
text_error:     db 13, 10, "Startfehler: ", 0
text_a20:       db "A20-Leitung nicht verf", 0x81, "gbar", 0
text_disk:      db "Festplatte nicht lesbar", 0
text_missing:   db "Kein NovaOS-Kernel gefunden", 0
text_too_big:   db "Kernel zu gross", 0
text_checksum:  db " Startfehler: Kernel besch", 0x84, "digt (Pr", 0x81, "fsumme falsch) ", 0

    times STAGE2_SECTORS * 512 - ($ - $$) db 0
