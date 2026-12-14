"""xnaport: Xbox 360 XNA game -> native PC / PS3 program. See docs/PIPELINE.md.

    python tools/xnaport.py <package file | extracted folder> [--work DIR] [--target pc|ps3|all]
                            [--profile NAME|auto|none] [--stages a,b,...] [--install] [--run] ...
"""
from __future__ import annotations

import argparse
import fnmatch
import glob
import hashlib
import json
import os
import shutil
import subprocess
import sys
import time

from . import package, profiles

HERE = os.path.dirname(os.path.abspath(__file__))
TOOLS = os.path.dirname(HERE)
REPO = os.path.dirname(TOOLS)

STAGES = ["extract", "scan", "compile", "content", "title", "build", "package", "install", "run"]
DEFAULT_STAGES = ["extract", "scan", "compile", "content", "title", "build", "package"]
CONVERTED_EXT = (".xnb",)                       # replaced by the converter's output
XACT_EXT = (".xwb", ".xsb", ".xgs")             # XACT projects: described / converted by the audio tools

_log_file = None
_t0 = time.time()


def log(msg=""):
    line = "[%7.1fs] %s" % (time.time() - _t0, msg)
    print(line, flush=True)
    if _log_file:
        _log_file.write(line + "\n")
        _log_file.flush()


def run(cmd, cwd=None, env=None, check=True, log_to=None, shell=False):
    shown = cmd if isinstance(cmd, str) else " ".join('"%s"' % c if " " in c else c for c in cmd)
    log("$ " + (shown if len(shown) < 600 else shown[:600] + " ..."))
    out = open(log_to, "w", encoding="utf-8", errors="replace") if log_to else None
    try:
        p = subprocess.Popen(cmd, cwd=cwd, env=env, stdout=subprocess.PIPE, stderr=subprocess.STDOUT,
                             shell=shell, text=True, errors="replace")
        tail, errors = [], []
        for line in p.stdout:
            line = line.rstrip("\r\n")
            if len(errors) < 3 and is_error_line(line) and line.strip() not in errors:
                errors.append(line.strip())
            if out:
                out.write(line + "\n")
            if _log_file:
                _log_file.write("    " + line + "\n")
            tail.append(line)
            if len(tail) > 40:
                tail.pop(0)
        rc = p.wait()
    finally:
        if out:
            out.close()
    if _log_file:
        _log_file.flush()
    if check and rc != 0:
        for line in tail:
            print("    " + line)
        # name the tool: the program and its script / project, not the whole command line
        words = cmd if isinstance(cmd, list) else [shown]
        name = " ".join(os.path.basename(w) for w in words[:8] if w.lower().endswith((".py", ".sh", ".csproj", ".dll", ".exe", ".bat"))
                        or w in ("build", "pkg")) or words[0][:80]
        raise SystemExit("%s failed with exit code %d (output: %s)%s" % (name, rc, log_to or "xnaport.log",
                                                                          "".join("\n  " + e[:400] for e in errors)))
    return rc


def is_error_line(line):
    """A compiler / tool error line (MSVC, C#, gcc, make, Python) worth quoting in a stage failure."""
    low = line.lower()
    return (": error " in low or ": fatal error" in low or low.startswith(("error:", "error ", "fatal:", "traceback"))
            or "error: " in low or "*** [" in line or "unhandled exception" in low)


def wsl_path(p):
    p = os.path.abspath(p)
    return "/mnt/" + p[0].lower() + p[2:].replace("\\", "/")


# ---------------------------------------------------------------------------- file helpers

def link_or_copy(src, dst):
    """Hard link when possible (same volume, nothing copied), else copy. Skips an identical file."""
    try:
        st, dt = os.stat(src), os.stat(dst)
        if st.st_size == dt.st_size and (os.path.samestat(st, dt) or int(st.st_mtime) == int(dt.st_mtime)):
            return False
        os.remove(dst)
    except FileNotFoundError:
        pass
    os.makedirs(os.path.dirname(dst), exist_ok=True)
    try:
        os.link(src, dst)
    except OSError:
        shutil.copy2(src, dst)
    return True


def sync_tree(src, dst, exclude=lambda rel, is_dir: False):
    n = 0
    for dp, dn, fn in os.walk(src):
        rel_dir = os.path.relpath(dp, src)
        keep = []
        for d in dn:
            rel = os.path.normpath(os.path.join(rel_dir, d))
            if not exclude(rel, True):
                keep.append(d)
        dn[:] = keep
        for f in fn:
            rel = os.path.normpath(os.path.join(rel_dir, f))
            if exclude(rel, False):
                continue
            if link_or_copy(os.path.join(dp, f), os.path.join(dst, rel)):
                n += 1
    return n


def tree_stamp(root, exts=None):
    h = hashlib.sha1()
    for dp, dn, fn in os.walk(root):
        dn.sort()
        for f in sorted(fn):
            if exts and not f.lower().endswith(exts):
                continue
            p = os.path.join(dp, f)
            st = os.stat(p)
            h.update(("%s|%d|%d\n" % (os.path.relpath(p, root), st.st_size, int(st.st_mtime))).encode())
    return h.hexdigest()


def is_binary_module(path):
    """A PE image (MZ) or an Xbox 360 XEX (XEX2; 360 DLLs such as HostLoader.dll are XEX files)."""
    try:
        with open(path, "rb") as f:
            head = f.read(4)
        return head[:2] == b"MZ" or head == b"XEX2"
    except OSError:
        return False


# ---------------------------------------------------------------------------- state

class Game:
    def __init__(self, work):
        self.work = work
        self.path = os.path.join(work, "game.json")
        self.d = {}
        if os.path.exists(self.path):
            with open(self.path, encoding="utf-8") as f:
                self.d = json.load(f)

    def save(self):
        with open(self.path, "w", encoding="utf-8") as f:
            json.dump(self.d, f, indent=1)

    def need(self, key, stage):
        if key not in self.d:
            raise SystemExit("%s: run the '%s' stage first (%s has no %r)" % (stage, key, self.path, key))
        return self.d[key]


# ---------------------------------------------------------------------------- stages

def stage_extract(args, g):
    log("== extract")
    r = package.extract(args.input, args.work, log)
    g.d["input"] = os.path.abspath(args.input)
    g.d["extract"] = r
    g.save()


def stage_scan(args, g):
    log("== scan: CIL assemblies")
    ex = g.need("extract", "scan")
    prof = select_profile(args, ex.get("package"), None)
    # the unpacker of an earlier scan is reused when resuming the work folder
    xex_tool = args.xex_tool or os.environ.get("XNAPORT_XEX_TOOL") or g.d.get("xex_tool")
    if xex_tool and not os.path.exists(xex_tool):
        raise SystemExit("the XEX unpacker %s does not exist (--xex-tool / XNAPORT_XEX_TOOL)" % xex_tool)
    if xex_tool:
        g.d["xex_tool"] = os.path.abspath(xex_tool)
    r = package.scan(ex["root"], args.work, prof or {}, xex_tool, args.assembly, log)
    if prof is None and args.profile == "auto":
        prof = profiles.match(ex.get("package"), r["entry"])
    info = ex.get("package")
    if not info and r.get("gameinfo_title"):
        info = {"display_name": r["gameinfo_title"]}      # extracted XBLIG folder: GameInfo.xml
    settings = profiles.resolve(prof, info, r["entry"])
    g.d["scan"] = r
    g.d["settings"] = settings
    g.save()
    log("profile: %s; title \"%s\", program %s, PS3 %s \"%s\"" % (
        settings["profile"] or "none (defaults)", settings["title"], settings["program_name"],
        settings["ps3_title_id"], settings["ps3_title"]))


def select_profile(args, package_info, entry):
    if args.profile == "none":
        return None
    if args.profile and args.profile != "auto":
        return profiles.load(args.profile)
    return profiles.match(package_info, entry)


def managed_tools(args, g):
    """cil2c, the corlib and the XNA layer, built with their intermediate files under the work
    folder so parallel builds of the same sources do not share obj/ folders."""
    tdir = os.path.join(args.tools_dir or os.path.join(args.work, "tools"))
    art = os.path.join(tdir, "artifacts")
    run(["dotnet", "build", os.path.join(REPO, "compiler", "Cil2C", "Cil2C.csproj"), "-c", "Release",
         "-o", os.path.join(tdir, "cil2c"), "--artifacts-path", art, "--nologo", "-v", "q"])
    run(["dotnet", "build", os.path.join(REPO, "xna", "Xna", "Cil2C.Xna.csproj"), "-c", "Release",
         "-o", os.path.join(tdir, "bin"), "--artifacts-path", art, "--nologo", "-v", "q"])
    return os.path.join(tdir, "cil2c", "cil2c.dll"), os.path.join(tdir, "bin")


def cil2c_includes():
    """Headers the generated C includes for [RuntimeImport] prototypes outside runtime/:
    xna/native/cil2c-includes.txt, one file name per line (searched in the include path)."""
    out = []
    p = os.path.join(REPO, "xna", "native", "cil2c-includes.txt")
    with open(p, encoding="utf-8") as f:
        for line in f:
            line = line.split("#")[0].strip()
            if line:
                out.append(line)
    return out


def stage_compile(args, g):
    log("== compile: cil2c whole program (game + XNA layer + corlib)")
    sc = g.need("scan", "compile")
    cil2c, bindir = managed_tools(args, g)
    gen = os.path.join(args.work, "gen")
    os.makedirs(gen, exist_ok=True)
    for f in glob.glob(os.path.join(gen, "game*.[ch]")):
        os.remove(f)
    cmd = ["dotnet", cil2c, "-o", os.path.join(gen, "game"), "--split", str(args.split)]
    for h in cil2c_includes():
        cmd += ["--include", h]
    cmd += [a["file"] for a in sc["assemblies"]]
    cmd += [os.path.join(bindir, "Cil2C.Xna.dll"), os.path.join(bindir, "Cil2C.Corlib.dll")]
    run(cmd, log_to=os.path.join(args.work, "cil2c.log"))
    files = sorted(glob.glob(os.path.join(gen, "game*.c")))
    size = sum(os.path.getsize(f) for f in files)
    log("generated %d C files, %.1f MB -> %s" % (len(files), size / 1048576.0, gen))
    g.d["compile"] = {"gen": gen, "files": len(files), "bytes": size, "time": time.strftime("%Y-%m-%d %H:%M:%S")}
    g.save()


def stage_content(args, g):
    log("== content: Xbox 360 content -> target formats")
    sc = g.need("scan", "content")
    src = os.path.join(sc["game_root"], "Content")
    out = os.path.join(args.work, "content")
    os.makedirs(out, exist_ok=True)
    if not os.path.isdir(src):
        log("no Content folder in %s: nothing to convert" % sc["game_root"])
        g.d["content"] = {"dir": out, "xnb": 0}
        g.save()
        return
    stamp_file = os.path.join(out, "_xnaport_stamp.json")
    stamp = {"source": src, "xnb": tree_stamp(src, (".xnb",)), "args": args.content_args or ""}
    old = {}
    if os.path.exists(stamp_file):
        with open(stamp_file, encoding="utf-8") as f:
            old = json.load(f)
    report = os.path.join(out, "_report.json")
    if not args.force_content and old.get("xnb") == stamp["xnb"] and old.get("args") == stamp["args"] and os.path.exists(report):
        log("XNB conversion up to date (%s)" % report)
    else:
        cmd = [sys.executable, os.path.join(TOOLS, "convert_content.py"), "--game", src, "--out", out]
        if args.jobs:
            cmd += ["--jobs", str(args.jobs)]
        if args.content_args:
            cmd += args.content_args.split()
        rc = run(cmd, log_to=os.path.join(args.work, "convert_content.log"), check=False)
        if rc not in (0, 1):
            raise SystemExit("convert_content.py failed (%d)" % rc)
    with open(report, encoding="utf-8") as f:
        tot = json.load(f)["totals"]
    log("XNB: %d files, %d textures, %d fonts, %d effects, %d errors" % (
        tot["xnb"], tot["textures"], tot["fonts"], tot["effects"], tot["errors"]))
    if tot["effects"]:
        cmd = [sys.executable, os.path.join(TOOLS, "build_effects.py"), "--game", src, "--out", out]
        if "ps3" in args.targets:
            cmd += ["--cgcomp", "--distro", args.distro]
        run(cmd, log_to=os.path.join(args.work, "build_effects.log"))
    stage_content_audio(args, src, out)
    # every other file in Content (data the game opens itself) goes over unchanged
    n = sync_tree(src, out, exclude=lambda rel, is_dir: (not is_dir) and rel.lower().endswith(CONVERTED_EXT + XACT_EXT))
    log("other Content files copied: %d new or changed" % n)
    with open(stamp_file, "w", encoding="utf-8") as f:
        json.dump(stamp, f)
    g.d["content"] = {"dir": out, "totals": tot}
    g.save()


def stage_content_audio(args, src, out):
    """XACT projects and XNB SoundEffect/Song -> .cmgs/.cmsb/.cmwb/.cmsnd/.cmsong
    (tools/audio/build_audio.py, docs/AUDIO.md). Needs an FFmpeg with the xma2 decoder;
    without one the game runs silent."""
    if args.no_audio:
        log("audio conversion skipped (--no-audio)")
        return
    stamp_file = os.path.join(out, "_xnaport_audio_stamp.json")
    ffmpeg = args.ffmpeg or os.environ.get("XNAPORT_FFMPEG") or os.environ.get("FFMPEG") or "ffmpeg"
    tools = hashlib.sha1()               # the converter itself: a changed output format redoes the step
    for t in ("tools/audio/build_audio.py", "content/xact.py", "content/xma.py", "content/xma_banks.py", "content/xma_xnb.py"):
        with open(os.path.join(REPO, t), "rb") as f:
            tools.update(f.read())
    stamp = {"source": src, "files": tree_stamp(src, XACT_EXT + (".xnb",)), "ffmpeg": ffmpeg, "tools": tools.hexdigest()}
    report = os.path.join(out, "_audio_report.json")
    if os.path.exists(stamp_file) and os.path.exists(report):
        with open(stamp_file, encoding="utf-8") as f:
            if json.load(f) == stamp and not args.force_content:
                log("audio conversion up to date (%s)" % report)
                return
    cmd = [sys.executable, os.path.join(TOOLS, "audio", "build_audio.py"), "--game", src, "--out", out,
           "--ffmpeg", ffmpeg, "--cache", os.path.join(args.work, "cache", "audio")]
    if args.jobs:
        cmd += ["--jobs", str(args.jobs)]
    rc = run(cmd, log_to=os.path.join(args.work, "build_audio.log"), check=False)
    if rc == 2:
        log("WARNING: no FFmpeg with the xma2 decoder (%s): audio not converted, the game runs silent "
            "(--ffmpeg or XNAPORT_FFMPEG)" % ffmpeg)
        return
    if rc not in (0, 1):
        raise SystemExit("build_audio.py failed (%d), see %s" % (rc, os.path.join(args.work, "build_audio.log")))
    with open(report, encoding="utf-8") as f:
        rep = json.load(f)
    log("audio: %d wave banks (%d waves, %d streamed banks), %d sound banks, %d XNB audio assets%s" % (
        len(rep["wave_banks"]), sum(w["entries"] for w in rep["wave_banks"]),
        sum(1 for w in rep["wave_banks"] if w.get("streamed")), len(rep["sound_banks"]), len(rep["xnb"]),
        ", %d waves with problems" % sum(len(w["problems"]) for w in rep["wave_banks"]) if rc == 1 else ""))
    with open(stamp_file, "w", encoding="utf-8") as f:
        json.dump(stamp, f)


def title_exclude(g):
    sc = g.d["scan"]
    st = g.d["settings"]
    sources = {os.path.normcase(os.path.normpath(a["source"])) for a in sc["assemblies"] if not os.path.isabs(a["source"])}
    framework_dirs = {os.path.normcase(os.path.normpath(os.path.relpath(s["source"], g.d["extract"]["root"])))
                      for s in sc["skipped"] if s.get("why") == "XNA/.NET runtime folder"}
    root = sc["game_root"]
    pats = st.get("title_folder_exclude", [])

    def exclude(rel, is_dir):
        nrel = os.path.normcase(os.path.normpath(rel))
        if nrel == "content":
            return True
        full_rel = os.path.normcase(os.path.normpath(os.path.relpath(os.path.join(root, rel), g.d["extract"]["root"])))
        if is_dir and full_rel in framework_dirs:
            return True
        if any(fnmatch.fnmatch(rel.replace("\\", "/"), p) or fnmatch.fnmatch(os.path.basename(rel), p) for p in pats):
            return True
        if is_dir:
            return False
        low = rel.lower()
        if low.endswith(".xex") or full_rel in sources or low.endswith(".backup"):
            return True
        if low.endswith((".exe", ".dll")) and is_binary_module(os.path.join(root, rel)):
            return True                      # assemblies (compiled) and native host binaries
        return False
    return exclude


def stage_title(args, g):
    log("== title: the folder the program runs in")
    sc = g.need("scan", "title")
    content = g.need("content", "title")["dir"]
    t = os.path.join(args.work, "title")
    os.makedirs(t, exist_ok=True)
    n = sync_tree(sc["game_root"], t, exclude=title_exclude(g))
    c = os.path.join(t, "Content")
    if not os.path.exists(c):
        if os.name == "nt":
            subprocess.run(["cmd", "/c", "mklink", "/J", c, content], check=True, capture_output=True)
        else:
            os.symlink(content, c)
    log("title folder %s: %d data files new or changed, Content -> %s" % (t, n, content))
    g.d["title"] = {"dir": t}
    g.save()


# ---------------------------------------------------------------------------- native builds

def native_sources(target):
    """runtime + XNA native layer + the backend for the target. Audio (xna/native/audio) is
    compiled when present; files ending in _pc.c / _ps3.c belong to one target only."""
    other = "_ps3.c" if target == "pc" else "_pc.c"
    src = sorted(glob.glob(os.path.join(REPO, "runtime", "*.c")) + glob.glob(os.path.join(REPO, "runtime", "platform", "*.c")))
    src += sorted(glob.glob(os.path.join(REPO, "xna", "native", "*.c")))
    src += sorted(glob.glob(os.path.join(REPO, "xna", "native", "pc" if target == "pc" else "rsx", "*.c")))
    src += sorted(glob.glob(os.path.join(REPO, "xna", "native", "audio", "*.c")))
    return [s for s in src if not s.endswith(other)]


def find_vcvars():
    vswhere = os.path.join(os.environ.get("ProgramFiles(x86)", r"C:\Program Files (x86)"),
                           "Microsoft Visual Studio", "Installer", "vswhere.exe")
    if not os.path.exists(vswhere):
        raise SystemExit("vswhere.exe not found: install Visual Studio (Desktop development with C++)")
    vs = subprocess.run([vswhere, "-latest", "-products", "*", "-requires",
                         "Microsoft.VisualStudio.Component.VC.Tools.x86.x64", "-property", "installationPath"],
                        capture_output=True, text=True).stdout.strip()
    if not vs:
        raise SystemExit("MSVC (Visual Studio with the C++ tools) not found")
    return os.path.join(vs, "VC", "Auxiliary", "Build", "vcvars64.bat")


def build_pc(args, g):
    st = g.d["settings"]
    gen = g.need("compile", "build")["gen"]
    out = os.path.join(args.work, "pc")
    os.makedirs(out, exist_ok=True)
    exe = os.path.join(out, st["program_name"] + ".exe")
    opt = ["/Od", "/Zi"] if args.debug_c else ["/O2"]
    inc = [os.path.join(REPO, "runtime"), os.path.join(REPO, "xna", "native"), os.path.join(REPO, "xna", "native", "rsx"),
           os.path.join(REPO, "xna", "native", "audio"), gen]
    src = sorted(glob.glob(os.path.join(gen, "game*.c"))) + native_sources("pc")
    # /bigobj: the generated files have more sections than the default COFF limit.
    # /fp:precise /fp:contract- : no FMA contraction, float results as in .NET.
    rsp = ["/nologo", "/MP", *opt, "/bigobj", "/W1", "/std:c11", "/fp:precise", "/D_CRT_SECURE_NO_WARNINGS", "/F8388608"]
    rsp += ['/I"%s"' % i for i in inc if os.path.isdir(i)]
    rsp += ['/Fo"%s\\\\"' % out, '/Fd"%s\\\\"' % out, '/Fe"%s"' % exe]
    rsp += ['"%s"' % s for s in src]
    rsp += ["/link", "/STACK:8388608", "opengl32.lib", "user32.lib", "gdi32.lib", "winmm.lib"]
    rsp_path = os.path.join(out, "cl.rsp")
    with open(rsp_path, "w", encoding="utf-8") as f:
        f.write("\n".join(rsp) + "\n")
    vcvars = find_vcvars()
    t = time.time()
    run('call "%s" >nul && cl @"%s"' % (vcvars, rsp_path), shell=True, log_to=os.path.join(out, "build.log"))
    log("built %s (%.0f s, %d C files)" % (exe, time.time() - t, len(src)))
    g.d.setdefault("build", {})["pc"] = {"exe": exe}
    g.save()


def build_ps3(args, g):
    st = g.d["settings"]
    gen = g.need("compile", "build")["gen"]
    out = os.path.join(args.work, "ps3")
    os.makedirs(out, exist_ok=True)
    key = hashlib.sha1(os.path.abspath(args.work).lower().encode()).hexdigest()[:8]
    bdir = "/root/xnaport-build/%s-%s" % (st["program_name"], key)
    t = time.time()
    run(["wsl", "-d", args.distro, "-u", "root", "--", "bash", wsl_path(os.path.join(REPO, "ps3", "build_game.sh")),
         "--gen", wsl_path(gen), "--out", wsl_path(out), "--opt", args.ps3_opt,
         "--name", st["program_name"], "--title", st["ps3_title"], "--appid", st["ps3_title_id"],
         "--build-dir", bdir], log_to=os.path.join(out, "build.log"))
    log("built %s\\EBOOT.BIN (%.0f s)" % (out, time.time() - t))
    g.d.setdefault("build", {})["ps3"] = {"dir": out, "eboot": os.path.join(out, "EBOOT.BIN"),
                                          "sfo": os.path.join(out, "PARAM.SFO")}
    g.save()


def stage_build(args, g):
    for tgt in args.targets:
        log("== build: %s" % tgt)
        (build_pc if tgt == "pc" else build_ps3)(args, g)


# ---------------------------------------------------------------------------- packaging

def make_icon(g, dst):
    """ICON0.PNG (320x176): the package thumbnail centred on black, or PSL1GHT's default icon."""
    thumb = os.path.join(g.work, "thumbnail.png")
    try:
        from PIL import Image
        if os.path.exists(thumb):
            im = Image.open(thumb).convert("RGBA")
            scale = min(176 / im.height, 320 / im.width)
            im = im.resize((max(1, int(im.width * scale)), max(1, int(im.height * scale))), Image.LANCZOS)
            canvas = Image.new("RGBA", (320, 176), (0, 0, 0, 255))
            canvas.paste(im, ((320 - im.width) // 2, (176 - im.height) // 2), im)
            canvas.save(dst)
            return "package thumbnail"
    except ImportError:
        pass
    return None


def stage_package(args, g):
    st = g.d["settings"]
    title = g.need("title", "package")["dir"]
    content = g.d["content"]["dir"]
    for tgt in args.targets:
        if tgt == "pc":
            log("== package: pc")
            b = g.need("build", "package").get("pc") or {}
            if not b:
                raise SystemExit("package pc: build the PC target first")
            d = os.path.join(args.work, "dist", "pc", st["program_name"])
            n = sync_tree(title, d, exclude=lambda rel, is_dir: rel.lower() in ("content", "shots", "save", "xna_log.txt", "xna_autotest.txt"))
            n += sync_tree(content, os.path.join(d, "Content"), exclude=lambda rel, is_dir: rel.startswith("_"))
            shutil.copy2(b["exe"], os.path.join(d, os.path.basename(b["exe"])))
            log("PC folder %s (%d files new or changed): run %s from there" % (d, n, os.path.basename(b["exe"])))
            g.d.setdefault("package", {})["pc"] = {"dir": d}
        else:
            log("== package: ps3")
            b = (g.need("build", "package").get("ps3")) or {}
            if not b:
                raise SystemExit("package ps3: build the PS3 target first")
            root = os.path.join(args.work, "ps3", "pkg", st["ps3_title_id"])
            usr = os.path.join(root, "USRDIR")
            os.makedirs(usr, exist_ok=True)
            shutil.copy2(b["sfo"], os.path.join(root, "PARAM.SFO"))
            shutil.copy2(b["eboot"], os.path.join(usr, "EBOOT.BIN"))
            icon = os.path.join(root, "ICON0.PNG")
            how = make_icon(g, icon)
            if not how:
                how = "PSL1GHT default"
                run(["wsl", "-d", args.distro, "-u", "root", "--", "cp", "/usr/local/ps3dev/bin/ICON0.PNG", wsl_path(icon)])
            n = sync_tree(title, usr, exclude=lambda rel, is_dir: rel.lower() in ("content", "shots", "save", "xna_log.txt", "xna_autotest.txt"))
            n += sync_tree(content, os.path.join(usr, "Content"), exclude=lambda rel, is_dir: os.path.basename(rel).startswith("_"))
            size = sum(os.path.getsize(os.path.join(dp, f)) for dp, _dn, fn in os.walk(root) for f in fn)
            log("game folder %s: %.1f MB, %d files new or changed, icon: %s" % (root, size / 1048576.0, n, how))
            pkgs = {}
            if not args.no_pkg:
                pkg = os.path.join(args.work, "ps3", "%s.pkg" % st["content_id"])
                t = time.time()
                # no shell variables in the command: wsl.exe expands them with the Windows PATH
                ps3bin = "/usr/local/ps3dev/bin/"
                gn = pkg[:-4] + ".gnpdrm.pkg"
                run(["wsl", "-d", args.distro, "-u", "root", "--", "bash", "-c",
                     "%spkg --contentid %s '%s/' '%s' && cp -f '%s' '%s' && %spackage_finalize '%s'" % (
                         ps3bin, st["content_id"], wsl_path(root), wsl_path(pkg), wsl_path(pkg),
                         wsl_path(gn), ps3bin, wsl_path(gn))],
                    log_to=os.path.join(args.work, "ps3", "pkg.log"))
                pkgs = {"pkg": pkg, "gnpdrm_pkg": pkg[:-4] + ".gnpdrm.pkg"}
                log("%s (%.1f MB, %.0f s) and %s" % (pkg, os.path.getsize(pkg) / 1048576.0, time.time() - t,
                                                       os.path.basename(pkgs["gnpdrm_pkg"])))
            g.d.setdefault("package", {})["ps3"] = {"dir": root, **pkgs}
        g.save()


def rpcs3_dir(args):
    return args.rpcs3 or os.environ.get("XNAPORT_RPCS3") or os.path.join(os.path.expanduser("~"), "Desktop", "rpcs3")


def stage_install(args, g):
    st = g.d["settings"]
    if "ps3" not in args.targets:
        return
    log("== install: RPCS3 dev_hdd0")
    src = g.need("package", "install")["ps3"]["dir"]
    dst = os.path.join(rpcs3_dir(args), "dev_hdd0", "game", st["ps3_title_id"])
    own = {"param.sfo", "icon0.png", os.path.join("usrdir", "eboot.bin")}
    n = sync_tree(src, dst, exclude=lambda rel, is_dir: rel.lower() in own)
    for f in ("PARAM.SFO", "ICON0.PNG", os.path.join("USRDIR", "EBOOT.BIN")):
        d = os.path.join(dst, f)                 # copies, not hard links: RPCS3 may lock these
        if os.path.exists(d):
            os.remove(d)
        shutil.copy2(os.path.join(src, f), d)
    log("installed %s (%d files new or changed)" % (dst, n))
    g.d["install"] = {"ps3": dst}
    g.save()


# ---------------------------------------------------------------------------- running

def automation_text(args, g):
    st = g.d["settings"]
    a = {}
    if args.autotest:
        if os.path.isfile(args.autotest):
            with open(args.autotest, encoding="utf-8") as f:
                return f.read(), os.path.basename(args.autotest)
        if args.autotest not in st["automation"]:
            raise SystemExit("no automation preset %r in the profile (have: %s)" % (args.autotest, ", ".join(st["automation"]) or "none"))
        a = dict(st["automation"][args.autotest])
    if args.shots:
        a["shots"] = [int(x) for x in args.shots.split(",")]
    if args.exit_frame is not None:
        a["exit"] = args.exit_frame
    if args.pad_input:
        a["input"] = args.pad_input
    if args.log_every:
        a["log_every"] = args.log_every
    if args.vram_limit:
        a["vram_limit"] = args.vram_limit
    lines = []
    for k in ("vram_limit", "log_every", "shots", "exit", "input"):
        if k in a:
            v = a[k]
            lines.append("%s=%s" % (k, ",".join(map(str, v)) if isinstance(v, list) else v))
    return "\n".join(lines) + "\n", args.autotest or "custom"


def collect_shots(shots_dir, dst):
    os.makedirs(dst, exist_ok=True)
    out = []
    for f in sorted(glob.glob(os.path.join(shots_dir, "shot_*.bmp"))):
        target = os.path.join(dst, os.path.basename(f)[:-4] + ".png")
        try:
            from PIL import Image
            Image.open(f).save(target)
        except ImportError:
            target = os.path.join(dst, os.path.basename(f))
            shutil.copy2(f, target)
        out.append(target)
    return out


def blank_shots(shots):
    """Screenshots with at most 16 colours (a cleared screen: nothing drawn, or drawing failed)."""
    try:
        from PIL import Image
    except ImportError:
        return []
    bad = []
    for s in shots:
        try:
            if Image.open(s).convert("RGB").getcolors(16) is not None:
                bad.append(os.path.basename(s))
        except OSError:
            pass
    return bad


def run_warnings(logtext, shots):
    """Things a run can pass with that still mean something is wrong."""
    w = []
    for key in ("shader compile failed", "-> failed", "Unhandled exception", "texture upload failed"):
        n = logtext.count(key)
        if n:
            first = next(line for line in logtext.splitlines() if key in line)
            w.append("%d x '%s' (first: %s)" % (n, key, first.strip()[:160]))
    b = blank_shots(shots)
    if b:
        w.append("blank screenshots (<= 16 colours): %s" % ", ".join(b))
    for x in w:
        log("  WARNING: " + x)
    return w


def check_expect(args, g, logtext):
    st = g.d["settings"]
    exp = st["expect"].get(args.autotest or "", []) if args.autotest else []
    if args.expect:
        exp = exp + args.expect
    ok = True
    for line in exp:
        hit = line in logtext
        ok &= hit
        log("  expect %-60s %s" % (repr(line), "found" if hit else "MISSING"))
    return ok


def run_pc(args, g, text, name):
    st = g.d["settings"]
    exe = g.need("build", "run")["pc"]["exe"]
    title = g.d["title"]["dir"]
    for f in glob.glob(os.path.join(title, "shots", "*.bmp")):
        os.remove(f)
    with open(os.path.join(title, "xna_autotest.txt"), "w", encoding="utf-8", newline="\n") as f:
        f.write(text)
    rd = os.path.join(args.work, "runs", "pc-%s-%s" % (name, time.strftime("%Y%m%d-%H%M%S")))
    os.makedirs(rd, exist_ok=True)
    env = dict(os.environ, CIL2C_ROOT=title)
    lp = os.path.join(rd, "run.log")
    log("== run: pc (%s), log %s" % (name, lp))
    t = time.time()
    try:
        with open(lp, "w", encoding="utf-8", errors="replace") as out:
            p = subprocess.run([exe], cwd=title, env=env, stdout=out, stderr=subprocess.STDOUT, timeout=args.timeout)
        rc = p.returncode
        if rc < 0 or rc > 0xFFFF:
            rc = "0x%08X" % (rc & 0xFFFFFFFF)        # a Windows exception / NTSTATUS code
    except subprocess.TimeoutExpired:
        rc = "timeout"
    os.remove(os.path.join(title, "xna_autotest.txt"))
    with open(lp, encoding="utf-8", errors="replace") as f:
        text_log = f.read()
    shots = collect_shots(os.path.join(title, "shots"), rd)
    log("exit %s after %.0f s, %d screenshots -> %s" % (rc, time.time() - t, len(shots), rd))
    ok = check_expect(args, g, text_log) and rc == 0
    warn = run_warnings(text_log, shots)
    g.d.setdefault("runs", []).append({"target": "pc", "name": name, "dir": rd, "exit": rc, "ok": ok, "warnings": warn})
    g.save()
    return ok


def rpcs3_running():
    if os.name != "nt":
        return []
    r = subprocess.run(["tasklist", "/FI", "IMAGENAME eq rpcs3.exe", "/FO", "CSV", "/NH"], capture_output=True, text=True)
    return [line.split('","')[1] for line in r.stdout.splitlines() if line.lower().startswith('"rpcs3.exe"')]


RPCS3_FATAL = ("Thread terminated due to fatal error", "Emulation has been frozen", "Segfault", "Unhandled exception")


def scan_rpcs3_log(path, pos, since):
    """Reads RPCS3.log from pos (once this run's RPCS3 has rewritten it) for a fatal error line.
    Returns (line or None, new position)."""
    try:
        st = os.stat(path)
        if st.st_mtime < since:
            return None, 0                       # still the previous run's log
        if st.st_size < pos:
            pos = 0
        with open(path, "rb") as f:
            f.seek(pos)
            data = f.read()
    except OSError:
        return None, pos
    cut = data.rfind(b"\n") + 1                  # only whole lines
    for line in data[:cut].decode("utf-8", "replace").splitlines():
        if any(k in line for k in RPCS3_FATAL):
            return line.strip().lstrip("�")[:300], pos + cut
    return None, pos + cut


def run_ps3(args, g, text, name):
    st = g.d["settings"]
    game = g.need("install", "run")["ps3"]
    usr = os.path.join(game, "USRDIR")
    rp = rpcs3_dir(args)
    waited = 0
    while rpcs3_running():
        if waited >= args.rpcs3_wait:
            raise SystemExit("RPCS3 is already running (pid %s); another test may be using it" % ", ".join(rpcs3_running()))
        if waited == 0:
            log("RPCS3 is running (pid %s): waiting up to %d s" % (", ".join(rpcs3_running()), args.rpcs3_wait))
        time.sleep(15)
        waited += 15
    for f in glob.glob(os.path.join(usr, "shots", "*.bmp")) + [os.path.join(usr, "xna_log.txt")]:
        if os.path.exists(f):
            os.remove(f)
    with open(os.path.join(usr, "xna_autotest.txt"), "w", encoding="utf-8", newline="\n") as f:
        f.write(text)
    cfg = args.rpcs3_config or os.path.join(REPO, "ps3", "rpcs3-game.yml")
    rd = os.path.join(args.work, "runs", "ps3-%s-%s" % (name, time.strftime("%Y%m%d-%H%M%S")))
    os.makedirs(rd, exist_ok=True)
    log("== run: ps3 in RPCS3 (%s, config %s)" % (name, os.path.basename(cfg)))
    t = time.time()
    p = subprocess.Popen([os.path.join(rp, "rpcs3.exe"), "--no-gui", "--config", cfg, os.path.join(usr, "EBOOT.BIN")], cwd=rp)
    log("RPCS3 pid %d" % p.pid)
    game_log = os.path.join(usr, "xna_log.txt")
    # The game's log is not read while RPCS3 runs: the runtime opens it for every write, and
    # when another process has it open at that moment RPCS3's sys_fs_open fails with a host
    # sharing violation, which it treats as a fatal error (seen in a long run). RPCS3 exits
    # by itself when the program returns. RPCS3's own log is safe to read (the guest never
    # opens it): a fatal error there stops the run instead of waiting for the timeout.
    rc = None
    rlog, rlog_pos, fatal_at, fatal = os.path.join(rp, "log", "RPCS3.log"), 0, None, None
    while True:
        rc = p.poll()
        if rc is not None:
            break
        el = time.time() - t
        if fatal is None:
            fatal, rlog_pos = scan_rpcs3_log(rlog, rlog_pos, t)
            if fatal:
                fatal_at = time.time()
                log("RPCS3 reports a fatal error: %s" % fatal)
        if fatal_at and time.time() - fatal_at > 15:
            log("closing RPCS3 (pid %d) after the fatal error" % p.pid)
            p.kill()
            rc = "fatal"
            break
        if el > args.timeout:
            log("timeout after %d s: closing RPCS3 (pid %d)" % (args.timeout, p.pid))
            p.kill()
            rc = "timeout"
            break
        time.sleep(5)
    # copy RPCS3's logs at once: another RPCS3 started after this one truncates them
    for f, dst in ((os.path.join(rp, "log", "TTY.log"), "TTY.log"), (os.path.join(rp, "log", "RPCS3.log"), "RPCS3.log"),
                   (game_log, "xna_log.txt")):
        for _ in range(5):
            try:
                if os.path.exists(f):
                    shutil.copy2(f, os.path.join(rd, dst))
                break
            except OSError:
                time.sleep(1)
    os.remove(os.path.join(usr, "xna_autotest.txt"))
    shots = collect_shots(os.path.join(usr, "shots"), rd)
    text_log = tty = ""
    if os.path.exists(os.path.join(rd, "xna_log.txt")):
        with open(os.path.join(rd, "xna_log.txt"), encoding="utf-8", errors="replace") as f:
            text_log = f.read()
    if os.path.exists(os.path.join(rd, "TTY.log")):
        with open(os.path.join(rd, "TTY.log"), encoding="utf-8", errors="replace") as f:
            tty = f.read()
    log("RPCS3 %s after %.0f s, %d screenshots -> %s" % (rc, time.time() - t, len(shots), rd))
    # finished: the runtime's end marker on the TTY, or the game loop's exit line in the run log
    # and RPCS3 closing by itself with exit code 0 (the TTY log is written late)
    finished = "cil2c: exit code 0" in tty or (rc == 0 and "xna: Game.Run: exit after" in text_log)
    log("  program end: %s" % ("cil2c: exit code 0 (TTY)" if "cil2c: exit code 0" in tty else
                               "game loop left, RPCS3 exit code 0" if finished else "NOT SEEN"))
    ok = check_expect(args, g, text_log + tty) and finished
    run_rec = {"target": "ps3", "name": name, "dir": rd, "exit": rc, "ok": ok, "warnings": run_warnings(text_log, shots)}
    if fatal:
        run_rec["fatal"] = fatal
    g.d.setdefault("runs", []).append(run_rec)
    g.save()
    return ok


def stage_run(args, g):
    text, name = automation_text(args, g)
    log("automation (%s):\n    %s" % (name, text.strip().replace("\n", "\n    ")))
    bad = []
    for tgt in args.targets:
        ok = (run_pc if tgt == "pc" else run_ps3)(args, g, text, name)
        log("run %s: %s" % (tgt, "PASS" if ok else "FAIL"))
        if not ok:
            r = g.d["runs"][-1]
            bad.append("run %s/%s FAIL (exit %s%s; logs in %s)" % (tgt, name, r["exit"], ", " + r["fatal"] if r.get("fatal") else "", r["dir"]))
    if bad:
        raise SystemExit("; ".join(bad))


# ---------------------------------------------------------------------------- main

def main(argv=None):
    global _log_file
    ap = argparse.ArgumentParser(prog="xnaport", description=__doc__, formatter_class=argparse.RawDescriptionHelpFormatter)
    ap.add_argument("input", nargs="?", help="Xbox 360 package (STFS LIVE/PIRS/CON) or an extracted folder")
    ap.add_argument("--work", help="work folder (outside the repository; default ..\\xnaport-work\\<input name>)")
    ap.add_argument("--target", default="pc", choices=["pc", "ps3", "all"])
    ap.add_argument("--profile", default="auto", help="profile name or JSON path, 'auto' (match by title ID / entry assembly) or 'none'")
    ap.add_argument("--stages", help="comma-separated subset of: " + ",".join(STAGES) + " (default: " + ",".join(DEFAULT_STAGES) + ")")
    ap.add_argument("--from", dest="from_stage", choices=STAGES, help="start at this stage (with the default list)")
    ap.add_argument("--install", action="store_true", help="also install the PS3 build into RPCS3's dev_hdd0")
    ap.add_argument("--run", action="store_true", help="also run the result (PC program / RPCS3)")
    ap.add_argument("--xex-tool", help="XEX2 unpacker: xexunpack.py-compatible (--raw-image OUT IN) or XexTool.exe (env XNAPORT_XEX_TOOL)")
    ap.add_argument("--assembly", action="append", help="use this already carved CIL assembly instead of unpacking XEX files (repeatable)")
    ap.add_argument("--tools-dir", help="where cil2c / corlib / XNA layer are built (default <work>\\tools)")
    ap.add_argument("--split", type=int, default=24, help="number of generated C files for the method bodies")
    ap.add_argument("--jobs", type=int, default=0, help="content converter processes")
    ap.add_argument("--content-args", help="extra arguments for tools/convert_content.py")
    ap.add_argument("--force-content", action="store_true", help="convert the XNB files even if up to date")
    ap.add_argument("--ffmpeg", help="FFmpeg with the xma2 decoder for the audio conversion (env XNAPORT_FFMPEG, FFMPEG, then PATH)")
    ap.add_argument("--no-audio", action="store_true", help="content: skip the audio conversion")
    ap.add_argument("--debug-c", action="store_true", help="PC: /Od /Zi instead of /O2")
    ap.add_argument("--ps3-opt", default="-O1", help="ppu-gcc optimisation of the generated game code")
    ap.add_argument("--distro", default="Arch", help="WSL distro with the PS3 toolchain in /usr/local/ps3dev")
    ap.add_argument("--no-pkg", action="store_true", help="PS3: make the game folder but no .pkg")
    ap.add_argument("--rpcs3", help="RPCS3 folder (default %%USERPROFILE%%\\Desktop\\rpcs3, env XNAPORT_RPCS3)")
    ap.add_argument("--rpcs3-config", help="RPCS3 config override for the run (default ps3/rpcs3-game.yml)")
    ap.add_argument("--rpcs3-wait", type=int, default=900, help="seconds to wait for another RPCS3 to close")
    ap.add_argument("--autotest", help="automation preset from the profile (e.g. boot, long) or an xna_autotest.txt file")
    ap.add_argument("--shots", help="frames to save as screenshots, e.g. 600,1200")
    ap.add_argument("--exit-frame", type=int, help="leave the game loop after this frame")
    ap.add_argument("--input", dest="pad_input", help="scripted pad 1 input, e.g. 600-605:START;900-910:A")
    ap.add_argument("--log-every", type=int, help="frame-rate / memory log line every N frames")
    ap.add_argument("--vram-limit", type=int, help="cap RSX local memory for textures (MB): tests the main-memory fallback")
    ap.add_argument("--expect", action="append", help="log line the run must print (repeatable)")
    ap.add_argument("--timeout", type=int, default=3600, help="seconds a run may take")
    ap.add_argument("--list-profiles", action="store_true")
    ap.add_argument("--status", action="store_true", help="print the state of every stage of the work folder and exit")
    args = ap.parse_args(argv)

    if args.list_profiles:
        for p in profiles.list_profiles():
            prof = profiles.load(p)
            print("%-20s %s" % (prof.get("name"), prof.get("description", "")))
        return 0
    if not args.input and not args.work:
        ap.error("give a package / folder, or --work of an earlier run")
    if not args.work:
        base = os.path.splitext(os.path.basename(os.path.normpath(args.input)))[0]
        args.work = os.path.join(os.path.dirname(REPO), "xnaport-work", profiles.slug(base))
    args.work = os.path.abspath(args.work)
    if os.path.commonpath([args.work, REPO]) == REPO:
        raise SystemExit("the work folder holds game data and code derived from it: put it outside the repository")
    if args.status:
        if not os.path.exists(os.path.join(args.work, "game.json")):
            raise SystemExit("no game.json in %s: nothing has run there" % args.work)
        print_summary(Game(args.work))
        return 0
    os.makedirs(args.work, exist_ok=True)
    args.targets = ["pc", "ps3"] if args.target == "all" else [args.target]

    if args.stages:
        stages = [s.strip() for s in args.stages.split(",") if s.strip()]
        bad = [s for s in stages if s not in STAGES]
        if bad:
            ap.error("unknown stage(s): " + ", ".join(bad))
    else:
        stages = list(DEFAULT_STAGES)
        if args.install or args.run:
            stages.append("install")
        if args.run:
            stages.append("run")
        if args.from_stage:
            stages = stages[stages.index(args.from_stage):] if args.from_stage in stages else [args.from_stage]
    if "install" in stages and "ps3" not in args.targets:
        stages.remove("install")

    _log_file = open(os.path.join(args.work, "xnaport.log"), "a", encoding="utf-8")
    log("xnaport %s" % " ".join(argv if argv is not None else sys.argv[1:]))
    log("work %s, target %s, stages %s" % (args.work, args.target, ",".join(stages)))
    g = Game(args.work)
    if args.input is None:
        args.input = g.d.get("input")          # resuming a work folder: the input it was made from
    if "extract" in stages and not args.input:
        ap.error("the extract stage needs the input package or folder")
    fns = {"extract": stage_extract, "scan": stage_scan, "compile": stage_compile, "content": stage_content,
           "title": stage_title, "build": stage_build, "package": stage_package, "install": stage_install,
           "run": stage_run}
    failed, ran = None, []
    for s in [s for s in STAGES if s in stages]:
        per_target = s in TARGET_STAGES
        for tgt in (args.targets if per_target else [None]):
            if s == "install" and tgt != "ps3":
                continue                                  # only the PS3 build is installed (in RPCS3)
            key = "%s:%s" % (s, tgt) if tgt else s
            ran.append(key)
            a = argparse.Namespace(**vars(args))
            if tgt:
                a.targets = [tgt]
            t = time.time()
            rec = {"status": "running", "started": time.strftime("%Y-%m-%d %H:%M:%S")}
            g.d.setdefault("stages", {})[key] = rec
            g.save()
            err = None
            try:
                fns[s](a, g)
            except SystemExit as e:
                err = e.code if isinstance(e.code, str) else ("failed (exit code %s)" % e.code if e.code else None)
            except KeyboardInterrupt:
                err = "interrupted"
            except Exception as e:                        # a bug in the porter: keep the traceback
                import traceback
                err = "%s: %s (porter error, traceback in xnaport.log)" % (type(e).__name__, e)
                if _log_file:
                    _log_file.write(traceback.format_exc())
            rec.update({"status": "failed" if err else "ok", "seconds": round(time.time() - t, 1)})
            if err:
                rec["error"] = err
            g.d["stages"][key] = rec
            g.save()
            if err:
                log("stage %s FAILED: %s" % (key, err))
                failed = failed or (s, tgt)
                if s != "run":                            # later stages need this one; other runs can go on
                    break
        if failed:
            break
    print_summary(g, ran)
    if failed:
        s, tgt = failed
        rest = [x for x in stages if STAGES.index(x) >= STAGES.index(s)]
        log("resume after fixing it with:\n    python tools\\xnaport.py --work \"%s\" --target %s --stages %s%s" % (
            args.work, tgt or args.target, ",".join(rest), resume_options(args)))
        return 1
    log("done")
    return 0


TARGET_STAGES = ("build", "package", "install", "run")


def resume_options(args):
    out = []
    for opt, v in (("--autotest", args.autotest), ("--profile", None if args.profile == "auto" else args.profile),
                   ("--xex-tool", args.xex_tool), ("--exit-frame", args.exit_frame), ("--shots", args.shots)):
        if v is not None:
            out.append('%s "%s"' % (opt, v) if " " in str(v) else "%s %s" % (opt, v))
    return (" " + " ".join(out)) if out else ""


def print_summary(g, ran=None):
    """The state of every stage recorded in game.json (this and earlier invocations)."""
    recs = g.d.get("stages", {})
    log("stages (%s; * = this invocation):" % g.path)
    for s in STAGES:
        keys = sorted(k for k in recs if k == s or k.startswith(s + ":"))
        if not keys and s in g.d and s != "run":
            log("    %-12s done    (recorded in game.json before stage records)" % s)
        for k in keys:
            r = recs[k]
            line = "  %s %-12s %-7s %-19s %7s" % ("*" if ran and k in ran else " ", k, r.get("status", "?"),
                                                   r.get("started", ""), ("%.0f s" % r["seconds"]) if "seconds" in r else "")
            if r.get("error"):
                line += "  " + r["error"].splitlines()[0][:200]
            log(line)
    last = {}
    for r in g.d.get("runs", []):
        last[(r["target"], r["name"])] = r
    for (tgt, name), r in sorted(last.items()):
        log("    last run %s/%s: %s, exit %s, %s%s" % (tgt, name, "PASS" if r.get("ok") else "FAIL", r.get("exit"),
                                                  r.get("dir"), ("  (" + r["fatal"] + ")") if r.get("fatal") else ""))
        for w in r.get("warnings", []):
            log("      warning: " + w)
