/* Interaktives Terminal */
#include "commands.h"
#include "lineedit.h"
#include <nova/console.h>
#include <nova/keyboard.h>
#include <nova/storage.h>
#include <nova/terminal.h>
#include <nova/version.h>
#include <stdbool.h>
#include <string.h>

#define MAX_ARGUMENTS 32

static void print_prompt(void)
{
    kprintf_color(COLOR_VIOLET, "nova");
    kprintf_color(COLOR_MUTED, ":%s", current_directory());
    kprintf_color(COLOR_CYAN, "> ");
}

/* Zeile in Argumente zerlegen, "..." hält Leerzeichen zusammen */
static int split(char *text, char **argv, bool *open_quote)
{
    int argc = 0;
    char *write = text;
    *open_quote = false;

    while (argc < MAX_ARGUMENTS) {
        while (*text == ' ')
            text++;
        if (!*text)
            break;
        argv[argc++] = write;
        bool quoted = false;
        for (; *text && (quoted || *text != ' '); text++) {
            if (*text == '"')
                quoted = !quoted;
            else
                *write++ = *text;
        }
        *open_quote = quoted;
        bool end = !*text;
        *write++ = '\0';
        if (end)
            break;
        text++;
    }
    return argc;
}

static const char *completion(const char *before, const char *word, size_t index)
{
    static const char *const file_commands[] = {
        "ls", "cd", "mkdir", "touch", "cat", "rm", "nano",
    };
    while (*before == ' ')
        before++;
    if (!*before || strcmp(before, "help ") == 0)
        return index < command_count ? commands[index].name : NULL;
    if (strcmp(before, "keymap ") == 0)
        return keyboard_layout_at(index, NULL);
    if (strcmp(before, "memory ") == 0)
        return index == 0 ? "karte" : index == 1 ? "test" : NULL;
    for (size_t i = 0; i < sizeof(file_commands) / sizeof(file_commands[0]); i++) {
        size_t length = strlen(file_commands[i]);
        if (strncmp(before, file_commands[i], length) == 0 && before[length] == ' ')
            return complete_path(word, index);
    }
    return NULL;
}

static void execute(char *line)
{
    char *argv[MAX_ARGUMENTS];
    bool open_quote;
    int argc = split(line, argv, &open_quote);
    if (argc == 0)
        return;
    if (open_quote) {
        kprintf_color(COLOR_LIGHT_RED, "Es fehlt ein schließendes Anführungszeichen.\n");
        return;
    }
    const struct command *command = command_find(argv[0]);
    if (command) {
        command->run(argc, argv);
        return;
    }
    kprintf_color(COLOR_LIGHT_RED, "Unbekannter Befehl: %s\n", argv[0]);
    kprintf_color(COLOR_MUTED, "Mit \"help\" siehst du alle Befehle.\n");
}

void terminal_run(void)
{
    static char line[LINE_MAX_BYTES];

    kprintf_color(COLOR_CYAN, "Willkommen bei NovaOS " NOVA_VERSION "\n");
    kprintf("Mit ");
    kprintf_color(COLOR_CYAN, "help");
    kprintf(" siehst du alle Befehle. Tastatur: %s.\n\n", keyboard_layout_description());

    if (storage_check()->performed)
        kprintf_color(COLOR_ORANGE, "NovaOS wurde nicht sauber beendet, die Festplatte wurde geprüft.\n"
                      "Entfernte beschädigte Einträge: %u\n\n", storage_check()->removed);

    for (;;) {
        lineedit_read(print_prompt, completion, line, sizeof(line));
        execute(line);
    }
}
