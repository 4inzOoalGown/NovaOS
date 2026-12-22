/* Zeileneditor */
#include "lineedit.h"
#include <nova/console.h>
#include <nova/keyboard.h>
#include <nova/serial.h>
#include <stdbool.h>
#include <stdlib.h>
#include <string.h>
#include <utf8.h>

static struct {
    uint16_t text[LINE_MAX_CHARS];
    int length, cursor, drawn;
    int row, column;
    void (*print_prompt)(void);
} line;

static char *history[HISTORY_SIZE];
static size_t history_next, history_used;

size_t history_count(void)
{
    return history_used;
}

const char *history_at(size_t index)
{
    return history[(history_next + HISTORY_SIZE - history_used + index) % HISTORY_SIZE];
}

void history_clear(void)
{
    for (size_t i = 0; i < HISTORY_SIZE; i++) {
        free(history[i]);
        history[i] = NULL;
    }
    history_next = history_used = 0;
}

static void history_add(const char *text)
{
    if (!*text || (history_used && strcmp(history_at(history_used - 1), text) == 0))
        return;
    char *copy = strdup(text);
    if (!copy)
        return;
    free(history[history_next]);
    history[history_next] = copy;
    history_next = (history_next + 1) % HISTORY_SIZE;
    if (history_used < HISTORY_SIZE)
        history_used++;
}

static void redraw(void)
{
    int last_row = line.row + (line.column + line.length) / VGA_COLUMNS;
    for (; last_row >= VGA_ROWS; last_row--) {
        console_scroll();
        line.row--;
    }

    int cells = line.length > line.drawn ? line.length : line.drawn;
    for (int i = 0; i < cells; i++) {
        int position = line.column + i;
        int row = line.row + position / VGA_COLUMNS;
        if (row < VGA_ROWS)
            console_put_cell(row, position % VGA_COLUMNS, i < line.length ? line.text[i] : ' ',
                             COLOR_WHITE);
    }
    line.drawn = line.length;

    int position = line.column + line.cursor;
    console_set_position(line.row + position / VGA_COLUMNS, position % VGA_COLUMNS);
}

static void start_prompt(void)
{
    line.print_prompt();
    console_get_position(&line.row, &line.column);
    line.drawn = 0;
}

static void move_to_end(void)
{
    line.cursor = line.length;
    redraw();
}

static void insert(uint32_t codepoint)
{
    if (line.length >= LINE_MAX_CHARS)
        return;
    memmove(line.text + line.cursor + 1, line.text + line.cursor,
            (size_t)(line.length - line.cursor) * sizeof(line.text[0]));
    line.text[line.cursor++] = (uint16_t)codepoint;
    line.length++;
}

static void delete_at(int position)
{
    if (position < 0 || position >= line.length)
        return;
    line.length--;
    memmove(line.text + position, line.text + position + 1,
            (size_t)(line.length - position) * sizeof(line.text[0]));
}

static void load(const char *text)
{
    line.length = 0;
    uint32_t codepoint;
    while (line.length < LINE_MAX_CHARS && (codepoint = utf8_next(&text)))
        line.text[line.length++] = (uint16_t)codepoint;
    line.cursor = line.length;
}

static void encode(int start, int end, char *out)
{
    for (int i = start; i < end; i++)
        out += utf8_encode(line.text[i], out);
    *out = '\0';
}

static void complete(completion_source source)
{
    char before[LINE_MAX_BYTES], word[LINE_MAX_BYTES];
    int start = line.cursor;
    while (start > 0 && line.text[start - 1] != ' ')
        start--;
    encode(0, start, before);
    encode(start, line.cursor, word);

    size_t typed = strlen(word), matches = 0, common = 0;
    const char *first = NULL, *candidate;
    for (size_t i = 0; (candidate = source(before, i)); i++) {
        if (strncmp(candidate, word, typed) != 0)
            continue;
        if (matches++ == 0) {
            first = candidate;
            common = strlen(candidate);
        } else {
            size_t same = 0;
            while (same < common && candidate[same] == first[same])
                same++;
            common = same;
        }
    }
    if (!matches)
        return;

    for (size_t i = typed; i < common; i++)
        insert((unsigned char)first[i]);
    if (matches == 1) {
        if (line.cursor == line.length || line.text[line.cursor] != ' ')
            insert(' ');
        return;
    }
    if (common > typed)
        return;

    int cursor = line.cursor;
    move_to_end();
    kprintf("\n");
    for (size_t i = 0; (candidate = source(before, i)); i++)
        if (strncmp(candidate, word, typed) == 0)
            kprintf_color(COLOR_CYAN, "%s  ", candidate);
    kprintf("\n");
    line.cursor = cursor;
    start_prompt();
}

void lineedit_read(void (*print_prompt)(void), completion_source source,
                   char *out, size_t size)
{
    static char draft[LINE_MAX_BYTES], text[LINE_MAX_BYTES];
    size_t position = history_used;

    line.print_prompt = print_prompt;
    line.length = line.cursor = 0;
    start_prompt();

    for (;;) {
        redraw();
        struct key_event event;
        keyboard_wait(&event);

        if (event.control) {
            switch (event.code) {
            case 'c':
                move_to_end();
                kprintf_color(COLOR_MUTED, "^C");
                kprintf("\n");
                line.length = line.cursor = 0;
                position = history_used;
                start_prompt();
                break;
            case 'l':
                console_clear();
                start_prompt();
                break;
            case 'u':
                line.length = line.cursor = 0;
                break;
            case 'a':
                line.cursor = 0;
                break;
            case 'e':
                line.cursor = line.length;
                break;
            }
            continue;
        }

        switch (event.code) {
        case '\n':
            move_to_end();
            encode(0, line.length, text);
            serial_write(text);
            kprintf("\n");
            history_add(text);
            strlcpy(out, text, size);
            return;
        case '\b':
            if (line.cursor > 0)
                delete_at(--line.cursor);
            break;
        case '\t':
            complete(source);
            break;
        case KEY_DELETE:
            delete_at(line.cursor);
            break;
        case KEY_LEFT:
            if (line.cursor > 0)
                line.cursor--;
            break;
        case KEY_RIGHT:
            if (line.cursor < line.length)
                line.cursor++;
            break;
        case KEY_HOME:
            line.cursor = 0;
            break;
        case KEY_END:
            line.cursor = line.length;
            break;
        case KEY_UP:
            if (position == 0)
                break;
            if (position == history_used)
                encode(0, line.length, draft);
            load(history_at(--position));
            break;
        case KEY_DOWN:
            if (position == history_used)
                break;
            position++;
            load(position == history_used ? draft : history_at(position));
            break;
        default:
            if (event.code >= ' ' && event.code < 0x10000 && !event.alt)
                insert(event.code);
        }
    }
}
