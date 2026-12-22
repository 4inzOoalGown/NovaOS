#pragma once

__attribute__((noreturn)) void power_reboot(void);

/* Kehrt nur zurück, wenn das Ausschalten nicht möglich ist */
void power_off(void);
