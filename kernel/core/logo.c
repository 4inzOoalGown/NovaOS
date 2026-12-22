/* NovaOS-Logo, zwei Bildpunkte pro Textzeile */
#include <nova/bootscreen.h>
#include <nova/vga.h>

#define LOGO_HEIGHT 28

static const char *const pixels[LOGO_HEIGHT] = {
    "................................................................................",
    ".......................................vv.......................................",
    ".......................................vv..bbbttttttttttttt.....................",
    "......................................vvvv................tt....................",
    ".....................................vvccvv................t....................",
    "...............................p....vvccccvv..............tt....................",
    "............................pp....vvvccwwccvvv..........ttt.....................",
    ".........................pp....vvvcccwwwwwwcccvvv.....ttt.......................",
    ".......................ppp.....vvvcccwwwwwwcccvvv....tt.........................",
    ".....................ppp..........vvvccwwccvvv....tt............................",
    "....................pp..............vvccccvv....t...............................",
    "....................p................vvccvv.....................................",
    "....................pp................vvvv......................................",
    ".....................pppppppppppppbbb..vv.......................................",
    ".......................................vv.......................................",
    "................................................................................",
    "................................................................................",
    ".......vv.....vv.....................................cccccc.....ccccccc.........",
    ".......vvv....vv....................................cccccccc...ccccccccc........",
    ".......vvvv...vv....vvvvv....bb.....bb...bbbbbb....ccc....ccc..cc...............",
    ".......vvvvv..vv...vvvvvvv...bb.....bb..bbbbbbbb...cc......cc..ccc..............",
    ".......vv.vvv.vv..vv.....vv..bb.....bb.........bb..cc......cc...ccccccc.........",
    ".......vv..vvvvv..vv.....vv...bb...bb....bbbbbbbb..cc......cc....ccccccc........",
    ".......vv...vvvv..vv.....vv...bb...bb...bbb....bb..cc......cc.........cc........",
    ".......vv....vvv..vv.....vv....bb.bb....bb.....bb..ccc....ccc.........cc........",
    ".......vv.....vv...vvvvvvv.....bbbbb....bbb...bbb...cccccccc...ccccccccc........",
    ".......vv.....vv....vvvvv.......bbb......bbbbb.bb....cccccc....cccccccc.........",
    "................................................................................",
};

static enum color pixel_color(char pixel)
{
    switch (pixel) {
    case 'p': return COLOR_PURPLE;
    case 'v': return COLOR_VIOLET;
    case 'b': return COLOR_LIGHT_BLUE;
    case 't': return COLOR_TEAL;
    case 'c': return COLOR_CYAN;
    case 'w': return COLOR_WHITE;
    }
    return COLOR_NIGHT;
}

void logo_draw(int row)
{
    const uint8_t upper_half_block = 0xDF;
    for (int y = 0; y < LOGO_HEIGHT; y += 2)
        for (int x = 0; x < VGA_COLUMNS; x++)
            vga_put(row + y / 2, x, upper_half_block,
                    VGA_ATTRIBUTE(pixel_color(pixels[y][x]), pixel_color(pixels[y + 1][x])));
}
