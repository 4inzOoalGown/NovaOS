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
#define strdup nova_strdup
#define malloc nova_malloc
#define calloc nova_calloc
#define realloc nova_realloc
#define free nova_free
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
#define qsort nova_qsort
#define __udivmoddi4 nova_udivmoddi4
#define __udivdi3 nova_udivdi3
#define __umoddi3 nova_umoddi3

#include "../libc/src/ctype.c"
#include "../libc/src/date.c"
#include "../libc/src/div64.c"
#include "../libc/src/malloc.c"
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

/* Kernelseite des Heaps: ein fester Bereich, der wächst und schrumpft */
#define ARENA_SIZE (8 * 1024 * 1024)
static char arena[ARENA_SIZE] __attribute__((aligned(4096)));
static size_t arena_used, arena_limit = ARENA_SIZE;
static const char *last_error;

void *heap_extend(size_t bytes)
{
    CHECK(bytes && bytes % PAGE == 0);
    if (bytes > arena_limit - arena_used)
        return NULL;
    void *start = arena + arena_used;
    memset(start, 0xA5, bytes);
    arena_used += bytes;
    return start;
}

void heap_release(size_t bytes)
{
    CHECK(bytes % PAGE == 0 && bytes <= arena_used);
    arena_used -= bytes;
    memset(arena + arena_used, 0x5A, bytes);
}

void heap_error(const char *reason, const void *address)
{
    (void)address;
    last_error = reason;
}

/* Alle Blöcke der Reihe nach ablaufen und Verkettung prüfen */
static bool heap_consistent(void)
{
    size_t previous = 0, used = 0, blocks = 0, free_blocks = 0, listed = 0;
    bool after_free = false;
    char *position = arena;
    struct block *block = NULL;
    while (position < arena + arena_used) {
        block = (struct block *)position;
        bool is_free = block->magic == MAGIC_FREE;
        if ((!is_free && block->magic != MAGIC_USED) || block->previous_size != previous
            || block->size < MIN_BLOCK || block->size % ALIGNMENT || (is_free && after_free))
            return false;
        used += is_free ? 0 : block->size;
        blocks += !is_free;
        free_blocks += is_free;
        after_free = is_free;
        previous = block->size;
        position += block->size;
    }
    for (int i = 0; i < BIN_COUNT; i++)
        for (struct free_block *entry = bins[i]; entry; entry = entry->next, listed++)
            if (entry->head.magic != MAGIC_FREE || bin_index(entry->head.size) != i)
                return false;
    return position == arena + arena_used && block == last && listed == free_blocks
        && used == statistics.used && blocks == statistics.blocks
        && statistics.size == arena_used && heap_end == arena + arena_used;
}

static void test_malloc(void)
{
    enum { SLOTS = 300 };
    static unsigned char *slots[SLOTS];
    static size_t sizes[SLOTS];
    uint32_t random = 42;
    bool aligned = true, intact = true, consistent = true;

    for (int step = 0; step < 60000; step++) {
        random = random * 1664525u + 1013904223u;
        int i = (int)((random >> 8) % SLOTS);
        size_t size = (random >> 20) % (step % 50 ? 300 : 40000);
        for (size_t j = 0; slots[i] && j < sizes[i]; j++)
            intact = intact && slots[i][j] == (unsigned char)(i + j);
        if (random >> 5 & 1) {
            unsigned char *moved = realloc(slots[i], size);
            if (moved) {
                size_t kept = !slots[i] ? 0 : size < sizes[i] ? size : sizes[i];
                for (size_t j = 0; j < kept; j++)
                    intact = intact && moved[j] == (unsigned char)(i + j);
                slots[i] = moved;
                sizes[i] = size;
            }
        } else {
            free(slots[i]);
            slots[i] = malloc(size);
            sizes[i] = slots[i] ? size : 0;
        }
        aligned = aligned && (uintptr_t)slots[i] % 16 == 0;
        for (size_t j = 0; slots[i] && j < sizes[i]; j++)
            slots[i][j] = (unsigned char)(i + j);
        if (step % 100 == 0)
            consistent = consistent && heap_consistent();
    }
    CHECK(aligned && intact && consistent && !last_error);
    CHECK(statistics.blocks > SLOTS / 2);
    for (int i = 0; i < SLOTS; i++)
        free(slots[i]);
    CHECK(heap_consistent() && statistics.used == 0 && statistics.blocks == 0);
    CHECK(arena_used < TRIM_BYTES);

    unsigned *zeroed = calloc(100, sizeof(unsigned));
    bool zero = zeroed != NULL;
    for (int i = 0; i < 100; i++)
        zero = zero && zeroed[i] == 0;
    CHECK(zero);
    free(zeroed);
    CHECK(calloc(SIZE_MAX / 2, 4) == NULL && malloc(SIZE_MAX) == NULL && malloc(SIZE_MAX / 2) == NULL);
    char *copy = strdup("Nova");
    CHECK(strcmp(copy, "Nova") == 0);
    free(copy);
    free(NULL);

    /* Speichermangel */
    void *big = malloc(ARENA_SIZE - 64 * 1024);
    CHECK(big && !malloc(ARENA_SIZE / 2) && heap_consistent());
    free(big);
    CHECK(heap_consistent() && !last_error);

    /* Fehler erkennen */
    char *first = malloc(32), *second = malloc(32), *third = malloc(32);
    free(second);
    CHECK(!last_error);
    free(second);
    CHECK(last_error && strcmp(last_error, "Speicher doppelt freigegeben") == 0);
    last_error = NULL;
    free(first + 8);
    CHECK(last_error);
    last_error = NULL;
    free(arena + ARENA_SIZE);
    CHECK(last_error);
    last_error = NULL;
    second = malloc(32);
    memset(second, 'x', 48);
    free(second);
    CHECK(last_error && strcmp(last_error, "Über das Ende des Blocks geschrieben") == 0);
    (void)third;
}

static int compare_ints(const void *a, const void *b)
{
    int x = *(const int *)a, y = *(const int *)b;
    return (x > y) - (x < y);
}

static void test_sort(void)
{
    int values[200];
    for (int count = 0; count <= 200; count += count < 10 ? 1 : 38) {
        long sum = 0, sorted_sum = 0;
        bool sorted = true;
        for (int i = 0; i < count; i++)
            sum += values[i] = (i * 7919 + 13) % 101 - 50;
        qsort(values, (size_t)count, sizeof(int), compare_ints);
        for (int i = 0; i < count; i++) {
            sorted_sum += values[i];
            sorted = sorted && (i == 0 || values[i - 1] <= values[i]);
        }
        CHECK(sorted && sum == sorted_sum);
    }
}

static void test_date(void)
{
    static const struct { struct date_time date; uint64_t seconds; } cases[] = {
        { { 1970, 1, 1, 0, 0, 0, 4 }, 0 },
        { { 2000, 2, 29, 12, 0, 0, 2 }, 951825600 },
        { { 2024, 12, 31, 23, 59, 59, 2 }, 1735689599 },
        { { 2026, 12, 22, 14, 3, 27, 2 }, 1797948207 },
        { { 2100, 3, 1, 0, 0, 0, 1 }, 4107542400 },
    };
    for (size_t i = 0; i < sizeof(cases) / sizeof(cases[0]); i++) {
        struct date_time date;
        CHECK(date_to_seconds(&cases[i].date) == cases[i].seconds);
        date_from_seconds(cases[i].seconds, &date);
        CHECK(memcmp(&date, &cases[i].date, sizeof(date)) == 0);
    }
    /* Jeder Tag von 1970 bis 2199 */
    bool same = true;
    for (uint64_t day = 0; day < 84000; day++) {
        struct date_time date;
        date_from_seconds(day * 86400 + 4711, &date);
        same = same && date_to_seconds(&date) == day * 86400 + 4711
            && date.month >= 1 && date.month <= 12 && date.day >= 1 && date.day <= 31;
    }
    CHECK(same);
}

int main(void)
{
    test_string();
    test_format();
    test_numbers();
    test_utf8();
    test_malloc();
    test_sort();
    test_date();
    printf("%d von %d libc-Prüfungen bestanden\n", checks - failures, checks);
    return failures != 0;
}
