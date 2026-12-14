// System.Xml: XmlWriter to a stream (declaration, escaping, empty elements, indentation) and
// XmlReader over the result, the way games write and read their save and settings files.
using System;
using System.IO;
using System.Text;
using System.Xml;

class Program
{
    static string Text(MemoryStream ms)
    {
        byte[] b = ms.ToArray();
        int skip = b.Length >= 3 && b[0] == 0xEF && b[1] == 0xBB && b[2] == 0xBF ? 3 : 0;
        return "bom=" + (skip == 3) + " " + Encoding.UTF8.GetString(b, skip, b.Length - skip);
    }

    static byte[] Save(bool indent)
    {
        var ms = new MemoryStream();
        XmlWriter w = indent ? XmlWriter.Create(ms, new XmlWriterSettings { Indent = true }) : XmlWriter.Create(ms);
        w.WriteStartElement("Save");
        w.WriteAttributeString("version", "2 \"beta\" <x>");
        w.WriteElementString("Name", "Ann & Bob <3>");
        w.WriteElementString("Level", "12");
        w.WriteElementString("Empty", "");
        w.WriteStartElement("Items");
        for (int i = 0; i < 3; i++)
        {
            w.WriteStartElement("Item");
            w.WriteAttributeString("id", i.ToString());
            w.WriteString("item" + i);
            w.WriteEndElement();
        }
        w.WriteEndElement();
        w.WriteStartElement("Nested");
        w.WriteStartElement("Deep");
        w.WriteEndElement();
        w.WriteEndElement();
        w.WriteEndElement();
        w.Close();
        Console.WriteLine(Text(ms).Replace("\r", ""));    // the cil2c console turns "\n" into "\r\n" on Windows
        return ms.ToArray();
    }

    static void Load(byte[] data)
    {
        using (XmlReader r = XmlReader.Create(new MemoryStream(data)))
        {
            r.MoveToContent();
            Console.WriteLine(r.NodeType + " " + r.Name + " " + r.GetAttribute("version") + " " + r.AttributeCount + " " + r.Depth);
            r.ReadStartElement("Save");
            string name = r.ReadElementString("Name"), level = r.ReadElementString("Level");
            if (r.NodeType != XmlNodeType.Element) try { r.ReadElementContentAsString(); } catch (InvalidOperationException) { Console.Write(r.NodeType + " InvalidOperationException "); }
            r.MoveToContent();
            Console.WriteLine("[" + name + "] [" + level + "] [" + r.ReadElementContentAsString() + "]");
            // on <Items>: the call reads into it and fails at the first child element
            r.MoveToContent();
            try { r.ReadElementContentAsString(); } catch (XmlException) { Console.Write("XmlException " + r.Name + " "); }
            while (r.IsStartElement("Item"))
            {
                string id = r.GetAttribute("id");
                Console.Write(id + "=" + r.ReadElementString() + " ");
            }
            Console.WriteLine();
            r.ReadEndElement();
            Console.WriteLine(r.IsStartElement() + " " + r.Name + " " + r.IsEmptyElement + " " + r.Depth);
            r.Skip();
            Console.WriteLine(r.NodeType + " " + r.Name);
            r.ReadEndElement();
            Console.WriteLine(r.EOF + " " + r.Read());
        }
    }

    static void Main()
    {
        Load(Save(false));
        Load(Save(true));

        string doc = "<?xml version=\"1.0\"?>\n<!-- settings -->\n<config a='1' b=\"two\">\n  <v>x &lt; y &amp;&#65;&#x42;</v>\n  <![CDATA[<raw>]]>\n  <e/>\n</config>";
        var r2 = XmlReader.Create(new StringReader(doc));
        while (r2.Read())
        {
            string v = r2.NodeType == XmlNodeType.Whitespace ? "ws" : r2.Value;
            Console.WriteLine(r2.NodeType + " '" + r2.Name + "' '" + v + "' d" + r2.Depth + (r2.IsEmptyElement ? " empty" : "") + (r2.NodeType == XmlNodeType.Element ? " attrs" + r2.AttributeCount : ""));
            if (r2.NodeType == XmlNodeType.Element && r2.MoveToFirstAttribute())
            {
                do Console.WriteLine("  @" + r2.Name + "=" + r2.Value + " d" + r2.Depth); while (r2.MoveToNextAttribute());
                r2.MoveToElement();
            }
        }
        try { XmlReader.Create(new StringReader("<a><b></a>")).ReadToFollowing("zzz"); }
        catch (XmlException) { Console.WriteLine("XmlException"); }
        var sb = new StringBuilder();
        using (var w = XmlWriter.Create(sb, new XmlWriterSettings { OmitXmlDeclaration = true }))
        {
            w.WriteStartElement("p");
            w.WriteString("a\nb");
            w.WriteEndElement();
        }
        Console.WriteLine(sb.ToString().Replace("\r", "\\r").Replace("\n", "\\n"));
    }
}
