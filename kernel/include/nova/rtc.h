#pragma once
#include <stdint.h>

struct date_time {
    uint16_t year;
    uint8_t month, day, hour, minute, second;
    uint8_t weekday;    /* 0 = Sonntag */
};

/* Echtzeituhr lesen, liefert die im CMOS gespeicherte Zeit */
void rtc_read(struct date_time *now);
