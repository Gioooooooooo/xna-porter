# xna-porter

Run Xbox 360 XNA games as native programs on platforms that have no .NET runtime, starting with
the PS3.

Every Xbox Live Indie Game, and Xbox Live Arcade titles such as Charlie Murder, was built on
Microsoft's XNA Framework: the game is a .NET (CIL) assembly plus XNB/XACT content. xna-porter
takes a game you own and turns it into a native build:

1. **Extract** the game from its Xbox 360 package (STFS) and find its CIL assemblies and content.
2. **Compile** the CIL ahead of time to C with `cil2c`, together with a replacement core library and
   a replacement XNA 4.0 layer, so no Microsoft runtime is needed.
3. **Convert** Xbox 360 content (tiled, big-endian textures, Xenos effects, XACT audio) to the
   target's formats.
4. **Build** with the target toolchain (PSL1GHT for the PS3; MSVC on the PC as the fast debug loop)
   and package it for RPCS3 or a CFW/HEN console.

## Status

Imported from [charlie-murder-ps3](https://github.com/Gioooooooooo/charlie-murder-ps3), where this
pipeline boots Charlie Murder to gameplay on the PC and in RPCS3. Work now in progress: making the
pipeline game-independent, widening XNA API coverage, audio, real threads, and testing more games.

## Layout

| Path | What |
| --- | --- |
| `compiler/Cil2C/` | CIL to C99 compiler (C#, `System.Reflection.Metadata`) |
| `runtime/` | C runtime: object model, GC, exceptions, strings, I/O, platform layer (PC and PPU) |
| `bcl/corlib/` | replacement core library (C#) |
| `xna/` | XNA 4.0 replacement (C#) and its native backends (`cmgfx` on RSX and OpenGL) |
| `content/` | Xbox 360 content converter: XNB/LZX, textures, fonts, effects, XACT |
| `tools/` | package extraction, API surface measurement, content conversion, build scripts |
| `ps3/` | PSL1GHT toolchain setup, build scripts, test programs |
| `tests/` | compiler differential tests and content tests |
| `docs/` | technical documentation |

## Legal

No game code, game data, keys or firmware are part of this repository. You provide your own
copy of the game; generated code and converted content stay outside the repository.
