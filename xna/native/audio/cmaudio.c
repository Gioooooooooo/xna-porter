/*
 * cmaudio.c - wave banks, voices and the software mixer (both targets). See cmaudio.h and
 * docs/AUDIO.md.
 *
 * Mixing: every CMA_BLOCK (256) output frames the output thread calls cma_render(), which
 * takes the lock, starts pending voices, and for every playing voice decodes source blocks
 * (IMA ADPCM / 16-bit PCM) into the voice's buffer, resamples them with a 4-point Hermite
 * interpolator to 48 kHz, applies the XAudio2 state-variable filter and adds them with
 * left/right gains that ramp linearly over the block. The sum is clamped to [-1, 1].
 *
 * Streamed banks: a voice of a streamed bank gets a ring of STREAM_SLOTS codec blocks that
 * the stream thread fills from the file (READ_BLOCKS blocks per read); the voice starts once
 * PRIME_BLOCKS blocks are in. Loop regions and loop counts are followed by both the reader and
 * the voice, so the ring always holds the blocks the voice will ask for next.
 *
 * Ogg Vorbis waves (streamed banks only): the stream thread decodes them with stb_vorbis
 * (pushdata API, in a memory block per stream slot allocated by the game thread) into ring
 * slots of 1024 frames of 16-bit PCM, so the voice side treats them as PCM blocks. The decoder
 * runs on sequentially; a jump back (a loop) reopens it at the start of the file and skips to
 * the block.
 */
#if defined(_MSC_VER) && !defined(_CRT_SECURE_NO_WARNINGS)
#define _CRT_SECURE_NO_WARNINGS
#endif
#include "cmaudio.h"
#include "cmaudio_platform.h"
#include <stdio.h>
#include <stdlib.h>
#include <string.h>
#include <stdarg.h>
#include <stddef.h>
#include <math.h>
#define STB_VORBIS_HEADER_ONLY
#include "stb_vorbis.c"

#define MAX_VOICES CMAUDIO_MAX_VOICES
#define MAX_STREAMS 16
#define STREAM_SLOTS 24          /* ring slots per stream, one codec block each */
#define SLOT_BYTES 4096          /* largest block: 16-bit stereo PCM, 1024 frames */
#define MAX_FPB 4096             /* frames per block (IMA mono, 2 KB blocks: 4089) */
#define HIST 3                   /* history frames kept for the interpolator */
#define PRIME_BLOCKS 4           /* stream blocks read before a streamed voice starts */
#define READ_BLOCKS 8            /* stream blocks per file read */

#define CODEC_PCM16BE 1
#define CODEC_IMA 2
#define CODEC_PCM16 3            /* host byte order (buffers made at run time) */
#define CODEC_VORBIS 4           /* Ogg Vorbis file, streamed banks only */
#define VORBIS_FPB 1024          /* frames per decoded block */
#define VORBIS_ARENA (384 * 1024)   /* stb_vorbis's memory per stream slot */
#define VORBIS_IN (64 * 1024)    /* compressed input buffer per stream slot */

/* ======================================================================== utilities */

static void cma_log(const char* fmt, ...)
{
    char buf[1024];
    int n;
    va_list ap;
    va_start(ap, fmt);
    n = vsnprintf(buf, sizeof(buf), fmt, ap);
    va_end(ap);
    if (n < 0) return;
    if (n >= (int)sizeof(buf)) n = (int)sizeof(buf) - 1;
    cil_platform_write(1, buf, (size_t)n);
    cil_platform_flush();
}

static uint32_t be32(const uint8_t* p) { return ((uint32_t)p[0] << 24) | ((uint32_t)p[1] << 16) | ((uint32_t)p[2] << 8) | p[3]; }
static uint16_t be16(const uint8_t* p) { return (uint16_t)((p[0] << 8) | p[1]); }

float cmaudio_bits_to_float(int32_t bits)
{
    float f;
    memcpy(&f, &bits, 4);
    return f;
}

/* ======================================================================== data */

typedef struct {
    uint8_t codec, channels;
    uint16_t block_align;
    uint32_t rate, frames, fpb, offset, size, loop_start, loop_length, nblocks;
} cma_wave;

typedef struct cma_bank {
    char name[32];
    int streamed, nwaves;
    cma_wave* waves;
    uint8_t* data;               /* in-memory bank: the data section */
    size_t data_size;
    cma_file* file;              /* streamed bank */
    uint64_t data_offset;
} cma_bank;

enum { VS_FREE = 0, VS_PENDING, VS_PLAYING };

typedef struct {
    int state, paused, stopping, fresh;
    uint32_t gen;
    cma_bank* bank;
    const cma_wave* w;
    int stream;                  /* -1: in memory */
    uint32_t group;              /* 0: not grouped */
    int loops_left;              /* 255: forever */
    uint32_t ls, le;             /* region that loops: [ls, le) */
    uint32_t cursor;             /* next source frame */
    int tail_done;
    int n;                       /* frames after the history */
    double pos;                  /* read position in buf (frames) */
    float vol, pitch, pan;
    float gl, gr;                /* gains reached at the end of the last block */
    int ftype;                   /* -1: no filter */
    float fF, fQ, lp[2], bp[2];
    int16_t buf[(MAX_FPB + HIST) * 2];
} cma_voice;

typedef struct {
    int used;
    uint32_t gen;
    cma_bank* bank;
    const cma_wave* w;
    uint32_t next_block, first_block, last_block;
    int loops_left, eof;
    uint32_t wr, rd;             /* blocks written / consumed */
    uint32_t slot_block[STREAM_SLOTS];
    uint8_t data[STREAM_SLOTS * SLOT_BYTES];
} cma_stream;

static struct {
    int ready, failed;
    volatile int quit;
    uint32_t gen, group_open, updates;
    uint64_t frames;             /* audio clock */
    /* settings */
    int enabled, null_device, log_every;
    float master;
    char dump[1024];
    /* statistics */
    uint64_t blocks;
    double sumsq;
    uint64_t nsamples;
    float peak;
    int peak_voices;
    uint32_t voice_fail, plays, stream_underruns, stream_errors, ring_skips;
    int64_t render_us;
    uint32_t render_blocks;
} E;

static cma_voice g_voices[MAX_VOICES];
static cma_stream g_streams[MAX_STREAMS];
static uint8_t* g_vmem[MAX_STREAMS];   /* Vorbis arena + input buffer per stream slot (game thread allocates) */
static cma_file* volatile g_reading;   /* file the stream thread is reading from (outside the lock) */

/* ======================================================================== settings */

static void apply_setting(const char* k, const char* v)
{
    if (strcmp(k, "audio") == 0) E.enabled = atoi(v) != 0;
    else if (strcmp(k, "audio_device") == 0) E.null_device = strcmp(v, "null") == 0;
    else if (strcmp(k, "audio_dump") == 0) snprintf(E.dump, sizeof(E.dump), "%s", v);
    else if (strcmp(k, "audio_log_every") == 0) E.log_every = atoi(v);
    else if (strcmp(k, "audio_volume") == 0) E.master = (float)atof(v);
}

static void read_settings_file(const char* name)
{
    char path[1100], line[1200];
    FILE* f;
    snprintf(path, sizeof(path), "%s%s", cil_io_root(), name);
    f = fopen(path, "rb");
    if (!f) return;
    while (fgets(line, sizeof(line), f)) {
        char* eq = strchr(line, '=');
        char* e;
        if (!eq || strncmp(line, "audio", 5) != 0) continue;
        *eq = 0;
        for (e = eq + 1 + strlen(eq + 1); e > eq + 1 && (e[-1] == '\n' || e[-1] == '\r' || e[-1] == ' '); ) *--e = 0;
        apply_setting(line, eq + 1);
    }
    fclose(f);
}

static void load_settings(void)
{
    static const char* keys[] = { "audio", "audio_device", "audio_dump", "audio_log_every", "audio_volume" };
    char probe[1100];
    FILE* f;
    size_t i;
    E.enabled = 1; E.log_every = 600; E.master = 1.0f;
    snprintf(probe, sizeof(probe), "%sxna_autotest.txt", cil_io_root());
    f = fopen(probe, "rb");
    if (f) { fclose(f); read_settings_file("xna_autotest.txt"); }
    else read_settings_file("cm_autotest.txt");
    for (i = 0; i < sizeof(keys) / sizeof(keys[0]); i++) {
        char env[64];
        const char* v;
        size_t j;
        snprintf(env, sizeof(env), "XNA_%s", keys[i]);
        for (j = 4; env[j]; j++) if (env[j] >= 'a' && env[j] <= 'z') env[j] = (char)(env[j] - 32);
        v = cil_platform_getenv(env);
        if (v && *v) apply_setting(keys[i], v);
    }
    if (E.dump[0] && E.dump[0] != '/' && !(E.dump[0] && E.dump[1] == ':')) {
        char tmp[1024];
        snprintf(tmp, sizeof(tmp), "%s", E.dump);
        snprintf(E.dump, sizeof(E.dump), "%s%s", cil_io_root(), tmp);
    }
}

/* ======================================================================== WAV dump (PC) */

#if !defined(__PPU__)
static FILE* g_dump;
static uint32_t g_dump_frames;

static void dump_header(void)
{
    uint8_t h[44];
    uint32_t data = g_dump_frames * 4;
#define LE32(o, v) do { h[o] = (uint8_t)(v); h[o + 1] = (uint8_t)((v) >> 8); h[o + 2] = (uint8_t)((v) >> 16); h[o + 3] = (uint8_t)((v) >> 24); } while (0)
    memcpy(h, "RIFF", 4); LE32(4, 36 + data); memcpy(h + 8, "WAVEfmt ", 8); LE32(16, 16u);
    h[20] = 1; h[21] = 0; h[22] = 2; h[23] = 0; LE32(24, (uint32_t)CMA_RATE); LE32(28, (uint32_t)CMA_RATE * 4);
    h[32] = 4; h[33] = 0; h[34] = 16; h[35] = 0; memcpy(h + 36, "data", 4); LE32(40, data);
#undef LE32
    fseek(g_dump, 0, SEEK_SET);
    fwrite(h, 1, 44, g_dump);
    fseek(g_dump, 0, SEEK_END);
}
#endif

/* ======================================================================== engine */

static void stream_thread(void* arg);
static void cma_shutdown(void);

int32_t cmaudio_init(void)
{
    char desc[256];
    if (E.ready) return 1;
    if (E.failed) return 0;
    E.failed = 1;                 /* until the end of this function */
    load_settings();
    if (!E.enabled) { cma_log("audio: disabled (audio=0)\n"); return 0; }
    if (cma_lock_init() != 0) { cma_log("audio: lock creation failed\n"); return 0; }
#if !defined(__PPU__)
    if (E.dump[0]) {
        g_dump = fopen(E.dump, "wb");
        if (g_dump) { dump_header(); cma_log("audio: writing the mix to %s\n", E.dump); }
        else cma_log("audio: cannot write %s\n", E.dump);
    }
#endif
    E.ready = 1;
    E.failed = 0;
    E.group_open = 1;
    if (cma_thread_start(stream_thread, NULL, "xna_stream", 0) != 0) cma_log("audio: stream thread failed\n");
    if (cma_device_open(E.null_device, desc, sizeof(desc)) != 0) {
        cma_log("audio: no output device (%s); mixing without output\n", desc);
        if (cma_device_open(1, desc, sizeof(desc)) != 0) cma_log("audio: null device failed\n");
    }
    cma_log("audio: output %s, %d Hz, %d-frame blocks, %d voices\n", desc, CMA_RATE, CMA_BLOCK, MAX_VOICES);
    atexit(cma_shutdown);
    return 1;
}

int64_t cmaudio_time(void)
{
    int64_t t;
    if (!E.ready) return 0;
    cma_lock();
    t = (int64_t)E.frames;
    cma_unlock();
    return t;
}

static void cma_shutdown(void)
{
    E.quit = 1;
    cma_device_close();
#if !defined(__PPU__)
    if (g_dump) {
        cma_lock();
        dump_header();
        fclose(g_dump);
        g_dump = NULL;
        cma_unlock();
    }
#endif
}

/* ======================================================================== banks */

static int wave_valid(const cma_wave* w)
{
    if (w->codec == CODEC_VORBIS)
        return w->channels >= 1 && w->channels <= 2 && w->fpb == VORBIS_FPB && w->block_align == VORBIS_FPB * 2 * w->channels &&
               w->rate > 0 && w->rate <= 200000 && w->size > 0;
    return (w->codec == CODEC_IMA || w->codec == CODEC_PCM16BE || w->codec == CODEC_PCM16) &&
           w->channels >= 1 && w->channels <= 2 && w->fpb > 0 && w->fpb <= MAX_FPB &&
           w->block_align > 0 && w->block_align <= SLOT_BYTES && w->rate > 0 && w->rate <= 200000 &&
           (uint64_t)w->nblocks * w->block_align <= w->size;
}

intptr_t cmaudio_bank_open(cil_string* gpath)
{
    char* path;
    cma_file* f;
    uint8_t head[64];
    uint8_t* table = NULL;
    cma_bank* b = NULL;
    uint32_t n, flags, data_off, i, bad = 0;
    int64_t fsize;
    size_t mem = 0;
    if (!E.ready) return 0;
    path = gpath ? cil_io_resolve(gpath) : NULL;
    if (!path) return 0;
    f = cma_file_open(path);
    if (!f) { cma_log("audio: cannot open %s\n", path); free(path); return 0; }
    fsize = cma_file_size(f);
    if (cma_file_read_at(f, 0, head, 64) != 64 || memcmp(head, "CMWB", 4) != 0 || be32(head + 4) != 1) {
        cma_log("audio: %s: not a CMWB v1 file\n", path);
        goto fail;
    }
    flags = be32(head + 8); n = be32(head + 12); data_off = be32(head + 16);
    if (n == 0 || n > 65535 || data_off > fsize) { cma_log("audio: %s: bad header\n", path); goto fail; }
    table = (uint8_t*)malloc((size_t)n * 32);
    b = (cma_bank*)calloc(1, sizeof(*b));
    if (!table || !b || cma_file_read_at(f, 64, table, n * 32) != (int64_t)n * 32) goto fail;
    b->waves = (cma_wave*)calloc(n, sizeof(cma_wave));
    if (!b->waves) goto fail;
    memcpy(b->name, head + 20, 31);
    b->nwaves = (int)n;
    b->streamed = (flags & 1) != 0;
    b->data_offset = data_off;
    for (i = 0; i < n; i++) {
        const uint8_t* t = table + i * 32;
        cma_wave* w = &b->waves[i];
        w->codec = t[0]; w->channels = t[1]; w->block_align = be16(t + 2);
        w->rate = be32(t + 4); w->frames = be32(t + 8); w->fpb = be32(t + 12);
        w->offset = be32(t + 16); w->size = be32(t + 20);
        w->loop_start = be32(t + 24); w->loop_length = be32(t + 28);
        w->nblocks = w->fpb ? (w->frames + w->fpb - 1) / w->fpb : 0;
        if (!wave_valid(w) || (w->codec == CODEC_VORBIS && !b->streamed) || data_off + (uint64_t)w->offset + w->size > (uint64_t)fsize) {
            if (bad++ < 4) cma_log("audio: %s: wave %u unusable (codec %u, %u ch, %u frames)\n", path, i, w->codec, w->channels, w->frames);
            w->frames = 0; w->nblocks = 0;
        }
        if (w->loop_start >= w->frames || w->loop_start + w->loop_length > w->frames) w->loop_length = 0;
    }
    if (b->streamed) {
        b->file = f;
        f = NULL;
    } else {
        mem = (size_t)(fsize - data_off);
        b->data = (uint8_t*)malloc(mem ? mem : 1);
        if (!b->data || cma_file_read_at(f, data_off, b->data, (uint32_t)mem) != (int64_t)mem) {
            cma_log("audio: %s: cannot load %u bytes\n", path, (unsigned)mem);
            goto fail;
        }
        b->data_size = mem;
        cma_file_close(f);
        f = NULL;
    }
    free(table);
    cma_log("audio: wave bank \"%s\" (%s): %u waves, %s, %.1f MB in memory\n", b->name, path, n,
            b->streamed ? "streamed from disk" : "in memory", (double)mem / 1048576.0);
    free(path);
    return (intptr_t)b;
fail:
    if (f) cma_file_close(f);
    free(table);
    if (b) { free(b->waves); free(b->data); free(b); }
    free(path);
    return 0;
}

int32_t cmaudio_bank_count(intptr_t bank) { return bank ? ((cma_bank*)bank)->nwaves : 0; }
int32_t cmaudio_bank_streamed(intptr_t bank) { return bank ? ((cma_bank*)bank)->streamed : 0; }
cil_string* cmaudio_bank_name(intptr_t bank) { return cil_string_from_utf8(bank ? ((cma_bank*)bank)->name : ""); }

int32_t cmaudio_wave_info(intptr_t bank, int32_t wave, int32_t* rate, int32_t* channels, int32_t* frames,
                          int32_t* loop_start, int32_t* loop_length)
{
    cma_bank* b = (cma_bank*)bank;
    const cma_wave* w;
    if (!b || wave < 0 || wave >= b->nwaves) return 0;
    w = &b->waves[wave];
    *rate = (int32_t)w->rate; *channels = w->channels; *frames = (int32_t)w->frames;
    *loop_start = (int32_t)w->loop_start; *loop_length = (int32_t)w->loop_length;
    return w->nblocks > 0;
}

intptr_t cmaudio_buffer_create(cil_array* data, int32_t offset, int32_t count, int32_t rate, int32_t channels,
                               int32_t bits, int32_t loop_start, int32_t loop_length)
{
    const uint8_t* src;
    cma_bank* b;
    cma_wave* w;
    int32_t bps = bits == 8 ? 1 : 2, frames, i, nblocks;
    int16_t* pcm;
    if (!E.ready || !data || channels < 1 || channels > 2 || rate <= 0 || offset < 0 || count <= 0 ||
        offset + count > cil_array_length(data))
        return 0;
    frames = count / (bps * channels);
    if (frames <= 0) return 0;
    nblocks = (frames + 1023) / 1024;
    b = (cma_bank*)calloc(1, sizeof(*b));
    if (!b) return 0;
    b->waves = (cma_wave*)calloc(1, sizeof(cma_wave));
    pcm = (int16_t*)calloc((size_t)nblocks * 1024 * channels, 2);
    if (!b->waves || !pcm) { free(b->waves); free(pcm); free(b); return 0; }
    src = (const uint8_t*)cil_array_data(data) + offset;
    for (i = 0; i < frames * channels; i++)
        pcm[i] = bps == 1 ? (int16_t)((src[i] - 128) << 8) : (int16_t)(src[2 * i] | (src[2 * i + 1] << 8));
    snprintf(b->name, sizeof(b->name), "buffer");
    b->nwaves = 1;
    b->data = (uint8_t*)pcm;
    b->data_size = (size_t)nblocks * 1024 * channels * 2;
    w = &b->waves[0];
    w->codec = CODEC_PCM16; w->channels = (uint8_t)channels; w->block_align = (uint16_t)(1024 * channels * 2);
    w->rate = (uint32_t)rate; w->frames = (uint32_t)frames; w->fpb = 1024; w->offset = 0;
    w->size = (uint32_t)b->data_size; w->nblocks = (uint32_t)nblocks;
    if (loop_length > 0 && loop_start >= 0 && loop_start + loop_length <= frames) {
        w->loop_start = (uint32_t)loop_start;
        w->loop_length = (uint32_t)loop_length;
    }
    return (intptr_t)b;
}

static void voice_free(cma_voice* v);

void cmaudio_bank_release(intptr_t bank)
{
    cma_bank* b = (cma_bank*)bank;
    int i;
    if (!b || !E.ready) return;
    cma_lock();
    for (i = 0; i < MAX_VOICES; i++)
        if (g_voices[i].state != VS_FREE && g_voices[i].bank == b) voice_free(&g_voices[i]);
    for (i = 0; i < MAX_STREAMS; i++)
        if (g_streams[i].used && g_streams[i].bank == b) { g_streams[i].used = 0; g_streams[i].gen++; }
    cma_unlock();
    while (b->file) {                         /* wait for a read in progress on this file */
        int busy;
        cma_lock();
        busy = g_reading == b->file;
        cma_unlock();
        if (!busy) break;
        cma_sleep_ms(1);
    }
    if (b->file) cma_file_close(b->file);
    free(b->data);
    free(b->waves);
    free(b);
}

/* ======================================================================== voices */

static void voice_free(cma_voice* v)
{
    if (v->state == VS_FREE) return;
    if (v->stream >= 0) { g_streams[v->stream].used = 0; g_streams[v->stream].gen++; }
    v->state = VS_FREE;
    v->stream = -1;
}

static cma_voice* voice_of(int32_t id)
{
    uint32_t slot = (uint32_t)id & 0xFF;
    cma_voice* v;
    if (id <= 0 || slot >= MAX_VOICES) return NULL;
    v = &g_voices[slot];
    if (v->state == VS_FREE || v->gen != ((uint32_t)id >> 8)) return NULL;
    return v;
}

int32_t cmaudio_voice_play(intptr_t bank, int32_t wave, int32_t loops, float volume, float pitch, float pan,
                           int32_t flags)
{
    cma_bank* b = (cma_bank*)bank;
    const cma_wave* w;
    cma_voice* v = NULL;
    int i, s = -1;
    int32_t id;
    if (!E.ready || !b || wave < 0 || wave >= b->nwaves) return 0;
    w = &b->waves[wave];
    if (w->nblocks == 0) return 0;
    cma_lock();
    E.plays++;
    for (i = 0; i < MAX_VOICES; i++) if (g_voices[i].state == VS_FREE) { v = &g_voices[i]; break; }
    if (!v) { E.voice_fail++; cma_unlock(); return 0; }
    if (b->streamed) {
        for (i = 0; i < MAX_STREAMS; i++) if (!g_streams[i].used) { s = i; break; }
        if (s < 0) { E.voice_fail++; cma_unlock(); return 0; }
        if (w->codec == CODEC_VORBIS && !g_vmem[s]) {     /* kept for the slot's later streams */
            g_vmem[s] = (uint8_t*)malloc(VORBIS_ARENA + VORBIS_IN);
            if (!g_vmem[s]) { E.voice_fail++; cma_unlock(); return 0; }
        }
    }
    memset(v, 0, offsetof(cma_voice, buf));
    memset(v->buf, 0, sizeof(int16_t) * HIST * 2);
    E.gen = (E.gen + 1) & 0x7FFFFF;
    if (E.gen == 0) E.gen = 1;
    v->gen = E.gen;
    v->bank = b;
    v->w = w;
    v->stream = s;
    v->loops_left = loops < 0 ? 0 : loops > 255 ? 255 : loops;
    if ((flags & CMAUDIO_FLAG_REGION) && w->loop_length) { v->ls = w->loop_start; v->le = w->loop_start + w->loop_length; }
    else { v->ls = 0; v->le = w->frames; }
    v->cursor = 0;
    v->pos = HIST;
    v->vol = volume; v->pitch = pitch; v->pan = pan;
    v->fresh = 1;
    v->ftype = -1;
    v->paused = (flags & CMAUDIO_FLAG_PAUSED) != 0;
    v->group = (flags & CMAUDIO_FLAG_GROUP) ? E.group_open : 0;
    v->state = (b->streamed || v->group) ? VS_PENDING : VS_PLAYING;
    if (s >= 0) {
        cma_stream* st = &g_streams[s];
        st->used = 1; st->gen++; st->bank = b; st->w = w; st->eof = 0; st->wr = st->rd = 0;
        st->loops_left = v->loops_left;
        st->first_block = v->ls / w->fpb;
        st->last_block = (v->le - 1) / w->fpb;
        st->next_block = 0;
    }
    id = (int32_t)((v->gen << 8) | (uint32_t)(v - g_voices));
    cma_unlock();
    return id;
}

void cmaudio_voice_set(int32_t id, float volume, float pitch, float pan)
{
    cma_voice* v;
    if (!E.ready) return;
    cma_lock();
    if ((v = voice_of(id)) != NULL) { v->vol = volume; v->pitch = pitch; v->pan = pan; }
    cma_unlock();
}

void cmaudio_voice_filter(int32_t id, int32_t type, float frequency, float one_over_q)
{
    cma_voice* v;
    float f;
    if (!E.ready) return;
    cma_lock();
    if ((v = voice_of(id)) != NULL) {
        if (type < 0 || type > 3) v->ftype = -1;
        else {
            if (v->ftype != type) { v->lp[0] = v->lp[1] = v->bp[0] = v->bp[1] = 0.0f; }
            v->ftype = type;
            f = frequency / (float)CMA_RATE;
            if (f < 0.0f) f = 0.0f;
            if (f > 0.5f) f = 0.5f;
            v->fF = 2.0f * sinf(3.14159265f * f);
            if (v->fF > 1.0f) v->fF = 1.0f;          /* XAUDIO2_MAX_FILTER_FREQUENCY */
            v->fQ = one_over_q < 0.0f ? 0.0f : one_over_q > 1.5f ? 1.5f : one_over_q;   /* XAUDIO2_MAX_FILTER_ONEOVERQ */
        }
    }
    cma_unlock();
}

void cmaudio_voice_pause(int32_t id, int32_t paused)
{
    cma_voice* v;
    if (!E.ready) return;
    cma_lock();
    if ((v = voice_of(id)) != NULL) v->paused = paused != 0;
    cma_unlock();
}

void cmaudio_voice_stop(int32_t id)
{
    cma_voice* v;
    if (!E.ready) return;
    cma_lock();
    if ((v = voice_of(id)) != NULL) {
        if (v->state != VS_PLAYING || v->paused || v->fresh) voice_free(v);
        else v->stopping = 1;       /* one more block, ramped to silence */
    }
    cma_unlock();
}

void cmaudio_voice_end_loop(int32_t id)
{
    cma_voice* v;
    if (!E.ready) return;
    cma_lock();
    if ((v = voice_of(id)) != NULL) {
        v->loops_left = 0;
        if (v->stream >= 0) g_streams[v->stream].loops_left = 0;
    }
    cma_unlock();
}

int32_t cmaudio_voice_state(int32_t id)
{
    cma_voice* v;
    int32_t st;
    if (!E.ready) return CMAUDIO_STOPPED;
    cma_lock();
    v = voice_of(id);
    if (!v || v->stopping) st = CMAUDIO_STOPPED;
    else if (v->state == VS_PENDING) st = v->paused ? CMAUDIO_PAUSED : CMAUDIO_STARTING;
    else st = v->paused ? CMAUDIO_PAUSED : CMAUDIO_PLAYING;
    cma_unlock();
    return st;
}

/* ======================================================================== streams */

static int stream_primed(const cma_voice* v)
{
    const cma_stream* s;
    uint32_t need;
    if (v->stream < 0) return 1;
    s = &g_streams[v->stream];
    need = s->last_block - s->first_block + 1;
    if (v->loops_left == 0) need = s->last_block + 1;
    if (need > PRIME_BLOCKS) need = PRIME_BLOCKS;
    return s->eof || s->wr - s->rd >= need;
}

/* pending voices: ungrouped ones start when their stream has data; a group starts once it is
   closed (cmaudio_update) and every voice in it has data, so stems stay sample-aligned */
static void start_pending(void)
{
    int i, j;
    for (i = 0; i < MAX_VOICES; i++) {
        cma_voice* v = &g_voices[i];
        int ok = 1;
        if (v->state != VS_PENDING) continue;
        if (v->group == 0) { if (stream_primed(v)) v->state = VS_PLAYING; continue; }
        if (v->group == E.group_open) continue;
        for (j = 0; j < MAX_VOICES && ok; j++) {
            cma_voice* u = &g_voices[j];
            if (u->state == VS_PENDING && u->group == v->group && !stream_primed(u)) ok = 0;
        }
        if (!ok) continue;
        for (j = 0; j < MAX_VOICES; j++)
            if (g_voices[j].state == VS_PENDING && g_voices[j].group == v->group) g_voices[j].state = VS_PLAYING;
    }
}

/* ---------------------------------------------------------------- Vorbis (stream thread only) */

typedef struct {
    uint32_t gen;                /* stream generation this decoder serves */
    stb_vorbis* v;
    const cma_wave* w;
    uint32_t in_pos;             /* next byte of the Ogg file to read */
    int in_len, in_off;          /* bytes in the input buffer / consumed */
    float** out;                 /* decoded samples of the last frame, per channel */
    int out_n, out_off, out_ch;
    uint32_t frame;              /* source frame of the next output sample */
    int ended;
} cma_vdec;

static cma_vdec g_vdec[MAX_STREAMS];

/* more compressed input: 1 read, 0 end of the file, -1 error */
static int vd_fill(cma_vdec* d, uint8_t* in, cma_file* file, uint64_t base)
{
    uint32_t room, n;
    if (d->in_off > 0) {
        memmove(in, in + d->in_off, (size_t)(d->in_len - d->in_off));
        d->in_len -= d->in_off;
        d->in_off = 0;
    }
    if (d->in_pos >= d->w->size) return 0;
    room = VORBIS_IN - (uint32_t)d->in_len;
    if (room == 0) return -1;
    n = d->w->size - d->in_pos;
    if (n > room) n = room;
    if (cma_file_read_at(file, base + d->in_pos, in + d->in_len, n) != (int64_t)n) return -1;
    d->in_len += (int)n;
    d->in_pos += n;
    return 1;
}

static int vd_open(cma_vdec* d, uint32_t gen, const cma_wave* w, uint8_t* mem, cma_file* file, uint64_t base)
{
    stb_vorbis_alloc a;
    int used = 0, err = 0, r;
    if (d->v) stb_vorbis_close(d->v);        /* with an arena this frees nothing */
    memset(d, 0, sizeof(*d));
    d->gen = gen;
    d->w = w;
    a.alloc_buffer = (char*)mem;
    a.alloc_buffer_length_in_bytes = VORBIS_ARENA;
    for (;;) {
        r = vd_fill(d, mem + VORBIS_ARENA, file, base);
        if (r < 0) return -1;
        d->v = stb_vorbis_open_pushdata(mem + VORBIS_ARENA, d->in_len, &used, &err, &a);
        if (d->v) { d->in_off = used; return 0; }
        if (err != VORBIS_need_more_data || r == 0) return -1;
    }
}

/* decoded samples available: 1, 0 end of the stream, -1 error */
static int vd_more(cma_vdec* d, uint8_t* mem, cma_file* file, uint64_t base)
{
    while (d->out_off >= d->out_n) {
        int ch = 0, n = 0, used, r;
        float** out = NULL;
        if (d->ended) return 0;
        used = stb_vorbis_decode_frame_pushdata(d->v, mem + VORBIS_ARENA + d->in_off, d->in_len - d->in_off, &ch, &out, &n);
        if (used == 0) {
            r = vd_fill(d, mem + VORBIS_ARENA, file, base);
            if (r < 0) return -1;
            if (r == 0) { d->ended = 1; return 0; }
            continue;
        }
        d->in_off += used;
        if (n > 0 && ch > 0) { d->out = out; d->out_n = n; d->out_off = 0; d->out_ch = ch; }
    }
    return 1;
}

/* n blocks of 16-bit PCM (host order) starting at block `first` into dst: 0 ok, -1 error */
static int vorbis_blocks(int si, uint32_t gen, const cma_wave* w, uint8_t* mem, cma_file* file, uint64_t base,
                         uint32_t first, uint32_t n, uint8_t* dst)
{
    cma_vdec* d = &g_vdec[si];
    uint32_t target = first * VORBIS_FPB, f, end = target + n * VORBIS_FPB;
    int16_t* o = (int16_t*)dst;
    int ch = w->channels, c, r;
    if (d->gen != gen || d->w != w || !d->v || d->frame > target)
        if (vd_open(d, gen, w, mem, file, base) != 0) { d->gen = 0; return -1; }
    while (d->frame < target) {            /* skip to the block */
        uint32_t k;
        if ((r = vd_more(d, mem, file, base)) < 0) { d->gen = 0; return -1; }
        if (r == 0) break;
        k = (uint32_t)(d->out_n - d->out_off);
        if (k > target - d->frame) k = target - d->frame;
        d->out_off += (int)k;
        d->frame += k;
    }
    for (f = target; f < end; f++, o += ch) {
        if (d->frame == f && f < w->frames) {
            if ((r = vd_more(d, mem, file, base)) < 0) { d->gen = 0; return -1; }
            if (r > 0) {
                for (c = 0; c < ch; c++) {
                    float x = d->out[c < d->out_ch ? c : d->out_ch - 1][d->out_off] * 32767.0f;
                    o[c] = (int16_t)(x > 32767.0f ? 32767 : x < -32768.0f ? -32768 : (int)x);
                }
                d->out_off++;
                d->frame++;
                continue;
            }
        }
        for (c = 0; c < ch; c++) o[c] = 0;   /* past the end of the decoded stream */
    }
    return 0;
}

static void stream_thread(void* arg)
{
    static uint8_t tmp[READ_BLOCKS * SLOT_BYTES];
    (void)arg;
    while (!E.quit) {
        int i, did = 0;
        for (i = 0; i < MAX_STREAMS; i++) {
            cma_stream* s = &g_streams[i];
            uint32_t gen, n, first, room, j, align;
            uint64_t off;
            cma_file* file;
            int64_t got;
            cma_lock();
            if (!s->used || s->eof || s->wr - s->rd >= STREAM_SLOTS || !s->w) { cma_unlock(); continue; }
            if (s->next_block > s->last_block) {
                if (s->loops_left) {
                    if (s->loops_left != 255) s->loops_left--;
                    s->next_block = s->first_block;
                } else {
                    s->eof = 1;
                    cma_unlock();
                    continue;
                }
            }
            gen = s->gen;
            room = STREAM_SLOTS - (s->wr - s->rd);
            n = s->last_block + 1 - s->next_block;
            if (n > room) n = room;
            if (n > READ_BLOCKS) n = READ_BLOCKS;
            align = s->w->block_align;
            first = s->next_block;
            file = s->bank->file;
            g_reading = file;
            if (s->w->codec == CODEC_VORBIS) {
                const cma_wave* w = s->w;
                uint8_t* mem = g_vmem[i];
                off = s->bank->data_offset + w->offset;
                cma_unlock();
                got = mem && vorbis_blocks(i, gen, w, mem, file, off, first, n, tmp) == 0 ? (int64_t)n * align : -1;
            } else {
                off = s->bank->data_offset + s->w->offset + (uint64_t)first * align;
                cma_unlock();
                got = cma_file_read_at(file, off, tmp, n * align);
            }
            cma_lock();
            g_reading = NULL;
            if (s->used && s->gen == gen) {
                if (got != (int64_t)n * align) {
                    E.stream_errors++;
                    s->eof = 1;
                } else {
                    for (j = 0; j < n; j++) {
                        uint32_t slot = (s->wr + j) % STREAM_SLOTS;
                        memcpy(s->data + slot * SLOT_BYTES, tmp + j * align, align);
                        s->slot_block[slot] = first + j;
                    }
                    s->wr += n;
                    s->next_block += n;
                }
            }
            cma_unlock();
            did = 1;
        }
        if (!did) cma_sleep_ms(4);
    }
}

/* ======================================================================== decoding */

static const int16_t ima_steps[89] = {
    7, 8, 9, 10, 11, 12, 13, 14, 16, 17, 19, 21, 23, 25, 28, 31, 34, 37, 41, 45, 50, 55, 60, 66, 73, 80, 88, 97,
    107, 118, 130, 143, 157, 173, 190, 209, 230, 253, 279, 307, 337, 371, 408, 449, 494, 544, 598, 658, 724, 796,
    876, 963, 1060, 1166, 1282, 1411, 1552, 1707, 1878, 2066, 2272, 2499, 2749, 3024, 3327, 3660, 4026, 4428, 4871,
    5358, 5894, 6484, 7132, 7845, 8630, 9493, 10442, 11487, 12635, 13899, 15289, 16818, 18500, 20350, 22385, 24623,
    27086, 29794, 32767 };
static const int8_t ima_index[8] = { -1, -1, -1, -1, 2, 4, 6, 8 };

/* Microsoft IMA ADPCM block: per channel {int16 LE first sample, u8 step index, 0}, then groups
   of 4 bytes per channel (8 samples, low nibble first). The difference is
   ((2n+1) * step) >> 3, the reconstruction FFmpeg's encoder tracks (content/xma_banks.py). */
static void decode_ima(const uint8_t* src, int ch, int frames, int16_t* dst)
{
    int pred[2], idx[2], c, k;
    const uint8_t* p = src + 4 * ch;
    for (c = 0; c < ch; c++) {
        pred[c] = (int16_t)(src[4 * c] | (src[4 * c + 1] << 8));
        idx[c] = src[4 * c + 2] > 88 ? 88 : src[4 * c + 2];
        dst[c] = (int16_t)pred[c];
    }
    for (k = 1; k < frames; k += 8, p += 4 * ch) {
        for (c = 0; c < ch; c++) {
            const uint8_t* q = p + 4 * c;
            int s, b;
            for (s = 0; s < 8; s++) {
                int nib = (q[s >> 1] >> ((s & 1) * 4)) & 15;
                int step = ima_steps[idx[c]];
                int d = ((2 * (nib & 7) + 1) * step) >> 3;
                b = nib & 8 ? pred[c] - d : pred[c] + d;
                pred[c] = b < -32768 ? -32768 : b > 32767 ? 32767 : b;
                idx[c] += ima_index[nib & 7];
                if (idx[c] < 0) idx[c] = 0; else if (idx[c] > 88) idx[c] = 88;
                if (k + s < frames) dst[(k + s) * ch + c] = (int16_t)pred[c];
            }
        }
    }
}

static void decode_block(const cma_wave* w, const uint8_t* src, int frames, int16_t* dst)
{
    int i, n = frames * w->channels;
    if (w->codec == CODEC_IMA) decode_ima(src, w->channels, frames, dst);
    else if (w->codec == CODEC_PCM16BE) for (i = 0; i < n; i++) dst[i] = (int16_t)((src[2 * i] << 8) | src[2 * i + 1]);
    else memcpy(dst, src, (size_t)n * 2);
}

static int16_t g_scratch[MAX_FPB * 2];

/* Next source frames into buf after the history: 1 done, 0 finished, -1 stream not ready */
static int voice_refill(cma_voice* v)
{
    const cma_wave* w = v->w;
    const uint8_t* src = NULL;
    uint32_t bi, off, bframes, take;
    int ch = w->channels;
    if (v->cursor >= v->le) {
        if (v->loops_left > 0) {
            if (v->loops_left != 255) v->loops_left--;
            v->cursor = v->ls;
        } else goto finished;
    }
    bi = v->cursor / w->fpb;
    off = v->cursor % w->fpb;
    bframes = w->frames - bi * w->fpb < w->fpb ? w->frames - bi * w->fpb : w->fpb;
    if (v->stream >= 0) {
        cma_stream* s = &g_streams[v->stream];
        for (;;) {
            if (s->rd == s->wr) {
                if (!s->eof) { E.stream_underruns++; return -1; }
                goto finished;
            }
            if (s->slot_block[s->rd % STREAM_SLOTS] == bi) break;
            s->rd++;                      /* not the block this voice needs (cannot happen) */
            E.ring_skips++;
        }
        src = s->data + (s->rd % STREAM_SLOTS) * SLOT_BYTES;
        decode_block(w, src, (int)bframes, g_scratch);
        s->rd++;
    } else {
        src = v->bank->data + w->offset + (size_t)bi * w->block_align;
        decode_block(w, src, (int)bframes, g_scratch);
    }
    take = bframes - off;
    if (take > v->le - v->cursor) take = v->le - v->cursor;
    memmove(v->buf, v->buf + v->n * ch, sizeof(int16_t) * HIST * ch);
    memcpy(v->buf + HIST * ch, g_scratch + off * ch, sizeof(int16_t) * take * ch);
    v->pos -= v->n;
    v->n = (int)take;
    v->cursor += take;
    return 1;
finished:
    if (v->tail_done) return 0;
    memmove(v->buf, v->buf + v->n * ch, sizeof(int16_t) * HIST * ch);
    memset(v->buf + HIST * ch, 0, sizeof(int16_t) * HIST * ch);      /* ring out the interpolator */
    v->pos -= v->n;
    v->n = HIST;
    v->tail_done = 1;
    return 1;
}

/* ======================================================================== mixer */

static void target_gains(const cma_voice* v, float* l, float* r)
{
    float vol = v->stopping ? 0.0f : v->vol * E.master, pan = v->pan;
    if (pan < -1.0f) pan = -1.0f;
    if (pan > 1.0f) pan = 1.0f;
    *l = vol * (pan > 0.0f ? 1.0f - pan : 1.0f);
    *r = vol * (pan < 0.0f ? 1.0f + pan : 1.0f);
}

static void mix_voice(cma_voice* v, float* acc, int frames)
{
    const cma_wave* w = v->w;
    int ch = w->channels, i, c, r = 1;
    float tl, tr, gl, gr, dl, dr;
    double step, pitch = v->pitch;
    if (pitch < 0.0625) pitch = 0.0625;
    if (pitch > 16.0) pitch = 16.0;
    step = (double)w->rate * pitch / (double)CMA_RATE;
    target_gains(v, &tl, &tr);
    if (v->fresh) { v->gl = tl; v->gr = tr; v->fresh = 0; }
    gl = v->gl; gr = v->gr;
    dl = (tl - gl) / (float)frames;
    dr = (tr - gr) / (float)frames;
    for (i = 0; i < frames; i++) {
        float x[2];
        int k;
        float t;
        while (v->pos >= v->n + 1) {
            r = voice_refill(v);
            if (r <= 0) break;
        }
        if (r <= 0) break;
        k = (int)v->pos;
        t = (float)(v->pos - k);
        for (c = 0; c < ch; c++) {
            float xm1 = v->buf[(k - 1) * ch + c], x0 = v->buf[k * ch + c];
            float x1 = v->buf[(k + 1) * ch + c], x2 = v->buf[(k + 2) * ch + c];
            float c1 = 0.5f * (x1 - xm1);
            float c2 = xm1 - 2.5f * x0 + 2.0f * x1 - 0.5f * x2;
            float c3 = 0.5f * (x2 - xm1) + 1.5f * (x0 - x1);
            float y = (((c3 * t + c2) * t + c1) * t + x0) * (1.0f / 32768.0f);
            if (v->ftype >= 0) {          /* XAudio2's state-variable filter */
                float hp;
                v->lp[c] += v->fF * v->bp[c];
                hp = y - v->lp[c] - v->fQ * v->bp[c];
                v->bp[c] += v->fF * hp;
                y = v->ftype == 0 ? v->lp[c] : v->ftype == 1 ? v->bp[c] : v->ftype == 2 ? hp : hp + v->lp[c];
            }
            x[c] = y;
        }
        gl += dl;
        gr += dr;
        if (ch == 1) { acc[2 * i] += x[0] * gl; acc[2 * i + 1] += x[0] * gr; }
        else { acc[2 * i] += x[0] * gl; acc[2 * i + 1] += x[1] * gr; }
        v->pos += step;
    }
    v->gl = tl;
    v->gr = tr;
    if (r == 0 || v->stopping) voice_free(v);   /* r < 0: stream late, try again next block */
}

void cma_render(float* out, int frames)
{
    static float acc[CMA_BLOCK * 2];
    int i, voices = 0;
    int64_t t0 = cma_now_us();
    if (frames > CMA_BLOCK) frames = CMA_BLOCK;
    memset(acc, 0, sizeof(float) * 2 * (size_t)frames);
    cma_lock();
    if (E.ready && !E.quit) {
        start_pending();
        for (i = 0; i < MAX_VOICES; i++) {
            cma_voice* v = &g_voices[i];
            if (v->state == VS_FREE) continue;
            voices++;
            if (v->state != VS_PLAYING || v->paused) continue;
            mix_voice(v, acc, frames);
        }
        if (voices > E.peak_voices) E.peak_voices = voices;
    }
    for (i = 0; i < 2 * frames; i++) {
        float x = acc[i], ax;
        if (x > 1.0f) x = 1.0f; else if (x < -1.0f) x = -1.0f;
        out[i] = x;
        ax = x < 0 ? -x : x;
        if (ax > E.peak) E.peak = ax;
        E.sumsq += (double)x * x;
    }
    E.nsamples += (uint64_t)(2 * frames);
    E.blocks++;
    E.frames += (uint64_t)frames;
#if !defined(__PPU__)
    if (g_dump) {
        int16_t pcm[CMA_BLOCK * 2];
        for (i = 0; i < 2 * frames; i++) pcm[i] = (int16_t)(out[i] * 32767.0f);
        fwrite(pcm, 4, (size_t)frames, g_dump);
        g_dump_frames += (uint32_t)frames;
        if (g_dump_frames % (CMA_RATE * 2) < (uint32_t)frames) dump_header();
    }
#endif
    E.render_us += cma_now_us() - t0;
    E.render_blocks++;
    cma_unlock();
}

/* ======================================================================== update + statistics */

void cmaudio_update(void)
{
    int voices = 0, streams = 0, i, peak_voices;
    uint64_t blocks, ns;
    double sumsq, rms;
    float peak;
    uint32_t vf, su, se, plays, skips;
    int64_t rus;
    uint32_t rb;
    if (!E.ready) return;
    cma_lock();
    E.group_open++;
    if (E.group_open == 0) E.group_open = 1;
    E.updates++;
    if (E.log_every <= 0 || E.updates % (uint32_t)E.log_every != 0) { cma_unlock(); return; }
    for (i = 0; i < MAX_VOICES; i++) if (g_voices[i].state != VS_FREE) voices++;
    for (i = 0; i < MAX_STREAMS; i++) if (g_streams[i].used) streams++;
    blocks = E.blocks; sumsq = E.sumsq; ns = E.nsamples; peak = E.peak; peak_voices = E.peak_voices;
    vf = E.voice_fail; su = E.stream_underruns; plays = E.plays; se = E.stream_errors; skips = E.ring_skips;
    rus = E.render_us; rb = E.render_blocks;
    E.sumsq = 0; E.nsamples = 0; E.peak = 0; E.peak_voices = 0; E.render_us = 0; E.render_blocks = 0;
    cma_unlock();
    rms = ns ? sqrt(sumsq / (double)ns) : 0.0;
    cma_log("audio: update %u, %.1f s mixed, device underruns %u, stream underruns %u, read errors %u, ring skips %u, "
            "voices %d (peak %d, %u played, %u refused), streams %d, rms %.1f dBFS, peak %.1f dBFS, mix %.0f us/block\n",
            E.updates, (double)blocks * CMA_BLOCK / CMA_RATE, cma_device_underruns(), su, se, skips, voices,
            peak_voices, plays, vf, streams, rms > 0 ? 20.0 * log10(rms) : -120.0,
            peak > 0 ? 20.0 * log10(peak) : -120.0, rb ? (double)rus / rb : 0.0);
}
