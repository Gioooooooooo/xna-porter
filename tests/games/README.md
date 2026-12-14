# Test corpus of XNA games

The games xna-porter is measured and tested against. `corpus.json` lists them; nothing here
contains game code, binaries or content: owned games are extracted from the user's own
packages and open-source games are fetched and compiled on the machine, both into a work
folder outside the repository (`..\cm360-work\xp-coverage\games` by default).

| Script | What |
| --- | --- |
| `build_corpus.ps1` | fetches the open-source games (sparse git clone at a pinned commit) and compiles them |
| `coverage.ps1` | runs `cilsurface coverage` over the corpus and regenerates [`docs/API-COVERAGE.md`](../../docs/API-COVERAGE.md) |
| `build_content.py` | builds a sample's content from its `.contentproj` sources (textures, sprite fonts, copied files) into the port's formats |

```powershell
.\tests\games\build_corpus.ps1            # -> <work>\games\src\..., <work>\games\build\<id>\*.exe|dll
.\tests\games\coverage.ps1                # -> docs\API-COVERAGE.md, <work>\coverage\coverage.json
```

## How the open-source games are compiled

Like a shipped XNA 4.0 game: `build_corpus.ps1` reads each project's `.csproj` (sources,
references, the defines of its Release configuration; Xbox 360 projects get `XBOX;XBOX360`) and
compiles it with the .NET Framework 4 C# compiler (`%WINDIR%\Microsoft.NET\Framework\v4.0.30319\csc.exe`)
against `mscorlib` 4.0 and the XNA Framework 4.0 assemblies that the Microsoft XNA Framework
Redistributable 4.0 installs in the GAC. The resulting CIL references `Microsoft.Xna.Framework*`
4.0.0.0 and `mscorlib` 4.0, the names cil2c binds to `xna/Xna` and `bcl/corlib`. Where a
sample has an Xbox 360 project, that project is used; otherwise the Windows one. The XNA
redistributable is only a build reference here and is not part of the repository.

`.resx` files are compiled with the Windows SDK's `ResGen.exe` and embedded as
`<RootNamespace>.<name>.resources`, as MSBuild does; the `.resources` file is also left next to
the assembly, where the porter's title stage picks it up (the corlib's `ResourceManager` reads it
from the title folder).

## Content and running a sample

The samples ship content sources, not XNB files (the XNA content pipeline needs Visual Studio
2010 with XNA Game Studio 4.0). `build_content.py` builds what the port needs from the sources
directly: `TextureProcessor` items become `.rsxt` (colour key and premultiplied alpha as XNA's
processor), `FontDescriptionProcessor` items are rasterized with Pillow from the Windows font of
that name (a close Windows font when it is an XNA Game Studio font) into `.rsxt` +
`.font.json`, and items copied to the output (level files) are copied. Models, effects, audio
and custom processors are listed as skipped.

```powershell
python tools\xnaport.py <games>\build\platformer --work ..\xnaport-work\platformer --target pc
python tests\games\build_content.py platformer --out ..\xnaport-work\platformer\content
python tools\xnaport.py --work ..\xnaport-work\platformer --target pc --stages run --exit-frame 300 --shots 299
```

See [API-COVERAGE.md](../../docs/API-COVERAGE.md) for the per-game status.

## Sources and licenses

| Id | Game | Source | License |
| --- | --- | --- | --- |
| `charlie-murder` | Charlie Murder (XBLA, Ska Studios) | the user's own Xbox 360 package, extracted with `tools/extract_package.py` | commercial; not redistributed |
| `platformer` | Platformer Starter Kit | [XNAGameStudio/Samples/Platformer_4_0](https://github.com/SimonDarksideJ/XNAGameStudio/tree/archive/Samples/Platformer_4_0) | MS-PL |
| `gsm` | Game State Management sample | [GSMSample_4_0_WIN_XBOX](https://github.com/SimonDarksideJ/XNAGameStudio/tree/archive/Samples/GSMSample_4_0_WIN_XBOX) | MS-PL |
| `rpg` | Role-Playing Game Starter Kit | [RolePlayingGame_4_0_Win_Xbox](https://github.com/SimonDarksideJ/XNAGameStudio/tree/archive/Samples/RolePlayingGame_4_0_Win_Xbox) | MS-PL |
| `blackjack` | Card Game Starter Kit (Blackjack) | [CardsStarterKit_4_0](https://github.com/SimonDarksideJ/XNAGameStudio/tree/archive/Samples/CardsStarterKit_4_0) | MS-PL |
| `netrumble` | Net Rumble | [NetRumble_4_0](https://github.com/SimonDarksideJ/XNAGameStudio/tree/archive/Samples/NetRumble_4_0) | MS-PL |
| `spacewar` | Spacewar | [Spacewar_4_0](https://github.com/SimonDarksideJ/XNAGameStudio/tree/archive/Samples/Spacewar_4_0) | MS-PL |
| `particles` | 2D Particles sample | [ParticleSample_4_0](https://github.com/SimonDarksideJ/XNAGameStudio/tree/archive/Samples/ParticleSample_4_0) | MS-PL |
| `perpixel` | Per-Pixel Collision sample | [PerPixelCollisionSample_4_0](https://github.com/SimonDarksideJ/XNAGameStudio/tree/archive/Samples/PerPixelCollisionSample_4_0) | MS-PL |
| `inputreporter` | Input Reporter sample | [InputReporter_4_0](https://github.com/SimonDarksideJ/XNAGameStudio/tree/archive/Samples/InputReporter_4_0) | MS-PL |
| `primitives3d` | 3D Primitives sample | [Primitives3DSample_4_0](https://github.com/SimonDarksideJ/XNAGameStudio/tree/archive/Samples/Primitives3DSample_4_0) | MS-PL |
| `chasecamera` | Chase Camera sample | [ChaseCamera_4_0](https://github.com/SimonDarksideJ/XNAGameStudio/tree/archive/Samples/ChaseCamera_4_0) | MS-PL |
| `skinning` | Skinned Model sample | [SkinningSample_4_0](https://github.com/SimonDarksideJ/XNAGameStudio/tree/archive/Samples/SkinningSample_4_0) | MS-PL |
| `bloom` | Bloom Postprocess sample | [BloomSample_4_0](https://github.com/SimonDarksideJ/XNAGameStudio/tree/archive/Samples/BloomSample_4_0) | MS-PL |

The open-source games come from [SimonDarksideJ/XNAGameStudio](https://github.com/SimonDarksideJ/XNAGameStudio)
(branch `archive`, pinned at commit `d1f023ea170fa758270d7aa9ddb26efd4f3bcf93`), an archive of
Microsoft's XNA Game Studio 4.0 education catalog. Each sample folder carries its own license
file: the samples above are under the Microsoft Permissive License (MS-PL); the archive
repository itself is MIT. Not used: `ShipGame_4_0` (Microsoft XNA Premium Content License, not
an open-source license) and the XNA 4.0 port of Racing Game (no license file); the Windows
Phone-only samples (no Xbox 360 or Windows project).

## Owned games found on this PC

Searched on 2026-12-13: the user profile (Documents, Downloads, Desktop and the rest of
`C:\Users\gio`) and the other top-level folders of `C:\` (the only drive) for `.7z/.zip/.rar/.iso`
archives, `.xex`/`.xnb` files and STFS packages (`LIVE`/`PIRS`/`CON ` magic). Xbox 360
packages found: two copies of the Charlie Murder XBLA package (title `58410B83`), an Xbox 360
title update for another (non-XNA) title, profile/marketplace items in USB-drive backups, and
dashboard/homebrew `.xex` files. No other XNA game (XBLA or Xbox Live Indie Game) was found, so
the owned part of the corpus is Charlie Murder; more owned games can be added to `corpus.json`
with their extracted assemblies.
