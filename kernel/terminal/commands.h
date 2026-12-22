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
