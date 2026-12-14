#!/usr/bin/env python3
"""
Numeric tests of the XNA layer (xna/Xna) against FNA as the oracle.

For every tests/xna/programs/*.cs:

  1. compile it with the .NET SDK's C# compiler against the net9.0 reference pack and FNA.dll
     (FNA, https://github.com/FNA-XNA/FNA, MS-PL: a reimplementation of XNA 4.0)
  2. run it on .NET 9 with FNA -> expected output
  3. cil2c: the same program.dll + Cil2C.Xna.dll + Cil2C.Corlib.dll -> C (type references bind
     by name, so the program's Microsoft.Xna.Framework types become xna/Xna's)
  4. MSVC -> program.exe, run it -> actual output
  5. compare line by line. Lines are "name|values"; floats are printed as IEEE-754 bit patterns.
     Each value is exact, close (at most --ulps units in the last place apart), approximate
     (within --rel of the line's largest magnitude, at least 1: FNA and XNA 4.0 evaluate many
     formulas in a different order, which moves results by a few ulps of the inputs) or
     different. Only different values fail.

Known differences between FNA and XNA 4.0, where xna/Xna follows XNA, are listed in KNOWN with
the reason; they are reported but do not fail the run.

Usage:
  python tests/xna/run_tests.py [-k substring] [--work DIR] [--fna PATH\\FNA.dll] [--ulps N]

FNA is fetched (pinned commit, with its submodules) and built into <work>\\fna when --fna is not
given. Needs the .NET 9 SDK, Visual Studio 2022 (C++ workload), git and Python 3.8+.
"""
import argparse
import collections
import importlib.util
import json
import os
import pathlib
import shutil
import struct
import subprocess
import sys

HERE = pathlib.Path(__file__).resolve().parent
REPO = HERE.parents[1]
PROGRAMS = HERE / "programs"
XNA_PROJ = REPO / "xna" / "Xna" / "Cil2C.Xna.csproj"
FNA_URL = "https://github.com/FNA-XNA/FNA.git"
FNA_COMMIT = "ee5f78df57d5f76fe48991ad99bff92b9eac2c91"

# reuse the cil2c test runner's SDK / MSVC / runtime helpers
_spec = importlib.util.spec_from_file_location("cil2c_tests", REPO / "tests" / "cil2c" / "run_tests.py")
c2 = importlib.util.module_from_spec(_spec)
_spec.loader.exec_module(c2)

# name prefix -> why xna/Xna and FNA differ (xna/Xna follows XNA 4.0)
KNOWN = {
    "Color.Lerp": "XNA 4.0 interpolates the packed bytes in 16.16 fixed point; FNA lerps floats and truncates",
    "Matrix.ToString": "XNA 4.0 wraps the four rows in '{ ... }'; FNA does not",
    "Sphere.FromPoints": "XNA 4.0 grows the sphere from the extreme points along the axes (Ritter); FNA's algorithm differs",
    "Frustum.Intersects.ray": "FNA returns null whenever the ray starts outside the frustum; XNA 4.0 clips the ray against the six planes",
    "Touch.readonly": "XNA 4.0's TouchCollection is read-only (Add throws NotSupportedException); FNA's can be modified",
}


def run(cmd, **kw):
    return c2.run(cmd, **kw)


def build_fna(work):
    src = work / "fna-src"
    out = work / "fna-bin"
    dll = out / "FNA.dll"
    if dll.is_file():
        return dll
    if not (src / ".git").is_dir():
        rc, o, e = run(["git", "clone", "--filter=blob:none", "--no-checkout", FNA_URL, str(src)], timeout=900)
        if rc != 0:
            sys.exit("git clone FNA failed:\n" + o + e)
    for cmd in (["git", "-C", str(src), "fetch", "--depth", "1", "origin", FNA_COMMIT],
                ["git", "-C", str(src), "-c", "advice.detachedHead=false", "checkout", FNA_COMMIT],
                ["git", "-C", str(src), "submodule", "update", "--init", "--depth", "1"]):
        rc, o, e = run(cmd, timeout=900)
        if rc != 0:
            sys.exit(" ".join(cmd) + " failed:\n" + o + e)
    rc, o, e = run(["dotnet", "build", str(src / "FNA.Core.csproj"), "-c", "Release", "-o", str(out), "-nologo", "-v", "q"], timeout=900)
    if rc != 0 or not dll.is_file():
        sys.exit("FNA build failed:\n" + o + e)
    return dll


def build_xna(work):
    out = work / "xna-bin"
    rc, o, e = run(["dotnet", "build", str(XNA_PROJ), "-c", "Release", "-o", str(out), "-nologo", "-v", "q"])
    if rc != 0:
        sys.exit("xna/Xna build failed:\n" + o + e)
    return out / "Cil2C.Xna.dll", out / "Cil2C.Corlib.dll"


def f32(hexbits):
    return struct.unpack("<f", struct.pack("<I", int(hexbits, 16)))[0]


def ulp_distance(a, b):
    def key(h):
        v = int(h, 16)
        return v if v < 0x80000000 else 0x80000000 - v   # monotonic integer order of floats
    return abs(key(a) - key(b))


def compare(expected, actual, ulps, rel):
    """Per line name: counts of exact / close / approximate / different values; and the first examples."""
    stats = collections.OrderedDict()
    examples = collections.defaultdict(list)
    el, al = expected.splitlines(), actual.splitlines()
    if len(el) != len(al):
        return None, f"line count differs: oracle {len(el)}, cil2c {len(al)}"
    for i, (e, a) in enumerate(zip(el, al)):
        en, _, ev = e.partition("|")
        an, _, av = a.partition("|")
        if en != an:
            return None, f"line {i + 1}: oracle '{e}' vs cil2c '{a}' (test sequence diverged)"
        s = stats.setdefault(en, [0, 0, 0, 0])
        if ev == av:
            s[0] += 1
            continue
        et, at = ev.split(" "), av.split(" ")
        hexy = len(et) == len(at) and all(len(x) == 8 and all(c in "0123456789ABCDEF" for c in x) for x in et + at)
        if hexy and all(ulp_distance(x, y) <= ulps for x, y in zip(et, at)):
            s[1] += 1
            continue
        if hexy:
            fe, fa = [f32(x) for x in et], [f32(x) for x in at]
            finite = all(v == v and abs(v) != float("inf") for v in fe + fa)
            scale = max([1.0] + [abs(v) for v in fe + fa]) if finite else 0.0
            if finite and all(abs(x - y) <= rel * scale for x, y in zip(fe, fa)):
                s[3] += 1
                continue
        s[2] += 1
        if len(examples[en]) < 3:
            if hexy:
                examples[en].append("oracle " + " ".join(repr(f32(x)) for x in et) + " | cil2c " + " ".join(repr(f32(x)) for x in at))
            else:
                examples[en].append(f"oracle '{ev}' | cil2c '{av}'")
    return (stats, examples), None


def known_reason(name):
    for k, v in KNOWN.items():
        if name.startswith(k):
            return v
    return None


def main():
    try:
        sys.stdout.reconfigure(encoding="utf-8", errors="replace")
    except Exception:
        pass
    ap = argparse.ArgumentParser(description=__doc__, formatter_class=argparse.RawDescriptionHelpFormatter)
    ap.add_argument("-k", dest="filter", default="")
    ap.add_argument("--work", default=str(HERE / "build"))
    ap.add_argument("--fna", default="", help="path to an already built FNA.dll")
    ap.add_argument("--ulps", type=int, default=2, help="largest distance (units in the last place) counted as close")
    ap.add_argument("--rel", type=float, default=1e-5, help="largest difference, relative to the line's magnitude, counted as approximate")
    args = ap.parse_args()

    work = pathlib.Path(args.work).resolve()
    work.mkdir(parents=True, exist_ok=True)
    fna = pathlib.Path(args.fna).resolve() if args.fna else build_fna(work)
    csc, refdir = c2.find_sdk()
    refs = sorted(str(p) for p in refdir.glob("*.dll"))
    cil2c, _corlib = c2.build_tools(work)
    xna, corlib = build_xna(work)
    env, cl = c2.msvc_env()
    rtobjs = c2.build_runtime(work, env, cl)

    failed = 0
    report = {}
    for src in sorted(p for p in PROGRAMS.glob("*.cs") if args.filter in p.stem):
        name = src.stem
        d = work / "tests" / name
        shutil.rmtree(d, ignore_errors=True)
        d.mkdir(parents=True)
        dll = d / f"{name}.dll"
        rsp = d / "csc.rsp"
        lines = ["-nologo", "-nostdlib", "-target:exe", "-langversion:12", "-deterministic", "-nullable:disable",
                 "-unsafe+", "-optimize+", "-warn:0", f'-out:"{dll}"', f'-r:"{fna}"'] + [f'-r:"{r}"' for r in refs] + [f'"{src}"']
        rsp.write_text("\n".join(lines), encoding="utf-8")
        rc, o, e = run(["dotnet", str(csc), f"@{rsp}"])
        if rc != 0:
            print(f"FAIL {name}: csc\n{o}{e}")
            failed += 1
            continue
        shutil.copy2(fna, d / "FNA.dll")
        (d / f"{name}.runtimeconfig.json").write_text(json.dumps({"runtimeOptions": {
            "tfm": "net9.0", "framework": {"name": "Microsoft.NETCore.App", "version": "9.0.0"},
            "configProperties": {"System.Globalization.Invariant": True}}}), encoding="utf-8")
        rc, expected, err = run(["dotnet", "exec", str(dll)], cwd=d, timeout=300)
        expected = c2.norm(expected)
        (d / "expected.txt").write_text(expected, encoding="utf-8", newline="\n")
        if rc != 0:
            print(f"FAIL {name}: oracle run exit {rc}\n{err[-2000:]}")
            failed += 1
            continue
        cfile = d / f"{name}.c"
        rc, o, e = run(["dotnet", str(cil2c), "-o", str(cfile), str(dll), str(xna), str(corlib)], timeout=600)
        if rc != 0:
            print(f"FAIL {name}: cil2c\n{(o + e)[-3000:]}")
            failed += 1
            continue
        exe = d / f"{name}.exe"
        rc, o, e = run([cl, "/nologo", "/O2", "/W3", "/std:c11", f"/I{c2.RUNTIME}", str(cfile)] + rtobjs +
                       [f"/Fe{exe}", f"/Fo{d}\\", "/link", "/STACK:8388608"], env=env, cwd=d, timeout=900)
        if rc != 0:
            print(f"FAIL {name}: cl\n{(o + e)[-4000:]}")
            failed += 1
            continue
        rc, actual, err = run([str(exe)], cwd=d, timeout=300)
        actual = c2.norm(actual)
        (d / "actual.txt").write_text(actual, encoding="utf-8", newline="\n")
        if rc != 0:
            print(f"FAIL {name}: native run exit {rc & 0xFFFFFFFF:#x}\n{err[-2000:]}")
            failed += 1
            continue
        res, why = compare(expected, actual, args.ulps, args.rel)
        if res is None:
            print(f"FAIL {name}: {why}")
            failed += 1
            continue
        stats, examples = res
        tot = [sum(s[i] for s in stats.values()) for i in range(4)]
        bad = [(n, s) for n, s in stats.items() if s[2] and not known_reason(n)]
        known = [(n, s) for n, s in stats.items() if s[2] and known_reason(n)]
        print(f"{'FAIL' if bad else 'PASS'} {name}: {sum(tot)} lines, {len(stats)} checks: {tot[0]} exact, "
              f"{tot[1]} within {args.ulps} ulp, {tot[3]} approximate, {tot[2]} different ({sum(s[2] for _, s in known)} known)")
        by_type = collections.OrderedDict()
        for n, s in stats.items():
            t = n.split(".")[0]
            v = by_type.setdefault(t, [0, 0, 0, 0])
            for i in range(4):
                v[i] += s[i]
        for t, v in by_type.items():
            print(f"    {t:<12} exact {v[0]:5}  close {v[1]:4}  approximate {v[3]:4}  different {v[2]:4}")
        for n, s in known:
            print(f"  known  {n}: {s[2]} different ({known_reason(n)})")
            for x in examples[n][:1]:
                print(f"         e.g. {x}")
        for n, s in bad:
            print(f"  DIFF   {n}: {s[2]} of {sum(s)} different")
            for x in examples[n]:
                print(f"         {x}")
        report[name] = {"checks": len(stats), "exact": tot[0], "close": tot[1], "approximate": tot[3], "different": tot[2],
                        "failing": [n for n, _ in bad], "known": [n for n, _ in known]}
        if bad:
            failed += 1
    (work / "results.json").write_text(json.dumps(report, indent=1), encoding="utf-8")
    print(f"\nxna tests: {'all passed' if not failed else str(failed) + ' failed'}")
    return 1 if failed else 0


if __name__ == "__main__":
    sys.exit(main())
