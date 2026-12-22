#pragma once
#include <stdint.h>

struct date_time {
    uint16_t year;
    uint8_t month, day, hour, minute, second;
    uint8_t weekday;    /* 0 = Sonntag */
};

/* Umrechnung in Sekunden seit 1970, ohne Zeitzonen */
uint64_t date_to_seconds(const struct date_time *date);
void date_from_seconds(uint64_t seconds, struct date_time *date);
