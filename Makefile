# NovaOS

VERSION := $(shell cat VERSION)
BUILD_ID := $(shell git describe --always --dirty 2>/dev/null || echo lokal)

BUILD := build
IMAGE := $(BUILD)/novaos.img
IMAGE_MIB := 16

# Lage auf der Festplatte (Sektoren)
STAGE2_SECTORS := 16
KERNEL_LBA := 17

# Werkzeuge: i686-elf-gcc, falls vorhanden, sonst GCC des Systems
ifneq ($(shell command -v i686-elf-gcc 2>/dev/null),)
CROSS ?= i686-elf-
endif
ifdef CROSS
KERNEL_CC := $(CROSS)gcc
KERNEL_LD := $(CROSS)ld
OBJCOPY := $(CROSS)objcopy
else
KERNEL_CC := gcc
KERNEL_LD := ld
OBJCOPY := objcopy
endif
NASM ?= nasm
HOSTCC ?= cc
PYTHON ?= python3

QEMU ?= qemu-system-i386
QEMU_MEMORY ?= 128
QEMU_FLAGS ?= -m $(QEMU_MEMORY) -rtc base=localtime -serial stdio
QEMU_DISK = -drive format=raw,file=$(IMAGE),if=ide

CFLAGS := -m32 -march=i686 -std=gnu11 -O2 -g \
	-ffreestanding -nostdinc -fno-pic -fno-pie -fno-stack-protector \
	-fno-omit-frame-pointer -fno-asynchronous-unwind-tables -fcf-protection=none \
	-fno-tree-loop-distribute-patterns -mgeneral-regs-only -mpreferred-stack-boundary=2 \
	-Wall -Wextra -Wshadow -Wstrict-prototypes -Wmissing-prototypes \
	-isystem $(shell $(KERNEL_CC) -print-file-name=include) \
	-Ilibc/include -Ikernel/include -I$(BUILD)/include
LDFLAGS := -m elf_i386 -nostdlib -T kernel/linker.ld --build-id=none -z noexecstack \
	--no-warn-rwx-segments
BOOT_FLAGS := -f bin -DSTAGE2_SECTORS=$(STAGE2_SECTORS) -DKERNEL_LBA=$(KERNEL_LBA) \
	-DSTAGE2_ADDRESS=0x8000 -DSTAGE2_MAGIC=0x3253564E
ifdef WERROR
CFLAGS += -Werror
endif

C_SOURCES := $(sort $(shell find kernel libc -name '*.c'))
ASM_SOURCES := $(sort $(shell find kernel -name '*.asm'))
ROOTFS := $(sort $(wildcard rootfs/*))
OBJECTS := $(C_SOURCES:%.c=$(BUILD)/%.o) $(ASM_SOURCES:%.asm=$(BUILD)/%.asm.o)
VERSION_HEADER := $(BUILD)/include/nova/version.h

# Ausführliche Ausgabe mit V=1
ifndef V
Q := @
endif

.PHONY: all run debug test test-unit test-boot clean help FORCE

all: $(IMAGE)

$(IMAGE): $(BUILD)/mkimage $(BUILD)/stage1.bin $(BUILD)/stage2.bin $(BUILD)/kernel.bin $(ROOTFS)
	$(Q)$(BUILD)/mkimage $@ $(IMAGE_MIB) $(filter %.bin,$^) $(ROOTFS)

$(BUILD)/%.bin: boot/%.asm boot/disk.inc Makefile
	@mkdir -p $(@D)
	@echo "  NASM    $<"
	$(Q)$(NASM) $(BOOT_FLAGS) $< -o $@

$(BUILD)/kernel.bin: $(BUILD)/kernel.elf
	$(Q)$(OBJCOPY) -O binary $< $@

$(BUILD)/kernel.elf: $(OBJECTS) kernel/linker.ld
	@echo "  LD      $@"
	$(Q)$(KERNEL_LD) $(LDFLAGS) $(OBJECTS) -o $@

$(BUILD)/%.o: %.c Makefile | $(VERSION_HEADER)
	@mkdir -p $(@D)
	@echo "  CC      $<"
	$(Q)$(KERNEL_CC) $(CFLAGS) -MMD -MP -c $< -o $@

$(BUILD)/%.asm.o: %.asm
	@mkdir -p $(@D)
	@echo "  NASM    $<"
	$(Q)$(NASM) -f elf32 -g $< -o $@

$(BUILD)/mkimage: tools/mkimage.c kernel/fs/novafs.c kernel/include/nova/novafs.h Makefile
	@mkdir -p $(@D)
	$(Q)$(HOSTCC) -O2 -Wall -Wextra -DSTAGE2_SECTORS=$(STAGE2_SECTORS) -DKERNEL_LBA=$(KERNEL_LBA) \
		-Ikernel/include tools/mkimage.c kernel/fs/novafs.c -o $@

# Wird nur neu geschrieben, wenn sich die Version ändert
$(VERSION_HEADER): FORCE
	@mkdir -p $(@D)
	@printf '#pragma once\n#define NOVA_VERSION "%s"\n#define NOVA_BUILD "%s"\n' \
		'$(VERSION)' '$(BUILD_ID)' > $@.new
	@cmp -s $@.new $@ && rm $@.new || mv $@.new $@

run: $(IMAGE)
	$(QEMU) $(QEMU_DISK) $(QEMU_FLAGS)

# Wartet auf GDB an localhost:1234
debug: $(IMAGE)
	$(QEMU) $(QEMU_DISK) $(QEMU_FLAGS) -no-reboot -s -S

test: test-unit test-boot

test-unit:
	@mkdir -p $(BUILD)
	$(Q)$(HOSTCC) -std=gnu11 -g -Wall -Wextra -Wno-format-overflow -ffreestanding -nostdinc \
		-isystem $(shell $(HOSTCC) -print-file-name=include) -Ilibc/include \
		tests/test_libc.c -o $(BUILD)/test_libc
	$(Q)$(BUILD)/test_libc
	$(Q)$(HOSTCC) -std=gnu11 -O2 -g -Wall -Wextra -Ikernel/include tests/test_novafs.c -o $(BUILD)/test_novafs
	$(Q)$(BUILD)/test_novafs

test-boot: $(IMAGE)
	$(Q)$(PYTHON) tests/test_boot.py $(IMAGE)

clean:
	rm -rf $(BUILD)

help:
	@echo "make            Bootfähiges Abbild bauen ($(IMAGE))"
	@echo "make run        NovaOS in QEMU starten"
	@echo "make debug      In QEMU starten und auf GDB warten"
	@echo "make test       Tests für libc, NovaFS und das ganze System"
	@echo "make V=1        Alle Compileraufrufe anzeigen"
	@echo "make clean      Build-Verzeichnis löschen, auch deine Dateien im Abbild"

-include $(C_SOURCES:%.c=$(BUILD)/%.d)
