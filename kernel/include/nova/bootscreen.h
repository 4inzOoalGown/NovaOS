#pragma once
#include <nova/vga.h>

enum step_result { STEP_OK, STEP_MISSING, STEP_FAILED };

/* Startbildschirm: Logo und Ergebnis jedes Startschritts */
void bootscreen_begin(void);
void bootscreen_step(const char *name, enum step_result result);
void bootscreen_finish(void);

/* Logo ab der angegebenen Zeile zeichnen */
void logo_draw(int row);
