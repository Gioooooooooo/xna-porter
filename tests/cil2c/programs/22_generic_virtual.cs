// Generic virtual methods: virtual/abstract generic methods overridden at several levels,
// `new virtual` hiding, base calls, generic interface methods on classes and structs (boxed and
// through constrained calls), explicit implementations, generic owners, delegates to generic
// virtual methods (ldvirtftn), a ContentManager-like Load<T> override.
using System;
using System.Collections.Generic;

abstract class Shape
{
    public abstract string Describe<T>(T arg);
    public virtual T Pick<T>(T a, T b) { return a; }
    public virtual string Twice<T>(T v) { return "Shape:" + v + v; }
}

class Circle : Shape
{
    public override string Describe<T>(T arg) { return "Circle(" + typeof(T).Name + " " + arg + ")"; }
    public override T Pick<T>(T a, T b) { return b; }
}

class Ring : Circle
{
    public override string Describe<T>(T arg) { return "Ring/" + base.Describe(arg); }
    public override string Twice<T>(T v) { return "Ring:" + base.Twice(v); }
}

class Square : Shape
{
    public override string Describe<T>(T arg) { return "Square[" + arg + "]"; }
    public new virtual T Pick<T>(T a, T b) { return default(T); }   // hides Shape.Pick
}

class FancySquare : Square
{
    public override T Pick<T>(T a, T b) { return b; }               // overrides Square.Pick, not Shape.Pick
}

interface IVisitor
{
    string Visit<T>(T item);
    R Convert<T, R>(T item, Func<T, R> f);
}

class Printer : IVisitor
{
    public virtual string Visit<T>(T item) { return "print " + item; }
    public R Convert<T, R>(T item, Func<T, R> f) { return f(item); }
}

class LoudPrinter : Printer
{
    public override string Visit<T>(T item) { return base.Visit(item).ToUpper() + "!"; }
}

struct Counter : IVisitor
{
    public int Calls;
    public string Visit<T>(T item) { Calls++; return "count " + item + " #" + Calls; }
    R IVisitor.Convert<T, R>(T item, Func<T, R> f) { Calls += 10; return f(item); }
}

interface IStore<K>
{
    V Get<V>(K key) where V : class;
}

class Store : IStore<string>
{
    readonly Dictionary<string, object> items = new Dictionary<string, object>();
    public Store() { items["a"] = "alpha"; items["l"] = new List<int> { 1, 2, 3 }; }
    public V Get<V>(string key) where V : class { return items[key] as V; }
}

class Content
{
    public virtual T Load<T>(string name) { return default(T); }
}

class CachingContent : Content
{
    readonly Dictionary<string, object> cache = new Dictionary<string, object>();
    public override T Load<T>(string name)
    {
        object o;
        if (!cache.TryGetValue(name, out o)) { o = name.Length; cache[name] = o; Console.WriteLine("  load " + name + " as " + typeof(T).Name); }
        return (T)o;
    }
}

class Program
{
    static string VisitAll<V>(ref V v, int x) where V : IVisitor { return v.Visit(x) + " / " + v.Visit("s"); }

    static void Main()
    {
        var shapes = new List<Shape> { new Circle(), new Ring(), new Square(), new FancySquare() };
        foreach (var s in shapes)
            Console.WriteLine(s.Describe(42) + " " + s.Describe("x") + " " + s.Describe(2.5) + " pick " + s.Pick(1, 2) + " " + s.Pick("a", "b") + " " + s.Twice('z'));
        Square sq = new FancySquare();
        Console.WriteLine("square pick " + sq.Pick(1, 2) + " shape pick " + ((Shape)sq).Pick(1, 2));

        var visitors = new IVisitor[] { new Printer(), new LoudPrinter(), new Counter() };
        foreach (var v in visitors)
            Console.WriteLine(v.Visit(7) + " | " + v.Visit("seven") + " | " + v.Convert(5, i => i * 3) + " | " + v.Convert("abc", t => t.Length));

        var c = new Counter();
        Console.WriteLine(VisitAll(ref c, 3) + " calls " + c.Calls);
        IVisitor boxed = c;
        Console.WriteLine(boxed.Convert(1.5, d => d * 2) + " boxed calls " + ((Counter)boxed).Calls + " original " + c.Calls);

        IStore<string> store = new Store();
        Console.WriteLine(store.Get<string>("a") + " " + store.Get<List<int>>("l").Count + " " + (store.Get<string>("l") == null));

        Func<int, string> f = new Ring().Describe<int>;
        Func<string, string> g = visitors[1].Visit<string>;
        Console.WriteLine(f(9) + " " + g("hey"));

        Content content = new CachingContent();
        Console.WriteLine(content.Load<int>("player") + content.Load<int>("player") + content.Load<object>("enemy").GetHashCode());
        Console.WriteLine(new Content().Load<string>("x") == null);
    }
}
