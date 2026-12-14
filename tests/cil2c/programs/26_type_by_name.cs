// Type.GetType(string) and Activator.CreateInstance(Type), the way the XNA samples' screen
// managers re-create their screens from saved type names.
using System;
using System.Collections.Generic;

public abstract class Screen { public abstract string Describe(); }
public class MenuScreen : Screen { public int Items = 3; public override string Describe() { return "menu " + Items; } }
public class GameplayScreen : Screen
{
    static int created;
    public GameplayScreen() { created++; }
    public override string Describe() { return "gameplay #" + created; }
}
public class NoDefault { public NoDefault(int x) { } }
public class Outer { public class Inner { public override string ToString() { return "inner"; } } }

class Program
{
    static void Main()
    {
        var screens = new List<Screen> { new MenuScreen(), new GameplayScreen() };
        var names = new List<string>();
        foreach (var s in screens) names.Add(s.GetType().AssemblyQualifiedName);
        foreach (var n in names)
        {
            Type t = Type.GetType(n);
            Screen s = Activator.CreateInstance(t) as Screen;
            Console.WriteLine(t.FullName + " " + t.Name + " -> " + s.Describe());
        }
        Console.WriteLine(Type.GetType("MenuScreen").FullName + " " + (Type.GetType("NoSuchType") == null));
        Console.WriteLine(Activator.CreateInstance(typeof(int)) + " " + Activator.CreateInstance(typeof(Outer.Inner)) + " " + new NoDefault(1).GetType().Name);
        try { Activator.CreateInstance(typeof(NoDefault)); } catch (MissingMethodException) { Console.WriteLine("MissingMethodException"); }
    }
}
