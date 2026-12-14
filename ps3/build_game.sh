#!/bin/bash
# Builds a cil2c-compiled XNA game for the PS3 inside the WSL1 Arch distro (called by
# tools/xnaport.py's build stage; see docs/PIPELINE.md and docs/PS3-BUILD.md).
#
#   build_game.sh --gen DIR --out DIR [--opt -O1] [--name game] [--title "Title"]
#                 [--appid XNAP00001] [--build-dir /root/xnaport-build/game]
#
# Lays out a build tree on the Linux filesystem (WSL1 is slow on /mnt/c): the generated game C
# (cil2c --split: game.h, game_data.c, game_NN.c), runtime/, xna/native/*.[ch],
# xna/native/rsx (cmgfx + shaders), xna/native/audio when present (files ending in _pc.c are
# left out) and ps3/port, then runs ps3/port/Makefile there and copies the results to --out:
#   <name>.elf        stripped + sprxlinker'd, bootable
#   <name>.debug.elf  with symbols, for ppu-addr2line
#   <name>.self, <name>.fake.self
#   EBOOT.BIN         NPDRM SELF for dev_hdd0/game/<appid>/USRDIR (content ID UP0001-<appid>_00-0...0)
#   PARAM.SFO         title and title ID
set -e
GEN="" OUT="" GAME_OPT="-O1" NAME="game" TITLE="" APPID="XNAP00001" WORK=""
while [ $# -gt 0 ]; do
    case "$1" in
        --gen) GEN="$2"; shift 2 ;;
        --out) OUT="$2"; shift 2 ;;
        --opt) GAME_OPT="$2"; shift 2 ;;
        --name) NAME="$2"; shift 2 ;;
        --title) TITLE="$2"; shift 2 ;;
        --appid) APPID="$2"; shift 2 ;;
        --build-dir) WORK="$2"; shift 2 ;;
        *) echo "build_game.sh: unknown argument $1"; exit 2 ;;
    esac
done
[ -f "$GEN/game.h" ] || { echo "usage: build_game.sh --gen <dir with game.h> --out <dir> [--opt -O1] [--name N] [--title T] [--appid ABCD12345] [--build-dir D]"; exit 2; }
[ -n "$OUT" ] || { echo "build_game.sh: --out is required"; exit 2; }
[ -n "$TITLE" ] || TITLE="$NAME"
[ -n "$WORK" ] || WORK="/root/xnaport-build/$NAME"
echo "$APPID" | grep -Eq '^[A-Z]{4}[0-9]{5}$' || { echo "build_game.sh: --appid must be 4 capital letters and 5 digits"; exit 2; }
CONTENTID="UP0001-${APPID}_00-0000000000000000"

export PS3DEV=${PS3DEV:-/usr/local/ps3dev}
export PSL1GHT=${PSL1GHT:-$PS3DEV}
export PATH=$PS3DEV/bin:$PS3DEV/ppu/bin:$PS3DEV/spu/bin:$PATH
export LD_LIBRARY_PATH=$PS3DEV/cg/lib64${LD_LIBRARY_PATH:+:$LD_LIBRARY_PATH}

HERE="$(cd "$(dirname "${BASH_SOURCE[0]}")" && pwd)"   # <repo>/ps3
REPO="$(dirname "$HERE")"

mkdir -p "$WORK/generated" "$WORK/source" "$WORK/runtime/platform" "$WORK/xna" "$WORK/cmgfx/shaders" "$WORK/audio"
# copy only what changed, so make rebuilds only that (the generated files take long)
sync_file() { if [ ! -f "$2" ] || [ "$(cksum < "$1")" != "$(cksum < "$2")" ]; then cp -f "$1" "$2"; fi; }
# sync_dir SRC DST PATTERN...: mirror the matching files, remove the ones that went away
sync_dir() {
    local src="$1" dst="$2"; shift 2
    local f
    for pat in "$@"; do
        for f in "$src"/$pat; do
            [ -f "$f" ] || continue
            case "$f" in *_pc.c) continue ;; esac
            sync_file "$f" "$dst/$(basename "$f")"
        done
    done
    for f in "$dst"/*; do
        [ -f "$f" ] || continue
        [ -f "$src/$(basename "$f")" ] || rm -f "$f"
    done
}
sync_dir "$GEN" "$WORK/generated" 'game*.c' 'game.h'
for f in "$WORK"/build/game_*.o; do [ -f "$f" ] || continue; [ -f "$WORK/generated/$(basename "${f%.o}").c" ] || rm -f "$f"; done
sync_file "$HERE/port/Makefile" "$WORK/Makefile"
sed -i 's/\r$//' "$WORK/Makefile"
sync_dir "$HERE/port/source" "$WORK/source" '*.c' '*.h'
sync_dir "$REPO/runtime" "$WORK/runtime" '*.c' '*.h'
sync_dir "$REPO/runtime/platform" "$WORK/runtime/platform" '*.c' '*.h'
sync_dir "$REPO/xna/native" "$WORK/xna" '*.c' '*.h'
sync_dir "$REPO/xna/native/rsx" "$WORK/cmgfx" '*.c' '*.h'
sync_dir "$REPO/xna/native/rsx/shaders" "$WORK/cmgfx/shaders" '*.vcg' '*.fcg'
if [ -d "$REPO/xna/native/audio" ]; then sync_dir "$REPO/xna/native/audio" "$WORK/audio" '*.c' '*.h'; fi

cd "$WORK"
echo "build_game.sh: $NAME ($APPID), $(ls generated/game*.c | wc -l) generated C files, $(cat generated/game*.c | wc -c) bytes, GAME_OPT=$GAME_OPT, $(nproc) jobs, in $WORK"
start=$(date +%s)
make -j"$(nproc)" GAME_OPT="$GAME_OPT" TARGET="$NAME" APPID="$APPID" TITLE="$TITLE"
echo "build_game.sh: make took $(( $(date +%s) - start )) s"

# installed game folder (dev_hdd0/game/<APPID>): PARAM.SFO and an NPDRM EBOOT.BIN, made the way
# PSL1GHT's ppu_rules make them for a .pkg
sfo --title "$TITLE" --appid "$APPID" -f "$PSL1GHT/bin/sfo.xml" PARAM.SFO
make_self_npdrm "build/$NAME.elf" EBOOT.BIN "$CONTENTID" > /dev/null

mkdir -p "$OUT"
cp -f "build/$NAME.elf" "$OUT/$NAME.elf"
cp -f "$NAME.elf" "$OUT/$NAME.debug.elf"
for f in "$NAME.self" "$NAME.fake.self" PARAM.SFO EBOOT.BIN "build/$NAME.elf.map"; do [ -f "$f" ] && cp -f "$f" "$OUT/"; done
ls -la "$OUT"
