// XmlSerializer as the sample games use it for settings and save files: public fields and
// read/write properties of primitives, strings, enums, nested classes and structs, List<T>
// and arrays, [XmlIgnore], [XmlElement(name)] and [XmlAttribute]; Serialize to a stream and
// an XmlWriter, Deserialize from a stream and an XmlReader, unknown and missing elements.
using System;
using System.Collections.Generic;
using System.IO;
using System.Text;
using System.Xml;
using System.Xml.Serialization;

public enum Difficulty { Easy, Normal, Hard }

public struct Point2 { public float X; public float Y; }

public class Item
{
    public string Name;
    public int Count;
    [XmlAttribute] public bool Equipped;
}

public class BaseSettings
{
    public int Version = 1;
}

public class Settings : BaseSettings
{
    public string PlayerName;
    public float Volume;
    public double Gamma { get; set; }
    public bool Fullscreen;
    public Difficulty Level;
    public long Score;
    public byte Slot;
    public char Initial;
    public Point2 Spawn;
    public Item Weapon;
    public List<Item> Inventory = new List<Item>();
    public List<string> Tags = new List<string>();
    public int[] HighScores;
    [XmlIgnore] public int Secret = 42;
    [XmlElement("Renamed")] public string Original;
    public string Missing;
    private int hidden = 5;
    public int Hidden { get { return hidden; } }
    public int ReadWrite { get { return hidden * 2; } set { hidden = value / 2; } }
    public readonly int ReadOnlyField = 9;
}

class Program
{
    static string Show(MemoryStream ms)
    {
        byte[] b = ms.ToArray();
        int skip = b.Length >= 3 && b[0] == 0xEF && b[1] == 0xBB && b[2] == 0xBF ? 3 : 0;
        return Encoding.UTF8.GetString(b, skip, b.Length - skip).Replace("\r", "");
    }

    static void Print(Settings s)
    {
        Console.WriteLine(s.Version + " [" + s.PlayerName + "] " + s.Volume + " " + s.Gamma + " " + s.Fullscreen + " " + s.Level + " " + s.Score + " " + s.Slot + " " + s.Initial + " " + s.Spawn.X + "," + s.Spawn.Y);
        Console.WriteLine((s.Weapon == null ? "null" : s.Weapon.Name + "/" + s.Weapon.Count + "/" + s.Weapon.Equipped) + " inv=" + s.Inventory.Count + " tags=" + string.Join("|", s.Tags) + " hs=" + (s.HighScores == null ? "null" : string.Join(",", s.HighScores)));
        foreach (var it in s.Inventory) Console.Write(it.Name + ":" + it.Count + ":" + it.Equipped + " ");
        Console.WriteLine();
        Console.WriteLine(s.Secret + " [" + s.Original + "] " + (s.Missing == null) + " " + s.Hidden + " " + s.ReadWrite + " " + s.ReadOnlyField);
    }

    static void Main()
    {
        var s = new Settings
        {
            Version = 3, PlayerName = "Ann & <Bob>", Volume = 0.75f, Gamma = 1.25, Fullscreen = true, Level = Difficulty.Hard,
            Score = 12345678901L, Slot = 2, Initial = 'Q', Spawn = new Point2 { X = 1.5f, Y = -2f },
            Weapon = new Item { Name = "Sword", Count = 1, Equipped = true }, HighScores = new[] { 300, 200, 100 },
            Secret = 7, Original = "orig", ReadWrite = 8,
        };
        s.Inventory.Add(new Item { Name = "Potion", Count = 3 });
        s.Inventory.Add(new Item { Name = "Key", Count = 1, Equipped = true });
        s.Tags.Add("a"); s.Tags.Add("b c");

        var ser = new XmlSerializer(typeof(Settings));
        var ms = new MemoryStream();
        ser.Serialize(ms, s);
        string text = Show(ms);
        Console.WriteLine(text);

        var back = (Settings)ser.Deserialize(new MemoryStream(ms.ToArray()));
        Print(back);

        // through XmlWriter / XmlReader
        var ms2 = new MemoryStream();
        using (var w = XmlWriter.Create(ms2)) ser.Serialize(w, back);
        Console.WriteLine(Show(ms2) == text.Replace("\n", "").Replace("  ", "").Replace("<?xml version=\"1.0\" encoding=\"utf-8\"?>", "<?xml version=\"1.0\" encoding=\"utf-8\"?>"));
        Console.WriteLine(Show(ms2).Length);
        using (var r = XmlReader.Create(new MemoryStream(ms2.ToArray())))
            Print((Settings)ser.Deserialize(r));

        // hand-written input: elements in another order, unknown elements, missing ones
        string doc = "<?xml version=\"1.0\"?>\n<Settings>\n  <Level>Easy</Level>\n  <Unknown><Deep>1</Deep></Unknown>\n  <PlayerName>Zed</PlayerName>\n  <Inventory>\n    <Item Equipped=\"true\"><Count>9</Count><Name>Bow</Name></Item>\n  </Inventory>\n  <HighScores><int>5</int></HighScores>\n  <Volume>0.5</Volume>\n</Settings>";
        Print((Settings)ser.Deserialize(new MemoryStream(Encoding.UTF8.GetBytes(doc))));

        var items = new XmlSerializer(typeof(List<Item>));
        var ms3 = new MemoryStream();
        items.Serialize(ms3, new List<Item> { new Item { Name = "x", Count = 1 } });
        Console.WriteLine(Show(ms3));
        var list = (List<Item>)items.Deserialize(new MemoryStream(ms3.ToArray()));
        Console.WriteLine(list.Count + " " + list[0].Name);

        try { ser.Deserialize(new MemoryStream(Encoding.UTF8.GetBytes("<Other />"))); }
        catch (InvalidOperationException) { Console.WriteLine("InvalidOperationException"); }
    }
}
