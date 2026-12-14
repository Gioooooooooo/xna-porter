#!/usr/bin/env python3
"""xnaport: turn an Xbox 360 XNA game you own into a native PC or PS3 program.

    python tools/xnaport.py <package file | extracted folder> --target pc|ps3|all [--run] ...
    python tools/xnaport.py --help

Stages: extract, scan, compile, content, title, build, package, install, run.
See docs/PIPELINE.md.
"""
import os
import sys

sys.path.insert(0, os.path.dirname(os.path.abspath(__file__)))

from porter.cli import main  # noqa: E402

if __name__ == "__main__":
    sys.exit(main())
