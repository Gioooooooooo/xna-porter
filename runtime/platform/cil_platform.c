/* cil_platform.c - host OS layer. See cil_platform.h. */
#if defined(_MSC_VER) && !defined(_CRT_SECURE_NO_WARNINGS)
#define _CRT_SECURE_NO_WARNINGS   /* getenv */
#endif
#include "cil_platform.h"
#include <stdio.h>
#include <stdlib.h>
#include <string.h>

#if defined(__PPU__)
/* ------------------------------------------------------------------------
 * PS3 / PSL1GHT: lv2 kernel objects (sys_mutex, sys_cond) and PPU threads.
 * ------------------------------------------------------------------------ */
#include <sys/thread.h>
#include <sys/mutex.h>
#include <sys/cond.h>
#include <sys/systime.h>
#include <sys/time.h>
#include <unistd.h>

void cil_mutex_init(cil_mutex* m)
{
    sys_mutex_attr_t attr;
    sys_mutex_t id = 0;
    sysMutexAttrInitialize(attr);
    attr.attr_protocol = SYS_MUTEX_PROTOCOL_FIFO;
    if (sysMutexCreate(&id, &attr) != 0) { fputs("cil platform: sysMutexCreate failed\n", stderr); abort(); }
    m->id = (uint32_t)id;
}
void cil_mutex_lock(cil_mutex* m) { sysMutexLock((sys_mutex_t)m->id, 0); }
void cil_mutex_unlock(cil_mutex* m) { sysMutexUnlock((sys_mutex_t)m->id); }
void cil_mutex_destroy(cil_mutex* m) { sysMutexDestroy((sys_mutex_t)m->id); }

void cil_cond_init(cil_cond* c, cil_mutex* m)
{
    sys_cond_attr_t attr;
    sys_cond_t id = 0;
    sysCondAttrInitialize(attr);
    if (sysCondCreate(&id, (sys_mutex_t)m->id, &attr) != 0) { fputs("cil platform: sysCondCreate failed\n", stderr); abort(); }
    c->id = (uint32_t)id;
}
void cil_cond_destroy(cil_cond* c) { sysCondDestroy((sys_cond_t)c->id); }
void cil_cond_wait(cil_cond* c, cil_mutex* m) { (void)m; sysCondWait((sys_cond_t)c->id, 0); }
int cil_cond_timedwait(cil_cond* c, cil_mutex* m, int32_t ms)
{
    (void)m;
    if (ms <= 0) return 1;
    /* 0 means "no timeout" to lv2: a timed wait always passes at least 1 us */
    return sysCondWait((sys_cond_t)c->id, (u64)ms * 1000u) == 0 ? 0 : 1;
}
void cil_cond_signal(cil_cond* c) { sysCondSignal((sys_cond_t)c->id); }
void cil_cond_broadcast(cil_cond* c) { sysCondBroadcast((sys_cond_t)c->id); }

typedef struct thread_start { cil_thread_fn fn; void* arg; } thread_start;
static void thread_entry(void* p)
{
    thread_start ts = *(thread_start*)p;
    free(p);
    ts.fn(ts.arg);
    sysThreadExit(0);
}
int cil_thread_start(cil_thread_fn fn, void* arg, size_t stack_size)
{
    sys_ppu_thread_t id;
    thread_start* ts = (thread_start*)malloc(sizeof(thread_start));
    if (!ts) return -1;
    ts->fn = fn; ts->arg = arg;
    if (!stack_size) stack_size = CIL_THREAD_STACK_SIZE;
    /* the priority of the program's main thread (ps3_params.c / cil_platform_main); detached */
    if (sysThreadCreate(&id, thread_entry, ts, 1001, stack_size, 0, (char*)"cil2c thread") != 0) { free(ts); return -1; }
    return 0;
}
void cil_thread_yield(void) { sysThreadYield(); }
int32_t cil_platform_processor_count(void) { return 2; }   /* the PPU's two hardware threads */

#elif defined(_WIN32)
#define WIN32_LEAN_AND_MEAN
#include <windows.h>

void cil_mutex_init(cil_mutex* m) { InitializeSRWLock((PSRWLOCK)&m->opaque); }
void cil_mutex_lock(cil_mutex* m) { AcquireSRWLockExclusive((PSRWLOCK)&m->opaque); }
void cil_mutex_unlock(cil_mutex* m) { ReleaseSRWLockExclusive((PSRWLOCK)&m->opaque); }
void cil_mutex_destroy(cil_mutex* m) { (void)m; }

void cil_cond_init(cil_cond* c, cil_mutex* m) { (void)m; InitializeConditionVariable((PCONDITION_VARIABLE)&c->opaque); }
void cil_cond_destroy(cil_cond* c) { (void)c; }
void cil_cond_wait(cil_cond* c, cil_mutex* m) { SleepConditionVariableSRW((PCONDITION_VARIABLE)&c->opaque, (PSRWLOCK)&m->opaque, INFINITE, 0); }
int cil_cond_timedwait(cil_cond* c, cil_mutex* m, int32_t ms)
{
    if (ms <= 0) return 1;
    if (SleepConditionVariableSRW((PCONDITION_VARIABLE)&c->opaque, (PSRWLOCK)&m->opaque, (DWORD)ms, 0)) return 0;
    return GetLastError() == ERROR_TIMEOUT ? 1 : 0;
}
void cil_cond_signal(cil_cond* c) { WakeConditionVariable((PCONDITION_VARIABLE)&c->opaque); }
void cil_cond_broadcast(cil_cond* c) { WakeAllConditionVariable((PCONDITION_VARIABLE)&c->opaque); }

typedef struct thread_start { cil_thread_fn fn; void* arg; } thread_start;
static DWORD WINAPI thread_entry(LPVOID p)
{
    thread_start ts = *(thread_start*)p;
    free(p);
    ts.fn(ts.arg);
    return 0;
}
int cil_thread_start(cil_thread_fn fn, void* arg, size_t stack_size)
{
    HANDLE h;
    thread_start* ts = (thread_start*)malloc(sizeof(thread_start));
    if (!ts) return -1;
    ts->fn = fn; ts->arg = arg;
    if (!stack_size) stack_size = CIL_THREAD_STACK_SIZE;
    h = CreateThread(NULL, stack_size, thread_entry, ts, STACK_SIZE_PARAM_IS_A_RESERVATION, NULL);
    if (!h) { free(ts); return -1; }
    CloseHandle(h);
    return 0;
}
void cil_thread_yield(void) { SwitchToThread(); }
int32_t cil_platform_processor_count(void)
{
    SYSTEM_INFO si;
    GetSystemInfo(&si);
    return (int32_t)si.dwNumberOfProcessors;
}

#else /* POSIX */
#include <sched.h>
#include <errno.h>
#include <time.h>
#include <unistd.h>

void cil_mutex_init(cil_mutex* m) { pthread_mutex_init(&m->m, NULL); }
void cil_mutex_lock(cil_mutex* m) { pthread_mutex_lock(&m->m); }
void cil_mutex_unlock(cil_mutex* m) { pthread_mutex_unlock(&m->m); }
void cil_mutex_destroy(cil_mutex* m) { pthread_mutex_destroy(&m->m); }

void cil_cond_init(cil_cond* c, cil_mutex* m) { (void)m; pthread_cond_init(&c->c, NULL); }
void cil_cond_destroy(cil_cond* c) { pthread_cond_destroy(&c->c); }
void cil_cond_wait(cil_cond* c, cil_mutex* m) { pthread_cond_wait(&c->c, &m->m); }
int cil_cond_timedwait(cil_cond* c, cil_mutex* m, int32_t ms)
{
    struct timespec ts;
    if (ms <= 0) return 1;
    clock_gettime(CLOCK_REALTIME, &ts);
    ts.tv_sec += ms / 1000;
    ts.tv_nsec += (long)(ms % 1000) * 1000000L;
    if (ts.tv_nsec >= 1000000000L) { ts.tv_sec++; ts.tv_nsec -= 1000000000L; }
    return pthread_cond_timedwait(&c->c, &m->m, &ts) == ETIMEDOUT ? 1 : 0;
}
void cil_cond_signal(cil_cond* c) { pthread_cond_signal(&c->c); }
void cil_cond_broadcast(cil_cond* c) { pthread_cond_broadcast(&c->c); }

typedef struct thread_start { cil_thread_fn fn; void* arg; } thread_start;
static void* thread_entry(void* p)
{
    thread_start ts = *(thread_start*)p;
    free(p);
    ts.fn(ts.arg);
    return NULL;
}
int cil_thread_start(cil_thread_fn fn, void* arg, size_t stack_size)
{
    pthread_t t;
    pthread_attr_t attr;
    thread_start* ts = (thread_start*)malloc(sizeof(thread_start));
    if (!ts) return -1;
    ts->fn = fn; ts->arg = arg;
    if (!stack_size) stack_size = CIL_THREAD_STACK_SIZE;
    pthread_attr_init(&attr);
    pthread_attr_setstacksize(&attr, stack_size);
    if (pthread_create(&t, &attr, thread_entry, ts) != 0) { pthread_attr_destroy(&attr); free(ts); return -1; }
    pthread_attr_destroy(&attr);
    pthread_detach(t);
    return 0;
}
void cil_thread_yield(void) { sched_yield(); }
int32_t cil_platform_processor_count(void)
{
    long n = sysconf(_SC_NPROCESSORS_ONLN);
    return n > 0 ? (int32_t)n : 1;
}
#endif

/* ------------------------------------------------------------------------ program entry */

#if defined(__PPU__)
#ifndef CIL_MAIN_STACK_SIZE
#define CIL_MAIN_STACK_SIZE (8u * 1024u * 1024u)
#endif
typedef struct main_call { int argc; char** argv; int (*entry)(int, char**); int result; } main_call;
static size_t g_main_stack;
static void main_thread(void* p)
{
    main_call* c = (main_call*)p;
    c->result = c->entry(c->argc, c->argv);
    sysThreadExit(0);
}
int cil_platform_main(int argc, char** argv, int (*entry)(int, char**))
{
    static main_call c;
    sys_ppu_thread_t id;
    u64 ret = 0;
    c.argc = argc; c.argv = argv; c.entry = entry; c.result = 0;
    /* priority 1001 as the primary thread (ps3_params.c), joinable */
    if (sysThreadCreate(&id, main_thread, &c, 1001, CIL_MAIN_STACK_SIZE, THREAD_JOINABLE, (char*)"cil2c main") != 0) {
        g_main_stack = 1024u * 1024u;
        return entry(argc, argv);   /* no thread: run on the 1 MB primary stack */
    }
    g_main_stack = CIL_MAIN_STACK_SIZE;
    sysThreadJoin(id, &ret);
    return c.result;
}
size_t cil_platform_main_stack_size(void) { return g_main_stack; }
#else
int cil_platform_main(int argc, char** argv, int (*entry)(int, char**)) { return entry(argc, argv); }
size_t cil_platform_main_stack_size(void)
{
#if defined(_WIN32)
    ULONG_PTR lo = 0, hi = 0;
    GetCurrentThreadStackLimits(&lo, &hi);
    return (size_t)(hi - lo);
#else
    return 0;
#endif
}
#endif

static int g_argc;
static char** g_argv;
void cil_platform_set_args(int argc, char** argv) { g_argc = argc; g_argv = argv; }
int cil_platform_argc(void) { return g_argc; }
const char* cil_platform_argv(int i) { return (i >= 0 && i < g_argc && g_argv) ? g_argv[i] : NULL; }

/* stdio exists on every target (PSL1GHT routes it to the lv2 TTY). CIL2C_UNBUFFERED=1 makes
   stdout unbuffered (output of a program that hangs or crashes is not lost). */
void cil_platform_init(void)
{
    const char* s = cil_platform_getenv("CIL2C_UNBUFFERED");
    if (s && *s == '1') setvbuf(stdout, NULL, _IONBF, 0);
}

/* The log file is opened for each write and closed again, so other programs (an emulator's host
   file system keeps open files locked) can read it while the game runs. */
static char g_log_path[512];

void cil_platform_set_log_file(const char* path)
{
    FILE* f;
    g_log_path[0] = 0;
    if (!path || strlen(path) >= sizeof(g_log_path)) return;
    strcpy(g_log_path, path);
    f = fopen(g_log_path, "w");
    if (f) fclose(f); else g_log_path[0] = 0;
}

void cil_platform_write(int fd, const char* data, size_t len)
{
    fwrite(data, 1, len, fd == 2 ? stderr : stdout);
    if (g_log_path[0]) {
        FILE* f = fopen(g_log_path, "ab");
        if (f) { fwrite(data, 1, len, f); fclose(f); }
    }
}

void cil_platform_flush(void)
{
    fflush(stdout);
    fflush(stderr);
}

void cil_platform_exit(int code)
{
    cil_platform_flush();
#if defined(__PPU__)
    /* end marker for ps3/cil2c-smoke/run.ps1 (the TTY has no "process exited" event) */
    printf("cil2c: exit code %d\n", code);
    fflush(stdout);
#endif
    exit(code);
}

/* 100 ns ticks between 0001-01-01 and 1970-01-01 (DateTime's epoch and the Unix epoch) */
#define CIL_UNIX_EPOCH_TICKS 621355968000000000LL

#if defined(_WIN32)
int64_t cil_platform_ticks(void)
{
    LARGE_INTEGER f, c;
    QueryPerformanceFrequency(&f);
    QueryPerformanceCounter(&c);
    return (int64_t)((double)c.QuadPart * (10000000.0 / (double)f.QuadPart));
}
int64_t cil_platform_utc_ticks(void)
{
    FILETIME ft;
    GetSystemTimeAsFileTime(&ft);
    /* FILETIME: 100 ns since 1601-01-01 */
    return (int64_t)(((uint64_t)ft.dwHighDateTime << 32) | ft.dwLowDateTime) + 504911232000000000LL;
}
void cil_platform_sleep_ms(int32_t ms) { Sleep((DWORD)(ms < 0 ? 0 : ms)); }
#else
#include <sys/time.h>
#include <unistd.h>
int64_t cil_platform_ticks(void)
{
    struct timeval tv;
    gettimeofday(&tv, NULL);
    return (int64_t)tv.tv_sec * 10000000 + (int64_t)tv.tv_usec * 10;
}
int64_t cil_platform_utc_ticks(void)
{
    struct timeval tv;
    gettimeofday(&tv, NULL);
    return CIL_UNIX_EPOCH_TICKS + (int64_t)tv.tv_sec * 10000000 + (int64_t)tv.tv_usec * 10;
}
void cil_platform_sleep_ms(int32_t ms) { if (ms > 0) usleep((useconds_t)ms * 1000u); }
#endif

static int g_seed_set;
static int32_t g_seed;
void cil_platform_set_random_seed(int32_t seed) { g_seed = seed; g_seed_set = 1; }
int32_t cil_platform_random_seed(void)
{
    if (g_seed_set) return g_seed;
    return (int32_t)(cil_platform_ticks() & 0x7FFFFFFF);
}

const char* cil_platform_getenv(const char* name)
{
#if defined(__PPU__)
    (void)name;
    return NULL;
#else
    return getenv(name);
#endif
}
