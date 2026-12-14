/*
 * cmaudio.h - software mixer of the XNA layer: the managed/native boundary of the audio code
 * (docs/AUDIO.md). xna/Xna/Audio.cs (XACT), SoundEffect.cs and Media.cs bind these with
 * [RuntimeImport]; the generated game code sees the prototypes through this header
 * (xna/native/cil2c-includes.txt).
 *
 * The managed side owns all game-level logic (cues, variations, categories, RPC curves,
 * fades, instance limits, SoundEffectInstance and MediaPlayer state) and drives voices; this
 * side owns the wave data and mixes:
 *   - wave banks: .cmwb (XACT), .cmsnd (SoundEffect), .cmsong (Song), written at build time
 *     by tools/audio/build_audio.py; IMA ADPCM or 16-bit PCM; in memory or streamed from disk
 *     by a stream thread; and PCM buffers created at run time (SoundEffect from a byte[])
 *   - a fixed set of voices (CMAUDIO_MAX_VOICES): 4-point Hermite resampling to 48 kHz,
 *     volume and pan with per-block ramps, loop count and loop region, the XAudio2
 *     state-variable filter
 *   - output: waveOut on the PC (cmaudio_pc.c), PSL1GHT libaudio on the PS3 (cmaudio_ps3.c),
 *     each from its own thread; or a "null" device paced by the clock
 *
 * Threads: the game thread calls the API; the output thread mixes (cma_render); the stream
 * thread reads streamed banks. One lock guards the shared state; the output and stream threads
 * never allocate, log or touch managed objects.
 *
 * A voice is identified by an id (generation << 8 | slot): an id whose voice has ended reads
 * as CMAUDIO_STOPPED, and controlling it does nothing.
 *
 * Settings (key=value lines in <title>/xna_autotest.txt, or on the PC the environment
 * variable XNA_<KEY> in upper case):
 *   audio=0              no audio: every voice reads as stopped at once
 *   audio_device=null    mix in real time without an output device
 *   audio_dump=<file>    write the mixed output as a 16-bit 48 kHz stereo WAV (relative to
 *                        the title folder; PC only)
 *   audio_log_every=N    mixer statistics every N cmaudio_update calls (default 600, 0 = off)
 *   audio_volume=F       master volume (default 1)
 */
#ifndef CMAUDIO_H
#define CMAUDIO_H

#include <stdint.h>
#include "cil_runtime.h"

#define CMAUDIO_RATE 48000
#define CMAUDIO_MAX_VOICES 64

/* voice states (cmaudio_voice_state) */
#define CMAUDIO_STOPPED  0
#define CMAUDIO_PLAYING  1
#define CMAUDIO_PAUSED   2
#define CMAUDIO_STARTING 3   /* streamed voice waiting for its first blocks / its group */

/* cmaudio_voice_play flags */
#define CMAUDIO_FLAG_PAUSED 1   /* start paused */
#define CMAUDIO_FLAG_GROUP  2   /* start together with the other voices played before the next
                                   cmaudio_update, once all of them have data (XACT stems) */
#define CMAUDIO_FLAG_REGION 4   /* loop the wave's loop region instead of the whole wave */

#define CMAUDIO_LOOP_FOREVER 255

/* engine */
int32_t cmaudio_init(void);            /* 1: the mixer runs (device or null), 0: audio is off */
void cmaudio_update(void);             /* once per frame/AudioEngine.Update: closes the voice group, logs */
int64_t cmaudio_time(void);            /* frames mixed so far (48 kHz audio clock) */
float cmaudio_bits_to_float(int32_t bits);

/* wave banks and buffers (both are "banks": a buffer is a one-wave bank) */
intptr_t cmaudio_bank_open(cil_string* path);   /* 0 on failure (logged) */
int32_t cmaudio_bank_count(intptr_t bank);
int32_t cmaudio_bank_streamed(intptr_t bank);
cil_string* cmaudio_bank_name(intptr_t bank);
int32_t cmaudio_wave_info(intptr_t bank, int32_t wave, int32_t* rate, int32_t* channels, int32_t* frames,
                          int32_t* loop_start, int32_t* loop_length);   /* 0: no such wave */
/* SoundEffect from PCM: bits 16 (signed little-endian) or 8 (unsigned), 1 or 2 channels;
   the bytes are copied; loop region in frames (length 0: none) */
intptr_t cmaudio_buffer_create(cil_array* data, int32_t offset, int32_t count, int32_t rate, int32_t channels,
                               int32_t bits, int32_t loop_start, int32_t loop_length);
void cmaudio_bank_release(intptr_t bank);       /* stops its voices and frees it */

/* voices. loops: 0 = play once, n = n more times, 255 = forever. volume: linear gain;
   pitch: playback rate ratio (1 = the wave's rate); pan: -1 left .. 1 right. */
int32_t cmaudio_voice_play(intptr_t bank, int32_t wave, int32_t loops, float volume, float pitch, float pan,
                           int32_t flags);      /* voice id, 0: no free voice / bad wave */
void cmaudio_voice_set(int32_t id, float volume, float pitch, float pan);
/* XAudio2 filter: type 0 low pass, 1 band pass, 2 high pass, 3 notch, -1 off; frequency in Hz */
void cmaudio_voice_filter(int32_t id, int32_t type, float frequency, float one_over_q);
void cmaudio_voice_pause(int32_t id, int32_t paused);
void cmaudio_voice_stop(int32_t id);            /* immediate (with a 5 ms fade to avoid a click) */
void cmaudio_voice_end_loop(int32_t id);        /* finish the current pass, then stop */
int32_t cmaudio_voice_state(int32_t id);

#endif /* CMAUDIO_H */
