#pragma once
#include <stddef.h>

struct command {
    const char *name;
    const char *usage;
    const char *description;
    void (*run)(int argc, char **argv);
};

extern const struct command commands[];
extern const size_t command_count;

const struct command *command_find(const char *name);
void print_error(const char *text);

/* Dateibefehle, commands_files.c */
void run_ls(int argc, char **argv);
void run_cd(int argc, char **argv);
void run_mkdir(int argc, char **argv);
void run_touch(int argc, char **argv);
void run_cat(int argc, char **argv);
void run_rm(int argc, char **argv);
void run_nano(int argc, char **argv);

const char *current_directory(void);

/* Dateiname Nummer index passend zum begonnenen Wort, NULL am Ende */
const char *complete_path(const char *word, size_t index);
