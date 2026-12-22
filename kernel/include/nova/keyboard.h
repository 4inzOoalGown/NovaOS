#pragma once
#include <stdbool.h>
#include <stddef.h>
#include <stdint.h>

/* Sondertasten, oberhalb des Unicode-Bereichs */
enum key {
    KEY_UP = 0x110000, KEY_DOWN, KEY_LEFT, KEY_RIGHT,
    KEY_HOME, KEY_END, KEY_PAGE_UP, KEY_PAGE_DOWN,
    KEY_INSERT, KEY_DELETE, KEY_ESCAPE,
    KEY_F1, KEY_F2, KEY_F3, KEY_F4, KEY_F5, KEY_F6,
    KEY_F7, KEY_F8, KEY_F9, KEY_F10, KEY_F11, KEY_F12,
};

struct key_event {
    uint32_t code;      /* Unicode-Zeichen oder enum key */
    bool shift, control, alt;
};

bool keyboard_init(void);
bool keyboard_poll(struct key_event *event);
void keyboard_wait(struct key_event *event);

/* Tastaturbelegungen */
bool keyboard_set_layout(const char *name);
const char *keyboard_layout_name(void);
const char *keyboard_layout_description(void);
const char *keyboard_layout_at(size_t index, const char **description);
