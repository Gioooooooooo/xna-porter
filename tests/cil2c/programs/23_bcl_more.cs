// Core library members the sample games of the corpus use (docs/API-COVERAGE.md): TimeSpan and
// DateTime arithmetic, Enum.CompareTo/Parse/IsDefined, Array.Clone/Reverse(Array),
// List.AsReadOnly, Queue/Stack from a collection, StringBuilder.Replace on a range,
// String.Compare with StringComparison, text readers and writers, directories, a finalizer.
using System;
using System.Collections.Generic;
using System.IO;
using System.Text;

enum Suit { Clubs, Diamonds, Hearts, Spades }
enum Small : byte { A = 1, B = 200 }
[Flags] enum Opts { None = 0, Fast = 1, Loud = 2, Big = 4 }

class WithFinalizer
{
    public int Value = 7;
    ~WithFinalizer() { Value = 0; }
}

class Program
{
    static void Main()
    {
        // TimeSpan / DateTime
        Console.WriteLine(TimeSpan.FromMinutes(1.5).Ticks + " " + TimeSpan.FromHours(0.25).TotalMinutes + " " + TimeSpan.FromDays(1.0).TotalHours);
        var ts = new TimeSpan(1, 2, 3, 4, 5);
        Console.WriteLine(ts.Days + " " + ts.Hours + " " + ts.Minutes + " " + ts.Seconds + " " + ts.Milliseconds + " " + ts.TotalDays.ToString("F4"));
        Console.WriteLine(ts + " | " + new TimeSpan(0, 0, 5) + " | " + (-new TimeSpan(0, 1, 30)) + " | " + TimeSpan.FromMilliseconds(1.25) + " | " + ts.Negate().Duration());
        var d0 = new DateTime(600000000000000000L);
        var d1 = d0 + TimeSpan.FromSeconds(10.0);
        var d2 = d0.AddMilliseconds(2500.5);
        Console.WriteLine((d1 - d0).TotalSeconds + " " + (d2.Ticks - d0.Ticks) + " " + (d0 <= d1) + " " + (d1 <= d0) + " " + (d0 < d2) + " " + (d2 >= d1) + " " + d1.CompareTo(d0));
        Console.WriteLine((d1 - TimeSpan.FromSeconds(10.0) == d0) + " " + d0.AddSeconds(-1.5).Ticks % 100000000 + " " + d0.Subtract(d1).TotalSeconds);

        // Enum
        object a = Suit.Hearts, b = Suit.Clubs;
        Console.WriteLine(((IComparable)a).CompareTo(b) + " " + Suit.Clubs.CompareTo(Suit.Spades) + " " + Small.B.CompareTo(Small.A) + " " + Suit.Hearts.CompareTo(null));
        try { Suit.Hearts.CompareTo(Small.A); } catch (ArgumentException) { Console.WriteLine("ArgumentException"); }
        Console.WriteLine(Enum.Parse(typeof(Suit), "Spades") + " " + Enum.Parse(typeof(Suit), "diamonds", true) + " " + Enum.Parse(typeof(Suit), " 2 ") + " " + (Suit)Enum.Parse(typeof(Suit), "Clubs"));
        Console.WriteLine(Enum.Parse(typeof(Opts), "Fast, Big") + " " + Enum.Parse(typeof(Small), "200") + " " + ((Opts)Enum.Parse(typeof(Opts), "Loud") | Opts.Fast));
        foreach (string bad in new[] { "Joker", "", "300", "spades" })
        {
            try { Console.WriteLine(Enum.Parse(bad == "300" ? typeof(Small) : typeof(Suit), bad)); }
            catch (OverflowException) { Console.WriteLine("Overflow " + bad); }
            catch (ArgumentException) { Console.WriteLine("ArgumentException " + bad); }
        }
        Console.WriteLine(Enum.IsDefined(typeof(Suit), 3) + " " + Enum.IsDefined(typeof(Suit), 4) + " " + Enum.IsDefined(typeof(Suit), "Hearts") + " " + Enum.IsDefined(typeof(Suit), "hearts") + " " + Enum.IsDefined(typeof(Suit), Suit.Spades));
        Console.WriteLine(typeof(Suit).IsEnum + " " + typeof(Program).IsEnum);

        // Arrays
        int[] arr = { 1, 2, 3, 4, 5 };
        int[] copy = (int[])arr.Clone();
        Array.Reverse(arr);
        Console.WriteLine(string.Join(",", arr) + " " + string.Join(",", copy));
        string[] words = { "a", "b", "c", "d" };
        Array.Reverse((Array)words, 1, 2);
        Console.WriteLine(string.Join(",", words));
        var big = new Guidish[3];
        for (int i = 0; i < 3; i++) big[i] = new Guidish { A = i, B = i * 10L, C = i * 0.5 };
        Array.Reverse(big);
        Console.WriteLine(big[0].A + " " + big[0].B + " " + big[2].C + " " + big[1].B);

        // Collections
        var list = new List<int> { 3, 1, 2 };
        var ro = list.AsReadOnly();
        list.Add(9);
        Console.WriteLine(ro.Count + " " + ro[3]);
        var q = new Queue<string>(new[] { "x", "y", "z" });
        var st = new Stack<int>(new List<int> { 1, 2, 3 });
        Console.WriteLine(q.Dequeue() + q.Count + " " + st.Pop() + st.Count);

        // Strings
        var sb = new StringBuilder("a.b.c.d.e");
        sb.Replace('.', '-', 2, 4);
        Console.WriteLine(sb.ToString());
        Console.WriteLine(Math.Sign(string.Compare("abc", "ABD", StringComparison.OrdinalIgnoreCase)) + " " + string.Compare("Hello", "hello", StringComparison.OrdinalIgnoreCase) + " " + Math.Sign(string.Compare("a", "b", StringComparison.Ordinal)) + " " + string.Compare(null, "x", StringComparison.OrdinalIgnoreCase) + " " + string.Compare("ab", "a", true));

        // Text I/O and directories
        string dir = "cil2c_dir_test";
        Clean(dir);
        Console.WriteLine(Directory.Exists(dir));
        Directory.CreateDirectory(dir + "/sub/deeper");
        Console.WriteLine(Directory.Exists(dir) + " " + Directory.Exists(dir + "/sub/deeper"));
        using (var w = new StreamWriter(dir + "/notes.txt"))
        {
            w.WriteLine("first line");
            w.Write("second ");
            w.Write(42);
            w.WriteLine();
            w.Write("last, no newline");
        }
        File.WriteAllText(dir + "/b.TXT", "one\ntwo\r\nthree");
        File.WriteAllBytes(dir + "/c.bin", new byte[] { 1, 2, 3 });
        using (var r = new StreamReader(dir + "/notes.txt"))
        {
            string line;
            while ((line = r.ReadLine()) != null) Console.WriteLine("[" + line + "]");
            Console.WriteLine(r.EndOfStream);
        }
        Console.WriteLine(string.Join("|", File.ReadAllLines(dir + "/b.TXT")) + " " + File.ReadAllText(dir + "/b.TXT").Length);
        var di = new DirectoryInfo(dir);
        var names = new List<string>();
        foreach (FileInfo fi in di.GetFiles("*.txt")) names.Add(fi.Name + ":" + fi.Length);
        names.Sort(string.CompareOrdinal);
        Console.WriteLine(di.Name + " " + di.Exists + " " + string.Join(",", names) + " " + di.GetFiles().Length + " " + di.GetDirectories().Length + " " + di.GetDirectories()[0].Name);
        Console.WriteLine(new FileInfo(dir + "/c.bin").Length + " " + new FileInfo(dir + "/c.bin").Exists + " " + new FileInfo(dir + "/none").Exists + " " + new DirectoryInfo(dir + "/none").Exists);
        File.Delete(dir + "/c.bin");
        File.Delete(dir + "/c.bin");
        Console.WriteLine(File.Exists(dir + "/c.bin") + " " + di.GetFiles("?.*").Length);
        try { Directory.GetFiles("cil2c_no_such_dir"); } catch (DirectoryNotFoundException) { Console.WriteLine("DirectoryNotFoundException"); }
        var sr = new StringReader("alpha\r\nbeta\n\ngamma");
        Console.WriteLine(sr.ReadLine() + "/" + sr.ReadLine() + "/" + sr.ReadLine() + "/" + (char)sr.Peek() + "/" + sr.ReadToEnd() + "/" + (sr.ReadLine() == null));
        var sw = new StringWriter();
        sw.Write("x="); sw.Write(1.5); sw.Write(' '); sw.Write(true);
        Console.WriteLine(sw.ToString());

        Clean(dir);
        Console.WriteLine(Directory.Exists(dir));

        // A class with a finalizer (finalizers need not run; the object works normally)
        var wf = new WithFinalizer();
        Console.WriteLine(wf.Value);
    }

    static void Clean(string dir)
    {
        if (!Directory.Exists(dir)) return;
        foreach (string f in Directory.GetFiles(dir)) File.Delete(f);
        foreach (string s in Directory.GetDirectories(dir)) Clean(s);
        Directory.Delete(dir);
    }
}

struct Guidish { public int A; public long B; public double C; }
