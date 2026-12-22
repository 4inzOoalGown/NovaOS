/* Unit-Tests der NovaOS-libc auf dem Entwicklungsrechner */

/* Eigene Namen, damit die libc des Systems unberührt bleibt */
#define memcpy nova_memcpy
#define memmove nova_memmove
#define memset nova_memset
#define memcmp nova_memcmp
#define strlen nova_strlen
#define strnlen nova_strnlen
#define strcmp nova_strcmp
#define strncmp nova_strncmp
#define strchr nova_strchr
#define strrchr nova_strrchr
#define strstr nova_strstr
#define strlcpy nova_strlcpy
#define strlcat nova_strlcat
#define snprintf nova_snprintf
#define vsnprintf nova_vsnprintf
#define isdigit nova_isdigit
#define isxdigit nova_isxdigit
#define isalpha nova_isalpha
#define isalnum nova_isalnum
#define isspace nova_isspace
#define isupper nova_isupper
#define islower nova_islower
#define isprint nova_isprint
#define toupper nova_toupper
#define tolower nova_tolower
#define __udivmoddi4 nova_udivmoddi4
#define __udivdi3 nova_udivdi3
#define __umoddi3 nova_umoddi3

#include "../libc/src/ctype.c"
#include "../libc/src/div64.c"
#include "../libc/src/stdio.c"
#include "../libc/src/stdlib.c"
#include "../libc/src/string.c"
#include "../libc/src/utf8.c"

extern int printf(const char *format, ...);

static int checks, failures;

#define CHECK(condition) \
    do { \
        checks++; \
        if (!(condition)) { \
            failures++; \
            printf("FEHLER Zeile %d: %s\n", __LINE__, #condition); \
        } \
    } while (0)

#define CHECK_FORMAT(expected, ...) \
    do { \
        char text[128]; \
        int length = snprintf(text, sizeof(text), __VA_ARGS__); \
        checks++; \
        if (strcmp(text, expected) != 0 || length != (int)strlen(expected)) { \
            failures++; \
            printf("FEHLER Zeile %d: \"%s\" statt \"%s\"\n", __LINE__, text, expected); \
        } \
    } while (0)

static void test_string(void)
{
    char buffer[16] = "abcdefgh";
    memmove(buffer + 2, buffer, 6);
    CHECK(strcmp(buffer, "ababcdef") == 0);
    memmove(buffer, buffer + 2, 7);
    CHECK(strcmp(buffer, "abcdef") == 0);
    memset(buffer, 'x', 3);
    CHECK(memcmp(buffer, "xxxdef", 7) == 0);
    CHECK(memcmp("a\0b", "a\0c", 3) < 0);

    CHECK(strlen("") == 0 && strnlen("abcdef", 3) == 3 && strnlen("ab", 9) == 2);
    CHECK(strcmp("abc", "abd") < 0 && strcmp("abc", "ab") > 0 && strcmp("\xFF", "a") > 0);
    CHECK(strncmp("abcx", "abcy", 3) == 0 && strncmp("a", "b", 0) == 0);
    CHECK(strncmp("ab", "abc", 3) < 0);

    const char *text = "nova/os/nova";
    CHECK(strchr(text, '/') == text + 4 && strrchr(text, '/') == text + 7);
    CHECK(strchr(text, 'z') == NULL && *strchr(text, '\0') == '\0');
    CHECK(strstr(text, "os") == text + 5 && strstr(text, "xx") == NULL && strstr(text, "") == text);

    char small[5];
    CHECK(strlcpy(small, "NovaOS", sizeof(small)) == 6 && strcmp(small, "Nova") == 0);
    CHECK(strlcpy(small, "ab", sizeof(small)) == 2);
    CHECK(strlcat(small, "cdef", sizeof(small)) == 6 && strcmp(small, "abcd") == 0);
}

static void test_format(void)
{
    CHECK_FORMAT("Text 100%", "Text %d%%", 100);
    CHECK_FORMAT("-2147483648", "%d", -2147483647 - 1);
    CHECK_FORMAT("4294967295 ffffffff FFFFFFFF", "%u %x %X", ~0u, ~0u, ~0u);
    CHECK_FORMAT("18446744073709551615", "%llu", ~0ull);
    CHECK_FORMAT("-9223372036854775808", "%lld", -9223372036854775807ll - 1);
    CHECK_FORMAT("   42|42   |00042|+42", "%5d|%-5d|%05d|%+d", 42, 42, 42, 42);
    CHECK_FORMAT("-0042", "%05d", -42);
    CHECK_FORMAT("[  ab][ab  ][abc]", "[%4s][%-4s][%.3s]", "ab", "ab", "abcdef");
    CHECK_FORMAT("[   Öl][Öl   ]", "[%5s][%-5s]", "Öl", "Öl");
    CHECK_FORMAT("[  7][ab]", "[%*d][%.*s]", 3, 7, 2, "abc");
    CHECK_FORMAT("x (null)", "%c %s", 'x', (const char *)NULL);
    CHECK_FORMAT("0x00100000", "%p", (void *)0x100000);
    CHECK_FORMAT("5", "%zu", (size_t)5);

    char small[4];
    CHECK(snprintf(small, sizeof(small), "%s", "NovaOS") == 6 && strcmp(small, "Nov") == 0);
    CHECK(snprintf(NULL, 0, "%d", 12345) == 5);
}

static void test_numbers(void)
{
    uint32_t value = 0;
    CHECK(parse_u32("4294967295", &value) && value == ~0u);
    CHECK(parse_u32("0xFFffFFff", &value) && value == ~0u);
    CHECK(!parse_u32("4294967296", &value) && !parse_u32("", &value));
    CHECK(!parse_u32("0x", &value) && !parse_u32("12a", &value) && !parse_u32("-1", &value));

    static const uint64_t values[] = {
        0, 1, 7, 10, 0xFFFFFFFF, 0x100000000, 0x123456789ABCDEF, ~0ull, 1ull << 63,
    };
    for (size_t i = 0; i < sizeof(values) / sizeof(values[0]); i++) {
        for (size_t j = 1; j < sizeof(values) / sizeof(values[0]); j++) {
            CHECK(__udivdi3(values[i], values[j]) == values[i] / values[j]);
            CHECK(__umoddi3(values[i], values[j]) == values[i] % values[j]);
        }
    }
}

static void test_utf8(void)
{
    static const uint32_t codepoints[] = { 'A', 0x7F, 0x80, 0xE4, 0x7FF, 0x800, 0x20AC, 0x1F680 };
    for (size_t i = 0; i < sizeof(codepoints) / sizeof(codepoints[0]); i++) {
        char text[5] = { 0 };
        size_t length = utf8_encode(codepoints[i], text);
        const char *position = text;
        CHECK(utf8_next(&position) == codepoints[i] && position == text + length);
        CHECK(utf8_next(&position) == 0 && position == text + length);
    }
    CHECK(utf8_length("Grüße €") == 7);

    const char *broken = "\xC3" "a\x80";
    CHECK(utf8_next(&broken) == 0xFFFD && utf8_next(&broken) == 'a');
    CHECK(utf8_next(&broken) == 0xFFFD && utf8_next(&broken) == 0);
}

int main(void)
{
    test_string();
    test_format();
    test_numbers();
    test_utf8();
    printf("%d von %d libc-Prüfungen bestanden\n", checks - failures, checks);
    return failures != 0;
}
