/*
 * cil_gc.c - non-moving mark & sweep collector for several mutator threads.
 *
 *  - Every object is a separate malloc block: [cil_gchdr][object]. Each thread links the
 *    objects it allocates into its own list (its allocation context, no lock); a collection
 *    merges every list into the global one. cil_gchdr.info holds size << 2 | mark bits.
 *  - Stop the world at safepoints: the collecting thread sets cil_gc_pending and waits until
 *    every other thread is parked (at a poll that cil2c emits on loop back-edges and at the
 *    entry of methods that call, or in an allocation) or in a safe region (a blocking call:
 *    Thread.Sleep, Monitor waits, Join). lv2 has no signals, so stopping is cooperative.
 *  - Roots: static fields (tables emitted by cil2c), extra registered slots, every thread's
 *    managed Thread object and [ThreadStatic] block, and every thread's C stack, scanned
 *    conservatively from the address recorded when it stopped to its base, plus the callee-
 *    saved registers it spilled (setjmp) when it stopped. Interior pointers count.
 *  - Heap objects are traced precisely using the reference offsets in cil_type.
 *  - Sweep frees unmarked blocks. Collection happens when the bytes allocated since the last
 *    collection exceed a threshold (max(4 MB, live bytes)).
 */
#include "cil_runtime.h"
#include <stdio.h>
#include <stdlib.h>

#ifdef _MSC_VER
#pragma warning(disable: 4324)   /* cil_thread is padded for jmp_buf's 16-byte alignment: intended */
#endif

#define GC_SIZE(h) ((size_t)((h)->info >> 2))

/* thread states */
enum { TS_STARTING = 0, TS_RUNNING = 1, TS_SAFE = 2, TS_PARKED = 3, TS_COLLECTING = 4 };

/* allocation bytes a thread accumulates before it reports them to the global counter */
#define GC_REPORT_CHUNK ((size_t)32 << 10)

struct cil_thread {
    struct cil_thread* next;
    char* stack_base;              /* highest address of the stack that holds managed frames */
    char* stack_lo;                /* when stopped: the lowest address in use */
    jmp_buf regs;                  /* when in a safe region: callee-saved registers */
    volatile int32_t state;
    int32_t foreground;            /* counts toward the foreground threads the process waits for */
    cil_gchdr* objects;            /* allocation context: objects allocated since the last collection */
    size_t count, bytes;
    size_t unreported;             /* bytes not yet added to g_since */
    void* managed;                 /* System.Threading.Thread object (root) */
    char* tls;                     /* [ThreadStatic] block of this thread, scanned conservatively */
    size_t tls_size;
    cil_fnptr entry;               /* managed entry point, called with `managed` */
};

static CIL_THREAD_LOCAL cil_thread* t_self;
volatile int32_t cil_gc_pending;

static cil_mutex g_lock;           /* thread list, thread states, collections */
static cil_cond g_stopped;         /* a thread stopped (parked or entered a safe region) */
static cil_cond g_resume;          /* a collection finished */
static cil_cond g_exited;          /* a foreground thread exited */
static cil_thread* g_threads;
static int g_initialized;
static int32_t g_foreground;       /* running foreground threads other than the main thread */

static cil_gchdr* g_objects;       /* all objects as of the last collection, plus those of exited threads */
static size_t g_count;
static size_t g_live_bytes;        /* after the last collection (+ exited threads' allocations) */
static volatile int64_t g_since;   /* bytes allocated since the last collection (reported in chunks) */
static size_t g_threshold = (size_t)4 << 20;
static size_t g_min_threshold = (size_t)4 << 20;

static void** const* g_ref_roots;
static size_t g_n_ref_roots;
static const cil_vtroot* g_vt_roots;
static size_t g_n_vt_roots;
static void** g_extra_roots[64];
static size_t g_n_extra;

static void** g_mark_stack;
static size_t g_mark_top, g_mark_cap;

static cil_gchdr** g_sorted;       /* objects sorted by address, rebuilt per collection */
static uintptr_t g_heap_lo, g_heap_hi;

static size_t g_collections, g_freed_objects, g_freed_bytes;
static int64_t g_pause_ticks, g_pause_max;

/* ---------------------------------------------------------------- threads */

static void gc_init_locks(void)
{
    if (g_initialized) return;
    cil_mutex_init(&g_lock);
    cil_cond_init(&g_stopped, &g_lock);
    cil_cond_init(&g_resume, &g_lock);
    cil_cond_init(&g_exited, &g_lock);
    g_initialized = 1;
}

static void attach_current(cil_thread* th, void* stack_base)
{
    th->stack_base = (char*)stack_base;
    th->tls = (char*)cil_glue_tls_block();
    th->tls_size = cil_glue_tls_size();
    t_self = th;
    cil_mutex_lock(&g_lock);
    while (cil_gc_pending) cil_cond_wait(&g_resume, &g_lock);   /* never join during a collection */
    th->state = TS_RUNNING;
    cil_mutex_unlock(&g_lock);
}

void cil_gc_set_stack_base(void* base)
{
    const char* s;
    cil_thread* th;
    gc_init_locks();
    s = cil_platform_getenv("CIL2C_GC_THRESHOLD");
    if (s && *s) {
        long v = atol(s);
        if (v > 0) g_min_threshold = g_threshold = (size_t)v;
    }
    /* the main thread */
    th = (cil_thread*)calloc(1, sizeof(cil_thread));
    if (!th) { fputs("cil gc: out of memory (thread)\n", stderr); abort(); }
    th->state = TS_STARTING;
    cil_mutex_lock(&g_lock);
    th->next = g_threads;
    g_threads = th;
    cil_mutex_unlock(&g_lock);
    attach_current(th, base);
}

cil_thread* cil_thread_self(void) { return t_self; }

void* cil_thread_managed(void) { return t_self ? t_self->managed : NULL; }
void cil_thread_set_managed(void* thread_object) { if (t_self) t_self->managed = thread_object; }

static void thread_trampoline(void* p)
{
    cil_thread* th = (cil_thread*)p;
    void* stack_base = NULL;
    attach_current(th, (void*)&stack_base);
    ((void (*)(void*))th->entry)(th->managed);
    cil_thread_exit_current();
}

int32_t cil_thread_create(void* thread_object, intptr_t entry, int32_t stack_size, uint8_t background)
{
    cil_thread* th = (cil_thread*)calloc(1, sizeof(cil_thread));
    if (!th) return -1;
    th->state = TS_STARTING;          /* not scanned until it runs; its Thread object is a root */
    th->managed = thread_object;
    th->entry = (cil_fnptr)entry;
    th->foreground = background ? 0 : 1;
    cil_mutex_lock(&g_lock);
    th->next = g_threads;
    g_threads = th;
    if (th->foreground) g_foreground++;
    cil_mutex_unlock(&g_lock);
    if (cil_thread_start(thread_trampoline, th, stack_size > 0 ? (size_t)stack_size : 0) != 0) {
        cil_thread** link;
        cil_mutex_lock(&g_lock);
        for (link = &g_threads; *link; link = &(*link)->next)
            if (*link == th) { *link = th->next; break; }
        if (th->foreground) g_foreground--;
        cil_mutex_unlock(&g_lock);
        free(th);
        return -1;
    }
    return 0;
}

/* Thread.IsBackground set by a running thread on itself (before Start it is passed to
   cil_thread_create). The main thread never counts as a foreground thread here. */
void cil_thread_set_background(uint8_t background)
{
    cil_thread* th = t_self;
    if (!th) return;
    cil_mutex_lock(&g_lock);
    if (th->foreground && background) { th->foreground = 0; g_foreground--; cil_cond_broadcast(&g_exited); }
    cil_mutex_unlock(&g_lock);
}

/* The calling thread's body returned: its objects go to the global list, it leaves the list. */
void cil_thread_exit_current(void)
{
    cil_thread* th = t_self;
    cil_thread** link;
    if (!th) return;
    cil_gc_enter_safe();               /* a collection may run while we wait for the lock */
    cil_mutex_lock(&g_lock);
    for (link = &g_threads; *link; link = &(*link)->next)
        if (*link == th) { *link = th->next; break; }
    if (th->objects) {
        cil_gchdr* h = th->objects;
        while (h->next) h = h->next;
        h->next = g_objects;
        g_objects = th->objects;
        g_count += th->count;
        g_live_bytes += th->bytes;
    }
    if (th->foreground) { g_foreground--; cil_cond_broadcast(&g_exited); }
    cil_cond_broadcast(&g_stopped);    /* a collector may be waiting for this thread */
    cil_mutex_unlock(&g_lock);
    t_self = NULL;
    free(th);
}

void cil_thread_wait_foreground(void)
{
    if (!g_initialized) return;
    cil_gc_enter_safe();
    cil_mutex_lock(&g_lock);
    while (g_foreground > 0) cil_cond_wait(&g_exited, &g_lock);
    cil_mutex_unlock(&g_lock);
    cil_gc_leave_safe();
}

/* Safe regions: the thread runs native code that does not touch the managed heap (a blocking
   call); collections may proceed meanwhile. Its registers and stack top are recorded here. */
CIL_NOINLINE void cil_gc_enter_safe(void)
{
    cil_thread* th = t_self;
    char here = 0;
    if (!th) return;
    CIL_SPILL_REGISTERS();
    setjmp(th->regs);
    th->stack_lo = &here;
    cil_mutex_lock(&g_lock);
    th->state = TS_SAFE;
    cil_cond_broadcast(&g_stopped);
    cil_mutex_unlock(&g_lock);
}

void cil_gc_leave_safe(void)
{
    cil_thread* th = t_self;
    if (!th) return;
    cil_mutex_lock(&g_lock);
    while (cil_gc_pending) cil_cond_wait(&g_resume, &g_lock);
    th->state = TS_RUNNING;
    cil_mutex_unlock(&g_lock);
}

/* Park at a safepoint until the collection in progress is done. The caller's frame holds the
   spilled registers (jmp_buf), so the stack range from here up covers them. */
static CIL_NOINLINE void park_inner(void* regs)
{
    cil_thread* th = t_self;
    char here = 0;
    th->stack_lo = (char*)regs < &here ? (char*)regs : &here;
    cil_mutex_lock(&g_lock);
    while (cil_gc_pending) {
        th->state = TS_PARKED;
        cil_cond_broadcast(&g_stopped);
        cil_cond_wait(&g_resume, &g_lock);
    }
    th->state = TS_RUNNING;
    cil_mutex_unlock(&g_lock);
}

void cil_gc_poll_slow(void)
{
    jmp_buf regs;
    if (!t_self) return;
    CIL_SPILL_REGISTERS();
    if (setjmp(regs) == 0) park_inner(&regs);
}

/* ---------------------------------------------------------------- roots and allocation */

void cil_gc_set_roots(void** const* refs, size_t nrefs, const cil_vtroot* vts, size_t nvts)
{
    g_ref_roots = refs; g_n_ref_roots = nrefs;
    g_vt_roots = vts; g_n_vt_roots = nvts;
}

void cil_gc_add_root(void** slot)
{
    cil_mutex_lock(&g_lock);
    if (g_n_extra == sizeof(g_extra_roots) / sizeof(g_extra_roots[0])) {
        fputs("cil gc: too many extra roots\n", stderr);
        abort();
    }
    g_extra_roots[g_n_extra++] = slot;
    cil_mutex_unlock(&g_lock);
}

static CIL_NORETURN void no_thread(void)
{
    fputs("cil gc: allocation from a thread the runtime does not know\n", stderr);
    abort();
}

void* cil_gc_alloc(const cil_type* t, size_t size)
{
    cil_thread* th = t_self;
    cil_gchdr* h;
    if (!th) no_thread();
    if (th->unreported + size >= GC_REPORT_CHUNK) {
        int64_t since = cil_atomic_add64(&g_since, (int64_t)(th->unreported + size));
        th->unreported = 0;
        if ((size_t)since > g_threshold) cil_gc_collect();
        else if (cil_gc_pending) cil_gc_poll_slow();
    } else {
        th->unreported += size;
        if (CIL_UNLIKELY(cil_gc_pending)) cil_gc_poll_slow();
    }
    h = (cil_gchdr*)calloc(1, sizeof(cil_gchdr) + size);
    if (!h) {
        cil_gc_collect();
        h = (cil_gchdr*)calloc(1, sizeof(cil_gchdr) + size);
        if (!h) { fputs("cil gc: out of memory\n", stderr); abort(); }
    }
    h->info = (uintptr_t)size << 2;
    ((cil_object*)(h + 1))->type = t;
    h->next = th->objects;
    th->objects = h;
    th->count++;
    th->bytes += size;
    return h + 1;
}

int64_t cil_gc_total_memory(void)
{
    int64_t n = (int64_t)g_live_bytes;
    cil_thread* th;
    cil_mutex_lock(&g_lock);
    for (th = g_threads; th; th = th->next) n += (int64_t)th->bytes;
    cil_mutex_unlock(&g_lock);
    return n;
}

size_t cil_gc_stack_depth(void)
{
    volatile char here = 0;
    const char* p = (const char*)&here;
    const char* b = t_self ? t_self->stack_base : NULL;
    if (!b) return 0;
    return (size_t)(b > p ? b - p : p - b);
}

/* ---------------------------------------------------------------- mark */

static const cil_type* g_scanning;     /* object being traced, for the diagnostic below */

static void mark(void* p)
{
    cil_gchdr* h;
    if (!p) return;
    if ((uintptr_t)p & (sizeof(void*) - 1)) {
        /* every object is pointer-aligned: a reference field that is not means a wrong GC map */
        fprintf(stderr, "cil gc: misaligned reference %p while tracing a %s\n", p,
                g_scanning ? g_scanning->name : "(root)");
        abort();
    }
    h = (cil_gchdr*)p - 1;
    if (h->info & (CIL_GC_MARK | CIL_GC_PERMANENT)) return;
    h->info |= CIL_GC_MARK;
    if (g_mark_top == g_mark_cap) {
        g_mark_cap = g_mark_cap ? g_mark_cap * 2 : 1024;
        g_mark_stack = (void**)realloc(g_mark_stack, g_mark_cap * sizeof(void*));
        if (!g_mark_stack) { fputs("cil gc: out of memory (mark stack)\n", stderr); abort(); }
    }
    g_mark_stack[g_mark_top++] = p;
}

static void mark_value(const char* base, const cil_type* vt)
{
    uint32_t k;
    for (k = 0; k < vt->n_refs; k++) mark(*(void* const*)(base + vt->refs[k]));
}

static void scan_object(cil_object* o)
{
    const cil_type* t = o->type;
    uint32_t k;
    g_scanning = t;
    if (t->flags & CIL_TF_ARRAY) {
        cil_array* a = (cil_array*)o;
        int32_t i;
        if (t->flags & CIL_TF_ELEM_REF) {
            void** d = (void**)CIL_ARRAY_ELEMS(a);
            for (i = 0; i < a->length; i++) mark(d[i]);
        } else if (t->element && t->element->n_refs) {
            const char* d = (const char*)CIL_ARRAY_ELEMS(a);
            for (i = 0; i < a->length; i++) {
                const char* e = d + (size_t)i * t->size;
                uint32_t r;
                for (r = 0; r < t->element->n_refs; r++) {
                    void* p = *(void* const*)(e + t->element->refs[r]);
                    if ((uintptr_t)p & (sizeof(void*) - 1)) {
                        size_t w;
                        fprintf(stderr, "cil gc: %s: element %d of %d, element size %u, ref offset %u holds %p; element words:",
                                t->name, (int)i, (int)a->length, (unsigned)t->size, (unsigned)t->element->refs[r], p);
                        for (w = 0; w + 4 <= t->size; w += 4) fprintf(stderr, " %08x", *(const uint32_t*)(e + w));
                        fprintf(stderr, "\n");
                        abort();
                    }
                    mark(p);
                }
            }
        }
    } else if (t->flags & CIL_TF_VALUETYPE) {
        mark_value((const char*)o + t->box_offset, t);
    } else {
        for (k = 0; k < t->n_refs; k++) mark(*(void**)((char*)o + t->refs[k]));
    }
}

static int cmp_hdr(const void* a, const void* b)
{
    uintptr_t x = (uintptr_t)*(cil_gchdr* const*)a, y = (uintptr_t)*(cil_gchdr* const*)b;
    return x < y ? -1 : (x > y ? 1 : 0);
}

/* Conservative test: does word w point into (or at) a live heap object? */
static void mark_conservative(uintptr_t w)
{
    size_t lo = 0, hi = g_count;
    cil_gchdr* h;
    uintptr_t start;
    if (w < g_heap_lo || w >= g_heap_hi) return;
    /* find the last object whose start is <= w */
    while (hi - lo > 1) {
        size_t mid = lo + (hi - lo) / 2;
        if ((uintptr_t)(g_sorted[mid] + 1) <= w) lo = mid; else hi = mid;
    }
    h = g_sorted[lo];
    start = (uintptr_t)(h + 1);
    if (w >= start && w < start + GC_SIZE(h)) mark((void*)start);
}

static void scan_range(const char* lo, const char* hi)
{
    uintptr_t p = ((uintptr_t)lo + sizeof(void*) - 1) & ~(uintptr_t)(sizeof(void*) - 1);
    for (; p + sizeof(void*) <= (uintptr_t)hi; p += sizeof(void*))
        mark_conservative((uintptr_t)*(void* const*)p);
}

static void scan_stack(const char* lo, const char* base)
{
    if (!base || !lo) return;
    if (lo < base) scan_range(lo, base + sizeof(void*));
    else scan_range(base, lo);          /* upward-growing stack */
}

/* Called with g_lock held and every other thread stopped. */
static void collect_locked(cil_thread* self, char* sp)
{
    cil_gchdr* h;
    cil_gchdr** link;
    cil_thread* th;
    size_t i, live = 0;
    int64_t t0 = cil_platform_ticks(), dt;

    /* every thread's allocation context joins the global list */
    for (th = g_threads; th; th = th->next) {
        if (th->objects) {
            h = th->objects;
            while (h->next) h = h->next;
            h->next = g_objects;
            g_objects = th->objects;
            g_count += th->count;
        }
        th->objects = NULL;
        th->count = 0;
        th->bytes = 0;
        th->unreported = 0;
    }

    /* sorted object table for the conservative lookup */
    g_sorted = (cil_gchdr**)malloc((g_count ? g_count : 1) * sizeof(cil_gchdr*));
    if (!g_sorted) { fputs("cil gc: out of memory (object table)\n", stderr); abort(); }
    for (i = 0, h = g_objects; h; h = h->next) g_sorted[i++] = h;
    qsort(g_sorted, g_count, sizeof(cil_gchdr*), cmp_hdr);
    if (g_count) {
        g_heap_lo = (uintptr_t)(g_sorted[0] + 1);
        g_heap_hi = (uintptr_t)(g_sorted[g_count - 1] + 1) + GC_SIZE(g_sorted[g_count - 1]);
    } else {
        g_heap_lo = g_heap_hi = 0;
    }

    /* roots */
    g_scanning = NULL;
    for (i = 0; i < g_n_ref_roots; i++) mark(*g_ref_roots[i]);
    for (i = 0; i < g_n_vt_roots; i++) mark_value((const char*)g_vt_roots[i].addr, g_vt_roots[i].type);
    for (i = 0; i < g_n_extra; i++) mark(*g_extra_roots[i]);
    for (th = g_threads; th; th = th->next) {
        mark(th->managed);
        if (th->state == TS_STARTING) continue;
        if (th->tls) scan_range(th->tls, th->tls + th->tls_size);
        if (th == self) scan_stack(sp, th->stack_base);
        else {
            scan_stack(th->stack_lo, th->stack_base);
            if (th->state == TS_SAFE) scan_range((const char*)&th->regs, (const char*)&th->regs + sizeof(jmp_buf));
        }
    }

    /* trace */
    while (g_mark_top) scan_object((cil_object*)g_mark_stack[--g_mark_top]);

    /* monitors of dead objects go before their objects do */
    cil_monitor_prune();

    /* sweep */
    link = &g_objects;
    while ((h = *link) != NULL) {
        if (h->info & CIL_GC_MARK) {
            h->info &= ~CIL_GC_MARK;
            live += GC_SIZE(h);
            link = &h->next;
        } else {
            *link = h->next;
            g_freed_bytes += GC_SIZE(h);
            g_freed_objects++;
            g_count--;
            free(h);
        }
    }
    free(g_sorted);
    g_sorted = NULL;

    g_live_bytes = live;
    g_since = 0;
    g_threshold = live > g_min_threshold ? live : g_min_threshold;
    g_collections++;
    dt = cil_platform_ticks() - t0;
    g_pause_ticks += dt;
    if (dt > g_pause_max) g_pause_max = dt;
}

static CIL_NOINLINE void collect_inner(void* regs)
{
    cil_thread* self = t_self;
    char here = 0;
    char* sp = (char*)regs < &here ? (char*)regs : &here;
    cil_thread* th;
    if (!self) no_thread();
    cil_mutex_lock(&g_lock);
    if (cil_gc_pending) {
        /* another thread is collecting: stop like at a safepoint, that collection is ours too */
        self->stack_lo = sp;
        while (cil_gc_pending) {
            self->state = TS_PARKED;
            cil_cond_broadcast(&g_stopped);
            cil_cond_wait(&g_resume, &g_lock);
        }
        self->state = TS_RUNNING;
        cil_mutex_unlock(&g_lock);
        return;
    }
    cil_gc_pending = 1;
    self->state = TS_COLLECTING;
    for (;;) {
        int running = 0;
        for (th = g_threads; th; th = th->next)
            if (th != self && th->state == TS_RUNNING) { running = 1; break; }
        if (!running) break;
        cil_cond_wait(&g_stopped, &g_lock);
    }
    collect_locked(self, sp);
    cil_gc_pending = 0;
    self->state = TS_RUNNING;
    cil_cond_broadcast(&g_resume);
    cil_mutex_unlock(&g_lock);
}

void cil_gc_collect(void)
{
    jmp_buf regs;                     /* callee-saved registers end up in here */
    CIL_SPILL_REGISTERS();
    if (setjmp(regs) == 0)
        collect_inner(&regs);
}

void cil_gc_print_stats(void)
{
    fprintf(stderr, "cil gc: %lu collections, %lu objects freed (%lu bytes), %lu objects live (%lu bytes), pauses %.3f ms total, %.3f ms max\n",
            (unsigned long)g_collections, (unsigned long)g_freed_objects, (unsigned long)g_freed_bytes,
            (unsigned long)g_count, (unsigned long)g_live_bytes,
            (double)g_pause_ticks / 10000.0, (double)g_pause_max / 10000.0);
}

void cil_gc_get_stats(int64_t* collections, int64_t* pause_ticks, int64_t* pause_max_ticks)
{
    if (collections) *collections = (int64_t)g_collections;
    if (pause_ticks) *pause_ticks = g_pause_ticks;
    if (pause_max_ticks) *pause_max_ticks = g_pause_max;
}
