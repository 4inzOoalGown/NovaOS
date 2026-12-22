#pragma once
#include <stdbool.h>
#include <stdint.h>

/* ACPI-Tabellen: nur was für Ausschalten, Neustart und Uhr nötig ist */
bool acpi_init(void);
bool acpi_power_off(void);
void acpi_reset(void);
uint8_t acpi_century_register(void);
