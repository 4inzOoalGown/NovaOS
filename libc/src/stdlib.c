/* Umwandlungen und Sortieren */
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

static void swap(char *a, char *b, size_t size)
{
    while (size--) {
        char saved = *a;
        *a++ = *b;
        *b++ = saved;
    }
}

static void sift_down(char *base, size_t root, size_t count, size_t size,
                      int (*compare)(const void *, const void *))
{
    for (size_t child; (child = 2 * root + 1) < count; root = child) {
        if (child + 1 < count && compare(base + child * size, base + (child + 1) * size) < 0)
            child++;
        if (compare(base + root * size, base + child * size) >= 0)
            return;
        swap(base + root * size, base + child * size, size);
    }
}

void qsort(void *base, size_t count, size_t size, int (*compare)(const void *, const void *))
{
    for (size_t root = count / 2; root-- > 0;)
        sift_down(base, root, count, size, compare);
    for (size_t end = count; end-- > 1;) {
        swap(base, (char *)base + end * size, size);
        sift_down(base, 0, end, size, compare);
    }
}
