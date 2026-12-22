/* UTF-8 */
#include <utf8.h>

#define INVALID 0xFFFD

uint32_t utf8_next(const char **text)
{
    const unsigned char *p = (const unsigned char *)*text;
    uint32_t codepoint;
    int extra;

    if (p[0] < 0x80) {
        if (p[0])
            (*text)++;
        return p[0];
    } else if ((p[0] & 0xE0) == 0xC0) {
        codepoint = p[0] & 0x1F;
        extra = 1;
    } else if ((p[0] & 0xF0) == 0xE0) {
        codepoint = p[0] & 0x0F;
        extra = 2;
    } else if ((p[0] & 0xF8) == 0xF0) {
        codepoint = p[0] & 0x07;
        extra = 3;
    } else {
        (*text)++;
        return INVALID;
    }

    for (int i = 1; i <= extra; i++) {
        if ((p[i] & 0xC0) != 0x80) {
            *text += i;
            return INVALID;
        }
        codepoint = codepoint << 6 | (p[i] & 0x3F);
    }
    *text += extra + 1;
    return codepoint;
}

size_t utf8_encode(uint32_t codepoint, char out[4])
{
    if (codepoint < 0x80) {
        out[0] = (char)codepoint;
        return 1;
    }
    if (codepoint < 0x800) {
        out[0] = (char)(0xC0 | codepoint >> 6);
        out[1] = (char)(0x80 | (codepoint & 0x3F));
        return 2;
    }
    if (codepoint < 0x10000) {
        out[0] = (char)(0xE0 | codepoint >> 12);
        out[1] = (char)(0x80 | (codepoint >> 6 & 0x3F));
        out[2] = (char)(0x80 | (codepoint & 0x3F));
        return 3;
    }
    out[0] = (char)(0xF0 | codepoint >> 18);
    out[1] = (char)(0x80 | (codepoint >> 12 & 0x3F));
    out[2] = (char)(0x80 | (codepoint >> 6 & 0x3F));
    out[3] = (char)(0x80 | (codepoint & 0x3F));
    return 4;
}

size_t utf8_length(const char *text)
{
    size_t length = 0;
    while (utf8_next(&text))
        length++;
    return length;
}
