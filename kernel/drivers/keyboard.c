/* PS/2-Tastatur, Scancode-Satz 1 */
#include "keymaps.h"
#include <nova/interrupts.h>
#include <nova/io.h>
#include <nova/keyboard.h>
#include <string.h>
#include <utf8.h>

#define DATA_PORT    0x60
#define STATUS_PORT  0x64
#define COMMAND_PORT 0x64

#define STATUS_OUTPUT_FULL 0x01
#define STATUS_INPUT_FULL  0x02

#define KEY_COUNT    0x59
#define QUEUE_SIZE   64
#define KEYMAP_COUNT (sizeof(keymaps) / sizeof(keymaps[0]))

enum level { LEVEL_NORMAL, LEVEL_SHIFT, LEVEL_ALTGR, LEVEL_COUNT };

static uint16_t characters[LEVEL_COUNT][KEY_COUNT];
static const struct keymap *active;

static struct key_event queue[QUEUE_SIZE];
static volatile uint32_t queue_head, queue_tail;

static bool extended;
static int pause_bytes;
static bool shift_left, shift_right, control_left, control_right, alt_left, alt_right;
static bool caps_lock, num_lock = true;
static volatile bool leds_changed;

static bool wait_status(uint8_t mask, uint8_t expected)
{
    for (int i = 0; i < 100000; i++) {
        if ((inb(STATUS_PORT) & mask) == expected)
            return true;
        io_wait();
    }
    return false;
}

static void send_command(uint8_t command)
{
    wait_status(STATUS_INPUT_FULL, 0);
    outb(COMMAND_PORT, command);
}

static void send_data(uint8_t data)
{
    wait_status(STATUS_INPUT_FULL, 0);
    outb(DATA_PORT, data);
}

static void flush(void)
{
    for (int i = 0; i < 64 && (inb(STATUS_PORT) & STATUS_OUTPUT_FULL); i++) {
        inb(DATA_PORT);
        io_wait();
    }
}

/* Befehl an die Tastatur, wartet auf Bestätigung (0xFA) */
static bool send_to_keyboard(uint8_t data)
{
    for (int attempt = 0; attempt < 3; attempt++) {
        send_data(data);
        if (!wait_status(STATUS_OUTPUT_FULL, STATUS_OUTPUT_FULL))
            return false;
        if (inb(DATA_PORT) == 0xFA)
            return true;
    }
    return false;
}

static void update_leds(void)
{
    uint32_t flags;
    __asm__ volatile("pushfl; popl %0; cli" : "=r"(flags) : : "memory");
    leds_changed = false;
    if (send_to_keyboard(0xED))
        send_to_keyboard((uint8_t)(num_lock << 1 | caps_lock << 2));
    if (flags & 0x200)
        interrupts_enable();
}

static void load_row(uint16_t *level, const char *text, uint8_t scancode)
{
    uint32_t codepoint;
    while ((codepoint = utf8_next(&text)))
        level[scancode++] = codepoint == ' ' ? 0 : (uint16_t)codepoint;
}

static void load_level(uint16_t *level, const struct keymap_level *map)
{
    memset(level, 0, KEY_COUNT * sizeof(*level));
    load_row(level, map->digits, 0x02);
    load_row(level, map->upper, 0x10);
    load_row(level, map->middle, 0x1E);
    load_row(level, map->lower, 0x2C);

    static const uint8_t singles[] = { 0x29, 0x2B, 0x56 };
    const char *text = map->single;
    for (size_t i = 0; i < sizeof(singles); i++) {
        uint32_t codepoint = utf8_next(&text);
        level[singles[i]] = codepoint == ' ' ? 0 : (uint16_t)codepoint;
    }
}

bool keyboard_set_layout(const char *name)
{
    for (size_t i = 0; i < KEYMAP_COUNT; i++) {
        if (strcmp(keymaps[i].name, name) != 0)
            continue;
        active = &keymaps[i];
        load_level(characters[LEVEL_NORMAL], &active->normal);
        load_level(characters[LEVEL_SHIFT], &active->shift);
        load_level(characters[LEVEL_ALTGR], &active->altgr);
        return true;
    }
    return false;
}

const char *keyboard_layout_name(void)
{
    return active->name;
}

const char *keyboard_layout_description(void)
{
    return active->description;
}

const char *keyboard_layout_at(size_t index, const char **description)
{
    if (index >= KEYMAP_COUNT)
        return NULL;
    if (description)
        *description = keymaps[index].description;
    return keymaps[index].name;
}

static void push(uint32_t code)
{
    uint32_t next = (queue_head + 1) % QUEUE_SIZE;
    if (next == queue_tail)
        return;
    bool control = (control_left || control_right) && !alt_right;
    if (control && code >= 'A' && code <= 'Z')
        code += 'a' - 'A';
    queue[queue_head] = (struct key_event) {
        .code = code,
        .shift = shift_left || shift_right,
        .control = control,
        .alt = alt_left,
    };
    queue_head = next;
}

/* Umschalttasten verfolgen */
static bool handle_modifier(uint8_t key, bool pressed)
{
    switch (key) {
    case 0x2A:
        if (!extended)
            shift_left = pressed;
        return true;
    case 0x36:
        if (!extended)
            shift_right = pressed;
        return true;
    case 0x1D:
        *(extended ? &control_right : &control_left) = pressed;
        return true;
    case 0x38:
        *(extended ? &alt_right : &alt_left) = pressed;
        return true;
    case 0x3A:
        if (pressed) {
            caps_lock = !caps_lock;
            leds_changed = true;
        }
        return true;
    case 0x45:
        if (pressed && !extended) {
            num_lock = !num_lock;
            leds_changed = true;
        }
        return true;
    }
    return false;
}

static uint32_t navigation_key(uint8_t key)
{
    switch (key) {
    case 0x47: return KEY_HOME;
    case 0x48: return KEY_UP;
    case 0x49: return KEY_PAGE_UP;
    case 0x4B: return KEY_LEFT;
    case 0x4D: return KEY_RIGHT;
    case 0x4F: return KEY_END;
    case 0x50: return KEY_DOWN;
    case 0x51: return KEY_PAGE_DOWN;
    case 0x52: return KEY_INSERT;
    case 0x53: return KEY_DELETE;
    }
    return 0;
}

static uint32_t swap_case(uint32_t c)
{
    if ((c >= 'a' && c <= 'z') || (c >= 0xE0 && c <= 0xFE && c != 0xF7))
        return c - 0x20;
    if ((c >= 'A' && c <= 'Z') || (c >= 0xC0 && c <= 0xDE && c != 0xD7))
        return c + 0x20;
    return c;
}

static uint32_t translate(uint8_t key)
{
    if (extended) {
        if (key == 0x1C)
            return '\n';
        if (key == 0x35)
            return '/';
        return navigation_key(key);
    }

    switch (key) {
    case 0x01: return KEY_ESCAPE;
    case 0x0E: return '\b';
    case 0x0F: return '\t';
    case 0x1C: return '\n';
    case 0x39: return ' ';
    case 0x37: return '*';
    case 0x4A: return '-';
    case 0x4E: return '+';
    case 0x57: return KEY_F11;
    case 0x58: return KEY_F12;
    }
    if (key >= 0x3B && key <= 0x44)
        return KEY_F1 + key - 0x3B;
    if (key >= 0x47 && key <= 0x53)
        return num_lock ? (uint32_t)"789-456+1230."[key - 0x47] : navigation_key(key);
    if (key >= KEY_COUNT)
        return 0;

    if (alt_right)
        return characters[LEVEL_ALTGR][key];
    uint32_t c = characters[shift_left || shift_right ? LEVEL_SHIFT : LEVEL_NORMAL][key];
    return caps_lock ? swap_case(c) : c;
}

static void keyboard_interrupt(void)
{
    if (!(inb(STATUS_PORT) & STATUS_OUTPUT_FULL))
        return;
    uint8_t scancode = inb(DATA_PORT);

    if (pause_bytes) {
        pause_bytes--;
        return;
    }
    if (scancode == 0xE1) {
        pause_bytes = 5;
        return;
    }
    if (scancode == 0xE0) {
        extended = true;
        return;
    }
    if (scancode == 0xFA || scancode == 0xFE)
        return;

    uint8_t key = scancode & 0x7F;
    bool pressed = !(scancode & 0x80);
    if (!handle_modifier(key, pressed) && pressed) {
        uint32_t code = translate(key);
        if (code)
            push(code);
    }
    extended = false;
}

bool keyboard_init(void)
{
    keyboard_set_layout("de");

    send_command(0xAD);
    send_command(0xA7);
    flush();
    send_command(0x20);
    bool responding = wait_status(STATUS_OUTPUT_FULL, STATUS_OUTPUT_FULL);
    uint8_t config = inb(DATA_PORT);
    config = (uint8_t)((config | 0x41) & ~0x12);    /* IRQ1 und Übersetzung an, IRQ12 aus */
    send_command(0x60);
    send_data(config);
    send_command(0xAE);

    bool found = responding && send_to_keyboard(0xF4);
    update_leds();
    flush();
    irq_register(1, keyboard_interrupt);
    return found;
}

bool keyboard_poll(struct key_event *event)
{
    if (leds_changed)
        update_leds();
    if (queue_tail == queue_head)
        return false;
    *event = queue[queue_tail];
    queue_tail = (queue_tail + 1) % QUEUE_SIZE;
    return true;
}

void keyboard_wait(struct key_event *event)
{
    for (;;) {
        interrupts_disable();
        if (queue_tail != queue_head || leds_changed) {
            interrupts_enable();
            if (keyboard_poll(event))
                return;
            continue;
        }
        cpu_idle();
    }
}
