/* Umwandlungen */
#include <ctype.h>
#include <stdlib.h>

bool parse_u32(const char *text, uint32_t *value)
{
    uint32_t base = 10;
    if (text[0] == '0' && tolower(text[1]) == 'x') {
        base = 16;
        text += 2;
    }
    if (!*text)
        return false;

    uint32_t result = 0;
    for (; *text; text++) {
        int c = tolower(*text);
        uint32_t digit;
        if (isdigit(c))
            digit = (uint32_t)(c - '0');
        else if (base == 16 && isxdigit(c))
            digit = (uint32_t)(c - 'a' + 10);
        else
            return false;
        if (result > (UINT32_MAX - digit) / base)
            return false;
        result = result * base + digit;
    }
    *value = result;
    return true;
}
