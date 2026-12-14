/*
 * xna_graphics3d.h - the XNA layer's 3D drawing and texture data entry points
 * (xna/Xna/Graphics3D.cs: GraphicsDevice.Draw*Primitives with BasicEffect / SkinnedEffect,
 * Texture2D(GraphicsDevice, w, h), Texture2D.SetData / GetData). They unpack the managed
 * arrays into a cmgfx_draw3d_desc (xna/native/rsx/cmgfx.h) or raw texture data.
 * Parameter types follow docs/COMPILER.md ("Binding C# to C").
 */
#ifndef XNA_GRAPHICS3D_H
#define XNA_GRAPHICS3D_H

#include <stdint.h>
#include "cil_runtime.h"

/* effect: float[94] (world, view, projection, diffuse, emissive, specular, ambient,
   specular power, alpha, lighting, vertex colour, 3 x {enabled, direction, diffuse, specular});
   layout: int[5] (position offset, position size, normal, colour, texture coordinate offsets);
   state: int[5] (cull mode, wireframe, depth enable, depth write, depth function).
   vertices: any array; vertex_byte_offset: byte offset of the base vertex in it.
   indices: short[] / ushort[] / int[] / uint[] or null. */
void xna_draw3d(cil_array* effect, intptr_t texture, int32_t primitive, int32_t primitive_count,
                cil_array* vertices, int32_t vertex_byte_offset, int32_t stride, cil_array* layout,
                cil_array* indices, int32_t index_size, int32_t start_index, int32_t start_vertex,
                cil_array* state);

/* A linear A8R8G8B8 texture from XNA Color data (uint[] of packed values, row-major). */
intptr_t xna_tex_create_color(int32_t width, int32_t height, cil_array* packed, int32_t* err);
/* Reads a texture back as packed XNA colours (uint[width * height]). Returns 0 on success;
   -1 when the backend cannot read this texture. */
int32_t xna_tex_read_color(intptr_t tex, cil_array* packed);

/* The texture unit of a sampler of an effect's translated program, or -1 (EffectParameter.SetValue(Texture)). */
int32_t xna_program_find_sampler(intptr_t program, cil_string* name);

#endif /* XNA_GRAPHICS3D_H */
