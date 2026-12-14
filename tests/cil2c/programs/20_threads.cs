// Real threads: Thread start/join, Monitor (lock, re-entrancy, Wait/Pulse/PulseAll, errors),
// Interlocked, volatile flags, [ThreadStatic], events, the thread pool, a type initializer raced
// by several threads, exceptions inside threads. The output does not depend on scheduling.
using System;
using System.Collections.Generic;
using System.Threading;

class SlowInit
{
    public static readonly int Value;
    public static int Runs;
    static SlowInit()
    {
        Runs++;
        Thread.Sleep(50);              // other threads must wait for this, not see Value == 0
        Value = 42;
    }
}

class BoundedQueue
{
    readonly Queue<int> items = new Queue<int>();
    readonly int capacity;
    public BoundedQueue(int capacity) { this.capacity = capacity; }
    public void Put(int v)
    {
        lock (items)
        {
            while (items.Count == capacity) Monitor.Wait(items);
            items.Enqueue(v);
            Monitor.PulseAll(items);
        }
    }
    public int Take()
    {
        lock (items)
        {
            while (items.Count == 0) Monitor.Wait(items);
            int v = items.Dequeue();
            Monitor.PulseAll(items);
            return v;
        }
    }
}

class Program
{
    static readonly object gate = new object();
    static int counter;
    static int atomicCounter;
    static long atomicLong;
    static volatile bool go;
    static volatile int seen;
    [ThreadStatic] static int perThread;
    [ThreadStatic] static string perThreadName;

    static void LockCounter()
    {
        for (int i = 0; i < 20000; i++)
        {
            lock (gate)
            {
                lock (gate) { counter++; }   // re-entrant
            }
        }
    }

    static void InterlockedCounter()
    {
        for (int i = 0; i < 20000; i++)
        {
            Interlocked.Increment(ref atomicCounter);
            Interlocked.Add(ref atomicLong, 3);
            int old;
            do { old = atomicCounter; } while (Interlocked.CompareExchange(ref atomicCounter, old + 1, old) != old);
            Interlocked.Decrement(ref atomicCounter);
        }
    }

    static int Fib(int n) { return n < 2 ? n : Fib(n - 1) + Fib(n - 2); }

    static void Main()
    {
        // 1. start / join, results through fields; each thread allocates and recurses
        var results = new long[4];
        var threads = new Thread[4];
        for (int t = 0; t < threads.Length; t++)
        {
            int k = t;
            threads[t] = new Thread(() =>
            {
                long s = 0;
                var list = new List<string>();
                for (int i = 0; i < 20000; i++) { list.Add("t" + k + "_" + i); if (list.Count > 500) list.Clear(); s += list.Count; }
                results[k] = s + Fib(20 + k);
            });
        }
        foreach (var th in threads) th.Start();
        foreach (var th in threads) th.Join();
        Console.WriteLine("results " + string.Join(",", results));
        Console.WriteLine("alive after join " + threads[0].IsAlive + " state " + threads[0].ThreadState);

        // 2. lock + re-entrancy, 3. Interlocked
        var ts = new List<Thread>();
        for (int t = 0; t < 4; t++) { ts.Add(new Thread(LockCounter)); ts.Add(new Thread(InterlockedCounter)); }
        foreach (var th in ts) th.Start();
        foreach (var th in ts) th.Join();
        Console.WriteLine("lock counter " + counter + ", interlocked " + atomicCounter + " " + atomicLong);
        Console.WriteLine("exchange " + Interlocked.Exchange(ref atomicCounter, 5) + " -> " + atomicCounter);
        string sref = "a";
        Console.WriteLine("cas ref " + Interlocked.CompareExchange(ref sref, "b", "a") + " " + sref + " " + Interlocked.CompareExchange(ref sref, "c", "a") + " " + sref);

        // 4. Wait / PulseAll: producers and consumers over a bounded queue
        var q = new BoundedQueue(3);
        long consumed = 0;
        var workers = new List<Thread>();
        for (int p = 0; p < 3; p++)
        {
            int baseV = p * 1000;
            workers.Add(new Thread(() => { for (int i = 1; i <= 300; i++) q.Put(baseV + i); }));
        }
        for (int c = 0; c < 3; c++)
            workers.Add(new Thread(() => { long s = 0; for (int i = 0; i < 300; i++) s += q.Take(); Interlocked.Add(ref consumed, s); }));
        foreach (var th in workers) th.Start();
        foreach (var th in workers) th.Join();
        Console.WriteLine("consumed " + consumed);

        // 5. errors
        try { Monitor.Exit(gate); } catch (SynchronizationLockException e) { Console.WriteLine("exit: " + e.GetType().Name + ": " + e.Message); }
        try { Monitor.Wait(gate); } catch (SynchronizationLockException e) { Console.WriteLine("wait: " + e.GetType().Name); }
        try { Monitor.Pulse(gate); } catch (SynchronizationLockException e) { Console.WriteLine("pulse: " + e.GetType().Name); }
        try { Monitor.Enter(null); } catch (ArgumentNullException e) { Console.WriteLine("enter null: " + e.GetType().Name); }
        lock (gate) { Console.WriteLine("wait timeout " + Monitor.Wait(gate, 20) + " entered " + Monitor.IsEntered(gate)); }
        Console.WriteLine("entered after " + Monitor.IsEntered(gate));
        try { threads[0].Start(); } catch (ThreadStateException e) { Console.WriteLine("restart: " + e.GetType().Name); }

        // 6. Join timeout, TryEnter from another thread
        var release = new ManualResetEvent(false);
        var holding = new ManualResetEvent(false);
        var blocker = new Thread(() => { lock (gate) { holding.Set(); release.WaitOne(); } });
        blocker.Start();
        holding.WaitOne();
        bool tryEnter = true;
        var prober = new Thread(() => { tryEnter = Monitor.TryEnter(gate, 10); });
        prober.Start(); prober.Join();
        Console.WriteLine("try enter while held " + tryEnter + ", join(10) " + blocker.Join(10));
        release.Set();
        Console.WriteLine("join " + blocker.Join(5000) + " alive " + blocker.IsAlive);

        // 7. [ThreadStatic]
        perThread = 7; perThreadName = "main";
        var tsResults = new string[3];
        var tsThreads = new Thread[3];
        for (int t = 0; t < 3; t++)
        {
            int k = t;
            tsThreads[t] = new Thread(() =>
            {
                int before = perThread;
                string nameBefore = perThreadName ?? "null";
                perThread = 100 + k; perThreadName = "w" + k;
                for (int i = 0; i < 2000; i++) { var junk = new int[16]; junk[0] = i; }
                tsResults[k] = before + "/" + nameBefore + "->" + perThread + "/" + perThreadName;
            });
            tsThreads[t].Start();
        }
        foreach (var th in tsThreads) th.Join();
        Console.WriteLine("thread static " + string.Join(" ", tsResults) + " main " + perThread + "/" + perThreadName);

        // 8. volatile flag handshake
        var spinner = new Thread(() => { while (!go) Thread.Yield(); seen = 1; });
        spinner.Start();
        Thread.Sleep(10);
        go = true;
        spinner.Join();
        Console.WriteLine("volatile seen " + seen);

        // 9. AutoResetEvent ping-pong
        var ping = new AutoResetEvent(false); var pong = new AutoResetEvent(false);
        int rounds = 0;
        var ponger = new Thread(() => { for (int i = 0; i < 200; i++) { ping.WaitOne(); rounds++; pong.Set(); } });
        ponger.Start();
        for (int i = 0; i < 200; i++) { ping.Set(); pong.WaitOne(); }
        ponger.Join();
        Console.WriteLine("ping-pong " + rounds + " timeout " + ping.WaitOne(5));

        // 10. thread pool
        int pending = 50; long poolSum = 0;
        var done = new ManualResetEvent(false);
        for (int i = 1; i <= 50; i++)
            ThreadPool.QueueUserWorkItem(o => { Interlocked.Add(ref poolSum, (int)o); if (Interlocked.Decrement(ref pending) == 0) done.Set(); }, i);
        Console.WriteLine("pool " + done.WaitOne(10000) + " " + poolSum);

        // 11. type initializer raced by threads
        var initSeen = new int[4];
        var initThreads = new Thread[4];
        for (int t = 0; t < 4; t++) { int k = t; initThreads[t] = new Thread(() => { initSeen[k] = SlowInit.Value; }); }
        foreach (var th in initThreads) th.Start();
        foreach (var th in initThreads) th.Join();
        Console.WriteLine("cctor " + string.Join(",", initSeen) + " runs " + SlowInit.Runs);

        // 12. exceptions stay on their thread
        string caught = null;
        var thrower = new Thread(() =>
        {
            try
            {
                try { throw new InvalidOperationException("inner"); }
                finally { caught = "finally;"; }
            }
            catch (InvalidOperationException e) { caught += e.Message; }
        });
        thrower.Start(); thrower.Join();
        Console.WriteLine("thread exception " + caught);

        // 13. parameterized start, names, ids
        object got = null;
        var gate2 = new ManualResetEvent(false);
        var pt = new Thread(o => { gate2.WaitOne(); got = o; }) { Name = "worker", IsBackground = true };
        pt.Start("payload");
        bool bg = pt.IsBackground;
        gate2.Set();
        pt.Join();
        Console.WriteLine("param " + got + " name " + pt.Name + " background " + bg);
        try { bg = pt.IsBackground; } catch (ThreadStateException e) { Console.WriteLine("dead: " + e.Message); }
        Console.WriteLine("ids distinct " + (pt.ManagedThreadId != Thread.CurrentThread.ManagedThreadId) + " main alive " + Thread.CurrentThread.IsAlive);
    }
}
