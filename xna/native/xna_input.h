/*
 * xna_input.h - keyboard and mouse for the XNA layer (xna/Xna/Keyboard.cs: Keyboard and Mouse).
 *
 * PC: the keyboard is read with GetAsyncKeyState (XNA's Keys values are Windows virtual-key
 * codes), only while one of this process's windows has the focus; the mouse position is
 * relative to the client area of the focused window. PS3: no keyboard or mouse is reported
 * yet (an Xbox 360 without a chatpad reports none either).
 * Parameter types follow docs/COMPILER.md ("Binding C# to C").
 */
#ifndef XNA_INPUT_H
#define XNA_INPUT_H

#include <stdint.h>
#include "cil_runtime.h"

/* Fills keys (a managed uint[8], bit k of word k/32 = virtual key k down). Returns 1 when a
   keyboard is available. */
uint8_t xna_kbd_get(cil_array* keys);

/* Mouse state: position in client pixels, wheel in WHEEL_DELTA units (120 per notch, summed),
   buttons bit 0 left, 1 right, 2 middle, 3 X1, 4 X2. Returns 1 when a mouse is available. */
uint8_t xna_mouse_get(int32_t* x, int32_t* y, int32_t* wheel, uint32_t* buttons);
void xna_mouse_set(int32_t x, int32_t y);

#endif /* XNA_INPUT_H */
