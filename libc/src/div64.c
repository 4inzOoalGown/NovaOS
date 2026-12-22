/* 64-Bit-Division für 32-Bit-Code (sonst aus libgcc) */
#include <stdint.h>

uint64_t __udivmoddi4(uint64_t value, uint64_t divisor, uint64_t *remainder);
uint64_t __udivdi3(uint64_t value, uint64_t divisor);
uint64_t __umoddi3(uint64_t value, uint64_t divisor);

uint64_t __udivmoddi4(uint64_t value, uint64_t divisor, uint64_t *remainder)
{
    if (divisor >> 32 == 0) {
        uint32_t d = (uint32_t)divisor;
        uint32_t high = (uint32_t)(value >> 32);
        uint32_t low = (uint32_t)value;
        uint32_t quotient_high = high / d;
        uint32_t rest = high % d;
        uint32_t quotient_low;
        __asm__("divl %4" : "=a"(quotient_low), "=d"(rest) : "0"(low), "1"(rest), "rm"(d));
        if (remainder)
            *remainder = rest;
        return (uint64_t)quotient_high << 32 | quotient_low;
    }

    uint64_t quotient = 0, rest = 0;
    for (int bit = 63; bit >= 0; bit--) {
        rest = rest << 1 | (value >> bit & 1);
        if (rest >= divisor) {
            rest -= divisor;
            quotient |= 1ull << bit;
        }
    }
    if (remainder)
        *remainder = rest;
    return quotient;
}

uint64_t __udivdi3(uint64_t value, uint64_t divisor)
{
    return __udivmoddi4(value, divisor, 0);
}

uint64_t __umoddi3(uint64_t value, uint64_t divisor)
{
    uint64_t rest;
    __udivmoddi4(value, divisor, &rest);
    return rest;
}
