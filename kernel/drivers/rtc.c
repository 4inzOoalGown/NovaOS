/* Echtzeituhr (CMOS, MC146818) */
#include <nova/acpi.h>
#include <nova/io.h>
#include <nova/rtc.h>
#include <string.h>

enum { SECOND = 0x00, MINUTE = 0x02, HOUR = 0x04, DAY = 0x07, MONTH = 0x08, YEAR = 0x09 };

#define STATUS_A 0x0A
#define STATUS_B 0x0B

static uint8_t cmos_read(uint8_t index)
{
    outb(0x70, index);
    io_wait();
    return inb(0x71);
}

static void read_raw(uint8_t raw[7], uint8_t century_register)
{
    static const uint8_t registers[] = { SECOND, MINUTE, HOUR, DAY, MONTH, YEAR };
    for (int i = 0; i < 100000 && (cmos_read(STATUS_A) & 0x80); i++)
        ;
    for (int i = 0; i < 6; i++)
        raw[i] = cmos_read(registers[i]);
    raw[6] = century_register ? cmos_read(century_register) : 0;
}

static uint8_t from_bcd(uint8_t value)
{
    return (uint8_t)((value >> 4) * 10 + (value & 0x0F));
}

static uint8_t weekday(int year, int month, int day)
{
    static const uint8_t offsets[] = { 0, 3, 2, 5, 0, 3, 5, 1, 4, 6, 2, 4 };
    if (month < 3)
        year--;
    return (uint8_t)((year + year / 4 - year / 100 + year / 400 + offsets[month - 1] + day) % 7);
}

void rtc_read(struct date_time *now)
{
    uint8_t century_register = acpi_century_register();
    uint8_t raw[7], check[7];
    read_raw(raw, century_register);
    for (int i = 0; i < 10; i++) {
        read_raw(check, century_register);
        if (memcmp(raw, check, sizeof(raw)) == 0)
            break;
        memcpy(raw, check, sizeof(raw));
    }

    uint8_t format = cmos_read(STATUS_B);
    uint8_t afternoon = raw[2] & 0x80;
    raw[2] &= 0x7F;
    if (!(format & 0x04))
        for (int i = 0; i < 7; i++)
            raw[i] = from_bcd(raw[i]);
    if (!(format & 0x02))
        raw[2] = (uint8_t)(raw[2] % 12 + (afternoon ? 12 : 0));

    now->second = raw[0];
    now->minute = raw[1];
    now->hour = raw[2];
    now->day = raw[3];
    now->month = raw[4] >= 1 && raw[4] <= 12 ? raw[4] : 1;
    now->year = (uint16_t)((raw[6] >= 19 && raw[6] <= 99 ? raw[6] : 20) * 100 + raw[5]);
    now->weekday = weekday(now->year, now->month, now->day);
}
