"""Per-game profiles (tools/profiles/*.json).

A profile is optional: without one every value below has a default derived from the package
or the entry assembly, so an unknown game goes through the same path. A profile only adds
what cannot be derived: a fixed PS3 title ID, display names, automation scripts for
regression runs, the log lines those runs must print, and files to leave out.

    {
      "name": "charlie-murder",
      "match": {"title_ids": ["58410B83"], "entry_assemblies": ["game"]},
      "title": "Charlie Murder",                 # display name (default: package display name)
      "program_name": "charlie",                 # PC exe / PS3 ELF name (default: from the title)
      "entry_assembly": "game",                  # only when the scan's choice is wrong
      "ps3": {"title_id": "CMUR00001", "title": "Charlie Murder (cil2c port)"},
      "scan": {"skip_files": ["foo.dll"]},
      "title_folder": {"exclude": ["*.bak", "Video"]},
      "automation": {"boot": {"shots": [...], "exit": 2400, "log_every": 300, "input": "..."}},
      "expect": {"boot": ["xna: automation: exit after frame 2400"]}
    }
"""
from __future__ import annotations

import json
import os
import re
import zlib

HERE = os.path.dirname(os.path.abspath(__file__))
PROFILE_DIR = os.path.join(os.path.dirname(HERE), "profiles")


def list_profiles():
    out = []
    if os.path.isdir(PROFILE_DIR):
        for f in sorted(os.listdir(PROFILE_DIR)):
            if f.endswith(".json"):
                out.append(os.path.join(PROFILE_DIR, f))
    return out


def load(path_or_name: str) -> dict:
    p = path_or_name
    if not os.path.isfile(p):
        p = os.path.join(PROFILE_DIR, path_or_name + ".json")
    if not os.path.isfile(p):
        raise SystemExit("profile not found: %s (have: %s)" % (
            path_or_name, ", ".join(os.path.basename(x)[:-5] for x in list_profiles())))
    with open(p, encoding="utf-8") as f:
        prof = json.load(f)
    prof["_path"] = os.path.abspath(p)
    return prof


def match(package_info, entry_name=None):
    """The profile whose match block fits the package title ID or the entry assembly name."""
    tid = (package_info or {}).get("title_id", "").upper()
    for p in list_profiles():
        prof = load(p)
        m = prof.get("match", {})
        if tid and tid in [x.upper() for x in m.get("title_ids", [])]:
            return prof
        if entry_name and entry_name.lower() in [x.lower() for x in m.get("entry_assemblies", [])]:
            return prof
    return None


def slug(text: str) -> str:
    s = re.sub(r"[^a-z0-9]+", "_", (text or "").lower()).strip("_")
    return s[:32] or "game"


def resolve(profile: dict | None, package_info: dict | None, entry_name: str) -> dict:
    """Effective settings: the profile's values, else defaults."""
    profile = profile or {}
    title = profile.get("title") or (package_info or {}).get("display_name") or (package_info or {}).get("title_name") or entry_name
    program = profile.get("program_name") or slug(title)
    key = ((package_info or {}).get("title_id") or "") + ":" + (entry_name or "") + ":" + title
    ps3 = dict(profile.get("ps3", {}))
    # default PS3 title ID: four letters and five digits like a retail ID, stable per game
    ps3.setdefault("title_id", "XNAP%05d" % (zlib.crc32(key.encode("utf-8")) % 100000))
    ps3.setdefault("title", "%s (xna-porter)" % title)
    if not re.fullmatch(r"[A-Z]{4}[0-9]{5}", ps3["title_id"]):
        raise SystemExit("PS3 title ID must be 4 capital letters and 5 digits: %r" % ps3["title_id"])
    return {
        "profile": profile.get("name"),
        "profile_path": profile.get("_path"),
        "title": title,
        "program_name": program,
        "ps3_title_id": ps3["title_id"],
        "ps3_title": ps3["title"][:63],
        "content_id": "UP0001-%s_00-0000000000000000" % ps3["title_id"],
        "title_folder_exclude": profile.get("title_folder", {}).get("exclude", []),
        "automation": profile.get("automation", {}),
        "expect": profile.get("expect", {}),
    }
