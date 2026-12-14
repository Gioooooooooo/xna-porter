# The porting pipeline (`tools/xnaport.py`)

One command takes an Xbox 360 XNA game that you own, as the package file you copied from the
console's drive (STFS `LIVE`, `PIRS` or `CON`) or as an already extracted folder, and turns it
into a native program for the PC (the fast debug loop, MSVC + OpenGL) or for the PS3 (PSL1GHT,
for RPCS3 or a CFW/HEN console). Everything it produces goes into a work folder outside the
repository: the extracted package, the carved CIL assemblies, the generated C and the converted
content are all derived from the game.

```mermaid
flowchart LR
  IN["package (STFS)<br/>or folder"] --> EX[extract]
  EX --> SC["scan:<br/>CIL assemblies"]
  SC --> CO["compile:<br/>cil2c whole program"]
  SC --> CT["content:<br/>XNB, effects"]
  CO --> BU["build:<br/>MSVC / ppu-gcc"]
  CT --> TI["title folder"]
  BU --> PK["package:<br/>PC folder / PS3 game folder + .pkg"]
  TI --> PK
  PK --> INS["install:<br/>RPCS3 dev_hdd0"]
  INS --> RUN["run:<br/>automation + checks"]
  PK --> RUN
```

## Quick start

```powershell
# Everything for both targets, then install in RPCS3 and run the profile's boot script
python tools\xnaport.py "<package file>" --target all --xex-tool <xexunpack.py> --run --autotest boot

# An extracted folder (e.g. an Xbox Live Indie Game copied out with another tool), PC only
python tools\xnaport.py D:\games\MyIndieGame --target pc

# Later runs reuse the work folder and can start anywhere
python tools\xnaport.py --work ..\xnaport-work\mygame --target ps3 --stages build,package,install
python tools\xnaport.py --work ..\xnaport-work\mygame --target ps3 --stages run --exit-frame 1800 --shots 600,1200
```

Requirements: Python 3.10 or later (Pillow optional: PNG screenshots and the PS3 icon from the
package thumbnail), the .NET SDK (8 or later; `--artifacts-path` is used), Visual Studio with
the C++ tools (PC), the PS3 toolchain in the WSL distro `Arch` under `/usr/local/ps3dev`
([PS3-BUILD.md](PS3-BUILD.md)), RPCS3 with firmware for `install`/`run` (default
`%USERPROFILE%\Desktop\rpcs3`, `--rpcs3` or `XNAPORT_RPCS3` otherwise), and for Xbox Live
Arcade titles an XEX unpacker (below).

`python tools\xnaport.py --help` lists every option; `--list-profiles` the per-game profiles.

## Work folder

Default `..\xnaport-work\<input name>` next to the repository, or `--work DIR` (refused inside
the repository).

| Path | Written by | What |
| --- | --- | --- |
| `game.json` | every stage | what the stages found and made: package metadata, assemblies, settings, outputs, runs |
| `xnaport.log` | every stage | the log of every invocation, with the output of the tools it ran |
| `package\`, `package.extracted`, `thumbnail.png` | extract | the extracted package and its thumbnail (not used for a folder input) |
| `xex\*.img`, `managed\*.exe/*.dll` | scan | unpacked XEX images, the game's CIL assemblies |
| `tools\cil2c`, `tools\bin`, `tools\artifacts` | compile | cil2c, `Cil2C.Corlib.dll`, `Cil2C.Xna.dll`; their `obj` folders (so parallel builds of the same sources do not share them) |
| `gen\game.h`, `game_data.c`, `game_NN.c`, `cil2c.log` | compile | the generated program |
| `content\` | content | converted content, the `Content\` of the title folder |
| `title\` | title | the folder the PC program runs in: the game's data files plus a `Content` junction |
| `pc\<program>.exe`, `pc\build.log` | build | PC program |
| `ps3\EBOOT.BIN`, `PARAM.SFO`, `<program>.elf`, `.debug.elf`, `.self`, `.fake.self`, `build.log` | build | PS3 program |
| `dist\pc\<program>\` | package | self-contained PC folder (program + data + Content) |
| `ps3\pkg\<TITLE ID>\`, `ps3\UP0001-<TITLE ID>_00-0000000000000000.pkg` and `.gnpdrm.pkg` | package | the `dev_hdd0/game/<TITLE ID>` folder and the installable packages |
| `runs\<target>-<script>-<time>\` | run | the run's log(s) and screenshots (PNG) |

Files are hard-linked where possible (same volume), so the title folder, the PC folder, the PS3
game folder and the RPCS3 installation share one copy of the converted content.

## Stages

`--stages a,b,...` runs exactly those stages; without it the default list runs (extract, scan,
compile, content, title, build, package), plus install with `--install` and install + run with
`--run`. `--from STAGE` starts the default list at a stage. Each stage reads what the earlier
ones recorded in `game.json`.

### extract

A package is extracted by `tools/stfs_extract.py` into `package\`. Every data block is checked
against the SHA-1 in its level-0 hash table, so an address calculation error stops the
extraction instead of producing a damaged file. The hash-table layout follows the volume
descriptor's block-separation bit ("female" packages keep one copy of each hash table, "male"
packages two), except that a header ending in the 0xB000 block always has one copy (as in
free60's STFS notes). The metadata recorded in `game.json`: magic, content type (0x000D0000
Arcade Title for Xbox Live Arcade, 0x02000000 Community Game for Xbox Live Indie Games),
title ID, display name, title name and the thumbnail PNG. Extraction is skipped when the same
package (path, size, time) was already extracted.

A folder input is used where it is. A folder that holds a single package file and no XEX or
PE files is treated as that package.

### scan

Finds the game's CIL assemblies in the extracted tree (`tools/porter/package.py`):

* **Plain managed PE files** (`*.exe`, `*.dll` with a CLI header). This is how Xbox Live Indie
  Games ship: the .NET Compact Framework assemblies of the game sit in the package as ordinary
  files and run under the console's XNA runtime; `GameInfo.xml` (XNA Game Studio's metadata)
  gives the title of an extracted folder. (This is the layout that the XnaToFna and XbligPort
  projects describe and load; no Indie Game package was available to test with, see
  [Status](#status).)
* **XEX files that carry a managed image.** XNA titles on Xbox Live Arcade ship native XEX
  modules: `default.xex` (the XNA runtime host), `HostLoader.dll` (an XEX despite its name) and
  `game.exe.xex`, whose image embeds the game assembly as a file (in Charlie Murder through a
  native stub, `StubBin.dll`). Each XEX is decrypted and decompressed by an external unpacker,
  then every embedded PE with a CLI header is carved out of the image
  (`clrmeta.find_embedded_assemblies`). XEX images are cached in `xex\` by content hash.
* The runtime folder of Arcade titles (`Runtime\v4.0` with `mscorlib.dll.xex`,
  `MXF.*.dll.xex`, `RuntimeHost.xex`) and every framework assembly by name (`mscorlib`,
  `System*`, `Microsoft.Xna.*`) are skipped: the replacement corlib and XNA layer stand in
  for them.

**The XEX unpacker** is not part of this repository, because decrypting retail XEX files needs
the console's key. `--xex-tool PATH` (or `XNAPORT_XEX_TOOL`) accepts a Python script with the
command line `--raw-image OUT IN` (writes the decrypted, decompressed memory image) or
xorloser's `XexTool.exe` (`-b OUT IN`, the base file). Instead of unpacking, assemblies you
already carved can be given with `--assembly PATH` (repeatable).

The **entry assembly** is the managed `.exe` with an entry point, the one closest to the package
root and then the largest (a profile can name it). The **game assemblies** are the entry plus the
assemblies it references, transitively, among those found; references that are neither found nor
framework assemblies are reported. `tools/porter/clrmeta.py` reads what this needs from the
ECMA-335 metadata: the Assembly and AssemblyRef rows and the CLI header's entry point token.
The XNA versions the game references are recorded; anything other than 4.0 (XNA Game Studio
3.0/3.1 Indie Games) is reported, because the XNA layer implements the 4.0 API.

The **game root**, the folder the game's own relative paths start from, is the folder of the
entry assembly (or of the XEX it came from).

### compile

1. `dotnet build` of `compiler/Cil2C` (`tools\cil2c`) and `xna/Xna` with the corlib
   (`tools\bin`), with `--artifacts-path tools\artifacts`.
2. `cil2c -o gen\game --split 24 --include <header>... <entry> <game assemblies...>
   Cil2C.Xna.dll Cil2C.Corlib.dll` ([COMPILER.md](COMPILER.md)). cil2c binds the game's
   references to the replacement libraries by namespace and type name, so the assembly names
   and public key tokens of the console's framework do not matter. The headers come from
   `xna/native/cil2c-includes.txt` (one per line): the prototypes of the C functions that
   `[RuntimeImport]` binds outside `runtime/`.

### content

1. `tools/convert_content.py --game <game root>\Content --out content` converts every XNB
   (textures to `.rsxt`, fonts, effect descriptions, [CONTENT.md](CONTENT.md)) and describes the
   XACT banks; `content\_report.json` has the per-file results. Skipped when the XNB files and
   `--content-args` are unchanged since the last conversion (`--force-content` to redo it).
2. `tools/build_effects.py` translates every effect the report lists (wherever it is in the
   Content tree) to a Cg program, its GLSL form for the PC and the parameter map; with the PS3
   target the Cg is compiled by `cgcomp` in WSL ([BOOT.md](BOOT.md#effects)).
3. Every other file under `Content` (data the game opens itself through `TitleContainer` or
   `File`) is copied unchanged, except the XACT projects (`.xgs`, `.xsb`, `.xwb`).
4. `tools/audio/build_audio.py` converts the XACT projects and the XNB SoundEffect / Song assets
   for the mixer (`.cmgs`, `.cmsb`, `.cmwb`, `.cmsnd`, `.cmsong`; [AUDIO.md](AUDIO.md)) with an FFmpeg
   that has the `xma2` decoder (`--ffmpeg`, `XNAPORT_FFMPEG`, `FFMPEG` or `PATH`; without one the
   stage warns and the game runs silent). Decoded waves are cached in `cache\audio`; skipped while
   the audio sources and FFmpeg are unchanged; `--no-audio` leaves it out.

### title

The title folder (`title\`) holds the game root's files except `Content` (a junction to
`content\` on Windows), the assemblies and native modules (`*.exe`, `*.dll`, `*.xex`), the
runtime folder and what the profile excludes. The runtime resolves every relative path against
this folder ([BOOT.md](BOOT.md#the-title-folder)).

### build

* **pc**: MSVC (`vcvars64.bat` found with `vswhere`) compiles the generated files, `runtime/`,
  `xna/native/*.c`, `xna/native/pc/*.c` and `xna/native/audio/*.c` (when present; files ending
  in `_ps3.c` are left out) with `/O2` (`--debug-c`: `/Od /Zi`), `/fp:precise`, an 8 MB stack,
  into `pc\<program>.exe`. The command line goes through a response file.
* **ps3**: `ps3/build_game.sh` in WSL copies the generated files, `runtime/`, `xna/native`,
  `xna/native/rsx` (cmgfx and its shaders), `xna/native/audio` (files ending in `_pc.c` left
  out) and `ps3/port` into a build tree on the Linux file system
  (`/root/xnaport-build/<program>-<hash of the work folder>`, so work folders do not share one),
  runs `ps3/port/Makefile` (`make -j<cores>`, the generated game at `--ps3-opt`, default
  `-O1`), then makes `PARAM.SFO` (`sfo`) and the NPDRM `EBOOT.BIN` (`make_self_npdrm`, content
  ID `UP0001-<TITLE ID>_00-0000000000000000`) as PSL1GHT's `pkg` rule does. Only changed files
  are copied, so make rebuilds only what changed. The title folder baked into the program for
  the case where `argv[0]` is not a path is `/dev_hdd0/game/<TITLE ID>/USRDIR`.

### package

* **pc**: `dist\pc\<program>\`: the program, the title files and the converted content; it runs
  from that folder (the runtime falls back to the current folder when `CIL2C_ROOT` is not set).
* **ps3**: `ps3\pkg\<TITLE ID>\` is the `dev_hdd0/game/<TITLE ID>` folder: `PARAM.SFO`,
  `ICON0.PNG` (320x176: the package thumbnail centred on black, or PSL1GHT's default icon) and
  `USRDIR\` with `EBOOT.BIN`, the title files and `Content\`. PSL1GHT's `pkg` packs it into
  `UP0001-<TITLE ID>_00-0000000000000000.pkg`; a copy finalized with `package_finalize` is the
  `.gnpdrm.pkg`. `--no-pkg` skips the packages.

### install

Copies (hard-links) the PS3 game folder into `<RPCS3>\dev_hdd0\game\<TITLE ID>`;
`PARAM.SFO`, `ICON0.PNG` and `EBOOT.BIN` are real copies.

### run

Writes the automation script to `<title>\xna_autotest.txt` (PC: the title folder; PS3: the
installed `USRDIR`), runs the program and collects `run.log` / `xna_log.txt` (plus RPCS3's
`TTY.log` and `RPCS3.log`) and the screenshots (`shots\shot_NNNNN.bmp`, saved as PNG) into
`runs\...`. The script is a profile preset (`--autotest boot`) or a file, overridden by
`--shots`, `--exit-frame`, `--input`, `--log-every`, `--vram-limit`; the keys are listed in
`xna/native/xna_native.h`. A run passes when the program exits with code 0 (PS3: the log ends
with `cil2c: exit code 0`) and every expected line (the profile's `expect` for the preset, plus
`--expect`) is in the log.

On the PS3, RPCS3 is started with `--no-gui --config ps3/rpcs3-game.yml` (`--rpcs3-config` for
another, e.g. `ps3/rpcs3-game-llvm.yml`). If another RPCS3 is running the run waits for it (up
to `--rpcs3-wait` seconds, default 900), because two instances share RPCS3's log folder. RPCS3
exits by itself when the program returns. The game's `xna_log.txt` is not read while RPCS3 runs:
the runtime opens it for every write, and if another process has it open at that moment RPCS3's
`sys_fs_open` fails with a host sharing violation that it treats as a fatal error (this ended a
long run at 2:55). RPCS3's own `RPCS3.log` is followed instead: on a fatal error there (`Thread
terminated due to fatal error`, an emulation freeze, a segfault) RPCS3 is closed 15 s later and
the error is recorded with the run; otherwise only `--timeout` closes it (only the process the
run started).

## Failures, resuming and `--status`

Every stage is recorded in `game.json` under `stages` (the target-specific stages per target:
`build:pc`, `build:ps3`, `package:ps3`, `install:ps3`, `run:pc`, ...) with its status (`ok`,
`failed`, `running` for one that was interrupted), start time, duration and, for a failure, the
error: which tool failed and the log file that has its output (`cil2c.log`,
`convert_content.log`, `build_effects.log`, `pc\build.log`, `ps3\build.log`, `ps3\pkg.log`, the
run folder). A failed stage stops the invocation (a failed run of one target still lets the run
of the other target go ahead); xnaport then prints the state of every stage and the command that
resumes from the failed stage with the same work folder, and exits with code 1. An error inside
the porter itself is reported with its traceback in `xnaport.log`.

```powershell
python tools\xnaport.py --work ..\xnaport-work\mygame --status     # the state of every stage
```

Each stage reads only what the earlier ones recorded, so a run can resume anywhere with
`--stages` or `--from`; stages that are up to date skip their work (the extraction of the same
package, the XNB conversion of unchanged files, unchanged files in the PS3 build tree).

## Profiles

A profile (`tools/profiles/<name>.json`) is optional; it is picked by `--profile NAME|PATH`, or
with the default `--profile auto` by the package's title ID or the entry assembly's name. Without
one every setting has a default derived from the game:

| Setting | Default | Charlie Murder profile |
| --- | --- | --- |
| `title` | package display name, else `GameInfo.xml`'s title, else the entry assembly name | Charlie Murder |
| `program_name` (PC exe, PS3 ELF) | the title in lower case, `_` for other characters | `charlie` |
| `ps3.title_id` | `XNAP` + 5 digits from a CRC-32 of title ID, entry assembly and title | `CMUR00001` |
| `ps3.title` (XMB name) | `<title> (xna-porter)` | Charlie Murder (cil2c port) |
| `entry_assembly`, `scan.skip_files`, `title_folder.exclude` | none | none |
| `automation.<preset>` | none | `boot` (logos to the first level, 2,400 frames), `long` (the opening levels, 6,000 frames) |
| `expect.<preset>` | none | the log lines of a successful boot run |

## Package layouts

| | Xbox Live Arcade, XNA (Charlie Murder) | Xbox Live Indie Games |
| --- | --- | --- |
| Content type | 0x000D0000 Arcade Title | 0x02000000 Community Game |
| Game code | `game.exe.xex`: a native XEX whose image embeds the CIL assembly | the CIL assemblies as plain `.exe`/`.dll` files |
| Runtime | shipped in the package: `default.xex`, `HostLoader.dll`, `Runtime\v4.0\*.xex` | the console's XNA runtime; not in the package |
| Content | `Content\` (Xbox 360 XNB, XACT) next to `game.exe.xex` | `Content\` next to the entry assembly |
| Other data | the game's own folders and files at the package root | next to the entry assembly |
| Metadata | `ArcadeInfo.xml`, achievement and avatar award images | `GameInfo.xml` |
| Unpacking needs | an XEX unpacker | nothing |

## Status

Verified on 2026-12-14 with Charlie Murder, from its XBLA package (LIVE, 388 MB):

| Stage | Result | Time |
| --- | --- | --- |
| extract | 983 files, 365.7 MB, all block hashes checked | 69 s |
| scan | `game.exe.xex` -> assembly `game` (1,616,384 bytes, entry point 0x060014BA); `default.xex` native; `HostLoader.dll` native; `Runtime\v4.0` skipped; profile `charlie-murder` matched by title ID 58410B83 | 17 s (XEX unpacking with a pure-Python unpacker) |
| compile | 25 C files, 29.6 MB | 40 s (of which cil2c 13 s) |
| content | 502 XNB, 0 errors (487 textures, 2 fonts, 15 effects); 14 effects translated and compiled by `cgcomp` | 92 s |
| build pc | `charlie.exe` | 83 s |
| build ps3 | `EBOOT.BIN`, 25 generated files at `-O1` | 146 s from a clean build tree |
| package ps3 | game folder 669.4 MB; `.pkg` 669.2 MB | 113 s (`pkg` through WSL1) |
| run pc, `boot` | logos, title screen, menus, character select, first level; exit code 0 at frame 2400; 194 textures, 217.4 MB | 67 s |
| run ps3, `boot` | the same script in RPCS3 (interpreter PPU): pad events at frames 1200 to 1700, first level loaded (192 textures, 214.3 MB in video memory), exit after frame 2400, RPCS3 exit code 0 | 110 s |

Not verified yet:

* **Xbox Live Indie Games.** No Indie Game package was available on this PC. The scan handles
  the layout described above (plain assemblies, `GameInfo.xml`); folder inputs are tested with
  the open-source games of the test corpus (below), which have no built content.
* XNA 3.x Indie Games (reported by the scan; the XNA layer is 4.0 only); content embedded in
  assemblies as resources; `.pkg` installation on a console.

Re-run on 2026-12-14 at 09:52 (commit `2452f95`: with real OS threads and the audio step)
from the existing work folder, `--target all --run --autotest boot`: every stage ok (compile 13 s,
content 60 s of which audio 58 s, PS3 game folder now 1,327 MB with 657 MB of decoded wave
banks); PS3 run in RPCS3 reaches the first level (exit after frame 2400,
55 s). The PC run passes its checks but draws nothing from the frames the game's loader threads
prepare (the frame 2100 and 2400 screenshots are blank, `worldmap.glsl` fails to compile with an
empty info log): Charlie Murder loads content on its own threads (`Loader`,
`BackgroundTextureLoad`), which are now OS threads, and the PC backend's OpenGL context is
current only on the main thread. The run now reports this kind of result as warnings (failed
shaders or effects, unhandled exceptions, screenshots of at most 16 colours).

### The test corpus as folder inputs (`tools/port_corpus.py`)

```powershell
python tools\port_corpus.py                                   # every built game, up to compile
python tools\port_corpus.py --stages extract,scan,compile,content,title,build,package --update-status
python tools\port_corpus.py --only gsm --stages extract,scan,compile,content,title,build
```

Each game of `tests/games/corpus.json` that `tests/games/build_corpus.ps1` has built goes through
xnaport with the folder of its assemblies as the input (`<work>\xp-pipeline\corpus\<id>`, the
managed tools built once in `corpus\tools`). The result per game (stages passed, the failing
stage and its first error) goes to `corpus\corpus-status.json` and, with `--update-status`
(or `--from-results` without running anything), to the game's `status` in `corpus.json`, which
[API-COVERAGE.md](API-COVERAGE.md) shows; a status written by hand is kept. cil2c stops at the
first API that the corlib or the XNA layer lacks, so a compile failure names one blocker at a
time. On 2026-12-14 (commit `6c17d93`): all 13 open-source games extract and scan; Game State
Management, Blackjack, 2D Particles and Input Reporter compile, build and package for the PC
(the samples have no built content, so the programs stop at their first `Content.Load`; Game
State Management also builds, installs and starts in RPCS3 as `XNAP57966` with default
settings); the others stop at compile on `TitleContainer`, `XmlSerializer`,
`GamerPresenceMode`, the `RenderTarget2D` constructor, `Texture2D.GetData<T>`, `VertexBuffer`
and `Model`.

## Replaced scripts

| Before | Now |
| --- | --- |
| `tools/extract_package.py PACKAGE WORK --xexunpack X` | `xnaport.py PACKAGE --xex-tool X --stages extract,scan` |
| `tools/build_game.ps1 -Stage managed,c` | `--stages compile` |
| `tools/build_game.ps1 -Stage pc` / `-Stage title` | `--target pc --stages build` / `--stages title` |
| `tools/build_game.ps1 -Stage run -Shots ... -ExitFrame N -PadInput ...` | `--target pc --stages run --shots ... --exit-frame N --input ...` |
| `ps3/build_game.ps1` (build, install) | `--target ps3 --stages build,package,install` |
| `ps3/build_game.ps1 -Stage run` | `--target ps3 --stages run` |
| `cm_autotest.txt`, `cm_log.txt`, `CM_*` variables | `xna_autotest.txt`, `xna_log.txt`, `XNA_*` (the old names are still read) |
| `ps3/charlie` | `ps3/port` |
