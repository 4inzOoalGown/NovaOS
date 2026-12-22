/* Speicher- und Zeichenkettenfunktionen */
#include <stdlib.h>
#include <string.h>

void *memcpy(void *dest, const void *src, size_t count)
{
    void *result = dest;
    __asm__ volatile("rep movsb" : "+D"(dest), "+S"(src), "+c"(count) : : "memory");
    return result;
}

void *memmove(void *dest, const void *src, size_t count)
{
    if ((char *)dest <= (const char *)src || (char *)dest >= (const char *)src + count)
        return memcpy(dest, src, count);

    unsigned char *d = (unsigned char *)dest + count - 1;
    const unsigned char *s = (const unsigned char *)src + count - 1;
    __asm__ volatile("std; rep movsb; cld" : "+D"(d), "+S"(s), "+c"(count) : : "memory");
    return dest;
}

void *memset(void *dest, int value, size_t count)
{
    void *result = dest;
    __asm__ volatile("rep stosb" : "+D"(dest), "+c"(count) : "a"(value) : "memory");
    return result;
}

int memcmp(const void *a, const void *b, size_t count)
{
    const unsigned char *x = a;
    const unsigned char *y = b;
    for (; count; count--, x++, y++)
        if (*x != *y)
            return *x - *y;
    return 0;
}

size_t strlen(const char *text)
{
    const char *end = text;
    while (*end)
        end++;
    return (size_t)(end - text);
}

size_t strnlen(const char *text, size_t max)
{
    size_t length = 0;
    while (length < max && text[length])
        length++;
    return length;
}

int strcmp(const char *a, const char *b)
{
    while (*a && *a == *b) {
        a++;
        b++;
    }
    return (unsigned char)*a - (unsigned char)*b;
}

int strncmp(const char *a, const char *b, size_t count)
{
    while (count && *a && *a == *b) {
        a++;
        b++;
        count--;
    }
    return count ? (unsigned char)*a - (unsigned char)*b : 0;
}

char *strchr(const char *text, int c)
{
    for (;; text++) {
        if (*text == (char)c)
            return (char *)text;
        if (!*text)
            return NULL;
    }
}

char *strrchr(const char *text, int c)
{
    const char *found = NULL;
    for (;; text++) {
        if (*text == (char)c)
            found = text;
        if (!*text)
            return (char *)found;
    }
}

char *strstr(const char *text, const char *needle)
{
    size_t length = strlen(needle);
    for (; ; text++) {
        if (strncmp(text, needle, length) == 0)
            return (char *)text;
        if (!*text)
            return NULL;
    }
}

size_t strlcpy(char *dest, const char *src, size_t size)
{
    size_t length = strlen(src);
    if (size) {
        size_t count = length < size - 1 ? length : size - 1;
        memcpy(dest, src, count);
        dest[count] = '\0';
    }
    return length;
}

size_t strlcat(char *dest, const char *src, size_t size)
{
    size_t used = strnlen(dest, size);
    if (used == size)
        return size + strlen(src);
    return used + strlcpy(dest + used, src, size - used);
}

char *strdup(const char *text)
{
    size_t size = strlen(text) + 1;
    char *copy = malloc(size);
    return copy ? memcpy(copy, text, size) : NULL;
}
