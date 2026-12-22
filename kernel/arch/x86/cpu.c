/* Prozessorerkennung über CPUID */
#include <nova/cpu.h>
#include <nova/timer.h>
#include <string.h>

#define EFLAGS_ID   (1u << 21)
#define FEATURE_TSC (1u << 4)
#define FEATURE_HTT (1u << 28)

static struct cpu_info info;

static void cpuid(uint32_t leaf, uint32_t out[4])
{
    __asm__ volatile("cpuid" : "=a"(out[0]), "=b"(out[1]), "=c"(out[2]), "=d"(out[3])
                             : "a"(leaf), "c"(0));
}

static bool cpuid_supported(void)
{
    uint32_t before, after;
    __asm__ volatile("pushfl; popl %0; movl %0, %1; xorl %2, %1; pushl %1; popfl;"
                     "pushfl; popl %1; pushl %0; popfl"
                     : "=&r"(before), "=&r"(after) : "i"(EFLAGS_ID) : "cc");
    return (before ^ after) & EFLAGS_ID;
}

static uint64_t timestamp(void)
{
    uint64_t value;
    __asm__ volatile("rdtsc" : "=A"(value));
    return value;
}

void cpu_init(void)
{
    info.has_cpuid = cpuid_supported();
    if (!info.has_cpuid)
        return;

    uint32_t r[4];
    cpuid(0, r);
    uint32_t max_leaf = r[0];
    memcpy(info.vendor, &r[1], 4);
    memcpy(info.vendor + 4, &r[3], 4);
    memcpy(info.vendor + 8, &r[2], 4);

    if (max_leaf >= 1) {
        cpuid(1, r);
        info.stepping = r[0] & 0xF;
        info.model = r[0] >> 4 & 0xF;
        info.family = r[0] >> 8 & 0xF;
        if (info.family == 6 || info.family == 15)
            info.model |= (r[0] >> 16 & 0xF) << 4;
        if (info.family == 15)
            info.family += r[0] >> 20 & 0xFF;
        info.features_ecx = r[2];
        info.features_edx = r[3];
        info.logical_processors = r[3] & FEATURE_HTT ? r[1] >> 16 & 0xFF : 1;
    }

    cpuid(0x80000000, r);
    uint32_t max_extended = r[0];
    if (max_extended >= 0x80000001) {
        cpuid(0x80000001, r);
        info.long_mode = r[3] & (1u << 29);
    }
    if (max_extended >= 0x80000004) {
        char raw[49] = { 0 };
        for (uint32_t i = 0; i < 3; i++) {
            cpuid(0x80000002 + i, r);
            memcpy(raw + i * 16, r, 16);
        }
        const char *start = raw;
        while (*start == ' ')
            start++;
        strlcpy(info.name, start, sizeof(info.name));
        for (size_t end = strlen(info.name); end && info.name[end - 1] == ' '; end--)
            info.name[end - 1] = '\0';
    }
}

const struct cpu_info *cpu_get(void)
{
    return &info;
}

uint32_t cpu_measure_khz(void)
{
    if (!(info.features_edx & FEATURE_TSC))
        return 0;

    uint32_t tick = timer_milliseconds();
    while (timer_milliseconds() == tick)
        ;
    uint64_t start = timestamp();
    tick = timer_milliseconds();
    while (timer_milliseconds() - tick < 100)
        ;
    return (uint32_t)((timestamp() - start) / 100);
}
