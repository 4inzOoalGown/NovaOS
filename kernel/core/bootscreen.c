/* Startbildschirm */
#include <nova/bootscreen.h>
#include <nova/console.h>
#include <nova/keyboard.h>
#include <nova/timer.h>
#include <nova/version.h>
#include <stddef.h>
#include <string.h>
#include <utf8.h>

#define TAGLINE_ROW   16
#define STEPS_ROW     18
#define STEPS_PER_COLUMN 5
#define HINT_ROW      24
#define DISPLAY_MS    3000

static int step_count;

static void draw_text(int row, int column, const char *text, enum color color)
{
    uint32_t codepoint;
    while ((codepoint = utf8_next(&text)) && column < VGA_COLUMNS)
        console_put_cell(row, column++, codepoint, color);
}

static void draw_centered(int row, const char *text, enum color color)
{
    draw_text(row, (VGA_COLUMNS - (int)utf8_length(text)) / 2, text, color);
}

void bootscreen_begin(void)
{
    vga_show_cursor(0);
    logo_draw(1);
    draw_centered(TAGLINE_ROW, "Version " NOVA_VERSION, COLOR_MUTED);
    step_count = 0;
}

void bootscreen_step(const char *name, enum step_result result)
{
    static const struct {
        const char *text;
        enum color color;
    } labels[] = {
        [STEP_OK] = { "[  OK  ]", COLOR_CYAN },
        [STEP_MISSING] = { "[ FEHLT]", COLOR_ORANGE },
        [STEP_FAILED] = { "[FEHLER]", COLOR_LIGHT_RED },
    };

    int row = STEPS_ROW + step_count % STEPS_PER_COLUMN;
    int column = 9 + step_count / STEPS_PER_COLUMN * 34;
    draw_text(row, column, labels[result].text, labels[result].color);
    draw_text(row, column + 9, name, COLOR_TEXT);
    step_count++;
    klog("%s %s", labels[result].text, name);
}

void bootscreen_finish(void)
{
    draw_centered(HINT_ROW, "Weiter mit beliebiger Taste", COLOR_MUTED);
    struct key_event event;
    uint32_t start = timer_milliseconds();
    while (timer_milliseconds() - start < DISPLAY_MS && !keyboard_poll(&event))
        timer_sleep(10);
    vga_show_cursor(1);
}
