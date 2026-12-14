"""Extract stage and assembly scan.

extract(): an Xbox 360 package (STFS LIVE / PIRS / CON) is unpacked into <work>/package with
every block's SHA-1 checked (tools/stfs_extract.py); a folder is used where it is.

scan(): finds the game's CIL assemblies in the extracted tree:
  * plain managed PE files (*.exe, *.dll): Xbox Live Indie Games keep the game's .NET
    Compact Framework assemblies as ordinary files in the package;
  * XEX files whose image carries a managed PE: Xbox Live Arcade titles built on XNA wrap
    the game assembly in a native XEX (game.exe.xex); the XEX is decrypted and decompressed
    by an external tool (this repository ships no keys) and the embedded assembly is carved
    out of the image.
The framework itself (the XBLA Runtime/ folder with mscorlib.dll.xex, Microsoft.Xna.*,
System.*) is not compiled: the replacement corlib and XNA layer stand in for it.
The entry assembly is the managed .exe with an entry point (the shallowest, then the largest,
unless the profile names one); the game assemblies are those it references, transitively.
"""
from __future__ import annotations

import hashlib
import os
import shutil
import subprocess
import sys
from struct import error as struct_error

from . import clrmeta

HERE = os.path.dirname(os.path.abspath(__file__))
TOOLS = os.path.dirname(HERE)
if TOOLS not in sys.path:
    sys.path.insert(0, TOOLS)
from stfs_extract import Stfs  # noqa: E402

STFS_MAGICS = (b"LIVE", b"PIRS", b"CON ")

# Assemblies the replacement corlib / XNA layer provide (by assembly name, case-insensitive).
FRAMEWORK_PREFIXES = ("microsoft.xna.", "system.", "mxf.")
FRAMEWORK_NAMES = {"mscorlib", "system", "microsoft.xna.framework", "netcfusermode"}


def is_framework(name: str) -> bool:
    n = name.lower()
    if n.endswith(".dll") or n.endswith(".exe"):
        n = n[:-4]
    return n in FRAMEWORK_NAMES or n.startswith(FRAMEWORK_PREFIXES)


def is_package(path: str) -> bool:
    try:
        with open(path, "rb") as f:
            return f.read(4) in STFS_MAGICS
    except OSError:
        return False


def find_packages(folder: str):
    out = []
    for dp, _dn, fn in os.walk(folder):
        for f in fn:
            p = os.path.join(dp, f)
            if os.path.getsize(p) >= 0xA000 and is_package(p):
                out.append(p)
    return sorted(out)


def sha1_file(path, limit=None):
    h = hashlib.sha1()
    with open(path, "rb") as f:
        n = 0
        while True:
            b = f.read(1 << 20)
            if not b:
                break
            h.update(b)
            n += len(b)
            if limit and n >= limit:
                break
    return h.hexdigest()


def extract(input_path: str, work: str, log) -> dict:
    """Returns {"kind": "package"|"folder", "root": <extracted tree>, "package": {...}}."""
    if os.path.isdir(input_path):
        pk = find_packages(input_path)
        managed_or_xex = any(f.lower().endswith((".xex", ".exe", ".dll"))
                             for _dp, _dn, fn in os.walk(input_path) for f in fn)
        if pk and not managed_or_xex:
            if len(pk) > 1:
                raise SystemExit("%d packages under %s; pass one of them:\n  %s" % (len(pk), input_path, "\n  ".join(pk)))
            input_path = pk[0]
            log("package found in the folder: %s" % input_path)
        else:
            log("input is an extracted folder: %s" % input_path)
            return {"kind": "folder", "root": os.path.abspath(input_path), "package": None}
    if not is_package(input_path):
        raise SystemExit("not an Xbox 360 package (STFS LIVE/PIRS/CON) or folder: %s" % input_path)
    s = Stfs(input_path)
    info = s.info()
    info["file"] = os.path.abspath(input_path)
    info["size"] = os.path.getsize(input_path)
    out = os.path.join(work, "package")
    stamp = os.path.join(work, "package.extracted")
    key = "%s %d %s" % (info["file"], info["size"], os.path.getmtime(input_path))
    log("package: %s, content type %s (%s), title ID %s, \"%s\"" % (
        info["magic"], info["content_type"], info["content_type_name"], info["title_id"], info["display_name"]))
    if os.path.exists(stamp) and open(stamp, encoding="utf-8").read() == key:
        log("already extracted: %s" % out)
    else:
        if os.path.isdir(out):
            shutil.rmtree(out)
        os.makedirs(out)
        n = [0, 0]

        def count(line):
            n[0] += 1
            n[1] += int(line.split()[0])
        s.extract(out, verify=True, log=count)
        with open(stamp, "w", encoding="utf-8") as f:
            f.write(key)
        log("extracted %d files, %.1f MB (every block's SHA-1 checked) -> %s" % (n[0], n[1] / 1048576.0, out))
    thumb = s.thumbnail()
    if thumb:
        with open(os.path.join(work, "thumbnail.png"), "wb") as f:
            f.write(thumb)
    return {"kind": "package", "root": out, "package": info}


# ------------------------------------------------------------------------- XEX unpacking

def _xex_tool_cmd(tool: str, xex: str, out_img: str):
    low = os.path.basename(tool).lower()
    if low.endswith(".py"):
        return [sys.executable, tool, "--raw-image", out_img, xex]
    if low.startswith("xextool"):
        return [tool, "-b", out_img, xex]          # xorloser's XexTool: -b dumps the basefile
    return [tool, "--raw-image", out_img, xex]     # xexunpack-compatible command line


def unpack_xex(xex: str, tool: str, cache: str, log) -> bytes:
    os.makedirs(cache, exist_ok=True)
    img = os.path.join(cache, os.path.basename(xex) + ".%s.img" % sha1_file(xex)[:12])
    if not os.path.exists(img):
        if not tool:
            raise SystemExit(
                "%s needs an XEX2 unpacker (decryption + decompression); this repository ships no keys.\n"
                "Pass --xex-tool <xexunpack.py | XexTool.exe> or set XNAPORT_XEX_TOOL (see docs/PIPELINE.md),\n"
                "or give the already carved assemblies with --assembly." % xex)
        cmd = _xex_tool_cmd(tool, xex, img)
        log("  unpacking %s with %s" % (os.path.basename(xex), os.path.basename(tool)))
        r = subprocess.run(cmd, capture_output=True, text=True)
        if r.returncode != 0 or not os.path.exists(img):
            raise SystemExit("XEX unpacker failed on %s (exit %d):\n%s%s" % (xex, r.returncode, r.stdout[-2000:], r.stderr[-2000:]))
    with open(img, "rb") as f:
        return f.read()


# ------------------------------------------------------------------------- assembly scan

def _framework_dir(dirpath, files):
    """The XBLA runtime folder (Runtime/v4.0 with mscorlib.dll.xex, MXF.*.dll.xex)."""
    low = {f.lower() for f in files}
    return "mscorlib.dll.xex" in low or "mscorlib.dll" in low or "runtimehost.xex" in low


def scan(root: str, work: str, profile: dict, xex_tool: str, extra_assemblies, log) -> dict:
    managed_dir = os.path.join(work, "managed")
    os.makedirs(managed_dir, exist_ok=True)
    found = []        # {"name", "file" (in managed/), "source", "info"}
    skipped = []
    skip_files = {f.lower() for f in profile.get("scan", {}).get("skip_files", [])}

    def add(data: bytes, source: str):
        info = clrmeta.read_assembly_bytes(data)
        if is_framework(info.name):
            skipped.append({"source": source, "assembly": info.name, "why": "framework assembly"})
            return
        ext = ".exe" if info.is_exe else ".dll"
        dst = os.path.join(managed_dir, info.name + ext)
        with open(dst, "wb") as f:
            f.write(data)
        found.append({"name": info.name, "file": dst, "source": source, "info": info})

    for p in extra_assemblies or []:
        with open(p, "rb") as f:
            add(f.read(), os.path.abspath(p))

    for dp, dn, fn in os.walk(root):
        if _framework_dir(dp, fn):
            skipped.append({"source": dp, "why": "XNA/.NET runtime folder"})
            dn[:] = []
            continue
        dn.sort()
        for f in sorted(fn):
            path = os.path.join(dp, f)
            low = f.lower()
            rel = os.path.relpath(path, root)
            if low in skip_files:
                skipped.append({"source": rel, "why": "profile"})
                continue
            is_xex = low.endswith(".xex")
            if not is_xex and low.endswith((".exe", ".dll")):
                with open(path, "rb") as fh:
                    is_xex = fh.read(4) == b"XEX2"      # 360 modules keep .dll/.exe names too (HostLoader.dll)
            if is_xex:
                if extra_assemblies:
                    continue
                img = unpack_xex(path, xex_tool, os.path.join(work, "xex"), log)
                emb = clrmeta.find_embedded_assemblies(img)
                if not emb:
                    skipped.append({"source": rel, "why": "native XEX (no managed image inside)"})
                for off, size in emb:
                    add(img[off:off + size], rel)
            elif low.endswith((".exe", ".dll")):
                with open(path, "rb") as fh:
                    data = fh.read()
                try:
                    add(data, rel)
                except (clrmeta.NotManaged, ValueError, IndexError, struct_error):
                    skipped.append({"source": rel, "why": "not a managed assembly"})

    if not found:
        raise SystemExit("no game assembly found under %s (XEX files need --xex-tool)" % root)

    by_name = {a["name"].lower(): a for a in found}
    entry_name = profile.get("entry_assembly")
    if entry_name:
        entry = by_name.get(entry_name.lower())
        if not entry:
            raise SystemExit("profile entry assembly %r not found (have: %s)" % (entry_name, ", ".join(by_name)))
    else:
        exes = [a for a in found if a["info"].is_exe and a["info"].has_entry_point]
        if not exes:
            raise SystemExit("no managed .exe with an entry point among: %s" % ", ".join(a["name"] for a in found))

        def depth(a):
            return a["source"].replace("\\", "/").count("/") if not os.path.isabs(a["source"]) else 0
        exes.sort(key=lambda a: (depth(a), -a["info"].size))
        entry = exes[0]

    # the game assemblies: the entry's references, transitively, among what was found
    order, seen, queue = [], set(), [entry]
    missing = set()
    while queue:
        a = queue.pop(0)
        if a["name"].lower() in seen:
            continue
        seen.add(a["name"].lower())
        order.append(a)
        for r in a["info"].references:
            n = r.name.lower()
            if n in by_name:
                queue.append(by_name[n])
            elif not is_framework(r.name):
                missing.add(r.name)

    xna_refs = sorted({str(r) for a in order for r in a["info"].references if r.name.lower().startswith("microsoft.xna.")})
    xna_versions = sorted({r.split()[-1] for r in xna_refs})
    game_root = root
    src = entry["source"]
    if not os.path.isabs(src):
        game_root = os.path.join(root, os.path.dirname(src))

    # Xbox Live Indie Game packages carry GameInfo.xml (XNA Game Studio's game metadata)
    gameinfo_title = None
    for d in (game_root, root):
        gi = os.path.join(d, "GameInfo.xml")
        if os.path.isfile(gi):
            import html
            import re
            with open(gi, encoding="utf-8", errors="replace") as f:
                m = re.search(r"<TitleName>(.*?)</TitleName>", f.read(), re.S)
            if m:
                gameinfo_title = html.unescape(m.group(1)).strip()
                break

    result = {
        "entry": entry["name"],
        "gameinfo_title": gameinfo_title,
        "assemblies": [{"name": a["name"], "file": a["file"], "source": a["source"], **a["info"].to_json()} for a in order],
        "unused_assemblies": [a["name"] for a in found if a["name"].lower() not in seen],
        "missing_references": sorted(missing),
        "xna_references": xna_refs,
        "xna_versions": xna_versions,
        "game_root": os.path.abspath(game_root),
        "skipped": skipped,
    }
    log("entry assembly: %s (%s), game assemblies: %s" % (entry["name"], entry["source"], ", ".join(a["name"] for a in order)))
    log("XNA references: %s" % (", ".join(xna_refs) or "none"))
    if missing:
        log("WARNING: referenced assemblies not found in the package: %s" % ", ".join(sorted(missing)))
    if any(not v.startswith("4.") for v in xna_versions):
        log("WARNING: XNA %s: the replacement XNA layer implements the XNA 4.0 API; XNA 3.x games "
            "(early Xbox Live Indie Games) need their 3.x API surface first" % ", ".join(xna_versions))
    return result
