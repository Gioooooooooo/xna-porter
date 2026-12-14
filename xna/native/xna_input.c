/*
 * xna_input.c - keyboard and mouse for the XNA layer; see xna_input.h.
 */
#include "xna_input.h"
#include <string.h>

#if defined(_WIN32)
#define WIN32_LEAN_AND_MEAN
#include <windows.h>

static HWND focused_window(void)
{
    DWORD pid = 0;
    HWND h = GetForegroundWindow();
    if (!h) return NULL;
    GetWindowThreadProcessId(h, &pid);
    return pid == GetCurrentProcessId() ? h : NULL;
}

uint8_t xna_kbd_get(cil_array* keys)
{
    uint32_t* w = (uint32_t*)CIL_ARRAY_DATA(keys);
    int n = keys->length < 8 ? keys->length : 8;
    int vk;
    memset(w, 0, (size_t)n * sizeof(uint32_t));
    if (!focused_window()) return 1;
    for (vk = 8; vk < 256 && vk < n * 32; vk++) {
        /* the generic modifier codes are reported through their left/right variants, as XNA does */
        if (vk == VK_SHIFT || vk == VK_CONTROL || vk == VK_MENU) continue;
        if (GetAsyncKeyState(vk) & 0x8000) w[vk >> 5] |= 1u << (vk & 31);
    }
    return 1;
}

uint8_t xna_mouse_get(int32_t* x, int32_t* y, int32_t* wheel, uint32_t* buttons)
{
    POINT p;
    HWND h = focused_window();
    uint32_t b = 0;
    *x = *y = 0;
    *wheel = 0;   /* the window procedure does not report WM_MOUSEWHEEL yet */
    if (GetCursorPos(&p)) {
        HWND target = h ? h : GetActiveWindow();
        if (target) ScreenToClient(target, &p);
        *x = p.x;
        *y = p.y;
    }
    if (h) {
        int swap = GetSystemMetrics(SM_SWAPBUTTON);
        if (GetAsyncKeyState(swap ? VK_RBUTTON : VK_LBUTTON) & 0x8000) b |= 1;
        if (GetAsyncKeyState(swap ? VK_LBUTTON : VK_RBUTTON) & 0x8000) b |= 2;
        if (GetAsyncKeyState(VK_MBUTTON) & 0x8000) b |= 4;
        if (GetAsyncKeyState(VK_XBUTTON1) & 0x8000) b |= 8;
        if (GetAsyncKeyState(VK_XBUTTON2) & 0x8000) b |= 16;
    }
    *buttons = b;
    return 1;
}

void xna_mouse_set(int32_t x, int32_t y)
{
    POINT p;
    HWND h = focused_window();
    if (!h) return;
    p.x = x;
    p.y = y;
    ClientToScreen(h, &p);
    SetCursorPos(p.x, p.y);
}

#else   /* PS3 and other targets: no keyboard or mouse yet */

uint8_t xna_kbd_get(cil_array* keys)
{
    memset(CIL_ARRAY_DATA(keys), 0, (size_t)keys->length * sizeof(uint32_t));
    return 0;
}

uint8_t xna_mouse_get(int32_t* x, int32_t* y, int32_t* wheel, uint32_t* buttons)
{
    *x = *y = *wheel = 0;
    *buttons = 0;
    return 0;
}

void xna_mouse_set(int32_t x, int32_t y) { (void)x; (void)y; }

#endif
