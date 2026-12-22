#pragma once
#include <date.h>
#include <stdint.h>

/* Echtzeituhr lesen, liefert die im CMOS gespeicherte Zeit */
void rtc_read(struct date_time *now);

/* Aktuelle Zeit in Sekunden seit 1970 */
uint64_t rtc_seconds(void);
