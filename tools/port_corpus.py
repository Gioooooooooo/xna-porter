#!/usr/bin/env python3
"""Runs the test corpus (tests/games/corpus.json) through xnaport as folder inputs.

Every corpus game whose assemblies are built on this machine (tests/games/build_corpus.ps1)
goes through tools/xnaport.py with the folder of its assemblies as the input, one work folder
per game, up to the stages given (default extract,scan,compile). The per-game result (the
stages that passed, the stage that failed and why) is printed, written to
<out>/corpus-status.json and, with --update-status, to the game's "status" field in corpus.json
(only where that field is empty or was written by this script: a status written by hand stays).

    python tools/port_corpus.py                       # every built game, up to compile
    python tools/port_corpus.py --only rpg,gsm --stages extract,scan,compile,content,title,build
    python tools/port_corpus.py --update-status

Games listed with no build (the owned Xbox Live Arcade package) are skipped: they go through
xnaport from their package.
"""
from __future__ import annotations

import argparse
import json
import os
import re
import subprocess
import sys
import time

TOOLS = os.path.dirname(os.path.abspath(__file__))
REPO = os.path.dirname(TOOLS)
STATUS_PREFIX = "xnaport: "


def expand(p, vars_):
    for k, v in vars_.items():
        p = p.replace("{%s}" % k, v)
    return os.path.normpath(p)


def cil2c_summary(work):
    """The first error lines of cil2c.log (what the compile stage could not translate)."""
    p = os.path.join(work, "cil2c.log")
    if not os.path.exists(p):
        return []
    out = []
    with open(p, encoding="utf-8", errors="replace") as f:
        for line in f:
            s = line.strip()
            if re.search(r"\b(error|unhandled exception|not found|unresolved|cannot)\b", s, re.I) and s not in out:
                out.append(s[:300])
                if len(out) >= 5:
                    break
    return out


def game_result(work, stages):
    try:
        with open(os.path.join(work, "game.json"), encoding="utf-8") as f:
            g = json.load(f)
    except (OSError, ValueError):
        return {"ok": [], "failed": None, "error": "no game.json (xnaport did not start)"}
    recs = g.get("stages", {})
    ok, failed, error = [], None, None
    for s in stages:
        keys = [k for k in recs if k == s or k.startswith(s + ":")]
        if not keys:
            break
        bad = [k for k in keys if recs[k].get("status") != "ok"]
        if bad:
            failed, error = bad[0], recs[bad[0]].get("error") or recs[bad[0]].get("status")
            break
        ok.append(s)
    r = {"ok": ok, "failed": failed, "error": error}
    sc = g.get("scan")
    if sc:
        r["entry"] = sc.get("entry")
        r["assemblies"] = [a["name"] for a in sc.get("assemblies", [])]
        r["missing_references"] = sc.get("missing_references", [])
        r["xna_versions"] = sc.get("xna_versions", [])
    if g.get("compile"):
        r["generated"] = {"files": g["compile"]["files"], "bytes": g["compile"]["bytes"]}
    if failed == "compile":
        r["cil2c"] = cil2c_summary(work)
    return r


def blocker(line):
    """cil2c's first error, shortened to the missing API and where the game uses it."""
    m = re.search(r"cil2c: error: (\S+) IL_\w+ \w+: unresolved type (\S+)", line)
    if m:
        return "unresolved type %s (used in %s)" % (m.group(2), m.group(1))
    m = re.search(r"cil2c: error: (\S+) IL_\w+ \w+: method (\S+?)\s.*not found", line)
    if m:
        return "missing method %s (used in %s)" % (m.group(2), m.group(1))
    return line[:160]


def status_text(r, stages, day):
    if r.get("skipped"):
        return None
    if r["failed"]:
        first = (r.get("cil2c") or [None])[0] or (r["error"] or "").splitlines()[0]
        done = ", ".join(r["ok"]) or "nothing"
        return "%s%s ok; %s fails, first error: %s (%s)" % (STATUS_PREFIX, done, r["failed"], blocker(first), day)
    return "%s%s ok (%s)" % (STATUS_PREFIX, ", ".join(r["ok"]), day)


def update_corpus_status(path, statuses):
    """Rewrites only the "status" strings of the given games, keeping the file's own layout."""
    with open(path, encoding="utf-8") as f:
        text = f.read()
    changed = []
    for gid, st in statuses.items():
        m = re.search(r'"id"\s*:\s*"%s"' % re.escape(gid), text)
        if not m:
            continue
        s = re.compile(r'"status"\s*:\s*"((?:[^"\\]|\\.)*)"').search(text, m.end())
        nxt = re.compile(r'"id"\s*:').search(text, m.end())
        if not s or (nxt and s.start() > nxt.start()):
            continue
        old = json.loads('"%s"' % s.group(1))
        if old and not old.startswith(STATUS_PREFIX):
            continue                                       # written by hand: keep it
        text = text[:s.start()] + '"status": ' + json.dumps(st, ensure_ascii=False) + text[s.end():]
        changed.append(gid)
    with open(path, "w", encoding="utf-8", newline="") as f:
        f.write(text)
    return changed


def main(argv=None):
    ap = argparse.ArgumentParser(description=__doc__, formatter_class=argparse.RawDescriptionHelpFormatter)
    ap.add_argument("--corpus", default=os.path.join(REPO, "tests", "games", "corpus.json"))
    ap.add_argument("--work", default=os.path.join(os.path.dirname(REPO), "cm360-work"),
                    help="the corpus work folder ({work} in corpus.json)")
    ap.add_argument("--games", help="{games} in corpus.json (default <work>/xp-coverage/games)")
    ap.add_argument("--out", help="where the per-game xnaport work folders go (default <work>/xp-pipeline/corpus)")
    ap.add_argument("--stages", default="extract,scan,compile")
    ap.add_argument("--target", default="pc", choices=["pc", "ps3", "all"])
    ap.add_argument("--only", help="comma-separated game ids")
    ap.add_argument("--update-status", action="store_true", help="write the result to corpus.json's status fields")
    ap.add_argument("--from-results", action="store_true", help="run nothing: write the status fields from <out>/corpus-status.json")
    ap.add_argument("--xnaport-args", default="", help="extra arguments for xnaport.py")
    args = ap.parse_args(argv)

    work = os.path.abspath(args.work)
    games_dir = os.path.abspath(args.games or os.path.join(work, "xp-coverage", "games"))
    out = os.path.abspath(args.out or os.path.join(work, "xp-pipeline", "corpus"))
    os.makedirs(out, exist_ok=True)
    stages = [s.strip() for s in args.stages.split(",") if s.strip()]
    vars_ = {"work": work, "games": games_dir}
    with open(args.corpus, encoding="utf-8") as f:
        corpus = json.load(f)
    only = {x.strip() for x in args.only.split(",")} if args.only else None

    if args.from_results:
        with open(os.path.join(out, "corpus-status.json"), encoding="utf-8") as f:
            saved = json.load(f)
        st = {gid: status_text(r, saved["stages"], saved["date"]) for gid, r in saved["games"].items() if not only or gid in only}
        changed = update_corpus_status(args.corpus, {k: v for k, v in st.items() if v})
        print("corpus.json status updated: %s" % (", ".join(changed) or "none"))
        return 0

    results = {}
    tools_dir = os.path.join(out, "tools")                 # cil2c / corlib / XNA layer built once for all games
    for game in corpus["games"]:
        gid = game["id"]
        if only and gid not in only:
            continue
        if "build" not in game:
            results[gid] = {"skipped": "no build in the corpus (an owned package: run xnaport on the package)"}
            print("%-14s skipped: %s" % (gid, results[gid]["skipped"]), flush=True)
            continue
        asm = [expand(a, vars_) for a in game.get("assemblies", [])]
        if not asm or not all(os.path.exists(a) for a in asm):
            results[gid] = {"skipped": "not built (tests/games/build_corpus.ps1)", "ok": [], "failed": None}
            print("%-14s skipped: %s" % (gid, results[gid]["skipped"]), flush=True)
            continue
        folder = os.path.dirname(asm[0])
        gw = os.path.join(out, gid)
        cmd = [sys.executable, os.path.join(TOOLS, "xnaport.py"), folder, "--work", gw, "--target", args.target,
               "--stages", ",".join(stages), "--tools-dir", tools_dir] + args.xnaport_args.split()
        t = time.time()
        print("%-14s xnaport %s ..." % (gid, ",".join(stages)), flush=True)
        with open(os.path.join(out, gid + ".log"), "w", encoding="utf-8", errors="replace") as lf:
            rc = subprocess.run(cmd, stdout=lf, stderr=subprocess.STDOUT, cwd=REPO).returncode
        r = game_result(gw, stages)
        r.update({"input": folder, "work": gw, "exit": rc, "seconds": round(time.time() - t, 1)})
        results[gid] = r
        if r["failed"]:
            print("%-14s %s ok; %s FAILED: %s" % (gid, ",".join(r["ok"]) or "-", r["failed"],
                                                 ((r.get("cil2c") or [None])[0] or r["error"] or "").splitlines()[0][:200]), flush=True)
        else:
            print("%-14s %s ok (%.0f s)" % (gid, ",".join(r["ok"]), r["seconds"]), flush=True)

    day = time.strftime("%Y-%m-%d")
    with open(os.path.join(out, "corpus-status.json"), "w", encoding="utf-8") as f:
        json.dump({"date": day, "stages": stages, "games": results}, f, indent=1)
    print("results: %s" % os.path.join(out, "corpus-status.json"))
    if args.update_status:
        st = {gid: status_text(r, stages, day) for gid, r in results.items()}
        changed = update_corpus_status(args.corpus, {k: v for k, v in st.items() if v})
        print("corpus.json status updated: %s" % (", ".join(changed) or "none"))
    return 0 if all(not r.get("failed") for r in results.values()) else 1


if __name__ == "__main__":
    sys.exit(main())
