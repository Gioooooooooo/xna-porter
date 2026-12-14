/*
 * cil_platform.h - the only place where the runtime touches the host OS.
 *
 * Targets:
 *   _WIN32      Windows (MSVC)                      - built and tested (Win32 threads, SRW locks)
 *   POSIX       Linux/macOS (gcc or clang)          - pthreads
 *   __PPU__     PS3 PPU with PSL1GHT (ppu-gcc)      - lv2 sys_ppu_thread, sys_mutex, sys_cond
 *
 * Nothing here assumes a byte order: the PS3 PPU is big-endian, the PC little-endian.
 */
#ifndef CIL_PLATFORM_H
#define CIL_PLATFORM_H

#include <stddef.h>
#include <stdint.h>

#if defined(_MSC_VER)
#  define CIL_THREAD_LOCAL __declspec(thread)
#  define CIL_NORETURN __declspec(noreturn)
#  define CIL_NOINLINE __declspec(noinline)
#  define CIL_INLINE static __inline
#  define CIL_UNREACHABLE() __assume(0)
#  define CIL_UNLIKELY(x) (x)
#elif defined(__GNUC__) || defined(__clang__)
#  define CIL_THREAD_LOCAL __thread
#  define CIL_NORETURN __attribute__((noreturn))
#  define CIL_NOINLINE __attribute__((noinline))
#  define CIL_INLINE static inline
#  define CIL_UNREACHABLE() __builtin_unreachable()
#  define CIL_UNLIKELY(x) __builtin_expect(!!(x), 0)
#else
#  error "cil runtime: unsupported C compiler"
#endif

/* Forces callee-saved registers onto the stack before a conservative stack scan.
   setjmp() is used as well (see cil_gc.c); GCC/clang get the stronger builtin. */
#if defined(__GNUC__) || defined(__clang__)
#  define CIL_SPILL_REGISTERS() __builtin_unwind_init()
#else
#  define CIL_SPILL_REGISTERS() ((void)0)
#endif

/* ---- atomics and fences (System.Threading.Interlocked, volatile., Thread.MemoryBarrier) ----
   Every read-modify-write is a full barrier, as Interlocked is in .NET. */
#if defined(_MSC_VER)
#include <intrin.h>
CIL_INLINE int32_t cil_atomic_add32(volatile int32_t* p, int32_t v) { return (int32_t)_InterlockedExchangeAdd((volatile long*)p, (long)v) + v; }
CIL_INLINE int32_t cil_atomic_xchg32(volatile int32_t* p, int32_t v) { return (int32_t)_InterlockedExchange((volatile long*)p, (long)v); }
CIL_INLINE int32_t cil_atomic_cas32(volatile int32_t* p, int32_t v, int32_t cmp) { return (int32_t)_InterlockedCompareExchange((volatile long*)p, (long)v, (long)cmp); }
CIL_INLINE int64_t cil_atomic_add64(volatile int64_t* p, int64_t v) { return _InterlockedExchangeAdd64((volatile __int64*)p, v) + v; }
CIL_INLINE int64_t cil_atomic_xchg64(volatile int64_t* p, int64_t v) { return _InterlockedExchange64((volatile __int64*)p, v); }
CIL_INLINE int64_t cil_atomic_cas64(volatile int64_t* p, int64_t v, int64_t cmp) { return _InterlockedCompareExchange64((volatile __int64*)p, v, cmp); }
CIL_INLINE void* cil_atomic_xchgptr(void* volatile* p, void* v) { return _InterlockedExchangePointer(p, v); }
CIL_INLINE void* cil_atomic_casptr(void* volatile* p, void* v, void* cmp) { return _InterlockedCompareExchangePointer(p, v, cmp); }
/* x64 is TSO: acquire/release only need the compiler not to move accesses */
#  define CIL_ACQUIRE_FENCE() _ReadWriteBarrier()
#  define CIL_RELEASE_FENCE() _ReadWriteBarrier()
#  define CIL_FULL_FENCE() __faststorefence()
#else
CIL_INLINE int32_t cil_atomic_add32(volatile int32_t* p, int32_t v) { return __atomic_add_fetch(p, v, __ATOMIC_SEQ_CST); }
CIL_INLINE int32_t cil_atomic_xchg32(volatile int32_t* p, int32_t v) { return __atomic_exchange_n(p, v, __ATOMIC_SEQ_CST); }
CIL_INLINE int32_t cil_atomic_cas32(volatile int32_t* p, int32_t v, int32_t cmp) { __atomic_compare_exchange_n(p, &cmp, v, 0, __ATOMIC_SEQ_CST, __ATOMIC_SEQ_CST); return cmp; }
CIL_INLINE int64_t cil_atomic_add64(volatile int64_t* p, int64_t v) { return __atomic_add_fetch(p, v, __ATOMIC_SEQ_CST); }
CIL_INLINE int64_t cil_atomic_xchg64(volatile int64_t* p, int64_t v) { return __atomic_exchange_n(p, v, __ATOMIC_SEQ_CST); }
CIL_INLINE int64_t cil_atomic_cas64(volatile int64_t* p, int64_t v, int64_t cmp) { __atomic_compare_exchange_n(p, &cmp, v, 0, __ATOMIC_SEQ_CST, __ATOMIC_SEQ_CST); return cmp; }
CIL_INLINE void* cil_atomic_xchgptr(void* volatile* p, void* v) { return __atomic_exchange_n(p, v, __ATOMIC_SEQ_CST); }
CIL_INLINE void* cil_atomic_casptr(void* volatile* p, void* v, void* cmp) { __atomic_compare_exchange_n(p, &cmp, v, 0, __ATOMIC_SEQ_CST, __ATOMIC_SEQ_CST); return cmp; }
#  if defined(__PPU__) || defined(__powerpc__) || defined(__powerpc64__)
#    define CIL_ACQUIRE_FENCE() __asm__ __volatile__("lwsync" ::: "memory")
#    define CIL_RELEASE_FENCE() __asm__ __volatile__("lwsync" ::: "memory")
#  else
#    define CIL_ACQUIRE_FENCE() __atomic_thread_fence(__ATOMIC_ACQUIRE)
#    define CIL_RELEASE_FENCE() __atomic_thread_fence(__ATOMIC_RELEASE)
#  endif
#  define CIL_FULL_FENCE() __atomic_thread_fence(__ATOMIC_SEQ_CST)
#endif

/* ---- mutex and condition variable ----
   Plain (not recursive) locks; init before use (lv2 objects are created by cil_mutex_init).
   A cil_cond is bound to one mutex for its whole life (lv2 requirement). */
#if defined(__PPU__)
typedef struct cil_mutex { uint32_t id; } cil_mutex;          /* lv2 sys_mutex_t */
typedef struct cil_cond { uint32_t id; } cil_cond;            /* lv2 sys_cond_t */
#elif defined(_WIN32)
typedef struct cil_mutex { void* opaque; } cil_mutex;         /* SRWLOCK */
typedef struct cil_cond { void* opaque; } cil_cond;           /* CONDITION_VARIABLE */
#else
#  include <pthread.h>
typedef struct cil_mutex { pthread_mutex_t m; } cil_mutex;
typedef struct cil_cond { pthread_cond_t c; } cil_cond;
#endif

void cil_mutex_init(cil_mutex* m);
void cil_mutex_lock(cil_mutex* m);
void cil_mutex_unlock(cil_mutex* m);
void cil_mutex_destroy(cil_mutex* m);
void cil_cond_init(cil_cond* c, cil_mutex* m);
void cil_cond_destroy(cil_cond* c);
/* Waits with m held (m is released while waiting). Spurious wake-ups are possible. */
void cil_cond_wait(cil_cond* c, cil_mutex* m);
/* As cil_cond_wait with a timeout in milliseconds; returns 0 when woken, 1 on timeout. */
int cil_cond_timedwait(cil_cond* c, cil_mutex* m, int32_t ms);
void cil_cond_signal(cil_cond* c);
void cil_cond_broadcast(cil_cond* c);

/* ---- threads ---- */
typedef void (*cil_thread_fn)(void* arg);
/* Starts a detached OS thread running fn(arg) with a stack of stack_size bytes (0: the
   runtime's default, CIL_THREAD_STACK_SIZE). Returns 0 on success. */
int cil_thread_start(cil_thread_fn fn, void* arg, size_t stack_size);
void cil_thread_yield(void);
/* Number of hardware threads (System.Environment.ProcessorCount). */
int32_t cil_platform_processor_count(void);

#ifndef CIL_THREAD_STACK_SIZE
#  if defined(__PPU__)
#    define CIL_THREAD_STACK_SIZE (4u * 1024u * 1024u)    /* committed: lv2 allocates it */
#  else
#    define CIL_THREAD_STACK_SIZE (8u * 1024u * 1024u)    /* reserved, like the PC main thread */
#  endif
#endif

/* ---- I/O and process ---- */
void cil_platform_init(void);
/* fd: 1 = stdout, 2 = stderr. */
void cil_platform_write(int fd, const char* data, size_t len);
/* Also copy everything written through cil_platform_write to this file (NULL: stop). On the PS3
   the TTY is only visible through a debugger or the emulator's log, so a file in the title
   folder is the readable trace of a run. */
void cil_platform_set_log_file(const char* path);
void cil_platform_flush(void);
CIL_NORETURN void cil_platform_exit(int code);
const char* cil_platform_getenv(const char* name);
/* Monotonic time in 100 ns ticks (System.DateTime/Stopwatch/Environment.TickCount). */
int64_t cil_platform_ticks(void);
/* Wall-clock time: 100 ns ticks since 0001-01-01 UTC (DateTime.UtcNow). */
int64_t cil_platform_utc_ticks(void);
/* Seed of new System.Random(): the ticks, unless a fixed seed was set (test automation makes
   runs reproducible with one). */
int32_t cil_platform_random_seed(void);
void cil_platform_set_random_seed(int32_t seed);
/* Thread.Sleep (ms > 0) */
void cil_platform_sleep_ms(int32_t ms);
/* Runs the program (cil2c's generated main passes its body as entry) and returns its result.
   On the PS3 the body runs on a PPU thread with a CIL_MAIN_STACK_SIZE stack (default 8 MB):
   lv2 gives the primary thread at most 1 MB, and the compiled game needs more (deep call
   chains with large frames and setjmp-based exception frames). Elsewhere entry is called
   directly (the PC build links with an 8 MB stack). */
int cil_platform_main(int argc, char** argv, int (*entry)(int argc, char** argv));
/* Stack size of the thread that runs the program (0 if unknown). */
size_t cil_platform_main_stack_size(void);
/* main()'s arguments, recorded by the generated main before anything else runs
   (on the PS3 argv[0] is the path of the running ELF/SELF: the title folder is next to it). */
void cil_platform_set_args(int argc, char** argv);
int cil_platform_argc(void);
const char* cil_platform_argv(int i);

#endif /* CIL_PLATFORM_H */
