/*
 * cil_threads.c - System.Threading support: monitors (lock, Monitor.Wait/Pulse), type
 * initializer locks, Interlocked, sleeping.
 *
 * Monitors. A monitor record exists only while some thread holds, waits for or waits on the
 * object's lock (and while a collection has not yet found the object dead). Records live in a
 * small hash table of stripes; each stripe has one OS mutex and one condition variable, so
 * the number of kernel objects is fixed (lv2 limits them). Every monitor state change happens
 * under its stripe's mutex; a thread that must wait does so on the stripe's condition variable
 * in a GC safe region, and every state change that can unblock someone broadcasts.
 * Lock order: a stripe mutex is never held while taking the collector's lock (enter/leave
 * safe region happen outside), and the collector only takes stripe mutexes (cil_monitor_prune)
 * when every other thread is stopped or in a safe region without a stripe mutex held.
 */
#include "cil_runtime.h"
#include <stdio.h>
#include <stdlib.h>

#define N_STRIPES 64

/* A thread in Monitor.Wait, queued in arrival order (the node lives on that thread's stack). */
typedef struct waiter {
    struct waiter* next;
    int released;              /* set by Pulse/PulseAll */
} waiter;

typedef struct cil_monitor {
    struct cil_monitor* next;
    void* key;                 /* the object (or, for type initializers, the flag's address) */
    int heap_key;              /* key is a GC object: dropped when the object dies */
    cil_thread* owner;
    int32_t count;             /* recursion depth of the owner */
    int32_t contenders;        /* threads waiting to acquire */
    int32_t waiters;           /* threads inside Monitor.Wait (queued or released, not yet owners) */
    waiter* queue;             /* waiters not yet pulsed, oldest first: Pulse releases the head */
} cil_monitor;

typedef struct stripe {
    cil_mutex m;
    cil_cond c;
    cil_monitor* list;
} stripe;

static stripe g_stripes[N_STRIPES];
static int g_stripes_ready;

void cil_threads_init(void)
{
    int i;
    if (g_stripes_ready) return;
    for (i = 0; i < N_STRIPES; i++) {
        cil_mutex_init(&g_stripes[i].m);
        cil_cond_init(&g_stripes[i].c, &g_stripes[i].m);
    }
    g_stripes_ready = 1;
}

static stripe* stripe_of(void* key)
{
    uintptr_t a = (uintptr_t)key;
    return &g_stripes[((a >> 4) ^ (a >> 11)) & (N_STRIPES - 1)];
}

static cil_monitor* find(stripe* s, void* key)
{
    cil_monitor* r;
    for (r = s->list; r; r = r->next) if (r->key == key) return r;
    return NULL;
}

static cil_monitor* find_or_add(stripe* s, void* key, int heap_key)
{
    cil_monitor* r = find(s, key);
    if (r) return r;
    r = (cil_monitor*)calloc(1, sizeof(cil_monitor));
    if (!r) { fputs("cil threads: out of memory (monitor)\n", stderr); abort(); }
    r->key = key;
    r->heap_key = heap_key;
    r->next = s->list;
    s->list = r;
    return r;
}

/* drops the record if nobody uses it any more (call with the stripe locked) */
static void release_if_idle(stripe* s, cil_monitor* r)
{
    cil_monitor** link;
    if (r->owner || r->contenders || r->waiters) return;
    for (link = &s->list; *link; link = &(*link)->next)
        if (*link == r) { *link = r->next; free(r); return; }
}

static int64_t deadline_of(int32_t ms) { return ms < 0 ? -1 : cil_platform_ticks() + (int64_t)ms * 10000; }

/* remaining milliseconds before the deadline (-1: infinite), at least 1 while not expired */
static int32_t remaining_ms(int64_t deadline)
{
    int64_t left;
    if (deadline < 0) return -1;
    left = deadline - cil_platform_ticks();
    if (left <= 0) return 0;
    left = (left + 9999) / 10000;
    return left > 0x7FFFFFFF ? 0x7FFFFFFF : (int32_t)left;
}

/* waits on the stripe's condition variable; returns 0 when the deadline passed */
static int stripe_wait(stripe* s, int64_t deadline)
{
    int32_t ms = remaining_ms(deadline);
    if (ms < 0) { cil_cond_wait(&s->c, &s->m); return 1; }
    if (ms == 0) return 0;
    cil_cond_timedwait(&s->c, &s->m, ms);
    return 1;
}

/* Acquires key's monitor; ms < 0 waits forever. Returns 1 when acquired. */
static int monitor_enter(void* key, int heap_key, int32_t ms)
{
    cil_thread* self = cil_thread_self();
    stripe* s = stripe_of(key);
    cil_monitor* r;
    int64_t deadline;
    int got = 0;
    cil_mutex_lock(&s->m);
    r = find_or_add(s, key, heap_key);
    if (r->owner == self) { r->count++; cil_mutex_unlock(&s->m); return 1; }
    if (!r->owner) { r->owner = self; r->count = 1; cil_mutex_unlock(&s->m); return 1; }
    if (ms == 0) { cil_mutex_unlock(&s->m); return 0; }
    cil_mutex_unlock(&s->m);

    /* contended: block in a safe region so that collections can run meanwhile */
    deadline = deadline_of(ms);
    cil_gc_enter_safe();
    cil_mutex_lock(&s->m);
    r = find_or_add(s, key, heap_key);
    r->contenders++;
    for (;;) {
        if (!r->owner) { r->owner = self; r->count = 1; got = 1; break; }
        if (!stripe_wait(s, deadline)) break;
    }
    r->contenders--;
    if (!got) release_if_idle(s, r);
    cil_mutex_unlock(&s->m);
    cil_gc_leave_safe();
    return got;
}

/* returns 0 if the calling thread does not own the monitor */
static int monitor_exit(void* key)
{
    stripe* s = stripe_of(key);
    cil_monitor* r;
    cil_mutex_lock(&s->m);
    r = find(s, key);
    if (!r || r->owner != cil_thread_self()) { cil_mutex_unlock(&s->m); return 0; }
    if (--r->count == 0) {
        r->owner = NULL;
        if (r->contenders || r->waiters) cil_cond_broadcast(&s->c);
        else release_if_idle(s, r);
    }
    cil_mutex_unlock(&s->m);
    return 1;
}

/* The corlib checks the arguments (null, timeouts) and throws SynchronizationLockException when
   these report that the caller does not own the lock. */
void cil_monitor_enter(cil_object* o) { monitor_enter(cil_nullchk(o), 1, -1); }
uint8_t cil_monitor_try_enter(cil_object* o, int32_t ms) { return (uint8_t)monitor_enter(cil_nullchk(o), 1, ms); }
uint8_t cil_monitor_exit(cil_object* o) { return (uint8_t)monitor_exit(cil_nullchk(o)); }

uint8_t cil_monitor_is_entered(cil_object* o)
{
    stripe* s;
    cil_monitor* r;
    uint8_t res;
    s = stripe_of(cil_nullchk(o));
    cil_mutex_lock(&s->m);
    r = find(s, o);
    res = (uint8_t)(r && r->owner == cil_thread_self());
    cil_mutex_unlock(&s->m);
    return res;
}

/* Monitor.Wait: releases the lock completely, waits for a pulse (or the timeout), re-acquires
   the lock with the same recursion depth. Returns 1 if pulsed, 0 on timeout, -1 if the caller
   does not own the lock. */
int32_t cil_monitor_wait(cil_object* o, int32_t ms)
{
    cil_thread* self = cil_thread_self();
    stripe* s;
    cil_monitor* r;
    int32_t depth;
    int64_t deadline;
    int pulsed = 0;
    waiter me;
    waiter** link;
    s = stripe_of(cil_nullchk(o));
    cil_mutex_lock(&s->m);
    r = find(s, o);
    if (!r || r->owner != self) { cil_mutex_unlock(&s->m); return -1; }
    depth = r->count;
    r->owner = NULL;
    r->count = 0;
    r->waiters++;
    me.next = NULL;
    me.released = 0;
    for (link = &r->queue; *link; link = &(*link)->next) { }
    *link = &me;
    if (r->contenders) cil_cond_broadcast(&s->c);
    cil_mutex_unlock(&s->m);

    deadline = deadline_of(ms);
    cil_gc_enter_safe();
    cil_mutex_lock(&s->m);
    for (;;) {
        if (me.released) { pulsed = 1; break; }
        if (!stripe_wait(s, deadline)) break;
    }
    if (!pulsed) {
        /* timed out: leave the queue (a later Pulse goes to the next waiter) */
        for (link = &r->queue; *link; link = &(*link)->next)
            if (*link == &me) { *link = me.next; break; }
    }
    r->waiters--;
    /* re-acquire */
    r->contenders++;
    while (r->owner) cil_cond_wait(&s->c, &s->m);
    r->contenders--;
    r->owner = self;
    r->count = depth;
    cil_mutex_unlock(&s->m);
    cil_gc_leave_safe();
    return pulsed;
}

/* Monitor.Pulse (all = 0) / PulseAll (all = 1); returns 0 if the caller does not own the lock. */
uint8_t cil_monitor_pulse(cil_object* o, uint8_t all)
{
    stripe* s;
    cil_monitor* r;
    s = stripe_of(cil_nullchk(o));
    cil_mutex_lock(&s->m);
    r = find(s, o);
    if (!r || r->owner != cil_thread_self()) { cil_mutex_unlock(&s->m); return 0; }
    if (r->queue) {
        do {
            waiter* w = r->queue;
            r->queue = w->next;
            w->released = 1;
        } while (all && r->queue);
        cil_cond_broadcast(&s->c);
    }
    cil_mutex_unlock(&s->m);
    return 1;
}

/* Called by the collector after marking (every other thread stopped): records of objects that
   died are dropped before the memory is reused. */
void cil_monitor_prune(void)
{
    int i;
    if (!g_stripes_ready) return;
    for (i = 0; i < N_STRIPES; i++) {
        stripe* s = &g_stripes[i];
        cil_monitor** link;
        if (!s->list) continue;
        cil_mutex_lock(&s->m);
        link = &s->list;
        while (*link) {
            cil_monitor* r = *link;
            if (r->heap_key && !(((cil_gchdr*)r->key - 1)->info & (CIL_GC_MARK | CIL_GC_PERMANENT))) {
                *link = r->next;
                free(r);
            } else link = &r->next;
        }
        cil_mutex_unlock(&s->m);
    }
}

/* ---------------------------------------------------------------- type initializers */

/* Called by ccr_T before T's static constructor runs. The flag is 0 (not run), 2 (running) or
   1 (done). Returns 1 if the caller must run the constructor (it then holds the type's lock
   until cil_cctor_end); 0 if it already ran or is running on this thread (recursion sees the
   type as initialized, like .NET). Other threads wait until the constructor finished. */
int cil_cctor_begin(volatile uint8_t* flag)
{
    monitor_enter((void*)flag, 0, -1);
    if (*flag != 0) { monitor_exit((void*)flag); return 0; }
    *flag = 2;
    return 1;
}

void cil_cctor_end(volatile uint8_t* flag)
{
    CIL_FULL_FENCE();               /* the static fields are visible before the flag */
    *flag = 1;
    monitor_exit((void*)flag);
}

/* ---------------------------------------------------------------- Thread, Interlocked */

void cil_thread_sleep(int32_t ms)
{
    if (ms <= 0) { cil_thread_yield(); return; }
    cil_gc_enter_safe();
    cil_platform_sleep_ms(ms);
    cil_gc_leave_safe();
}

void cil_thread_spin(int32_t iterations)
{
    volatile int32_t n = 0;
    int32_t i;
    for (i = 0; i < iterations; i++) n++;
}

void cil_memory_barrier(void) { CIL_FULL_FENCE(); }

int32_t cil_interlocked_add32(int32_t* p, int32_t v) { return cil_atomic_add32((volatile int32_t*)cil_nullchk(p), v); }
int64_t cil_interlocked_add64(int64_t* p, int64_t v) { return cil_atomic_add64((volatile int64_t*)cil_nullchk(p), v); }
int32_t cil_interlocked_xchg32(int32_t* p, int32_t v) { return cil_atomic_xchg32((volatile int32_t*)cil_nullchk(p), v); }
int64_t cil_interlocked_xchg64(int64_t* p, int64_t v) { return cil_atomic_xchg64((volatile int64_t*)cil_nullchk(p), v); }
int32_t cil_interlocked_cas32(int32_t* p, int32_t v, int32_t cmp) { return cil_atomic_cas32((volatile int32_t*)cil_nullchk(p), v, cmp); }
int64_t cil_interlocked_cas64(int64_t* p, int64_t v, int64_t cmp) { return cil_atomic_cas64((volatile int64_t*)cil_nullchk(p), v, cmp); }
void* cil_interlocked_xchgptr(void* p, void* v) { return cil_atomic_xchgptr((void* volatile*)cil_nullchk(p), v); }
void* cil_interlocked_casptr(void* p, void* v, void* cmp) { return cil_atomic_casptr((void* volatile*)cil_nullchk(p), v, cmp); }
int64_t cil_interlocked_read64(int64_t* p) { return cil_atomic_cas64((volatile int64_t*)cil_nullchk(p), 0, 0); }

float cil_interlocked_xchg_r4(float* p, float v)
{
    return cil_f32_from_bits((uint32_t)cil_atomic_xchg32((volatile int32_t*)cil_nullchk(p), cil_f32_bits(v)));
}
float cil_interlocked_cas_r4(float* p, float v, float cmp)
{
    return cil_f32_from_bits((uint32_t)cil_atomic_cas32((volatile int32_t*)cil_nullchk(p), cil_f32_bits(v), cil_f32_bits(cmp)));
}
double cil_interlocked_xchg_r8(double* p, double v)
{
    return cil_f64_from_bits((uint64_t)cil_atomic_xchg64((volatile int64_t*)cil_nullchk(p), cil_f64_bits(v)));
}
double cil_interlocked_cas_r8(double* p, double v, double cmp)
{
    return cil_f64_from_bits((uint64_t)cil_atomic_cas64((volatile int64_t*)cil_nullchk(p), cil_f64_bits(v), cil_f64_bits(cmp)));
}
