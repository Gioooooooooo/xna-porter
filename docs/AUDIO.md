# Audio

How a ported game makes sound: XACT (AudioEngine / WaveBank / SoundBank / Cue),
SoundEffect / SoundEffectInstance and MediaPlayer / Song, on the PC and on the PS3.

```mermaid
flowchart LR
  X["Xbox 360 Content<br/>.xgs .xsb .xwb (XMA)<br/>SoundEffect / Song .xnb"] --> B["build_audio.py<br/>(FFmpeg xma2 decoder)"]
  B --> F[".cmgs .cmsb .cmwb<br/>.cmsnd .cmsong"]
  F --> M["xna/Xna Audio.cs, SoundEffect.cs, Media.cs<br/>(managed, game thread)"]
  M --> N["xna/native/audio cmaudio<br/>(mixer thread, stream thread)"]
  N --> O["waveOut (PC) / libaudio (PS3)<br/>or null device"]
```

| Part | Files |
| --- | --- |
| Build step | `tools/audio/build_audio.py`, `content/xact.py`, `content/xma.py`, `content/xma_banks.py`, `content/xma_xnb.py` |
| Managed API | `xna/Xna/Audio.cs` (XACT), `xna/Xna/SoundEffect.cs` (SoundEffect, SoundEffectInstance, AudioListener/Emitter, FrameworkDispatcher), `xna/Xna/Media.cs` (Song, MediaPlayer, MediaQueue) |
| Native mixer | `xna/native/audio/cmaudio.h` (the API), `cmaudio.c` (banks, voices, mixing), `cmaudio_platform.h`, `cmaudio_pc.c` (Win32, waveOut), `cmaudio_ps3.c` (lv2, PSL1GHT libaudio), `stb_vorbis.c` (Sean Barrett's public-domain Vorbis decoder, vendored unchanged) |
| Tests | `tests/audio` (build step, `python -m pytest tests/audio`) |

## Build step

The porter's content stage runs `tools/audio/build_audio.py` over the game's `Content`
folder ([PIPELINE.md](PIPELINE.md)); it can also be run by hand:

```powershell
python tools\audio\build_audio.py --game <extracted Content> --out <converted Content> --ffmpeg <ffmpeg.exe> --cache <dir>
```

FFmpeg must have the `xma2` decoder (the gyan.dev and BtbN Windows builds do). The porter
takes it from `--ffmpeg`, `XNAPORT_FFMPEG`, `FFMPEG` or `PATH`; without one it warns and the
game runs silent (every cue / sound reads as stopped at once). Decoded waves are cached in
`<work>\cache\audio`; the step is skipped while the sources and FFmpeg are unchanged
(`--force-content` redoes it, `--no-audio` skips it).

| Source | Output | What |
| --- | --- | --- |
| `<name>.xgs` | `<name>.cmgs` | categories, variables, RPC curves |
| `<bank>.xsb` | `<bank>.cmsb` | cues, sounds, tracks, events, variation tables, flattened for the runtime |
| `<bank>.xwb` | `<bank>.cmwb` + `.cmwb.json` | every wave decoded by FFmpeg and re-encoded, with a per-entry manifest and signal checks: in-memory banks as IMA ADPCM (`--codec`, or 16-bit big-endian PCM), streamed banks as Ogg Vorbis (`--stream-codec`, libvorbis quality 3 by default, `--vorbis-quality`) |
| `<asset>.xnb` (SoundEffect) | `<asset>.cmsnd` | one in-memory wave (PCM, MS ADPCM or XMA2 source) |
| `<asset>.xnb` (Song) | `<asset>.cmsong` | the song's stream file (WMA / XMA / WAV, anything FFmpeg reads) as one streamed wave (Ogg Vorbis) |

The parsing of the Xbox 360 XACT files is described in [CONTENT.md §11](CONTENT.md#11-xact-audio);
the `.cmwb` layout is at the top of `content/xma_banks.py`. Waves keep their own rate and
channel count (the mixer resamples). A wave bank is streamed from disk when XACT marks it
streaming, when it is listed in `--stream`, or when its decoded size is over 48 MB
(`--stream-over-mb`, for the PS3's memory); otherwise it is loaded whole. Vorbis is only used
for streamed waves: IMA ADPCM costs nothing to decode while mixing, Vorbis is decoded ahead
by the stream thread, which keeps the mixer's time per block flat. Without FFmpeg's libvorbis
encoder streamed banks fall back to `--codec`.

## Runtime

**Managed side** (game thread). All game-level logic is in C#: XACT cue selection
(variation tables: ordered, ordered from random, random, random without immediate repeats,
shuffle, and interactive tables picked by a variable), tracks and their play / stop /
volume / pitch / filter events, sound and category volumes, category pause / stop and
instance limits (fail or replace; queue is treated as fail), global and cue variables, RPC curves (volume,
pitch, filter frequency and Q), cue fades and `Apply3D`; SoundEffectInstance state, volume,
pitch, pan, looping and `Apply3D` (pan, distance attenuation, Doppler); MediaPlayer state,
volume, mute, repeat, queue, play position. Each playing wave is a voice of the native
mixer, controlled through `cmaudio.h` (`[RuntimeImport]`, so the generated C calls it
directly; `cmaudio.h` is in `xna/native/cil2c-includes.txt`).

The per-frame pump is `FrameworkDispatcher.Update`, called by `Game` before every
`Update` (as XNA's `Game.Tick` does) and by `AudioEngine.Update`; it closes the group of
voices started in the frame and logs the mixer statistics.

**Native side** (`cmaudio.c`). One lock guards the shared state; the output thread mixes,
the stream thread reads; neither allocates, logs or touches managed objects.

* 64 voices, 48 kHz stereo float mix in blocks of 256 frames, clamped to [-1, 1].
* Per voice: IMA ADPCM / PCM decode, 4-point Hermite resampling, the XAudio2
  state-variable filter (low / band / high pass, notch), volume and pan with per-block
  ramps, loop count (255 = forever) and loop region, a 5 ms fade on `Stop`.
* Streamed banks: a ring of 24 codec blocks per voice, filled by the stream thread 8
  blocks per read; a voice starts once 4 blocks are in. For an Ogg Vorbis wave the stream
  thread decodes instead of copying (stb_vorbis pushdata API, a 384 KB arena and a 64 KB
  input buffer per stream slot, allocated by the game thread at the slot's first Vorbis
  voice), into ring blocks of 1024 frames of 16-bit PCM; a jump back (a loop) reopens the
  decoder at the start of the file and decodes forward to the block. Voices started in the same frame
  with the group flag (XACT tracks of one sound, e.g. the stems of a song) start on the
  same sample once all have data.
* Output: PC `waveOut`, 6 buffers of 512 frames; PS3 libaudio, one 2-channel port of 16
  blocks of 256 frames, a thread at priority 100 woken by the port's notify event queue,
  8 blocks mixed ahead (43 ms). The `null` device mixes on the clock without output.

### Settings

`key=value` lines in `<title>/xna_autotest.txt` (the porter writes it from `--autotest`), or
on the PC the environment variable `XNA_<KEY>`:

| Key | Effect |
| --- | --- |
| `audio=0` | no audio: every voice reads as stopped at once |
| `audio_device=null` | mix in real time without an output device |
| `audio_dump=<file>` | write the mix as a 16-bit 48 kHz stereo WAV (relative to the title folder; PC only) |
| `audio_log_every=N` | mixer statistics every N updates (default 600, 0 = off) |
| `audio_volume=F` | master volume (default 1) |

A statistics line counts mixed time, device and stream underruns, read errors, voices
(now, peak, played, refused), streams, the RMS and peak of the mix since the previous line,
and the mixing time per block. Runs are checked from these lines and from `audio_dump`
captures, without listening.

## Results

**Charlie Murder** (4 XACT wave banks, 655 XMA waves; one `.xgs` with 12 categories,
9 variables, 2 RPC curves): `fx` (15.8 MB) and `vox` (18.2 MB) in memory, `music` and
`track` streamed.

| Bank | XMA source | 16-bit PCM | Output | Codec |
| --- | --- | --- | --- | --- |
| fx (187 waves, 411 s) | 6.1 MB | 62.3 MB | 15.8 MB | IMA ADPCM, in memory |
| vox (402 waves, 425 s) | 5.7 MB | 71.3 MB | 18.2 MB | IMA ADPCM, in memory |
| music (48 waves, 3.6 h) | 198.3 MB | 2,154.8 MB | 161.0 MB | Ogg Vorbis q3, streamed |
| track (18 waves, 33 min) | 18.0 MB | 328.4 MB | 21.2 MB | Ogg Vorbis q3, streamed |

With IMA ADPCM for the streamed banks too, music and track took 623 MB (540.6 + 82.4); Vorbis
brings the four banks from 657 MB to 216 MB. Converting from scratch takes about 110 s
(FFmpeg XMA decoding and libvorbis encoding, 10 jobs); over the first 20 s of the boot run (title music only)
the mix level per 5 s matches the IMA build within 0.4 dB.

The title music starts in the first frames; menu and gameplay cues add
voices (8 to 13 played by frame 2400 of the boot automation, depending on timing; peak 3-4 at
a time).

| Run | Output | Underruns (device / stream) | Mix per 256-frame block |
| --- | --- | --- | --- |
| PC, Intel Iris Xe laptop | waveOut, and null + `audio_dump` | 0 / 0 | 20-80 us |
| PS3 in RPCS3 | libaudio port (`cellAudio`), and null | 0 / 0 | 250-410 us (of the 5.3 ms a block lasts) |

The PC dump of the 40 s boot run has one silent second (the first), no clipped samples,
and -25 to -36 dBFS RMS once the music is in. The PS3 run logs the same voice counts as
the PC run at the same frames.

**SoundEffect / SoundEffectInstance / MediaPlayer**: a test program (an XNA 4.0 Game
compiled with csc against the XNA 4.0 assemblies, with a hand-written XNB SoundEffect, an
XNB Song with a WAV stream and a plain WAV) goes through the whole pipeline on the PC:
`Content.Load<SoundEffect>` / `Load<Song>`, `new SoundEffect(byte[])`,
`SoundEffect.FromStream`, `Play(volume, pitch, pan)`, a looped instance with Pause / Resume /
Stop, MediaPlayer Play / Pause / Resume / repeat (play position wraps after the 4 s song).
The corpus samples that use these APIs (platformer, blackjack, netrumble) cannot be
checked with their own sounds yet: their content is not built ([tests/games/README.md](../tests/games/README.md)).

## Not done

* 3D: stereo pan and distance / Doppler only; no HRTF, no multichannel speaker matrix, no
  XACT 3D RPC presets beyond the variables the game sets.
* XACT: reverb and DSP presets are ignored; compact wave banks are rejected; WMA wave bank
  entries are untested.
* `DynamicSoundEffectInstance`, `Microphone`, `MediaLibrary` / user playlists, `Video`.
* PC output is `waveOut` only (no WASAPI exclusive); `audio_dump` is PC only.
