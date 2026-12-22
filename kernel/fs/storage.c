/* Einbinden der Festplatte */
#include <nova/ata.h>
#include <nova/console.h>
#include <nova/rtc.h>
#include <nova/storage.h>

static const struct disk *mounted_disk;
static struct novafs_check check;

uint64_t novafs_time(void)
{
    return rtc_seconds();
}

enum novafs_result storage_init(void)
{
    enum novafs_result result = NOVAFS_NOT_MOUNTED;
    for (size_t i = 0; i < ata_disk_count(); i++) {
        enum novafs_result attempt = novafs_mount(ata_disk_at(i), NOVAFS_FIRST_SECTOR, &check);
        klog("Festplatte %zu: %s", i, novafs_error_text(attempt));
        if (attempt == NOVAFS_OK) {
            if (check.performed)
                klog("NovaFS geprüft, %u Einträge entfernt", check.removed);
            mounted_disk = ata_disk_at(i);
            return NOVAFS_OK;
        }
        if (attempt != NOVAFS_NOT_FORMATTED)
            result = attempt;
    }
    return result;
}

const struct novafs_check *storage_check(void)
{
    return &check;
}

const struct disk *storage_disk(void)
{
    return mounted_disk;
}
