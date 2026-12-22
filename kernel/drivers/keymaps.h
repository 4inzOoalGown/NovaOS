#pragma once
#include <stdint.h>

/* Eine Ebene der Tastatur, Zeile für Zeile; Leerzeichen = nicht belegt */
struct keymap_level {
    const char *digits;     /* Scancodes 0x02-0x0D */
    const char *upper;      /* Scancodes 0x10-0x1B */
    const char *middle;     /* Scancodes 0x1E-0x28 */
    const char *lower;      /* Scancodes 0x2C-0x35 */
    const char *single;     /* Scancodes 0x29, 0x2B, 0x56 */
};

struct keymap {
    const char *name;
    const char *description;
    struct keymap_level normal, shift, altgr;
};

static const struct keymap keymaps[] = {
    {
        "de", "Deutsch (QWERTZ)",
        { "1234567890ß´", "qwertzuiopü+", "asdfghjklöä", "yxcvbnm,.-", "^#<" },
        { "!\"§$%&/()=?`", "QWERTZUIOPÜ*", "ASDFGHJKLÖÄ", "YXCVBNM;:_", "°'>" },
        { " ²³   {[]}\\ ", "@ €        ~", "           ", "      µ   ", "  |" },
    },
    {
        "ch", "Schweizerdeutsch (QWERTZ)",
        { "1234567890'^", "qwertzuiopü¨", "asdfghjklöä", "yxcvbnm,.-", "§$<" },
        { "+\"*ç%&/()=?`", "QWERTZUIOPè!", "ASDFGHJKLéà", "YXCVBNM;:_", "°£>" },
        { "¦@#°§¬|¢  ´~", "  €       []", "          {", "          ", " }\\" },
    },
    {
        "us", "US-Englisch (QWERTY)",
        { "1234567890-=", "qwertyuiop[]", "asdfghjkl;'", "zxcvbnm,./", "`\\\\" },
        { "!@#$%^&*()_+", "QWERTYUIOP{}", "ASDFGHJKL:\"", "ZXCVBNM<>?", "~||" },
        { "            ", "            ", "           ", "          ", "   " },
    },
};
