#!/usr/bin/env python3
"""
Builds the content of an open-source corpus game from its source assets, straight into the
port's runtime formats (docs/CONTENT.md): the samples ship their .contentproj sources, not
compiled XNB files, and the XNA content pipeline needs Visual Studio 2010 + XNA Game Studio.

Handled (the asset name is the item's folder + its <Name>, as the XNA content pipeline does):
  TextureProcessor (.png/.jpg/.bmp/.tga)  -> <asset>.rsxt   colour key (magenta by default)
                                             and premultiplied alpha, as XNA's processor
  FontDescriptionProcessor (.spritefont)  -> <asset>.rsxt + <asset>.font.json, rasterized with
                                             Pillow from the Windows font of that name (a
                                             substitute when it is not installed)
  items copied to the output (<CopyToOutputDirectory>, e.g. level .txt files) -> copied as is
Not handled yet (listed in the report): models, effects, audio, custom processors.

Usage:
  python tests/games/build_content.py <game id> --out <work>\\content [--games DIR]
  python tests/games/build_content.py inputreporter --out ..\\xnaport-work\\inputreporter\\content

The sources are read from <games>\\src\\XNAGameStudio\\<build path of the game in corpus.json>
(default <games> = ..\\cm360-work\\xp-coverage\\games, where tests/games/build_corpus.ps1
puts them). Needs Python 3.8+ and Pillow.
"""
import argparse
import json
import os
import pathlib
import re
import shutil
import sys
import xml.etree.ElementTree as ET

HERE = pathlib.Path(__file__).resolve().parent
REPO = HERE.parents[1]
sys.path.insert(0, str(REPO))

from content import rsx  # noqa: E402

try:
    from PIL import Image, ImageDraw, ImageFont
except ImportError:  # pragma: no cover
    sys.exit("Pillow is needed: pip install pillow")

MSB = "{http://schemas.microsoft.com/developer/msbuild/2003}"
FONT_DIRS = [pathlib.Path(os.environ.get("WINDIR", r"C:\Windows")) / "Fonts",
             pathlib.Path(os.environ.get("LOCALAPPDATA", "")) / "Microsoft" / "Windows" / "Fonts"]
# fonts that XNA Game Studio installed (not present on a normal Windows) -> a close Windows font
FONT_SUBSTITUTES = {"kootenay": "segoeui", "pericles": "georgia", "lindsey": "segoeprint",
                    "miramonte": "verdana", "moire": "segoeui", "motorwerk": "impact",
                    "news gothic": "arialn", "ojuju": "segoeuisl", "peric": "georgia",
                    "pescadero": "trebuc", "buxton sketch": "segoepr", "segoe ui mono": "consola",
                    "segoe": "segoeui"}
FONT_FILES = {"arial": "arial", "segoe ui": "segoeui", "courier new": "cour", "consolas": "consola",
              "tahoma": "tahoma", "verdana": "verdana", "times new roman": "times", "georgia": "georgia",
              "trebuchet ms": "trebuc", "comic sans ms": "comic", "impact": "impact", "calibri": "calibri",
              "lucida console": "lucon"}
STYLE_SUFFIX = {"segoeui": {"bold": "segoeuib", "italic": "segoeuii", "bold italic": "segoeuiz"},
                "consola": {"bold": "consolab", "italic": "consolai", "bold italic": "consolaz"}}


def asset_items(contentproj):
    """(source path, asset name, processor, processor parameters, copy) per item."""
    root = ET.parse(contentproj).getroot()
    base = contentproj.parent
    items = []
    for kind in ("Compile", "None", "Content"):
        for it in root.iter(MSB + kind):
            inc = it.get("Include")
            if not inc:
                continue
            rel = pathlib.PureWindowsPath(inc)
            name_el = it.find(MSB + "Name")
            name = name_el.text if name_el is not None and name_el.text else rel.stem
            asset = str(pathlib.PurePosixPath(*rel.parent.parts, name)) if rel.parent.parts else name
            proc = it.find(MSB + "Processor")
            params = {}
            for p in it:
                tag = p.tag.replace(MSB, "")
                if tag.startswith("ProcessorParameters_"):
                    params[tag[len("ProcessorParameters_"):]] = (p.text or "").strip()
            copy = it.find(MSB + "CopyToOutputDirectory")
            copy = copy is not None and (copy.text or "").strip() not in ("", "Never")
            items.append((base / pathlib.Path(*rel.parts), asset, proc.text.strip() if proc is not None and proc.text else "",
                          params, copy, str(pathlib.PurePosixPath(*rel.parts))))
    return items


def write_rsxt(path, w, h, rgba):
    path.parent.mkdir(parents=True, exist_ok=True)
    t = rsx.build(0, w, h, [rgba], "auto")
    path.write_bytes(t.to_bytes())


def premultiply(img):
    img = img.convert("RGBA")
    px = bytearray(img.tobytes())
    for i in range(0, len(px), 4):
        a = px[i + 3]
        if a != 255:
            px[i] = px[i] * a // 255
            px[i + 1] = px[i + 1] * a // 255
            px[i + 2] = px[i + 2] * a // 255
    return bytes(px)


def build_texture(src, out, params):
    img = Image.open(src).convert("RGBA")
    if params.get("ColorKeyEnabled", "True").lower() != "false":
        key = params.get("ColorKeyColor", "255, 0, 255, 255")
        k = tuple(int(x) for x in re.findall(r"\d+", key))[:3] or (255, 0, 255)
        data = [(0, 0, 0, 0) if p[:3] == k else p for p in img.getdata()]
        img.putdata(data)
    if params.get("ResizeToPowerOfTwo", "False").lower() == "true":
        def p2(v):
            n = 1
            while n < v:
                n <<= 1
            return n
        img = img.resize((p2(img.width), p2(img.height)), Image.BICUBIC)
    if params.get("PremultiplyAlpha", "True").lower() != "false":
        rgba = premultiply(img)
    else:
        rgba = img.tobytes()
    write_rsxt(out.parent / (out.name + ".rsxt"), img.width, img.height, rgba)


def find_font(name, style):
    key = name.strip().lower()
    base = FONT_FILES.get(key) or FONT_SUBSTITUTES.get(key)
    substituted = base is None or key in FONT_SUBSTITUTES
    if base is None:
        base = "arial"
    st = style.strip().lower().replace(",", "")
    st = " ".join(st.split())
    candidates = []
    if st in ("bold", "italic", "bold italic"):
        if base in STYLE_SUFFIX:
            candidates.append(STYLE_SUFFIX[base][st])
        candidates.append(base + {"bold": "bd", "italic": "i", "bold italic": "bi"}[st])
        candidates.append(base + {"bold": "b", "italic": "i", "bold italic": "z"}[st])
    candidates.append(base)
    for c in candidates:
        for d in FONT_DIRS:
            for ext in (".ttf", ".otf", ".ttc"):
                p = d / (c + ext)
                if p.is_file():
                    return p, substituted or c != candidates[0]
    for d in FONT_DIRS:
        p = d / "arial.ttf"
        if p.is_file():
            return p, True
    raise SystemExit("no usable TrueType font found")


def build_font(src, out, report):
    root = ET.parse(src).getroot()
    a = root.find("Asset")
    name = a.findtext("FontName", "Arial")
    size = float(a.findtext("Size", "12"))
    spacing = float(a.findtext("Spacing", "0"))
    style = a.findtext("Style", "Regular")
    use_kerning = a.findtext("UseKerning", "true").strip().lower() == "true"
    default = a.findtext("DefaultCharacter")
    chars = []
    for r in a.iter("CharacterRegion"):
        s, e = r.findtext("Start"), r.findtext("End")
        chars.extend(chr(c) for c in range(ord(s), ord(e) + 1))
    chars = sorted(set(chars))
    path, subst = find_font(name, style)
    if subst:
        report.setdefault("substituted fonts", {})[f"{name} {style}"] = path.name
    px = max(1, round(size * 96.0 / 72.0))     # points at 96 DPI, as XNA's FontDescriptionProcessor
    font = ImageFont.truetype(str(path), px)
    ascent, descent = font.getmetrics()
    line = ascent + descent
    glyph_imgs, kerning, cropping = [], [], []
    for ch in chars:
        l, t, r, b = font.getbbox(ch, anchor="ls")
        adv = font.getlength(ch)
        if r <= l or b <= t:              # blank glyph (space): advance only
            img = Image.new("L", (1, 1), 0)
            kerning.append((0.0, float(round(adv)), 0.0))
            cropping.append((0, 0, 1, line))
            glyph_imgs.append(img)
            continue
        w, h = r - l, b - t
        img = Image.new("L", (w, h), 0)
        ImageDraw.Draw(img).text((-l, -t), ch, font=font, fill=255, anchor="ls")
        kerning.append((float(l), float(w), float(round(adv) - r)))
        cropping.append((0, ascent + t, w, h))
        glyph_imgs.append(img)
    # shelf packing into a power-of-two-wide texture, 1 pixel apart
    width = 256
    total = sum((g.width + 1) * (g.height + 1) for g in glyph_imgs)
    while width * width < total * 1.3:
        width *= 2
    x = y = shelf = 0
    pos = []
    for g in glyph_imgs:
        if x + g.width > width:
            x, y, shelf = 0, y + shelf + 1, 0
        pos.append((x, y))
        x += g.width + 1
        shelf = max(shelf, g.height)
    height = 1
    while height < y + shelf + 1:
        height *= 2
    sheet = Image.new("L", (width, height), 0)
    for g, (gx, gy) in zip(glyph_imgs, pos):
        sheet.paste(g, (gx, gy))
    alpha = sheet.tobytes()
    rgba = bytearray(len(alpha) * 4)
    rgba[0::4] = alpha
    rgba[1::4] = alpha
    rgba[2::4] = alpha
    rgba[3::4] = alpha                       # white, premultiplied
    write_rsxt(out.parent / (out.name + ".rsxt"), width, height, bytes(rgba))
    fj = {
        "glyphs": [{"x": p[0], "y": p[1], "width": g.width, "height": g.height} for g, p in zip(glyph_imgs, pos)],
        "cropping": [{"x": c[0], "y": c[1], "width": c[2], "height": c[3]} for c in cropping],
        "characterMap": chars,
        "verticalLineSpacing": line,
        "horizontalSpacing": spacing,
        "kerning": [{"x": k[0], "y": k[1], "z": k[2]} for k in kerning],
        "defaultCharacter": default if default else None,
        "source": {"font": path.name, "pixels": px, "kerning": use_kerning},
    }
    with open(out.parent / (out.name + ".font.json"), "w", encoding="utf-8") as f:
        json.dump(fj, f, ensure_ascii=False)


def main():
    ap = argparse.ArgumentParser(description=__doc__, formatter_class=argparse.RawDescriptionHelpFormatter)
    ap.add_argument("game")
    ap.add_argument("--out", required=True)
    ap.add_argument("--games", default=str(REPO.parent / "cm360-work" / "xp-coverage" / "games"))
    args = ap.parse_args()
    corpus = json.loads((HERE / "corpus.json").read_text(encoding="utf-8"))
    game = next((g for g in corpus["games"] if g["id"] == args.game), None)
    if game is None or "build" not in game:
        sys.exit(f"{args.game}: not an open-source corpus game")
    src_root = pathlib.Path(args.games) / "src" / game["build"]["repo"]
    projs = []
    for p in game["build"]["paths"]:
        projs += sorted((src_root / p).rglob("*.contentproj"))
    if not projs:
        sys.exit(f"no .contentproj under {src_root}: run tests/games/build_corpus.ps1 first")
    out = pathlib.Path(args.out).resolve()
    out.mkdir(parents=True, exist_ok=True)
    report = {"built": 0, "copied": 0, "skipped": {}}
    seen = set()
    for proj in projs:
        # a sample has one content project per platform (Xbox / Windows / Phone) with the same items
        for src, asset, proc, params, copy, rel in asset_items(proj):
            key = (asset, proc, copy)
            if key in seen:
                continue
            seen.add(key)
            dst = out / pathlib.PurePosixPath(asset)
            try:
                if copy:
                    tgt = out / pathlib.PurePosixPath(rel)
                    tgt.parent.mkdir(parents=True, exist_ok=True)
                    shutil.copy2(src, tgt)
                    report["copied"] += 1
                elif proc == "TextureProcessor" or (not proc and src.suffix.lower() in (".png", ".jpg", ".bmp", ".tga")):
                    build_texture(src, dst, params)
                    report["built"] += 1
                elif proc == "FontDescriptionProcessor" or src.suffix.lower() == ".spritefont":
                    build_font(src, dst, report)
                    report["built"] += 1
                elif not proc and src.suffix.lower() in (".txt", ".xml"):
                    continue
                else:
                    report["skipped"].setdefault(proc or src.suffix, []).append(asset)
            except Exception as e:  # report and go on: one bad asset should not stop the rest
                report["skipped"].setdefault("error: " + type(e).__name__ + ": " + str(e)[:120], []).append(asset)
    print(json.dumps(report, indent=1))
    return 0


if __name__ == "__main__":
    sys.exit(main())
