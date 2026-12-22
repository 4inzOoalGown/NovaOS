/* Formatierte Ausgabe in einen Puffer */
#include <stdbool.h>
#include <stdint.h>
#include <stdio.h>
#include <string.h>

struct sink {
    char *buffer;
    size_t size;
    size_t length;
};

static void put(struct sink *sink, char c)
{
    if (sink->length + 1 < sink->size)
        sink->buffer[sink->length] = c;
    sink->length++;
}

static void pad(struct sink *sink, char c, int count)
{
    while (count-- > 0)
        put(sink, c);
}

/* Breite in Zeichen, nicht in Bytes (UTF-8) */
static int display_width(const char *text, size_t bytes)
{
    int width = 0;
    for (size_t i = 0; i < bytes; i++)
        if (((unsigned char)text[i] & 0xC0) != 0x80)
            width++;
    return width;
}

static size_t format_number(char *out, uint64_t value, unsigned base, bool upper)
{
    const char *digits = upper ? "0123456789ABCDEF" : "0123456789abcdef";
    char reversed[24];
    size_t count = 0;
    do {
        reversed[count++] = digits[value % base];
        value /= base;
    } while (value);
    for (size_t i = 0; i < count; i++)
        out[i] = reversed[count - 1 - i];
    return count;
}

int vsnprintf(char *buffer, size_t size, const char *format, va_list args)
{
    struct sink sink = { buffer, size, 0 };

    for (; *format; format++) {
        if (*format != '%') {
            put(&sink, *format);
            continue;
        }
        format++;

        bool left = false, zero = false, plus = false;
        for (;; format++) {
            if (*format == '-')
                left = true;
            else if (*format == '0')
                zero = true;
            else if (*format == '+')
                plus = true;
            else
                break;
        }

        int width = 0;
        if (*format == '*') {
            width = va_arg(args, int);
            if (width < 0) {
                left = true;
                width = -width;
            }
            format++;
        } else {
            while (*format >= '0' && *format <= '9')
                width = width * 10 + (*format++ - '0');
        }

        int precision = -1;
        if (*format == '.') {
            format++;
            precision = 0;
            if (*format == '*') {
                precision = va_arg(args, int);
                format++;
            } else {
                while (*format >= '0' && *format <= '9')
                    precision = precision * 10 + (*format++ - '0');
            }
        }

        size_t argument_size = sizeof(int);
        if (*format == 'z') {
            argument_size = sizeof(size_t);
            format++;
        } else if (*format == 'l') {
            argument_size = sizeof(long);
            format++;
            if (*format == 'l') {
                argument_size = sizeof(long long);
                format++;
            }
        }

        char number[24];
        const char *text = number;
        size_t bytes = 0;
        const char *prefix = "";

        switch (*format) {
        case 'd':
        case 'i': {
            int64_t value = argument_size == 8 ? va_arg(args, long long) : va_arg(args, int);
            uint64_t magnitude = value < 0 ? 0 - (uint64_t)value : (uint64_t)value;
            prefix = value < 0 ? "-" : plus ? "+" : "";
            bytes = format_number(number, magnitude, 10, false);
            break;
        }
        case 'u':
        case 'x':
        case 'X': {
            uint64_t value = argument_size == 8 ? va_arg(args, unsigned long long)
                                                : va_arg(args, unsigned int);
            bytes = format_number(number, value, *format == 'u' ? 10 : 16, *format == 'X');
            break;
        }
        case 'p':
            prefix = "0x";
            bytes = format_number(number, (uintptr_t)va_arg(args, void *), 16, false);
            zero = true;
            width = 10;
            break;
        case 'c':
            number[0] = (char)va_arg(args, int);
            bytes = 1;
            zero = false;
            break;
        case 's':
            text = va_arg(args, const char *);
            if (!text)
                text = "(null)";
            bytes = precision >= 0 ? strnlen(text, (size_t)precision) : strlen(text);
            zero = false;
            break;
        case '%':
            put(&sink, '%');
            continue;
        case '\0':
            format--;
            continue;
        default:
            put(&sink, '%');
            put(&sink, *format);
            continue;
        }

        int fill = width - display_width(text, bytes) - (int)strlen(prefix);
        if (!left && !zero)
            pad(&sink, ' ', fill);
        while (*prefix)
            put(&sink, *prefix++);
        if (!left && zero)
            pad(&sink, '0', fill);
        for (size_t i = 0; i < bytes; i++)
            put(&sink, text[i]);
        if (left)
            pad(&sink, ' ', fill);
    }

    if (size)
        buffer[sink.length < size ? sink.length : size - 1] = '\0';
    return (int)sink.length;
}

int snprintf(char *buffer, size_t size, const char *format, ...)
{
    va_list args;
    va_start(args, format);
    int length = vsnprintf(buffer, size, format, args);
    va_end(args);
    return length;
}
