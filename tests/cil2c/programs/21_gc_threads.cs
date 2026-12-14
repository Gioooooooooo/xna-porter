// Collector under several threads: six threads allocate (the runner's 256 KB threshold makes
// collections frequent, each one stopping every thread at a safepoint) while each keeps its own
// tree, list and ring of arrays alive; one thread sleeps and one waits on a monitor during
// collections (safe regions). Checksums are compared with .NET.
using System;
using System.Collections.Generic;
using System.Threading;

class Node
{
    public Node Left, Right; public int Value; public string Tag;
    public static Node Build(int depth, int seed)
    {
        var n = new Node { Value = seed, Tag = depth == 0 ? "leaf" + seed : null };
        if (depth > 0) { n.Left = Build(depth - 1, seed * 2); n.Right = Build(depth - 1, seed * 2 + 1); }
        return n;
    }
    public long Sum() { long s = Value + (Tag == null ? 0 : Tag.Length); if (Left != null) s += Left.Sum() + Right.Sum(); return s; }
}

struct Holder { public string Name; public int[] Data; }

class Program
{
    static readonly object gate = new object();
    static bool release;

    static long Work(int id)
    {
        var keep = Node.Build(9, id);
        long expect = keep.Sum();
        var ring = new int[64][];
        var holders = new Holder[100];
        for (int i = 0; i < holders.Length; i++) holders[i] = new Holder { Name = "h" + id + "_" + i, Data = new int[] { i, id } };
        var list = new List<object>();
        long total = 0;
        for (int iter = 0; iter < 60000; iter++)
        {
            var a = new int[(iter % 200) + 4];
            a[0] = iter; a[a.Length - 1] = id;
            ring[iter & 63] = a;
            if (iter % 7 == 0) list.Add(iter % 3 == 0 ? (object)("s" + iter) : (object)new int[] { iter });
            if (list.Count > 300) list.RemoveRange(0, 150);
            if (iter % 3000 == 0) total += Node.Build(6, iter).Sum() & 0xFF;
            total += a.Length;
        }
        long ringSum = 0;
        foreach (var a in ring) ringSum += a[0] + a[a.Length - 1] + a.Length;
        long holderSum = 0;
        foreach (var h in holders) holderSum += h.Name.Length + h.Data[0] + h.Data[1];
        long listSum = 0;
        foreach (var o in list) listSum += o is string s ? s.Length : ((int[])o)[0];
        return (keep.Sum() == expect ? 1 : 0) + total + ringSum * 3 + holderSum * 5 + listSum * 7;
    }

    static void Main()
    {
        var results = new long[6];
        var threads = new List<Thread>();
        for (int t = 0; t < results.Length; t++)
        {
            int k = t;
            threads.Add(new Thread(() => { results[k] = Work(k + 1); }));
        }
        // a thread that holds references while sleeping, and one that waits on a monitor
        string sleeperCheck = null, waiterCheck = null;
        var sleeper = new Thread(() =>
        {
            var mine = new List<string>();
            for (int i = 0; i < 1000; i++) mine.Add("z" + i);
            Thread.Sleep(300);
            int n = 0; foreach (var s in mine) n += s.Length;
            sleeperCheck = mine[999] + " " + n;
        });
        var waiter = new Thread(() =>
        {
            var mine = Node.Build(8, 77);
            long before = mine.Sum();
            lock (gate) { while (!release) Monitor.Wait(gate); }
            waiterCheck = (mine.Sum() == before) + " " + before;
        });
        sleeper.Start(); waiter.Start();
        foreach (var th in threads) th.Start();
        foreach (var th in threads) th.Join();
        lock (gate) { release = true; Monitor.PulseAll(gate); }
        sleeper.Join(); waiter.Join();
        for (int t = 0; t < results.Length; t++) Console.WriteLine("worker " + t + " " + results[t]);
        Console.WriteLine("sleeper " + sleeperCheck);
        Console.WriteLine("waiter " + waiterCheck);
        GC.Collect();
        Console.WriteLine("done " + Work(9));
    }
}
