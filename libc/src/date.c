/* Kalenderrechnung */
#include <date.h>

#define SECONDS_PER_DAY 86400u

/* Tage seit 1970, das Jahr beginnt intern im März */
static uint32_t days_from_date(uint32_t year, uint32_t month, uint32_t day)
{
    year -= month <= 2;
    uint32_t era = year / 400, year_of_era = year % 400;
    uint32_t day_of_year = (153 * (month > 2 ? month - 3 : month + 9) + 2) / 5 + day - 1;
    return era * 146097 + year_of_era * 365 + year_of_era / 4 - year_of_era / 100 + day_of_year
        - 719468;
}

uint64_t date_to_seconds(const struct date_time *date)
{
    if (date->year < 1970)
        return 0;
    return (uint64_t)days_from_date(date->year, date->month, date->day) * SECONDS_PER_DAY
        + date->hour * 3600u + date->minute * 60u + date->second;
}

void date_from_seconds(uint64_t seconds, struct date_time *date)
{
    uint32_t days = (uint32_t)(seconds / SECONDS_PER_DAY);
    uint32_t rest = (uint32_t)(seconds % SECONDS_PER_DAY);
    date->hour = (uint8_t)(rest / 3600);
    date->minute = (uint8_t)(rest / 60 % 60);
    date->second = (uint8_t)(rest % 60);
    date->weekday = (uint8_t)((days + 4) % 7);

    days += 719468;
    uint32_t era = days / 146097, day_of_era = days % 146097;
    uint32_t year = (day_of_era - day_of_era / 1460 + day_of_era / 36524 - day_of_era / 146096) / 365;
    uint32_t day_of_year = day_of_era - (365 * year + year / 4 - year / 100);
    uint32_t month = (5 * day_of_year + 2) / 153;
    date->day = (uint8_t)(day_of_year - (153 * month + 2) / 5 + 1);
    date->month = (uint8_t)(month < 10 ? month + 3 : month - 9);
    date->year = (uint16_t)(year + era * 400 + (date->month <= 2));
}
