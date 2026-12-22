; Festplattenzugriff über BIOS INT 13h (LBA, sonst CHS)
; Erwartet: DS = 0, [boot_drive] gesetzt

; Laufwerk prüfen: LBA-Erweiterung oder CHS-Geometrie
disk_init:
    mov byte [disk_has_lba], 0
    mov ah, 0x41
    mov bx, 0x55AA
    mov dl, [boot_drive]
    int 0x13
    jc .geometry
    cmp bx, 0xAA55
    jne .geometry
    test cx, 1
    jz .geometry
    mov byte [disk_has_lba], 1
    ret
.geometry:
    push es
    mov ah, 0x08
    mov dl, [boot_drive]
    xor di, di
    mov es, di
    int 0x13
    pop es
    jc .done
    and cx, 0x3F
    mov [disk_sectors], cx
    movzx dx, dh
    inc dx
    mov [disk_heads], dx
.done:
    ret

; Einen Sektor lesen: EAX = LBA, ES:0 = Ziel, CF = Fehler
disk_read_sector:
    mov byte [disk_retries], 4
.retry:
    pushad
    cmp byte [disk_has_lba], 0
    je .chs
    mov word [disk_packet + 2], 1
    mov word [disk_packet + 4], 0
    mov [disk_packet + 6], es
    mov [disk_packet + 8], eax
    mov si, disk_packet
    mov ah, 0x42
    jmp .call
.chs:
    xor edx, edx
    movzx ecx, word [disk_sectors]
    div ecx
    mov cl, dl
    inc cl
    xor edx, edx
    movzx ebx, word [disk_heads]
    div ebx
    mov dh, dl
    mov ch, al
    shl ah, 6
    or cl, ah
    xor bx, bx
    mov ax, 0x0201
.call:
    mov dl, [boot_drive]
    int 0x13
    popad
    jnc .done
    pushad
    xor ah, ah
    mov dl, [boot_drive]
    int 0x13
    popad
    dec byte [disk_retries]
    jnz .retry
    stc
.done:
    ret

disk_packet:
    db 16, 0
    dw 1, 0, 0
    dq 0
disk_sectors:   dw 18
disk_heads:     dw 2
disk_has_lba:   db 0
disk_retries:   db 0
boot_drive:     db 0
