"""Build-time audio conversion for the XNA layer (docs/AUDIO.md).

    python tools/audio/build_audio.py --game <extracted Content> --out <converted Content>
        [--ffmpeg <ffmpeg.exe>] [--codec ima|pcm16] [--stream-codec vorbis|ima|pcm16]
        [--vorbis-quality Q] [--stream BANK,...] [--stream-over-mb N]
        [--jobs N] [--cache <dir>] [--snr-every N] [--only SUBSTR] [--no-xnb]

For every XACT project found under --game (paths mirrored under --out):

    <name>.xgs -> <name>.cmgs      categories, variables, RPC curves (content/xact.py)
    <bank>.xsb -> <bank>.cmsb      cues, sounds, tracks, events, variations (content/xact.py)
    <bank>.xwb -> <bank>.cmwb      every wave decoded by FFmpeg and re-encoded (in-memory banks:
                  + .cmwb.json     IMA ADPCM or 16-bit PCM; streamed banks: Ogg Vorbis by
                                   default), with a manifest (content/xma_banks.py)

and for every XNB SoundEffect / Song (content/xma_xnb.py):

    <asset>.xnb (SoundEffect) -> <asset>.cmsnd   one-wave bank (same layout as .cmwb)
    <asset>.xnb (Song)        -> <asset>.cmsong  the song's stream file decoded into a
                                                  streamed one-wave bank

The runtime (xna/Xna/Audio.cs, SoundEffect.cs, Media.cs) opens the game's paths with these
extensions. Nothing here is written into the repository; --out is outside it. FFmpeg must
have the xma2 decoder (the gyan.dev and BtbN Windows builds do).
"""
from __future__ import annotations

import argparse
import json
import os
import sys
import time

sys.path.insert(0, os.path.join(os.path.dirname(os.path.abspath(__file__)), "..", ".."))
from content import xact, xma, xma_banks  # noqa: E402


def stream_decision(xwb: str, codec: int, streamed_names: set, over_mb: float) -> tuple:
    wb = xact.read_wavebank_header(xwb)
    bank = os.path.splitext(os.path.basename(xwb))[0]
    pcm = sum(e.duration * e.format.channels * 2 for e in wb.entries)
    est = pcm / 4 if codec == xma_banks.CODEC_IMA else pcm
    if wb.streaming:
        return True, "XACT streaming bank"
    if bank.lower() in streamed_names:
        return True, "--stream"
    if est > over_mb * 1048576:
        return True, f"about {est / 1048576:.0f} MB decoded (over {over_mb:g} MB)"
    return False, f"about {est / 1048576:.1f} MB in memory"


def main(argv=None):
    ap = argparse.ArgumentParser(description=__doc__, formatter_class=argparse.RawDescriptionHelpFormatter)
    ap.add_argument("--game", required=True, help="extracted Content folder (or any folder with .xgs/.xsb/.xwb/.xnb)")
    ap.add_argument("--out", required=True, help="converted Content folder (outside the repository)")
    ap.add_argument("--ffmpeg", default=None, help="FFmpeg with the xma2 decoder (default: $FFMPEG, then PATH)")
    ap.add_argument("--codec", default="ima", choices=["ima", "pcm16"], help="codec of in-memory banks and SoundEffects")
    ap.add_argument("--stream-codec", default="vorbis", choices=sorted(xma_banks.CODEC_NAMES),
                    help="codec of streamed banks and Songs (vorbis needs FFmpeg's libvorbis encoder; else --codec)")
    ap.add_argument("--vorbis-quality", type=float, default=xma_banks.VORBIS_QUALITY, help="libvorbis -q:a")
    ap.add_argument("--stream", default="", help="comma-separated wave banks to stream from disk")
    ap.add_argument("--stream-over-mb", type=float, default=48.0,
                    help="stream in-memory XACT banks whose decoded size is over this (PS3 memory)")
    ap.add_argument("--jobs", type=int, default=max(1, (os.cpu_count() or 2) - 1))
    ap.add_argument("--cache", default=None, help="folder for decoded entries, reused by later runs")
    ap.add_argument("--snr-every", type=int, default=0, help="measure the IMA quality on every Nth entry")
    ap.add_argument("--only", default=None, help="only files whose relative path contains this")
    ap.add_argument("--no-xnb", action="store_true", help="skip SoundEffect/Song XNB files")
    args = ap.parse_args(argv)

    ffmpeg = xma.find_ffmpeg(args.ffmpeg)
    if not xma.ffmpeg_has_decoder(ffmpeg, "xma2"):
        print(f"build_audio: {ffmpeg} has no xma2 decoder", file=sys.stderr)
        return 2
    codec = xma_banks.CODEC_NAMES[args.codec]
    stream_codec = xma_banks.CODEC_NAMES[args.stream_codec]
    xma_banks.VORBIS_QUALITY = args.vorbis_quality
    if stream_codec == xma_banks.CODEC_VORBIS and not xma.ffmpeg_has_encoder(ffmpeg, "libvorbis"):
        print(f"build_audio: {ffmpeg} has no libvorbis encoder: streamed banks use {args.codec}", file=sys.stderr)
        stream_codec = codec
    streamed_names = {s.strip().lower() for s in args.stream.split(",") if s.strip()}
    t0 = time.time()
    rep = {"ffmpeg": ffmpeg, "codec": args.codec, "stream_codec": xma_banks.CODEC_LABEL[stream_codec], "settings": [], "wave_banks": [], "sound_banks": [], "xnb": []}
    found = {".xgs": [], ".xsb": [], ".xwb": [], ".xnb": []}
    for dp, _dn, fn in os.walk(args.game):
        for f in sorted(fn):
            ext = os.path.splitext(f)[1].lower()
            rel = os.path.relpath(os.path.join(dp, f), args.game)
            if ext in found and (not args.only or args.only in rel.replace("\\", "/")):
                found[ext].append(rel)

    def out_path(rel, ext):
        p = os.path.join(args.out, os.path.splitext(rel)[0] + ext)
        os.makedirs(os.path.dirname(p), exist_ok=True)
        return p

    settings = {}
    for rel in found[".xgs"]:
        with open(os.path.join(args.game, rel), "rb") as f:
            gs = xact.read_global_settings(f.read())
        p = out_path(rel, ".cmgs")
        with open(p, "wb") as f:
            f.write(xact.write_settings(gs))
        settings[os.path.dirname(rel)] = gs
        r = {"file": rel, "out": os.path.relpath(p, args.out), "categories": [c.name for c in gs.categories],
             "variables": [v.name for v in gs.variables],
             "rpc_curves": [{"variable": gs.variables[c.variable].name, "parameter": c.parameter, "points": c.points}
                            for c in gs.rpc_curves]}
        print(json.dumps(r))
        rep["settings"].append(r)

    wave_counts = {}
    for rel in found[".xwb"]:
        src = os.path.join(args.game, rel)
        streamed, why = stream_decision(src, codec, streamed_names, args.stream_over_mb)
        r = xma_banks.build_wavebank(src, out_path(rel, ".cmwb"), ffmpeg, stream_codec if streamed else codec,
                                     streamed, args.jobs,
                                     args.cache, args.snr_every)
        r["stream_reason"] = why
        r["source"] = rel
        wave_counts[xact.read_wavebank_header(src).name] = r["entries"]
        rep["wave_banks"].append(r)

    for rel in found[".xsb"]:
        gs = settings.get(os.path.dirname(rel)) or (next(iter(settings.values())) if settings else None)
        if gs is None:
            print(f"build_audio: {rel}: no .xgs next to it, skipped", file=sys.stderr)
            continue
        with open(os.path.join(args.game, rel), "rb") as f:
            sb = xact.read_soundbank_full(f.read())
        problems = xact.check_soundbank_layout(sb)
        if problems:
            raise xact.XactError(f"{rel}: layout: {problems}")
        blob, r = xact.write_soundbank(sb, gs, wave_counts)
        p = out_path(rel, ".cmsb")
        with open(p, "wb") as f:
            f.write(blob)
        r["file"] = rel
        print(json.dumps(r))
        rep["sound_banks"].append(r)

    if not args.no_xnb and found[".xnb"]:
        from content import xma_xnb
        rep["xnb"] = xma_xnb.convert_all(args.game, args.out, found[".xnb"], ffmpeg, codec, args.jobs, stream_codec)

    rep["seconds"] = round(time.time() - t0, 1)
    os.makedirs(args.out, exist_ok=True)
    with open(os.path.join(args.out, "_audio_report.json"), "w", encoding="utf-8") as f:
        json.dump(rep, f, indent=1)
    bad = sum(len(w["problems"]) for w in rep["wave_banks"])
    print(f"build_audio: {len(rep['settings'])} settings, {len(rep['wave_banks'])} wave banks "
          f"({sum(w['entries'] for w in rep['wave_banks'])} waves, {bad} with problems), "
          f"{len(rep['sound_banks'])} sound banks, {len(rep['xnb'])} XNB audio assets in {rep['seconds']} s")
    return 1 if bad else 0


if __name__ == "__main__":
    sys.exit(main())
