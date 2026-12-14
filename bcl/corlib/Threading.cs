// System.Threading on real OS threads (runtime/cil_threads.c, runtime/cil_gc.c):
//   * Thread: one OS thread per Start (Win32 threads on the PC, lv2 PPU threads on the PS3).
//     The collector stops every thread at safepoints, so threads allocate freely.
//   * Monitor (C# lock, Wait/Pulse/PulseAll, re-entrant), Interlocked (atomic, full barrier),
//     Volatile, Thread.MemoryBarrier.
//   * WaitHandle, EventWaitHandle, AutoResetEvent, ManualResetEvent and ThreadPool, written on
//     top of Monitor.
using System.Collections.Generic;
using Cil2C.Runtime;

namespace System
{
    [AttributeUsage(AttributeTargets.Field, Inherited = false)]
    public class ThreadStaticAttribute : Attribute { }
}

namespace System.Threading
{
    internal static class ThreadNative
    {
        [RuntimeImport("cil_thread_create")] internal static extern int Create(Thread thread, IntPtr entry, int stackSize, bool background);
        [RuntimeImport("cil_thread_managed")] internal static extern Thread GetCurrent();
        [RuntimeImport("cil_thread_set_managed")] internal static extern void SetCurrent(Thread thread);
        [RuntimeImport("cil_thread_set_background")] internal static extern void SetBackground(bool background);
        [RuntimeImport("cil_thread_sleep")] internal static extern void Sleep(int ms);
        [RuntimeImport("cil_thread_yield")] internal static extern void Yield();
        [RuntimeImport("cil_thread_spin")] internal static extern void Spin(int iterations);
        [RuntimeImport("cil_memory_barrier")] internal static extern void MemoryBarrier();
        [RuntimeImport("cil_platform_processor_count")] internal static extern int ProcessorCount();
        [RuntimeImport("cil_monitor_enter")] internal static extern void MonitorEnter(object obj);
        [RuntimeImport("cil_monitor_try_enter")] internal static extern bool MonitorTryEnter(object obj, int ms);
        [RuntimeImport("cil_monitor_exit")] internal static extern bool MonitorExit(object obj);
        [RuntimeImport("cil_monitor_is_entered")] internal static extern bool MonitorIsEntered(object obj);
        [RuntimeImport("cil_monitor_wait")] internal static extern int MonitorWait(object obj, int ms);
        [RuntimeImport("cil_monitor_pulse")] internal static extern bool MonitorPulse(object obj, bool all);

        internal static int ToMilliseconds(TimeSpan timeout, string paramName)
        {
            long ms = (long)timeout.TotalMilliseconds;
            if (ms < -1 || ms > int.MaxValue) throw new ArgumentOutOfRangeException(paramName, "Number must be either non-negative and less than or equal to Int32.MaxValue or -1.");
            return (int)ms;
        }

        internal static void CheckTimeout(int ms, string paramName)
        {
            if (ms < -1) throw new ArgumentOutOfRangeException(paramName, "Number must be either non-negative and less than or equal to Int32.MaxValue or -1.");
        }
    }

    public delegate void WaitCallback(object state);

    public enum ThreadPriority { Lowest = 0, BelowNormal = 1, Normal = 2, AboveNormal = 3, Highest = 4 }

    [Flags]
    public enum ThreadState
    {
        Running = 0, StopRequested = 1, SuspendRequested = 2, Background = 4, Unstarted = 8,
        Stopped = 16, WaitSleepJoin = 32, Suspended = 64, AbortRequested = 128, Aborted = 256
    }

    public static class Timeout
    {
        public const int Infinite = -1;
        public static readonly TimeSpan InfiniteTimeSpan = new TimeSpan(-10000);
    }

    public sealed class Thread
    {
        private const int Unstarted = 0, Running = 1, Stopped = 2;
        private delegate void Entry(Thread thread);
        private static Entry entry;
        private static int lastId = 1;              // the main thread is 1

        private Delegate start;
        private object startArg;
        private volatile int state;
        private readonly int maxStackSize;
        private readonly int id;
        private bool background;
        private string name;
        private ThreadPriority priority = ThreadPriority.Normal;
        private System.Globalization.CultureInfo culture, uiCulture;

        public Thread(ThreadStart start) : this((Delegate)start, 0) { }
        public Thread(ThreadStart start, int maxStackSize) : this((Delegate)start, maxStackSize) { }
        public Thread(ParameterizedThreadStart start) : this((Delegate)start, 0) { }
        public Thread(ParameterizedThreadStart start, int maxStackSize) : this((Delegate)start, maxStackSize) { }

        private Thread(Delegate start, int maxStackSize)
        {
            if (start == null) throw new ArgumentNullException("start");
            if (maxStackSize < 0) throw new ArgumentOutOfRangeException("maxStackSize", "Non-negative number required.");
            this.start = start;
            this.maxStackSize = maxStackSize;
            id = Interlocked.Increment(ref lastId);
        }

        private Thread(int id) { this.id = id; state = Running; }

        /// <summary>The Thread object of the calling thread (created on first use for the main thread).</summary>
        public static Thread CurrentThread
        {
            get
            {
                Thread t = ThreadNative.GetCurrent();
                if (t == null)
                {
                    t = new Thread(1);
                    ThreadNative.SetCurrent(t);
                }
                return t;
            }
        }

        public string Name
        {
            get { return name; }
            set
            {
                if (name != null) throw new InvalidOperationException("This property has already been set and cannot be modified.");
                name = value;
            }
        }

        public bool IsBackground
        {
            get
            {
                if (state == Stopped) throw new ThreadStateException("Thread is dead; state cannot be accessed.");
                return background;
            }
            set
            {
                if (state == Stopped) throw new ThreadStateException("Thread is dead; state cannot be accessed.");
                background = value;
                if (state == Running && ThreadNative.GetCurrent() == this) ThreadNative.SetBackground(value);
            }
        }

        public bool IsAlive { get { return state == Running; } }
        public int ManagedThreadId { get { return id; } }
        public ThreadPriority Priority { get { return priority; } set { priority = value; } }
        public ThreadState ThreadState
        {
            get
            {
                ThreadState s = state == Unstarted ? ThreadState.Unstarted : state == Stopped ? ThreadState.Stopped : ThreadState.Running;
                return background ? s | ThreadState.Background : s;
            }
        }
        public System.Globalization.CultureInfo CurrentCulture
        {
            get { return culture ?? System.Globalization.CultureInfo.InvariantCulture; }
            set { culture = value; }
        }
        public System.Globalization.CultureInfo CurrentUICulture
        {
            get { return uiCulture ?? System.Globalization.CultureInfo.InvariantCulture; }
            set { uiCulture = value; }
        }

        public void Start()
        {
            StartCore(null);
        }

        public void Start(object parameter)
        {
            if (!(start is ParameterizedThreadStart))
                throw new InvalidOperationException("The thread was created with a ThreadStart delegate that does not accept a parameter.");
            StartCore(parameter);
        }

        private void StartCore(object parameter)
        {
            lock (this)
            {
                if (state != Unstarted) throw new ThreadStateException("Thread is running or terminated; it cannot restart.");
                state = Running;
            }
            startArg = parameter;
            if (entry == null) entry = ThreadMain;
            if (ThreadNative.Create(this, entry._methodPtr, maxStackSize, background) != 0)
            {
                state = Unstarted;
                throw new OutOfMemoryException("Thread creation failed.");
            }
        }

        // Runs on the new thread. An exception that escapes the body ends the process, as in .NET
        // (the runtime prints "Unhandled exception." and exits with 0xE0434352).
        private static void ThreadMain(Thread t)
        {
            try
            {
                ThreadStart ts = t.start as ThreadStart;
                if (ts != null) ts();
                else ((ParameterizedThreadStart)t.start)(t.startArg);
            }
            finally
            {
                t.start = null;
                t.startArg = null;
                lock (t)
                {
                    t.state = Stopped;
                    Monitor.PulseAll(t);
                }
            }
        }

        public void Join() { Join(Timeout.Infinite); }
        public bool Join(TimeSpan timeout) { return Join(ThreadNative.ToMilliseconds(timeout, "timeout")); }
        public bool Join(int millisecondsTimeout)
        {
            ThreadNative.CheckTimeout(millisecondsTimeout, "millisecondsTimeout");
            if (state == Unstarted) throw new ThreadStateException("Thread has not been started.");
            lock (this)
            {
                if (millisecondsTimeout < 0)
                {
                    while (state != Stopped) Monitor.Wait(this);
                    return true;
                }
                long deadline = RT.Ticks() + millisecondsTimeout * 10000L;
                while (state != Stopped)
                {
                    long left = (deadline - RT.Ticks() + 9999) / 10000;
                    if (left <= 0) return false;
                    Monitor.Wait(this, (int)left);
                }
                return true;
            }
        }

        /// <summary>Xbox 360: pins the thread to hardware threads. No effect here (the OS schedules).</summary>
        public void SetProcessorAffinity(params int[] processorNumbers) { }

        public void Abort() { throw new PlatformNotSupportedException("Thread abort is not supported on this platform."); }
        public void Interrupt() { throw new PlatformNotSupportedException("Thread interruption is not supported on this platform."); }

        public static void Sleep(int millisecondsTimeout)
        {
            ThreadNative.CheckTimeout(millisecondsTimeout, "millisecondsTimeout");
            if (millisecondsTimeout == Timeout.Infinite)
            {
                for (; ; ) ThreadNative.Sleep(int.MaxValue);
            }
            ThreadNative.Sleep(millisecondsTimeout);
        }
        public static void Sleep(TimeSpan timeout) { Sleep(ThreadNative.ToMilliseconds(timeout, "timeout")); }
        public static bool Yield() { ThreadNative.Yield(); return true; }
        public static void SpinWait(int iterations) { ThreadNative.Spin(iterations); }
        public static void MemoryBarrier() { ThreadNative.MemoryBarrier(); }

        public static int VolatileRead(ref int address) { return Volatile.Read(ref address); }
        public static long VolatileRead(ref long address) { return Volatile.Read(ref address); }
        public static float VolatileRead(ref float address) { return Volatile.Read(ref address); }
        public static double VolatileRead(ref double address) { return Volatile.Read(ref address); }
        public static object VolatileRead(ref object address) { return Volatile.Read(ref address); }
        public static void VolatileWrite(ref int address, int value) { Volatile.Write(ref address, value); }
        public static void VolatileWrite(ref long address, long value) { Volatile.Write(ref address, value); }
        public static void VolatileWrite(ref float address, float value) { Volatile.Write(ref address, value); }
        public static void VolatileWrite(ref double address, double value) { Volatile.Write(ref address, value); }
        public static void VolatileWrite(ref object address, object value) { Volatile.Write(ref address, value); }
    }

    public class ThreadStateException : SystemException
    {
        public ThreadStateException() : base("Thread was in an invalid state for the operation being executed.") { }
        public ThreadStateException(string message) : base(message) { }
    }

    public class SynchronizationLockException : SystemException
    {
        public SynchronizationLockException() : base("Object synchronization method was called from an unsynchronized block of code.") { }
        public SynchronizationLockException(string message) : base(message) { }
    }

    public static class Monitor
    {
        public static void Enter(object obj)
        {
            if (obj == null) throw new ArgumentNullException("obj");
            ThreadNative.MonitorEnter(obj);
        }

        public static void Enter(object obj, ref bool lockTaken)
        {
            if (lockTaken) throw new ArgumentException("The lockTaken argument must be set to false before calling this method.", "lockTaken");
            Enter(obj);
            lockTaken = true;
        }

        public static bool TryEnter(object obj) { return TryEnter(obj, 0); }
        public static bool TryEnter(object obj, TimeSpan timeout) { return TryEnter(obj, ThreadNative.ToMilliseconds(timeout, "timeout")); }
        public static bool TryEnter(object obj, int millisecondsTimeout)
        {
            if (obj == null) throw new ArgumentNullException("obj");
            ThreadNative.CheckTimeout(millisecondsTimeout, "millisecondsTimeout");
            return ThreadNative.MonitorTryEnter(obj, millisecondsTimeout);
        }
        public static void TryEnter(object obj, ref bool lockTaken) { TryEnter(obj, 0, ref lockTaken); }
        public static void TryEnter(object obj, int millisecondsTimeout, ref bool lockTaken)
        {
            if (lockTaken) throw new ArgumentException("The lockTaken argument must be set to false before calling this method.", "lockTaken");
            lockTaken = TryEnter(obj, millisecondsTimeout);
        }

        public static void Exit(object obj)
        {
            if (obj == null) throw new ArgumentNullException("obj");
            if (!ThreadNative.MonitorExit(obj)) throw new SynchronizationLockException();
        }

        public static bool IsEntered(object obj)
        {
            if (obj == null) throw new ArgumentNullException("obj");
            return ThreadNative.MonitorIsEntered(obj);
        }

        public static bool Wait(object obj) { return Wait(obj, Timeout.Infinite); }
        public static bool Wait(object obj, TimeSpan timeout) { return Wait(obj, ThreadNative.ToMilliseconds(timeout, "timeout")); }
        public static bool Wait(object obj, int millisecondsTimeout, bool exitContext) { return Wait(obj, millisecondsTimeout); }
        public static bool Wait(object obj, int millisecondsTimeout)
        {
            if (obj == null) throw new ArgumentNullException("obj");
            ThreadNative.CheckTimeout(millisecondsTimeout, "millisecondsTimeout");
            int r = ThreadNative.MonitorWait(obj, millisecondsTimeout);
            if (r < 0) throw new SynchronizationLockException();
            return r != 0;
        }

        public static void Pulse(object obj)
        {
            if (obj == null) throw new ArgumentNullException("obj");
            if (!ThreadNative.MonitorPulse(obj, false)) throw new SynchronizationLockException();
        }

        public static void PulseAll(object obj)
        {
            if (obj == null) throw new ArgumentNullException("obj");
            if (!ThreadNative.MonitorPulse(obj, true)) throw new SynchronizationLockException();
        }
    }

    /// <summary>Atomic operations; each is a full memory barrier, as in .NET.</summary>
    public static class Interlocked
    {
        [RuntimeImport("cil_interlocked_add32")] public static extern int Add(ref int location1, int value);
        [RuntimeImport("cil_interlocked_add64")] public static extern long Add(ref long location1, long value);
        public static int Increment(ref int location) { return Add(ref location, 1); }
        public static long Increment(ref long location) { return Add(ref location, 1L); }
        public static int Decrement(ref int location) { return Add(ref location, -1); }
        public static long Decrement(ref long location) { return Add(ref location, -1L); }

        [RuntimeImport("cil_interlocked_xchg32")] public static extern int Exchange(ref int location1, int value);
        [RuntimeImport("cil_interlocked_xchg64")] public static extern long Exchange(ref long location1, long value);
        [RuntimeImport("cil_interlocked_xchg_r4")] public static extern float Exchange(ref float location1, float value);
        [RuntimeImport("cil_interlocked_xchg_r8")] public static extern double Exchange(ref double location1, double value);
        [RuntimeImport("cil_interlocked_xchgptr")] public static extern object Exchange(ref object location1, object value);
        [RuntimeImport("cil_interlocked_xchgptr")] public static extern T Exchange<T>(ref T location1, T value) where T : class;

        [RuntimeImport("cil_interlocked_cas32")] public static extern int CompareExchange(ref int location1, int value, int comparand);
        [RuntimeImport("cil_interlocked_cas64")] public static extern long CompareExchange(ref long location1, long value, long comparand);
        [RuntimeImport("cil_interlocked_cas_r4")] public static extern float CompareExchange(ref float location1, float value, float comparand);
        [RuntimeImport("cil_interlocked_cas_r8")] public static extern double CompareExchange(ref double location1, double value, double comparand);
        [RuntimeImport("cil_interlocked_casptr")] public static extern object CompareExchange(ref object location1, object value, object comparand);
        [RuntimeImport("cil_interlocked_casptr")] public static extern T CompareExchange<T>(ref T location1, T value, T comparand) where T : class;

        [RuntimeImport("cil_interlocked_read64")] public static extern long Read(ref long location);
        public static void MemoryBarrier() { ThreadNative.MemoryBarrier(); }
    }

    /// <summary>Volatile reads and writes (a full barrier after the read / before the write).</summary>
    public static class Volatile
    {
        public static bool Read(ref bool location) { bool v = location; ThreadNative.MemoryBarrier(); return v; }
        public static int Read(ref int location) { int v = location; ThreadNative.MemoryBarrier(); return v; }
        public static uint Read(ref uint location) { uint v = location; ThreadNative.MemoryBarrier(); return v; }
        public static long Read(ref long location) { long v = location; ThreadNative.MemoryBarrier(); return v; }
        public static float Read(ref float location) { float v = location; ThreadNative.MemoryBarrier(); return v; }
        public static double Read(ref double location) { double v = location; ThreadNative.MemoryBarrier(); return v; }
        public static T Read<T>(ref T location) where T : class { T v = location; ThreadNative.MemoryBarrier(); return v; }
        public static void Write(ref bool location, bool value) { ThreadNative.MemoryBarrier(); location = value; }
        public static void Write(ref int location, int value) { ThreadNative.MemoryBarrier(); location = value; }
        public static void Write(ref uint location, uint value) { ThreadNative.MemoryBarrier(); location = value; }
        public static void Write(ref long location, long value) { ThreadNative.MemoryBarrier(); location = value; }
        public static void Write(ref float location, float value) { ThreadNative.MemoryBarrier(); location = value; }
        public static void Write(ref double location, double value) { ThreadNative.MemoryBarrier(); location = value; }
        public static void Write<T>(ref T location, T value) where T : class { ThreadNative.MemoryBarrier(); location = value; }
    }

    public abstract class WaitHandle : IDisposable
    {
        public const int WaitTimeout = 258;

        public virtual bool WaitOne() { return WaitOne(Timeout.Infinite); }
        public virtual bool WaitOne(TimeSpan timeout) { return WaitOne(ThreadNative.ToMilliseconds(timeout, "timeout")); }
        public virtual bool WaitOne(int millisecondsTimeout, bool exitContext) { return WaitOne(millisecondsTimeout); }
        public abstract bool WaitOne(int millisecondsTimeout);
        internal abstract bool TryTake();
        public virtual void Close() { }
        public void Dispose() { Close(); }

        public static bool WaitAll(WaitHandle[] waitHandles) { return WaitAll(waitHandles, Timeout.Infinite); }
        public static bool WaitAll(WaitHandle[] waitHandles, int millisecondsTimeout)
        {
            if (waitHandles == null) throw new ArgumentNullException("waitHandles");
            ThreadNative.CheckTimeout(millisecondsTimeout, "millisecondsTimeout");
            long deadline = millisecondsTimeout < 0 ? -1 : RT.Ticks() + millisecondsTimeout * 10000L;
            for (int i = 0; i < waitHandles.Length; i++)
            {
                int left = Timeout.Infinite;
                if (deadline >= 0)
                {
                    long l = (deadline - RT.Ticks() + 9999) / 10000;
                    left = l < 0 ? 0 : (int)l;
                }
                if (!waitHandles[i].WaitOne(left)) return false;
            }
            return true;
        }

        public static int WaitAny(WaitHandle[] waitHandles) { return WaitAny(waitHandles, Timeout.Infinite); }
        public static int WaitAny(WaitHandle[] waitHandles, int millisecondsTimeout)
        {
            if (waitHandles == null) throw new ArgumentNullException("waitHandles");
            ThreadNative.CheckTimeout(millisecondsTimeout, "millisecondsTimeout");
            long deadline = millisecondsTimeout < 0 ? -1 : RT.Ticks() + millisecondsTimeout * 10000L;
            for (; ; )
            {
                for (int i = 0; i < waitHandles.Length; i++) if (waitHandles[i].TryTake()) return i;
                if (deadline >= 0 && RT.Ticks() >= deadline) return WaitTimeout;
                ThreadNative.Sleep(1);
            }
        }
    }

    public enum EventResetMode { AutoReset = 0, ManualReset = 1 }

    public class EventWaitHandle : WaitHandle
    {
        private bool signaled;
        private readonly bool autoReset;

        public EventWaitHandle(bool initialState, EventResetMode mode)
        {
            signaled = initialState;
            autoReset = mode == EventResetMode.AutoReset;
        }

        public bool Set()
        {
            lock (this)
            {
                signaled = true;
                if (autoReset) Monitor.Pulse(this); else Monitor.PulseAll(this);
            }
            return true;
        }

        public bool Reset()
        {
            lock (this) signaled = false;
            return true;
        }

        internal override bool TryTake()
        {
            lock (this)
            {
                if (!signaled) return false;
                if (autoReset) signaled = false;
                return true;
            }
        }

        public override bool WaitOne(int millisecondsTimeout)
        {
            ThreadNative.CheckTimeout(millisecondsTimeout, "millisecondsTimeout");
            lock (this)
            {
                long deadline = millisecondsTimeout < 0 ? -1 : RT.Ticks() + millisecondsTimeout * 10000L;
                while (!signaled)
                {
                    if (deadline < 0) Monitor.Wait(this);
                    else
                    {
                        long left = (deadline - RT.Ticks() + 9999) / 10000;
                        if (left <= 0) return false;
                        Monitor.Wait(this, (int)left);
                    }
                }
                if (autoReset) signaled = false;
                return true;
            }
        }
    }

    public sealed class AutoResetEvent : EventWaitHandle
    {
        public AutoResetEvent(bool initialState) : base(initialState, EventResetMode.AutoReset) { }
    }

    public sealed class ManualResetEvent : EventWaitHandle
    {
        public ManualResetEvent(bool initialState) : base(initialState, EventResetMode.ManualReset) { }
    }

    /// <summary>Work items run on background threads, at most two per processor.</summary>
    public static class ThreadPool
    {
        private struct Item { public WaitCallback Callback; public object State; }
        private static readonly Queue<Item> queue = new Queue<Item>();
        private static int workers, idle;

        public static bool QueueUserWorkItem(WaitCallback callBack) { return QueueUserWorkItem(callBack, null); }
        public static bool QueueUserWorkItem(WaitCallback callBack, object state)
        {
            if (callBack == null) throw new ArgumentNullException("callBack");
            bool spawn = false;
            lock (queue)
            {
                Item it;
                it.Callback = callBack;
                it.State = state;
                queue.Enqueue(it);
                if (idle > 0) Monitor.Pulse(queue);
                else if (workers < 2 * ThreadNative.ProcessorCount()) { workers++; spawn = true; }
            }
            if (spawn)
            {
                Thread t = new Thread(Worker);
                t.IsBackground = true;
                t.Start();
            }
            return true;
        }

        private static void Worker()
        {
            for (; ; )
            {
                Item it;
                lock (queue)
                {
                    while (queue.Count == 0)
                    {
                        idle++;
                        Monitor.Wait(queue);
                        idle--;
                    }
                    it = queue.Dequeue();
                }
                it.Callback(it.State);
            }
        }

        public static void GetMaxThreads(out int workerThreads, out int completionPortThreads)
        {
            workerThreads = 2 * ThreadNative.ProcessorCount();
            completionPortThreads = 0;
        }
    }
}
