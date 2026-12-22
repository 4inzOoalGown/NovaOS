/* Speicherlayout des Kernels, Ladeadresse 1 MiB */
OUTPUT_FORMAT(elf32-i386)
ENTRY(kernel_entry)

SECTIONS
{
    . = 0x100000;
    __kernel_start = .;

    .text : { KEEP(*(.header)) *(.text .text.*) }
    .rodata : ALIGN(4096) { *(.rodata .rodata.*) }
    .data : ALIGN(4096) { *(.data .data.*) . = ALIGN(4); }
    __image_end = .;
    __image_size = __image_end - __kernel_start;

    .bss : ALIGN(4096) { __bss_start = .; *(.bss .bss.* COMMON) . = ALIGN(4); __bss_end = .; }
    __kernel_end = .;

    /DISCARD/ : { *(.comment) *(.note*) *(.eh_frame*) }
}
