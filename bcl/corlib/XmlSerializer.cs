// System.Xml.Serialization.XmlSerializer over the serialization metadata cil2c generates for
// the types a program names with typeof (compiler/Cil2C/Reflection.cs, runtime cil_reflect_*):
// public fields and read/write properties of primitives, strings, enums, classes, structs,
// List<T> and T[]; [XmlIgnore], [XmlElement]/[XmlAttribute] names and [XmlRoot] are honoured.
// The output matches .NET's (declaration, xsi/xsd namespace declarations on the root,
// indented on streams and text writers).
using System.Collections.Generic;
using System.IO;
using System.Text;
using Cil2C.Runtime;

namespace System.Xml.Serialization
{
    internal static class RR
    {
        [RuntimeImport("cil_reflect_find")] internal static extern IntPtr Find(IntPtr td);
        [RuntimeImport("cil_reflect_member_count")] internal static extern int MemberCount(IntPtr r);
        [RuntimeImport("cil_reflect_member_name")] internal static extern string MemberName(IntPtr r, int i);
        [RuntimeImport("cil_reflect_member_type")] internal static extern IntPtr MemberType(IntPtr r, int i);
        [RuntimeImport("cil_reflect_member_flags")] internal static extern int MemberFlags(IntPtr r, int i);
        [RuntimeImport("cil_reflect_get")] internal static extern object Get(IntPtr r, int i, object obj);
        [RuntimeImport("cil_reflect_set")] internal static extern void Set(IntPtr r, int i, object obj, object value);
        [RuntimeImport("cil_reflect_create")] internal static extern object Create(IntPtr r);
        [RuntimeImport("cil_reflect_xml_name")] internal static extern string XmlName(IntPtr r);
        [RuntimeImport("cil_reflect_item_type")] internal static extern IntPtr ItemType(IntPtr r);
        [RuntimeImport("cil_reflect_list_count")] internal static extern int ListCount(IntPtr r, object list);
        [RuntimeImport("cil_reflect_list_get")] internal static extern object ListGet(IntPtr r, object list, int i);
        [RuntimeImport("cil_reflect_list_add")] internal static extern void ListAdd(IntPtr r, object list, object item);
        [RuntimeImport("cil_type_flags")] internal static extern uint TypeFlags(IntPtr td);
        [RuntimeImport("cil_type_element")] internal static extern IntPtr Element(IntPtr td);
        [RuntimeImport("cil_reflect_new_array")] internal static extern Array NewArray(IntPtr arrtd, int n);
        [RuntimeImport("cil_array_get_boxed")] internal static extern object ArrayGet(Array a, int i);
        [RuntimeImport("cil_array_set_boxed")] internal static extern void ArraySet(Array a, int i, object v);
        [RuntimeImport("cil_type_name_of")] internal static extern string TypeName(IntPtr td);
        [RuntimeImport("cil_enum_parse")] internal static extern object EnumParse(IntPtr td, string value, bool ignoreCase, out int status);

        internal const uint TF_VALUETYPE = 0x001, TF_ARRAY = 0x004, TF_STRING = 0x008, TF_ENUM = 0x010, TF_PRIMITIVE = 0x080, TF_MDARRAY = 0x400;
    }

    public class XmlSerializer
    {
        const string Xsi = "http://www.w3.org/2001/XMLSchema-instance";
        const string Xsd = "http://www.w3.org/2001/XMLSchema";
        private readonly IntPtr td;
        private readonly string rootName;

        public XmlSerializer(Type type)
        {
            if (type == null) throw new ArgumentNullException("type");
            td = type.TypeHandleValue;
            if (td == IntPtr.Zero || !Known(td))
                throw new InvalidOperationException("There was an error reflecting type '" + type.FullName + "' (cil2c keeps serialization metadata only for types the program names with typeof).");
            rootName = XmlTypeName(td);
        }
        public XmlSerializer(Type type, Type[] extraTypes) : this(type) { }
        public XmlSerializer(Type type, string defaultNamespace) : this(type) { }

        static bool Known(IntPtr t)
        {
            uint f = RR.TypeFlags(t);
            if ((f & RR.TF_ARRAY) != 0) return (f & RR.TF_MDARRAY) == 0 && Known(RR.Element(t));
            if ((f & (RR.TF_PRIMITIVE | RR.TF_ENUM | RR.TF_STRING)) != 0) return true;
            return RR.Find(t) != IntPtr.Zero;
        }

        // ---- names

        static string Prim(string clr)
        {
            switch (clr)
            {
                case "System.String": return "string";
                case "System.Int32": return "int";
                case "System.Boolean": return "boolean";
                case "System.Single": return "float";
                case "System.Double": return "double";
                case "System.Int64": return "long";
                case "System.Int16": return "short";
                case "System.Byte": return "unsignedByte";
                case "System.SByte": return "byte";
                case "System.UInt16": return "unsignedShort";
                case "System.UInt32": return "unsignedInt";
                case "System.UInt64": return "unsignedLong";
                case "System.Char": return "char";
                case "System.Object": return "anyType";
            }
            return null;
        }

        static string XmlTypeName(IntPtr t)
        {
            uint f = RR.TypeFlags(t);
            if ((f & RR.TF_ARRAY) != 0) return "ArrayOf" + Cap(XmlTypeName(RR.Element(t)));
            IntPtr r = RR.Find(t);
            if (r != IntPtr.Zero) return RR.XmlName(r);
            string clr = RR.TypeName(t);
            string p = Prim(clr);
            if (p != null) return p;
            int i = Math.Max(clr.LastIndexOf('.'), clr.LastIndexOf('+'));
            return i < 0 ? clr : clr.Substring(i + 1);
        }

        static string Cap(string s) { return s.Length == 0 ? s : char.ToUpperInvariant(s[0]) + s.Substring(1); }

        // ---- serialization

        public void Serialize(Stream stream, object o)
        {
            XmlWriter w = XmlWriter.Create(stream, new XmlWriterSettings { Indent = true });
            Serialize(w, o);
            w.Close();
        }

        public void Serialize(TextWriter textWriter, object o)
        {
            XmlWriter w = XmlWriter.Create(textWriter, new XmlWriterSettings { Indent = true });
            Serialize(w, o);
            w.Close();
        }

        public void Serialize(XmlWriter xmlWriter, object o)
        {
            if (xmlWriter == null) throw new ArgumentNullException("xmlWriter");
            xmlWriter.WriteStartElement(rootName);
            xmlWriter.WriteAttributeString("xmlns:xsi", Xsi);
            xmlWriter.WriteAttributeString("xmlns:xsd", Xsd);
            if (o == null) xmlWriter.WriteAttributeString("xsi:nil", "true");
            else WriteContent(xmlWriter, td, o);
            xmlWriter.WriteEndElement();
            xmlWriter.Flush();
        }

        static void WriteValue(XmlWriter w, string name, IntPtr t, object v)
        {
            if (v == null) return;                          // null members are left out
            w.WriteStartElement(name);
            WriteContent(w, t, v);
            w.WriteEndElement();
        }

        /// <summary>Attributes and children of an element whose start tag is open.</summary>
        static void WriteContent(XmlWriter w, IntPtr t, object v)
        {
            uint f = RR.TypeFlags(t);
            if ((f & (RR.TF_PRIMITIVE | RR.TF_ENUM | RR.TF_STRING)) != 0) { w.WriteString(Text(t, v)); return; }
            if ((f & RR.TF_ARRAY) != 0)
            {
                Array a = (Array)v;
                IntPtr et = RR.Element(t);
                string en = XmlTypeName(et);
                for (int i = 0; i < a.Length; i++) WriteItem(w, en, et, RR.ArrayGet(a, i));
                return;
            }
            IntPtr r = RR.Find(t);
            if (r == IntPtr.Zero) throw new InvalidOperationException("cil2c: no serialization metadata for " + RR.TypeName(t) + ".");
            IntPtr it = RR.ItemType(r);
            if (it != IntPtr.Zero)
            {
                string en = XmlTypeName(it);
                int n = RR.ListCount(r, v);
                for (int i = 0; i < n; i++) WriteItem(w, en, it, RR.ListGet(r, v, i));
                return;
            }
            int count = RR.MemberCount(r);
            for (int i = 0; i < count; i++)
            {
                if ((RR.MemberFlags(r, i) & 1) == 0) continue;
                object mv = RR.Get(r, i, v);
                if (mv != null) w.WriteAttributeString(RR.MemberName(r, i), Text(RR.MemberType(r, i), mv));
            }
            for (int i = 0; i < count; i++)
            {
                if ((RR.MemberFlags(r, i) & 1) != 0) continue;
                WriteValue(w, RR.MemberName(r, i), RR.MemberType(r, i), RR.Get(r, i, v));
            }
        }

        static void WriteItem(XmlWriter w, string name, IntPtr t, object v)
        {
            if (v == null)
            {
                w.WriteStartElement(name);
                w.WriteAttributeString("xsi:nil", "true");
                w.WriteEndElement();
                return;
            }
            WriteValue(w, name, t, v);
        }

        static string Text(IntPtr t, object v)
        {
            uint f = RR.TypeFlags(t);
            if ((f & RR.TF_ENUM) != 0) return v.ToString().Replace(", ", " ");
            if (v is bool) return (bool)v ? "true" : "false";
            if (v is char) return ((int)(char)v).ToString();
            if (v is float) return Real((float)v, ((float)v).ToString());
            if (v is double) return Real((double)v, ((double)v).ToString());
            return v.ToString();
        }

        static string Real(double d, string s)
        {
            if (d != d) return "NaN";
            if (d > double.MaxValue) return "INF";
            if (d < -double.MaxValue) return "-INF";
            return s;
        }

        // ---- deserialization

        public object Deserialize(Stream stream) { return Deserialize(XmlReader.Create(stream)); }
        public object Deserialize(TextReader textReader) { return Deserialize(XmlReader.Create(textReader)); }

        public object Deserialize(XmlReader xmlReader)
        {
            if (xmlReader == null) throw new ArgumentNullException("xmlReader");
            try
            {
                if (xmlReader.MoveToContent() != XmlNodeType.Element || xmlReader.LocalName != rootName)
                    throw new InvalidOperationException("<" + xmlReader.Name + " xmlns=''> was not expected.");
                return ReadValue(xmlReader, td, null);
            }
            catch (InvalidOperationException e) { throw new InvalidOperationException("There is an error in XML document.", e); }
            catch (XmlException e) { throw new InvalidOperationException("There is an error in XML document.", e); }
            catch (FormatException e) { throw new InvalidOperationException("There is an error in XML document.", e); }
            catch (OverflowException e) { throw new InvalidOperationException("There is an error in XML document.", e); }
        }

        /// <summary>Reads the element the reader is on (and moves past it) as a value of type t.
        /// current: the member's present value (lists are added to, as .NET does).</summary>
        static object ReadValue(XmlReader r, IntPtr t, object current)
        {
            if (r.GetAttribute("xsi:nil") == "true") { r.Skip(); return null; }
            uint f = RR.TypeFlags(t);
            if ((f & (RR.TF_PRIMITIVE | RR.TF_ENUM | RR.TF_STRING)) != 0) return Parse(t, r.ReadElementString());
            if ((f & RR.TF_ARRAY) != 0)
            {
                IntPtr et = RR.Element(t);
                List<object> items = ReadItems(r, et, XmlTypeName(et));
                Array a = RR.NewArray(t, items.Count);
                for (int i = 0; i < items.Count; i++) RR.ArraySet(a, i, items[i]);
                return a;
            }
            IntPtr info = RR.Find(t);
            if (info == IntPtr.Zero) throw new InvalidOperationException("cil2c: no serialization metadata for " + RR.TypeName(t) + ".");
            IntPtr it = RR.ItemType(info);
            if (it != IntPtr.Zero)
            {
                object list = current != null ? current : RR.Create(info);
                if (list == null) throw new InvalidOperationException(RR.TypeName(t) + " cannot be created: it has no parameterless constructor.");
                foreach (object o in ReadItems(r, it, XmlTypeName(it))) RR.ListAdd(info, list, o);
                return list;
            }
            object obj = (f & RR.TF_VALUETYPE) != 0 && current != null ? current : RR.Create(info);
            if (obj == null) throw new InvalidOperationException(RR.TypeName(t) + " cannot be serialized because it does not have a parameterless constructor.");
            int count = RR.MemberCount(info);
            for (int i = 0; i < count; i++)
            {
                if ((RR.MemberFlags(info, i) & 1) == 0) continue;
                string a = r.GetAttribute(RR.MemberName(info, i));
                if (a != null) RR.Set(info, i, obj, Parse(RR.MemberType(info, i), a));
            }
            if (r.IsEmptyElement) { r.Read(); return obj; }
            r.Read();
            while (r.MoveToContent() == XmlNodeType.Element)
            {
                string name = r.LocalName;
                int m = -1;
                for (int i = 0; i < count; i++)
                    if ((RR.MemberFlags(info, i) & 1) == 0 && RR.MemberName(info, i) == name) { m = i; break; }
                if (m < 0) { r.Skip(); continue; }
                IntPtr mt = RR.MemberType(info, m);
                uint mf = RR.TypeFlags(mt);
                object cur = (mf & RR.TF_VALUETYPE) != 0 || (RR.Find(mt) != IntPtr.Zero && RR.ItemType(RR.Find(mt)) != IntPtr.Zero) ? RR.Get(info, m, obj) : null;
                RR.Set(info, m, obj, ReadValue(r, mt, cur));
            }
            if (r.NodeType == XmlNodeType.EndElement) r.ReadEndElement();
            return obj;
        }

        static List<object> ReadItems(XmlReader r, IntPtr itemType, string itemName)
        {
            List<object> items = new List<object>();
            if (r.IsEmptyElement) { r.Read(); return items; }
            r.Read();
            while (r.MoveToContent() == XmlNodeType.Element)
            {
                if (r.LocalName == itemName) items.Add(ReadValue(r, itemType, null));
                else r.Skip();
            }
            if (r.NodeType == XmlNodeType.EndElement) r.ReadEndElement();
            return items;
        }

        static object Parse(IntPtr t, string s)
        {
            uint f = RR.TypeFlags(t);
            if ((f & RR.TF_STRING) != 0) return s;
            if ((f & RR.TF_ENUM) != 0)
            {
                int status;
                object e = RR.EnumParse(t, s.Trim().Replace(' ', ','), false, out status);
                if (status != 0) throw new InvalidOperationException("Instance validation error: '" + s + "' is not a valid value for " + RR.TypeName(t) + ".");
                return e;
            }
            string v = s.Trim();
            switch (RR.TypeName(t))
            {
                case "System.Boolean":
                    if (v == "true" || v == "1") return true;
                    if (v == "false" || v == "0") return false;
                    throw new FormatException("The string '" + s + "' is not a valid Boolean value.");
                case "System.Int32": return int.Parse(v);
                case "System.Int64": return long.Parse(v);
                case "System.Int16": { long x = long.Parse(v); if (x < short.MinValue || x > short.MaxValue) throw new OverflowException(); return (short)x; }
                case "System.SByte": { long x = long.Parse(v); if (x < sbyte.MinValue || x > sbyte.MaxValue) throw new OverflowException(); return (sbyte)x; }
                case "System.Byte": return byte.Parse(v);
                case "System.UInt16": { long x = long.Parse(v); if (x < 0 || x > ushort.MaxValue) throw new OverflowException(); return (ushort)x; }
                case "System.UInt32": { long x = long.Parse(v); if (x < 0 || x > uint.MaxValue) throw new OverflowException(); return (uint)x; }
                case "System.UInt64": { long x = long.Parse(v); if (x < 0) throw new OverflowException(); return (ulong)x; }
                case "System.Char": { long x = long.Parse(v); if (x < 0 || x > 0xFFFF) throw new OverflowException(); return (char)x; }
                case "System.Single":
                    if (v == "INF") return float.PositiveInfinity;
                    if (v == "-INF") return float.NegativeInfinity;
                    if (v == "NaN") return float.NaN;
                    return float.Parse(v);
                case "System.Double":
                    if (v == "INF") return double.PositiveInfinity;
                    if (v == "-INF") return double.NegativeInfinity;
                    if (v == "NaN") return double.NaN;
                    return double.Parse(v);
            }
            throw new InvalidOperationException("cil2c: cannot read a value of type " + RR.TypeName(t) + " from text.");
        }
    }
}
