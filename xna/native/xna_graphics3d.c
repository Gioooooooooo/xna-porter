/*
 * xna_graphics3d.c - 3D drawing and texture data for the XNA layer; see xna_graphics3d.h.
 */
#include "xna_graphics3d.h"
#include "cmgfx.h"
#include <stdlib.h>
#include <string.h>
#include <stdio.h>

static void copy3(float *d, const float *s) { d[0] = s[0]; d[1] = s[1]; d[2] = s[2]; }

void xna_draw3d(cil_array* effect, intptr_t texture, int32_t primitive, int32_t primitive_count,
                cil_array* vertices, int32_t vertex_byte_offset, int32_t stride, cil_array* layout,
                cil_array* indices, int32_t index_size, int32_t start_index, int32_t start_vertex,
                cil_array* state)
{
    cmgfx_draw3d_desc d;
    const float *f;
    const int32_t *l, *s;
    int i;
    if (!effect || effect->length < 94 || !vertices || !layout || layout->length < 5 || !state || state->length < 5)
        return;
    memset(&d, 0, sizeof(d));
    f = (const float *)CIL_ARRAY_DATA(effect);
    l = (const int32_t *)CIL_ARRAY_DATA(layout);
    s = (const int32_t *)CIL_ARRAY_DATA(state);
    memcpy(d.effect.world, f, sizeof(float) * 16);
    memcpy(d.effect.view, f + 16, sizeof(float) * 16);
    memcpy(d.effect.projection, f + 32, sizeof(float) * 16);
    copy3(d.effect.diffuse, f + 48);
    copy3(d.effect.emissive, f + 51);
    copy3(d.effect.specular, f + 54);
    copy3(d.effect.ambient, f + 57);
    d.effect.specular_power = f[60];
    d.effect.alpha = f[61];
    d.effect.lighting = f[62] != 0.0f;
    d.effect.vertex_color = f[63] != 0.0f;
    for (i = 0; i < 3; i++) {
        const float *L = f + 64 + i * 10;
        d.effect.lights[i].enabled = L[0] != 0.0f;
        copy3(d.effect.lights[i].direction, L + 1);
        copy3(d.effect.lights[i].diffuse, L + 4);
        copy3(d.effect.lights[i].specular, L + 7);
    }
    d.effect.texture = (cmgfx_texture *)texture;
    d.primitive = primitive;
    d.primitive_count = primitive_count;
    d.vertices = (const uint8_t *)CIL_ARRAY_DATA(vertices) + vertex_byte_offset;
    d.stride = stride;
    d.position_offset = l[0];
    d.position_size = l[1];
    d.normal_offset = l[2];
    d.color_offset = l[3];
    d.texcoord_offset = l[4];
    d.indices = indices ? CIL_ARRAY_DATA(indices) : NULL;
    d.index_size = index_size;
    d.start_index = start_index;
    d.start_vertex = start_vertex;
    d.cull_mode = s[0];
    d.wireframe = s[1];
    d.depth_enable = s[2];
    d.depth_write = s[3];
    d.depth_func = s[4];
    { static int dbg; if (dbg++ < 2) { fprintf(stderr, "DBG3D prim=%d cnt=%d stride=%d lay=%d,%d,%d,%d,%d idx=%p isz=%d st=%d,%d,%d,%d,%d light=%d w=%g,%g,%g,%g proj=%g,%g,%g,%g,%g view43=%g\n", d.primitive, d.primitive_count, d.stride, l[0], l[1], l[2], l[3], l[4], d.indices, d.index_size, s[0], s[1], s[2], s[3], s[4], d.effect.lighting, f[0], f[5], f[10], f[15], f[32], f[37], f[42], f[43], f[46], f[30]); { const float* vv = (const float*)d.vertices; fprintf(stderr, "DBG3D v0=%g,%g,%g\n", vv[0], vv[1], vv[2]); } } }
    cmgfx_draw3d(&d);
}

intptr_t xna_tex_create_color(int32_t width, int32_t height, cil_array* packed, int32_t* err)
{
    /* XNA Color.PackedValue is A<<24 | B<<16 | G<<8 | R; the RSX linear A8R8G8B8 layout is the
       bytes A, R, G, B (big-endian 0xAARRGGBB words), which the PC backend reads the same way */
    uint32_t n = (uint32_t)width * (uint32_t)height, i;
    const uint32_t *src;
    uint8_t *buf;
    int e = 0;
    cmgfx_texture *t;
    if (width <= 0 || height <= 0 || !packed || (uint32_t)packed->length < n) {
        *err = -1;
        return 0;
    }
    src = (const uint32_t *)CIL_ARRAY_DATA(packed);
    buf = (uint8_t *)malloc((size_t)n * 4);
    if (!buf) {
        *err = -2;
        return 0;
    }
    for (i = 0; i < n; i++) {
        uint32_t c = src[i];
        buf[i * 4 + 0] = (uint8_t)(c >> 24);
        buf[i * 4 + 1] = (uint8_t)c;
        buf[i * 4 + 2] = (uint8_t)(c >> 8);
        buf[i * 4 + 3] = (uint8_t)(c >> 16);
    }
    /* CELL_GCM_TEXTURE_A8R8G8B8 (0x85) | CELL_GCM_TEXTURE_LN (0x20), identity remap */
    t = cmgfx_texture_create_raw((uint32_t)width, (uint32_t)height, 1, 0xA5, (uint32_t)width * 4, 0xAAE4,
                                 buf, n * 4, &e);
    free(buf);
    *err = e;
    return (intptr_t)t;
}

int32_t xna_tex_read_color(intptr_t tex, cil_array* packed)
{
    cmgfx_texture *t = (cmgfx_texture *)tex;
    uint32_t w, h, i, n;
    uint32_t *out;
    int rc;
    if (!t || !packed)
        return -1;
    w = cmgfx_texture_width(t);
    h = cmgfx_texture_height(t);
    n = w * h;
    if ((uint32_t)packed->length < n)
        return -1;
    out = (uint32_t *)CIL_ARRAY_DATA(packed);
    if (cmgfx_texture_is_render_target(t))
        rc = cmgfx_read_pixels(t, 0, 0, w, h, out);
    else
        rc = cmgfx_texture_read(t, out);
    if (rc != CMGFX_OK)
        return -1;
    for (i = 0; i < n; i++) {          /* 0xAARRGGBB -> XNA packed (A, B, G, R from the top) */
        uint32_t c = out[i];
        out[i] = (c & 0xFF00FF00u) | ((c >> 16) & 0xFFu) | ((c & 0xFFu) << 16);
    }
    return 0;
}

int32_t xna_program_find_sampler(intptr_t program, cil_string* name)
{
    char buf[128];
    int32_t i, n;
    if (!program || !name)
        return -1;
    n = name->length < (int32_t)sizeof(buf) - 1 ? name->length : (int32_t)sizeof(buf) - 1;
    for (i = 0; i < n; i++)
        buf[i] = name->chars[i] < 128 ? (char)name->chars[i] : '?';
    buf[n] = 0;
    return cmgfx_program_find_sampler((const cmgfx_program *)program, buf);
}