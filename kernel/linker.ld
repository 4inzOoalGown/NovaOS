/* Speicherlayout des Kernels
 * Geladen ab 1 MiB, ausgeführt ab 3 GiB + 1 MiB */
OUTPUT_FORMAT(elf32-i386)
ENTRY(kernel_entry)

KERNEL_BASE = 0xC0000000;

SECTIONS
{
    . = KERNEL_BASE + 0x100000;
    __kernel_start = .;

    .text : AT(ADDR(.text) - KERNEL_BASE) { KEEP(*(.header)) *(.text .text.*) }
    .rodata : AT(ADDR(.rodata) - KERNEL_BASE) ALIGN(4096) { *(.rodata .rodata.*) }
    .data : AT(ADDR(.data) - KERNEL_BASE) ALIGN(4096) {
        __data_start = .;
        *(.data .data.*)
        . = ALIGN(4);
    }
    __image_end = .;
    __image_size = __image_end - __kernel_start;

    .bss : AT(ADDR(.bss) - KERNEL_BASE) ALIGN(4096) {
        __bss_start = .;
        *(.bss .bss.* COMMON)
        . = ALIGN(4);
        __bss_end = .;
    }
    __kernel_end = .;

    /DISCARD/ : { *(.comment) *(.note*) *(.eh_frame*) }
}

ASSERT(__kernel_end - KERNEL_BASE < 0x300000, "Kernel passt nicht in die erste Seitentabelle")
