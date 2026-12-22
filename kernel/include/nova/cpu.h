#pragma once
#include <stdbool.h>
#include <stdint.h>

struct cpu_info {
    bool has_cpuid;
    char vendor[13];
    char name[49];
    uint32_t family, model, stepping;
    uint32_t logical_processors;
    uint32_t features_edx, features_ecx;
    bool long_mode;
};

void cpu_init(void);
const struct cpu_info *cpu_get(void);

/* Taktfrequenz des Zeitstempelzählers in kHz, misst 100 ms lang; 0 = nicht verfügbar */
uint32_t cpu_measure_khz(void);
