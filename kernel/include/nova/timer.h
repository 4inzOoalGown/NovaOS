#pragma once
#include <stdint.h>

/* Systemtimer mit 1000 Hz */
void timer_init(void);
uint32_t timer_milliseconds(void);
void timer_sleep(uint32_t milliseconds);
