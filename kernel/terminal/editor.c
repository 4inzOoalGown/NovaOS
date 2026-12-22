/* Texteditor */
#include "editor.h"
#include "commands.h"
#include <nova/console.h>
#include <nova/cp437.h>
#include <nova/keyboard.h>
#include <nova/novafs.h>
#include <nova/vga.h>
#include <stdbool.h>
#include <stdint.h>
#include <stdio.h>
#include <stdlib.h>
#include <string.h>
#include <utf8.h>

#define TEXT_TOP    1
#define TEXT_ROWS   (VGA_ROWS - 3)
#define MESSAGE_ROW (VGA_ROWS - 2)
#define HELP_ROW    (VGA_ROWS - 1)
#define TAB_WIDTH   8
#define SEARCH_MAX  40

struct line {
    uint32_t *text;
    int length, capacity;
};

static struct {
    const char *path;
    struct line *lines;
    int count, capacity;
    int row, column;            /* Cursor: Zeile und Zeichen */
    int wanted;                 /* gewünschte Bildschirmspalte bei hoch/runter */
    int top, left;              /* sichtbarer Ausschnitt */
    bool modified;
    struct line clipboard;
    uint32_t search[SEARCH_MAX];
    int search_length;
    char message[100];
} editor;

static void show_message(const char *text)
{
    strlcpy(editor.message, text, sizeof(editor.message));
}

/* Zeilen */

static bool line_reserve(struct line *line, int length)
{
    if (length <= line->capacity)
        return true;
    int capacity = length + length / 2 + 8;
    uint32_t *text = realloc(line->text, (size_t)capacity * sizeof(*text));
    if (!text)
        return false;
    line->text = text;
    line->capacity = capacity;
    return true;
}

static bool line_insert(struct line *line, int position, const uint32_t *text, int length)
{
    if (!line_reserve(line, line->length + length))
        return false;
    memmove(line->text + position + length, line->text + position,
            (size_t)(line->length - position) * sizeof(*text));
    memcpy(line->text + position, text, (size_t)length * sizeof(*text));
    line->length += length;
    return true;
}

static void line_delete(struct line *line, int position)
{
    line->length--;
    memmove(line->text + position, line->text + position + 1,
            (size_t)(line->length - position) * sizeof(*line->text));
}

/* Leere Zeile einfügen */
static bool insert_row(int row)
{
    if (editor.count == editor.capacity) {
        int capacity = editor.capacity * 2 + 32;
        struct line *lines = realloc(editor.lines, (size_t)capacity * sizeof(*lines));
        if (!lines)
            return false;
        editor.lines = lines;
        editor.capacity = capacity;
    }
    memmove(editor.lines + row + 1, editor.lines + row,
            (size_t)(editor.count - row) * sizeof(*editor.lines));
    editor.lines[row] = (struct line) { NULL, 0, 0 };
    editor.count++;
    return true;
}

static void delete_row(int row)
{
    free(editor.lines[row].text);
    editor.count--;
    memmove(editor.lines + row, editor.lines + row + 1,
            (size_t)(editor.count - row) * sizeof(*editor.lines));
}

static struct line *current(void)
{
    return &editor.lines[editor.row];
}

/* Bildschirmspalte eines Zeichens, Tabs eingerechnet */
static int screen_column(const struct line *line, int position)
{
    int column = 0;
    for (int i = 0; i < position; i++)
        column += line->text[i] == '\t' ? TAB_WIDTH - column % TAB_WIDTH : 1;
    return column;
}

static int position_at(const struct line *line, int wanted)
{
    int position = 0;
    while (position < line->length && screen_column(line, position + 1) <= wanted)
        position++;
    return position;
}

/* Laden und Speichern */

enum load_result { LOAD_OK, LOAD_NO_MEMORY, LOAD_NOT_TEXT };

static enum load_result load_text(const char *data, size_t size)
{
    const char *position = data, *end = data + size;
    if (!insert_row(0))
        return LOAD_NO_MEMORY;
    while (position < end) {
        const char *start = position;
        uint32_t c = utf8_next(&position);
        char encoded[4];
        if (c == 0 || position > end || utf8_encode(c, encoded) != (size_t)(position - start)
            || memcmp(encoded, start, (size_t)(position - start)) != 0)
            return LOAD_NOT_TEXT;
        struct line *line = &editor.lines[editor.count - 1];
        if (c == '\n' ? !insert_row(editor.count) : !line_insert(line, line->length, &c, 1))
            return LOAD_NO_MEMORY;
    }
    return LOAD_OK;
}

static bool save(void)
{
    size_t size = 0;
    char encoded[4];
    for (int row = 0; row < editor.count; row++) {
        const struct line *line = &editor.lines[row];
        for (int i = 0; i < line->length; i++)
            size += utf8_encode(line->text[i], encoded);
        size += row + 1 < editor.count;
    }
    char *data = malloc(size + 4);
    if (!data) {
        show_message("Nicht gespeichert: Zu wenig Arbeitsspeicher");
        return false;
    }
    char *out = data;
    for (int row = 0; row < editor.count; row++) {
        const struct line *line = &editor.lines[row];
        for (int i = 0; i < line->length; i++)
            out += utf8_encode(line->text[i], out);
        if (row + 1 < editor.count)
            *out++ = '\n';
    }
    enum novafs_result result = novafs_write(editor.path, data, size);
    free(data);
    if (result != NOVAFS_OK) {
        snprintf(editor.message, sizeof(editor.message), "Nicht gespeichert: %s",
                 novafs_error_text(result));
        return false;
    }
    editor.modified = false;
    snprintf(editor.message, sizeof(editor.message), "Gespeichert: %d Zeilen, %zu Bytes",
             editor.count, size);
    return true;
}

/* Anzeige */

static void draw_bar(int row, const char *text, uint8_t attribute)
{
    int column = 0;
    uint32_t codepoint;
    while (column < VGA_COLUMNS && (codepoint = utf8_next(&text)))
        vga_put(row, column++, cp437_from_unicode(codepoint), attribute);
    while (column < VGA_COLUMNS)
        vga_put(row, column++, ' ', attribute);
}

static void draw_line(int screen_row, const struct line *line)
{
    int column = -editor.left;
    for (int i = 0; line && i < line->length && column < VGA_COLUMNS; i++) {
        uint32_t c = line->text[i];
        int width = c == '\t' ? TAB_WIDTH - (column + editor.left) % TAB_WIDTH : 1;
        for (; width > 0; width--, column++)
            if (column >= 0 && column < VGA_COLUMNS)
                console_put_cell(screen_row, column, c == '\t' ? ' ' : c, COLOR_WHITE);
    }
    for (column = column < 0 ? 0 : column; column < VGA_COLUMNS; column++)
        console_put_cell(screen_row, column, ' ', COLOR_TEXT);
}

static void draw(void)
{
    int column = screen_column(current(), editor.column);
    if (editor.row < editor.top)
        editor.top = editor.row;
    if (editor.row >= editor.top + TEXT_ROWS)
        editor.top = editor.row - TEXT_ROWS + 1;
    if (column < editor.left)
        editor.left = column > 8 ? column - 8 : 0;
    if (column >= editor.left + VGA_COLUMNS)
        editor.left = column - VGA_COLUMNS + 9;

    char text[NOVAFS_PATH_SIZE + 60];
    const uint8_t bar = VGA_ATTRIBUTE(COLOR_WHITE, COLOR_PURPLE);
    snprintf(text, sizeof(text), " NovaOS-Editor  %s%s", editor.path,
             editor.modified ? "  (geändert)" : "");
    draw_bar(0, text, bar);
    for (int i = 0; i < TEXT_ROWS; i++)
        draw_line(TEXT_TOP + i,
                  editor.top + i < editor.count ? &editor.lines[editor.top + i] : NULL);

    snprintf(text, sizeof(text), " %s", editor.message);
    draw_bar(MESSAGE_ROW, text, VGA_ATTRIBUTE(COLOR_YELLOW, COLOR_NIGHT));
    snprintf(text, sizeof(text), "%d:%d ", editor.row + 1, editor.column + 1);
    for (size_t i = 0; text[i]; i++)
        vga_put(MESSAGE_ROW, VGA_COLUMNS - (int)strlen(text) + (int)i, (uint8_t)text[i],
                VGA_ATTRIBUTE(COLOR_MUTED, COLOR_NIGHT));
    draw_bar(HELP_ROW, " Strg +  S Speichern  X Beenden  K Zeile ausschneiden  U Einfügen  W Suchen",
             bar);
    console_set_position(TEXT_TOP + editor.row - editor.top, column - editor.left);
}

/* Bearbeiten */

static void changed(bool success)
{
    if (success)
        editor.modified = true;
    else
        show_message("Zu wenig Arbeitsspeicher");
}

static void insert_character(uint32_t c)
{
    bool ok = line_insert(current(), editor.column, &c, 1);
    editor.column += ok;
    changed(ok);
}

static void split_line(void)
{
    if (!insert_row(editor.row + 1)) {
        changed(false);
        return;
    }
    struct line *line = current(), *next = line + 1;
    if (!line_insert(next, 0, line->text + editor.column, line->length - editor.column)) {
        delete_row(editor.row + 1);
        changed(false);
        return;
    }
    line->length = editor.column;
    editor.row++;
    editor.column = 0;
    changed(true);
}

/* Zeile row an die vorherige anhängen */
static void join_line(int row)
{
    struct line *line = &editor.lines[row], *before = line - 1;
    if (!line_insert(before, before->length, line->text, line->length)) {
        changed(false);
        return;
    }
    delete_row(row);
    changed(true);
}

static void delete_forward(void)
{
    if (editor.column < current()->length) {
        line_delete(current(), editor.column);
        changed(true);
    } else if (editor.row + 1 < editor.count) {
        join_line(editor.row + 1);
    }
}

static void delete_backward(void)
{
    if (editor.column > 0) {
        line_delete(current(), --editor.column);
        changed(true);
    } else if (editor.row > 0) {
        int length = editor.lines[editor.row - 1].length;
        int count = editor.count;
        join_line(editor.row);
        if (editor.count < count) {
            editor.row--;
            editor.column = length;
        }
    }
}

static void cut_line(void)
{
    editor.clipboard.length = 0;
    if (!line_insert(&editor.clipboard, 0, current()->text, current()->length)) {
        changed(false);
        return;
    }
    if (editor.count > 1)
        delete_row(editor.row);
    else
        current()->length = 0;
    if (editor.row >= editor.count)
        editor.row = editor.count - 1;
    editor.column = 0;
    changed(true);
}

static void paste_line(void)
{
    if (!editor.clipboard.capacity)
        return;
    if (!insert_row(editor.row)) {
        changed(false);
        return;
    }
    if (!line_insert(current(), 0, editor.clipboard.text, editor.clipboard.length)) {
        delete_row(editor.row);
        changed(false);
        return;
    }
    editor.row++;
    editor.column = 0;
    changed(true);
}

/* Suchen, beginnt hinter dem Cursor und läuft über das Ende hinaus */

static bool read_search(void)
{
    for (;;) {
        char text[SEARCH_MAX * 4 + 1];
        size_t used = 0;
        for (int i = 0; i < editor.search_length; i++)
            used += utf8_encode(editor.search[i], text + used);
        text[used] = '\0';
        snprintf(editor.message, sizeof(editor.message), "Suchen: %.80s", text);
        draw();
        console_set_position(MESSAGE_ROW, 9 + editor.search_length);

        struct key_event event;
        keyboard_wait(&event);
        if (event.code == KEY_ESCAPE || (event.control && event.code == 'c')) {
            show_message("");
            return false;
        }
        if (event.code == '\n')
            return editor.search_length > 0;
        if (event.code == '\b' && editor.search_length > 0)
            editor.search_length--;
        else if (!event.control && event.code >= ' ' && event.code < KEY_UP
                 && editor.search_length < SEARCH_MAX)
            editor.search[editor.search_length++] = event.code;
    }
}

static void search(void)
{
    if (!read_search())
        return;
    for (int i = 0; i <= editor.count; i++) {
        int row = (editor.row + i) % editor.count;
        const struct line *line = &editor.lines[row];
        for (int position = i == 0 ? editor.column + 1 : 0;
             position + editor.search_length <= line->length; position++) {
            if (memcmp(line->text + position, editor.search,
                       (size_t)editor.search_length * sizeof(*editor.search)) == 0) {
                editor.row = row;
                editor.column = position;
                show_message("");
                return;
            }
        }
    }
    show_message("Nicht gefunden");
}

/* Bewegen */

static void move_rows(int distance)
{
    editor.row += distance;
    if (editor.row < 0)
        editor.row = 0;
    if (editor.row >= editor.count)
        editor.row = editor.count - 1;
    editor.column = position_at(current(), editor.wanted);
}

static void move_left(void)
{
    if (editor.column > 0) {
        editor.column--;
    } else if (editor.row > 0) {
        editor.row--;
        editor.column = current()->length;
    }
}

static void move_right(void)
{
    if (editor.column < current()->length) {
        editor.column++;
    } else if (editor.row + 1 < editor.count) {
        editor.row++;
        editor.column = 0;
    }
}

/* true = Editor verlassen */
static bool confirm_exit(void)
{
    if (!editor.modified)
        return true;
    for (;;) {
        show_message("Änderungen speichern?  J = Ja, N = Nein, Esc = Abbrechen");
        draw();
        struct key_event event;
        keyboard_wait(&event);
        switch (event.code) {
        case 'j':
        case 'J':
            return save();
        case 'n':
        case 'N':
            return true;
        case KEY_ESCAPE:
            show_message("");
            return false;
        }
    }
}

/* true = Editor verlassen */
static bool handle_control(uint32_t code)
{
    switch (code) {
    case 's':
    case 'o':
        save();
        break;
    case 'x':
        return confirm_exit();
    case 'k':
        cut_line();
        break;
    case 'u':
        paste_line();
        break;
    case 'w':
        search();
        break;
    }
    return false;
}

static void handle_key(const struct key_event *event)
{
    switch (event->code) {
    case KEY_UP: move_rows(-1); return;
    case KEY_DOWN: move_rows(1); return;
    case KEY_PAGE_UP: move_rows(-(TEXT_ROWS - 1)); return;
    case KEY_PAGE_DOWN: move_rows(TEXT_ROWS - 1); return;
    case KEY_LEFT: move_left(); break;
    case KEY_RIGHT: move_right(); break;
    case KEY_HOME: editor.column = 0; break;
    case KEY_END: editor.column = current()->length; break;
    case KEY_DELETE: delete_forward(); break;
    case '\b': delete_backward(); break;
    case '\n': split_line(); break;
    case '\t': insert_character('\t'); break;
    default:
        if (event->code >= ' ' && event->code < KEY_UP && !event->alt)
            insert_character(event->code);
    }
    editor.wanted = screen_column(current(), editor.column);
}

static void edit(void)
{
    vga_show_cursor(1);
    for (;;) {
        draw();
        struct key_event event;
        keyboard_wait(&event);
        show_message("");
        if (event.control) {
            if (handle_control(event.code))
                break;
            editor.wanted = screen_column(current(), editor.column);
        } else {
            handle_key(&event);
        }
    }
    console_clear();
}

static void close(void)
{
    for (int i = 0; i < editor.count; i++)
        free(editor.lines[i].text);
    free(editor.lines);
    free(editor.clipboard.text);
}

void editor_run(const char *path)
{
    void *data = NULL;
    size_t size = 0;
    enum novafs_result result = novafs_read(path, &data, &size);
    bool new_file = result == NOVAFS_NOT_FOUND;
    if (result != NOVAFS_OK && !new_file) {
        print_error(novafs_error_text(result));
        return;
    }

    memset(&editor, 0, sizeof(editor));
    editor.path = path;
    enum load_result loaded = load_text(data, size);
    free(data);
    if (loaded == LOAD_OK) {
        show_message(new_file ? "Neue Datei" : "");
        edit();
    }
    close();
    if (loaded == LOAD_NOT_TEXT)
        print_error("Das ist keine Textdatei.");
    if (loaded == LOAD_NO_MEMORY)
        print_error("Zu wenig Arbeitsspeicher für diese Datei.");
}
