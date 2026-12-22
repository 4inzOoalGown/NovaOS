/* ATA-Festplatten, programmierter Zugriff (PIO) */
#include <nova/ata.h>
#include <nova/console.h>
#include <nova/io.h>
#include <nova/timer.h>

#define MAX_DISKS       4
#define MAX_TRANSFER    128u
#define TIMEOUT_MS      5000u

/* Register, relativ zur Basisadresse */
enum { DATA, FEATURES, COUNT, LBA_LOW, LBA_MIDDLE, LBA_HIGH, DEVICE, COMMAND, STATUS = COMMAND };

enum {
    STATUS_ERROR = 0x01, STATUS_REQUEST = 0x08, STATUS_FAULT = 0x20, STATUS_BUSY = 0x80,
};

enum {
    COMMAND_READ = 0x20, COMMAND_READ_EXT = 0x24, COMMAND_WRITE = 0x30, COMMAND_WRITE_EXT = 0x34,
    COMMAND_FLUSH = 0xE7, COMMAND_FLUSH_EXT = 0xEA, COMMAND_IDENTIFY = 0xEC,
};

struct ata_device {
    uint16_t base, control;
    uint8_t slave;
    bool lba48;
};

static struct disk disks[MAX_DISKS];
static struct ata_device devices[MAX_DISKS];
static size_t disk_count;

/* Mindestens 400 ns warten */
static void settle(const struct ata_device *device)
{
    for (int i = 0; i < 4; i++)
        inb(device->control);
}

static bool wait_ready(const struct ata_device *device, bool data)
{
    uint32_t start = timer_milliseconds();
    settle(device);
    do {
        uint8_t status = inb(device->base + STATUS);
        if (status & STATUS_BUSY)
            continue;
        if (status & (STATUS_ERROR | STATUS_FAULT))
            return false;
        if (!data || status & STATUS_REQUEST)
            return true;
    } while (timer_milliseconds() - start < TIMEOUT_MS);
    return false;
}

static bool wait_idle(const struct ata_device *device)
{
    uint32_t start = timer_milliseconds();
    while (inb(device->base + STATUS) & (STATUS_BUSY | STATUS_REQUEST))
        if (timer_milliseconds() - start >= TIMEOUT_MS)
            return false;
    return true;
}

static bool select_device(const struct ata_device *device, uint8_t value)
{
    if (!wait_idle(device))
        return false;
    outb(device->base + DEVICE, (uint8_t)(value | device->slave << 4));
    settle(device);
    return wait_idle(device);
}

static void read_words(uint16_t port, void *data, uint32_t count)
{
    __asm__ volatile("rep insw" : "+D"(data), "+c"(count) : "d"(port) : "memory");
}

static void write_words(uint16_t port, const void *data, uint32_t count)
{
    __asm__ volatile("rep outsw" : "+S"(data), "+c"(count) : "d"(port) : "memory");
}

static bool start_transfer(const struct ata_device *device, uint64_t sector, uint32_t count,
                           bool write)
{
    bool extended = sector + count > 0x10000000;
    if (extended && !device->lba48)
        return false;
    if (!select_device(device, (uint8_t)(0xE0 | (extended ? 0 : sector >> 24 & 0x0F))))
        return false;
    if (extended) {
        outb(device->base + COUNT, (uint8_t)(count >> 8));
        outb(device->base + LBA_LOW, (uint8_t)(sector >> 24));
        outb(device->base + LBA_MIDDLE, (uint8_t)(sector >> 32));
        outb(device->base + LBA_HIGH, (uint8_t)(sector >> 40));
    }
    outb(device->base + COUNT, (uint8_t)count);
    outb(device->base + LBA_LOW, (uint8_t)sector);
    outb(device->base + LBA_MIDDLE, (uint8_t)(sector >> 8));
    outb(device->base + LBA_HIGH, (uint8_t)(sector >> 16));
    outb(device->base + COMMAND, write ? extended ? COMMAND_WRITE_EXT : COMMAND_WRITE
                                       : extended ? COMMAND_READ_EXT : COMMAND_READ);
    return true;
}

static bool range_valid(const struct disk *disk, uint64_t sector, uint32_t count)
{
    return sector <= disk->sectors && count <= disk->sectors - sector;
}

bool disk_read(const struct disk *disk, uint64_t sector, uint32_t count, void *data)
{
    const struct ata_device *device = disk->driver;
    uint8_t *position = data;
    if (!range_valid(disk, sector, count))
        return false;
    while (count) {
        uint32_t part = count < MAX_TRANSFER ? count : MAX_TRANSFER;
        if (!start_transfer(device, sector, part, false))
            return false;
        for (uint32_t i = 0; i < part; i++, position += SECTOR_SIZE) {
            if (!wait_ready(device, true))
                return false;
            read_words(device->base + DATA, position, SECTOR_SIZE / 2);
        }
        sector += part;
        count -= part;
    }
    return true;
}

bool disk_write(const struct disk *disk, uint64_t sector, uint32_t count, const void *data)
{
    const struct ata_device *device = disk->driver;
    const uint8_t *position = data;
    if (!range_valid(disk, sector, count))
        return false;
    while (count) {
        uint32_t part = count < MAX_TRANSFER ? count : MAX_TRANSFER;
        if (!start_transfer(device, sector, part, true))
            return false;
        for (uint32_t i = 0; i < part; i++, position += SECTOR_SIZE) {
            if (!wait_ready(device, true))
                return false;
            write_words(device->base + DATA, position, SECTOR_SIZE / 2);
        }
        if (!wait_ready(device, false))
            return false;
        sector += part;
        count -= part;
    }
    return true;
}

bool disk_flush(const struct disk *disk)
{
    const struct ata_device *device = disk->driver;
    if (!select_device(device, 0xE0))
        return false;
    outb(device->base + COMMAND, device->lba48 ? COMMAND_FLUSH_EXT : COMMAND_FLUSH);
    return wait_ready(device, false);
}

/* Festplatte erkennen, andere Geräte (CD-Laufwerke) auslassen */
static bool identify(struct ata_device *device, struct disk *disk)
{
    if (inb(device->base + STATUS) == 0xFF)
        return false;
    outb(device->control, 0x02);    /* keine Interrupts */
    outb(device->base + DEVICE, (uint8_t)(0xA0 | device->slave << 4));
    settle(device);
    uint8_t status = inb(device->base + STATUS);
    if (status == 0 || status == 0xFF || !select_device(device, 0xA0))
        return false;
    outb(device->base + COUNT, 0);
    outb(device->base + LBA_LOW, 0);
    outb(device->base + LBA_MIDDLE, 0);
    outb(device->base + LBA_HIGH, 0);
    outb(device->base + COMMAND, COMMAND_IDENTIFY);
    settle(device);
    if (inb(device->base + STATUS) == 0 || !wait_ready(device, true)
        || inb(device->base + LBA_MIDDLE) || inb(device->base + LBA_HIGH))
        return false;

    uint16_t data[256];
    read_words(device->base + DATA, data, 256);
    if (!(data[49] & 1 << 9))
        return false;               /* kein LBA */
    device->lba48 = data[83] & 1 << 10;
    disk->sectors = (uint32_t)data[61] << 16 | data[60];
    if (device->lba48)
        disk->sectors = (uint64_t)data[103] << 48 | (uint64_t)data[102] << 32
            | (uint32_t)data[101] << 16 | data[100];

    int length = 40;
    for (int i = 0; i < length; i++)
        disk->model[i] = (char)(data[27 + i / 2] >> (i % 2 ? 0 : 8));
    while (length > 0 && (disk->model[length - 1] == ' ' || !disk->model[length - 1]))
        length--;
    disk->model[length] = '\0';
    disk->driver = device;
    return disk->sectors != 0;
}

void ata_init(void)
{
    static const uint16_t channels[][2] = { { 0x1F0, 0x3F6 }, { 0x170, 0x376 } };
    for (int channel = 0; channel < 2; channel++) {
        for (uint8_t slave = 0; slave < 2; slave++) {
            devices[disk_count] = (struct ata_device) {
                channels[channel][0], channels[channel][1], slave, false,
            };
            if (!identify(&devices[disk_count], &disks[disk_count]))
                continue;
            klog("Festplatte %u: %s, %llu MiB", disk_count, disks[disk_count].model,
                 disks[disk_count].sectors / 2048);
            disk_count++;
        }
    }
}

size_t ata_disk_count(void)
{
    return disk_count;
}

const struct disk *ata_disk_at(size_t index)
{
    return index < disk_count ? &disks[index] : NULL;
}
