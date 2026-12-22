/* Dateibefehle */
#include "commands.h"
#include "editor.h"
#include <date.h>
#include <nova/console.h>
#include <nova/keyboard.h>
#include <nova/novafs.h>
#include <nova/path.h>
#include <stdio.h>
#include <stdlib.h>
#include <string.h>
#include <utf8.h>

static char directory[NOVAFS_PATH_SIZE] = "/";

const char *current_directory(void)
{
    return directory;
}

static void print_result(const char *name, enum novafs_result result)
{
    if (result != NOVAFS_OK)
        kprintf_color(COLOR_LIGHT_RED, "%s: %s\n", name, novafs_error_text(result));
}

/* Absoluten Pfad bilden, meldet zu lange Pfade */
static bool resolve(const char *name, char path[NOVAFS_PATH_SIZE])
{
    if (path_resolve(directory, name, path, NOVAFS_PATH_SIZE))
        return true;
    kprintf_color(COLOR_LIGHT_RED, "%s: Pfad ist zu lang\n", name);
    return false;
}

static void for_each_path(int argc, char **argv, const char *usage,
                          enum novafs_result (*action)(const char *path))
{
    if (argc < 2) {
        kprintf_color(COLOR_LIGHT_RED, "Verwendung: %s\n", usage);
        return;
    }
    for (int i = 1; i < argc; i++) {
        char path[NOVAFS_PATH_SIZE];
        if (resolve(argv[i], path))
            print_result(argv[i], action(path));
    }
}

/* Ordner zuerst, dann nach Namen */
static int compare_entries(const void *a, const void *b)
{
    const struct novafs_entry *x = a, *y = b;
    if (x->type != y->type)
        return x->type == NOVAFS_DIRECTORY ? -1 : 1;
    return strcmp(x->name, y->name);
}

static enum novafs_result load_directory(const char *path, struct novafs_entry **entries,
                                         size_t *count)
{
    enum novafs_result result = novafs_list(path, entries, count);
    if (result == NOVAFS_OK)
        qsort(*entries, *count, sizeof(**entries), compare_entries);
    return result;
}

static void print_details(const struct novafs_entry *entry)
{
    struct date_time date;
    date_from_seconds(entry->modified, &date);
    if (entry->type == NOVAFS_DIRECTORY)
        kprintf("%12s", "Ordner");
    else
        kprintf("%12llu", entry->size);
    kprintf_color(COLOR_MUTED, "  %02u.%02u.%04u %02u:%02u  ", date.day, date.month, date.year,
                  date.hour, date.minute);
}

static void print_name(const struct novafs_entry *entry)
{
    if (entry->type == NOVAFS_DIRECTORY)
        kprintf_color(COLOR_CYAN, "%s/", entry->name);
    else
        kprintf("%s", entry->name);
}

/* ls */
void run_ls(int argc, char **argv)
{
    bool details = false;
    const char *name = ".";
    for (int i = 1; i < argc; i++) {
        if (strcmp(argv[i], "-l") == 0)
            details = true;
        else
            name = argv[i];
    }

    char path[NOVAFS_PATH_SIZE];
    if (!resolve(name, path))
        return;
    struct novafs_entry *entries;
    size_t count;
    enum novafs_result result = load_directory(path, &entries, &count);
    if (result == NOVAFS_NOT_DIRECTORY) {
        entries = malloc(sizeof(*entries));
        count = 1;
        result = entries ? novafs_stat(path, entries) : NOVAFS_NO_MEMORY;
    }
    if (result != NOVAFS_OK) {
        print_result(name, result);
        return;
    }

    size_t width = 0;
    for (size_t i = 0; i < count; i++) {
        size_t length = utf8_length(entries[i].name) + 3;
        if (length > width)
            width = length;
    }
    size_t columns = width && width < VGA_COLUMNS ? VGA_COLUMNS / width : 1;
    for (size_t i = 0; i < count; i++) {
        if (details)
            print_details(&entries[i]);
        print_name(&entries[i]);
        if (details || (i + 1) % columns == 0 || i + 1 == count) {
            kprintf("\n");
            continue;
        }
        size_t used = utf8_length(entries[i].name) + (entries[i].type == NOVAFS_DIRECTORY);
        kprintf("%*s", (int)(width - used), "");
    }
    free(entries);
}

/* cd */
void run_cd(int argc, char **argv)
{
    const char *name = argc > 1 ? argv[1] : "/";
    char path[NOVAFS_PATH_SIZE];
    if (!resolve(name, path))
        return;
    struct novafs_entry entry;
    enum novafs_result result = novafs_stat(path, &entry);
    if (result == NOVAFS_OK && entry.type != NOVAFS_DIRECTORY)
        result = NOVAFS_NOT_DIRECTORY;
    if (result == NOVAFS_OK)
        strlcpy(directory, path, sizeof(directory));
    print_result(name, result);
}

/* mkdir */
void run_mkdir(int argc, char **argv)
{
    for_each_path(argc, argv, command_find("mkdir")->usage, novafs_make_directory);
}

/* touch */
void run_touch(int argc, char **argv)
{
    for_each_path(argc, argv, command_find("touch")->usage, novafs_touch);
}

static bool interrupted(void)
{
    struct key_event event;
    while (keyboard_poll(&event))
        if (event.control && event.code == 'c')
            return true;
    return false;
}

/* Inhalt ausgeben, Steuerzeichen als Punkt */
static void print_content(const char *data, size_t size)
{
    char buffer[200];
    size_t used = 0;
    for (size_t i = 0; i < size; i++) {
        unsigned char c = (unsigned char)data[i];
        if (used > sizeof(buffer) - 5 && (c & 0xC0) != 0x80) {
            buffer[used] = '\0';
            console_write(buffer);
            used = 0;
            if (interrupted())
                break;
        }
        if (c == '\r')
            continue;
        if (used < sizeof(buffer) - 1)
            buffer[used++] = (c < 0x20 && c != '\n' && c != '\t') || c == 0x7F ? '.' : (char)c;
    }
    buffer[used] = '\0';
    console_write(buffer);

    int row, column;
    console_get_position(&row, &column);
    if (column)
        console_write("\n");
}

static enum novafs_result print_file(const char *path)
{
    void *data;
    size_t size;
    enum novafs_result result = novafs_read(path, &data, &size);
    if (result != NOVAFS_OK)
        return result;
    print_content(data, size);
    free(data);
    return NOVAFS_OK;
}

/* cat */
void run_cat(int argc, char **argv)
{
    for_each_path(argc, argv, command_find("cat")->usage, print_file);
}

static bool remove_recursive;

static enum novafs_result remove_path(const char *path)
{
    struct novafs_entry entry;
    enum novafs_result result = novafs_stat(path, &entry);
    if (result != NOVAFS_OK)
        return result;

    size_t length = strlen(path);
    if (strcmp(path, "/") == 0
        || (strncmp(directory, path, length) == 0
            && (directory[length] == '/' || !directory[length]))) {
        print_error("Der aktuelle Ordner und seine übergeordneten Ordner können nicht gelöscht werden.");
        return NOVAFS_OK;
    }
    if (entry.type == NOVAFS_DIRECTORY && !remove_recursive) {
        kprintf_color(COLOR_LIGHT_RED, "%s: Das ist ein Ordner, zum Löschen \"rm -r\" verwenden\n",
                      entry.name);
        return NOVAFS_OK;
    }
    return novafs_remove(path);
}

/* rm */
void run_rm(int argc, char **argv)
{
    remove_recursive = argc > 1 && strcmp(argv[1], "-r") == 0;
    if (remove_recursive) {
        argc--;
        argv++;
    }
    for_each_path(argc, argv, command_find("rm")->usage, remove_path);
}

/* nano */
void run_nano(int argc, char **argv)
{
    char path[NOVAFS_PATH_SIZE];
    if (argc != 2) {
        kprintf_color(COLOR_LIGHT_RED, "Verwendung: %s\n", command_find("nano")->usage);
        return;
    }
    if (resolve(argv[1], path))
        editor_run(path);
}

const char *complete_path(const char *word, size_t index)
{
    static struct novafs_entry *entries;
    static size_t count;
    static char candidate[NOVAFS_PATH_SIZE + NOVAFS_NAME_SIZE];

    const char *name = path_name(word);
    size_t prefix = (size_t)(name - word);
    if (index == 0) {
        char folder[NOVAFS_PATH_SIZE], path[NOVAFS_PATH_SIZE];
        free(entries);
        entries = NULL;
        count = 0;
        if (prefix >= sizeof(folder))
            return NULL;
        memcpy(folder, word, prefix);
        folder[prefix] = '\0';
        if (!path_resolve(directory, folder, path, sizeof(path))
            || load_directory(path, &entries, &count) != NOVAFS_OK)
            return NULL;
    }
    if (index >= count) {
        free(entries);
        entries = NULL;
        count = 0;
        return NULL;
    }
    snprintf(candidate, sizeof(candidate), "%.*s%s%s", (int)prefix, word, entries[index].name,
             entries[index].type == NOVAFS_DIRECTORY ? "/" : "");
    return candidate;
}
