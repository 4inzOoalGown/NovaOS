/* ACPI */
#include <nova/acpi.h>
#include <nova/io.h>
#include <nova/memory.h>
#include <nova/timer.h>
#include <stddef.h>
#include <string.h>

struct rsdp {
    char signature[8];
    uint8_t checksum;
    char oem[6];
    uint8_t revision;
    uint32_t rsdt;
    uint32_t length;
    uint64_t xsdt;
} __attribute__((packed));

struct table_header {
    char signature[4];
    uint32_t length;
    uint8_t revision, checksum;
    char oem[26];
} __attribute__((packed));

struct fadt {
    struct table_header header;
    uint32_t facs, dsdt;
    uint8_t reserved1[4];
    uint32_t smi_command;
    uint8_t acpi_enable, acpi_disable;
    uint8_t reserved2[10];
    uint32_t pm1a_control, pm1b_control;
    uint8_t reserved3[36];
    uint8_t century;
    uint8_t reserved4[3];
    uint32_t flags;
    uint8_t reset_space, reset_width, reset_offset, reset_access;
    uint64_t reset_address;
    uint8_t reset_value;
} __attribute__((packed));

_Static_assert(offsetof(struct fadt, smi_command) == 48, "FADT");
_Static_assert(offsetof(struct fadt, pm1a_control) == 64, "FADT");
_Static_assert(offsetof(struct fadt, century) == 108, "FADT");
_Static_assert(offsetof(struct fadt, flags) == 112, "FADT");
_Static_assert(offsetof(struct fadt, reset_value) == 128, "FADT");

#define TABLE_MAX            0x100000u
#define FADT_RESET_SUPPORTED (1u << 10)
#define CONTROL_SCI_ENABLED  0x0001
#define CONTROL_SLEEP_ENABLE 0x2000

static const struct fadt *fadt;
static bool sleep_known;
static uint16_t sleep_type_a, sleep_type_b;

static bool checksum_ok(const void *data, size_t length)
{
    const uint8_t *bytes = data;
    uint8_t sum = 0;
    while (length--)
        sum = (uint8_t)(sum + *bytes++);
    return sum == 0;
}

static const struct rsdp *find_rsdp(uint32_t start, uint32_t length)
{
    for (uint32_t offset = 0; offset < length; offset += 16) {
        const struct rsdp *candidate = physical_to_virtual(start + offset);
        if (memcmp(candidate->signature, "RSD PTR ", 8) == 0 && checksum_ok(candidate, 20))
            return candidate;
    }
    return NULL;
}

/* Tabelle einblenden, NULL bei ungültiger Prüfsumme */
static const struct table_header *map_table(uint32_t physical)
{
    if (!physical)
        return NULL;
    const struct table_header *header = device_map(physical, sizeof(*header));
    if (!header || header->length < sizeof(*header) || header->length > TABLE_MAX)
        return NULL;
    const struct table_header *table = device_map(physical, header->length);
    return table && checksum_ok(table, table->length) ? table : NULL;
}

static const struct table_header *find_table(const struct rsdp *rsdp, const char *signature)
{
    bool wide = rsdp->revision >= 2 && rsdp->xsdt && rsdp->xsdt >> 32 == 0;
    const struct table_header *root = map_table(wide ? (uint32_t)rsdp->xsdt : rsdp->rsdt);
    if (!root)
        return NULL;

    size_t entry_size = wide ? 8 : 4;
    size_t count = (root->length - sizeof(*root)) / entry_size;
    const uint8_t *entries = (const uint8_t *)(root + 1);
    for (size_t i = 0; i < count; i++) {
        uint32_t address, high = 0;
        memcpy(&address, entries + i * entry_size, 4);
        if (wide)
            memcpy(&high, entries + i * entry_size + 4, 4);
        const struct table_header *table = high ? NULL : map_table(address);
        if (table && memcmp(table->signature, signature, 4) == 0)
            return table;
    }
    return NULL;
}

static const uint8_t *read_integer(const uint8_t *code, uint16_t *value)
{
    switch (*code) {
    case 0x0A:
        *value = code[1];
        return code + 2;
    case 0x0B:
        *value = (uint16_t)(code[1] | code[2] << 8);
        return code + 3;
    default:
        *value = *code == 0x01 ? 1 : 0;
        return code + 1;
    }
}

/* Paket \_S5_ in der DSDT suchen */
static void find_sleep_type(void)
{
    const struct table_header *dsdt = map_table(fadt->dsdt);
    if (!dsdt || memcmp(dsdt->signature, "DSDT", 4) != 0 || dsdt->length < 64)
        return;

    const uint8_t *code = (const uint8_t *)dsdt;
    for (uint32_t i = sizeof(*dsdt) + 2; i + 16 < dsdt->length; i++) {
        if (memcmp(code + i, "_S5_", 4) != 0 || code[i + 4] != 0x12)
            continue;
        if (code[i - 1] != 0x08 && !(code[i - 1] == '\\' && code[i - 2] == 0x08))
            continue;
        const uint8_t *package = code + i + 5;
        package += (*package >> 6) + 2;
        package = read_integer(package, &sleep_type_a);
        read_integer(package, &sleep_type_b);
        sleep_known = true;
        return;
    }
}

bool acpi_init(void)
{
    uint32_t ebda = (uint32_t)*(volatile uint16_t *)physical_to_virtual(0x40E) << 4;
    const struct rsdp *rsdp = NULL;
    if (ebda >= 0x80000 && ebda < 0xA0000)
        rsdp = find_rsdp(ebda, 1024);
    if (!rsdp)
        rsdp = find_rsdp(0xE0000, 0x20000);
    if (!rsdp)
        return false;

    fadt = (const struct fadt *)find_table(rsdp, "FACP");
    if (!fadt)
        return false;
    find_sleep_type();
    return sleep_known;
}

bool acpi_power_off(void)
{
    if (!sleep_known || !fadt->pm1a_control)
        return false;

    uint16_t port_a = (uint16_t)fadt->pm1a_control;
    uint16_t port_b = (uint16_t)fadt->pm1b_control;

    if (!(inw(port_a) & CONTROL_SCI_ENABLED) && fadt->smi_command && fadt->acpi_enable) {
        outb((uint16_t)fadt->smi_command, fadt->acpi_enable);
        for (int i = 0; i < 300 && !(inw(port_a) & CONTROL_SCI_ENABLED); i++)
            timer_sleep(10);
    }

    outw(port_a, (uint16_t)(sleep_type_a << 10 | CONTROL_SLEEP_ENABLE));
    if (port_b)
        outw(port_b, (uint16_t)(sleep_type_b << 10 | CONTROL_SLEEP_ENABLE));
    timer_sleep(1000);
    return false;
}

void acpi_reset(void)
{
    if (!fadt || fadt->header.length < 129 || !(fadt->flags & FADT_RESET_SUPPORTED))
        return;
    if (fadt->reset_space == 1)
        outb((uint16_t)fadt->reset_address, fadt->reset_value);
}

uint8_t acpi_century_register(void)
{
    return fadt ? fadt->century : 0;
}
