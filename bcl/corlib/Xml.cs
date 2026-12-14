// System.Xml subset: a forward-only XmlReader (elements, attributes, text, CDATA, comments,
// processing instructions, the five predefined entities and character references; no DTDs or
// namespaces processing) and an XmlWriter, as games use them for save files and settings.
// XmlSerializer is not here: it needs reflection over fields and properties that the cil2c
// runtime does not keep.
using System.Collections.Generic;
using System.IO;
using System.Text;

namespace System.Xml
{
    public enum XmlNodeType
    {
        None = 0, Element = 1, Attribute = 2, Text = 3, CDATA = 4, EntityReference = 5, Entity = 6,
        ProcessingInstruction = 7, Comment = 8, Document = 9, DocumentType = 10, DocumentFragment = 11,
        Notation = 12, Whitespace = 13, SignificantWhitespace = 14, EndElement = 15, EndEntity = 16,
        XmlDeclaration = 17
    }

    public enum ReadState { Initial = 0, Interactive = 1, Error = 2, EndOfFile = 3, Closed = 4 }

    public class XmlException : SystemException
    {
        private readonly int line, pos;
        public XmlException() : base("An XML error has occurred.") { }
        public XmlException(string message) : base(message) { }
        public XmlException(string message, Exception innerException, int lineNumber, int linePosition)
            : base(message + " Line " + lineNumber + ", position " + linePosition + ".", innerException) { line = lineNumber; pos = linePosition; }
        public int LineNumber { get { return line; } }
        public int LinePosition { get { return pos; } }
    }

    public sealed class XmlReaderSettings
    {
        public bool IgnoreWhitespace { get; set; }
        public bool IgnoreComments { get; set; }
        public bool IgnoreProcessingInstructions { get; set; }
        public bool CloseInput { get; set; }
    }

    public abstract class XmlReader : IDisposable
    {
        public static XmlReader Create(Stream input) { return Create(input, null); }
        public static XmlReader Create(Stream input, XmlReaderSettings settings)
        {
            if (input == null) throw new ArgumentNullException("input");
            string text = new StreamReader(input).ReadToEnd();
            return new XmlTextReaderImpl(text, settings, (settings != null && settings.CloseInput) ? input : null);
        }
        public static XmlReader Create(TextReader input) { return Create(input, null); }
        public static XmlReader Create(TextReader input, XmlReaderSettings settings)
        {
            if (input == null) throw new ArgumentNullException("input");
            return new XmlTextReaderImpl(input.ReadToEnd(), settings, null);
        }
        public static XmlReader Create(string inputUri) { return Create(File.OpenRead(inputUri), new XmlReaderSettings { CloseInput = true }); }

        public abstract XmlNodeType NodeType { get; }
        public abstract string Name { get; }
        public virtual string LocalName { get { string n = Name; int i = n.IndexOf(':'); return i < 0 ? n : n.Substring(i + 1); } }
        public virtual string Prefix { get { string n = Name; int i = n.IndexOf(':'); return i < 0 ? "" : n.Substring(0, i); } }
        public virtual string NamespaceURI { get { return ""; } }
        public abstract string Value { get; }
        public virtual bool HasValue
        {
            get
            {
                XmlNodeType t = NodeType;
                return t == XmlNodeType.Text || t == XmlNodeType.CDATA || t == XmlNodeType.Comment || t == XmlNodeType.Whitespace ||
                       t == XmlNodeType.SignificantWhitespace || t == XmlNodeType.ProcessingInstruction || t == XmlNodeType.XmlDeclaration ||
                       t == XmlNodeType.Attribute;
            }
        }
        public abstract int Depth { get; }
        public abstract bool IsEmptyElement { get; }
        public abstract bool EOF { get; }
        public abstract ReadState ReadState { get; }
        public abstract int AttributeCount { get; }
        public abstract string GetAttribute(string name);
        public abstract string GetAttribute(int i);
        public string this[string name] { get { return GetAttribute(name); } }
        public string this[int i] { get { return GetAttribute(i); } }
        public abstract bool MoveToAttribute(string name);
        public abstract bool MoveToFirstAttribute();
        public abstract bool MoveToNextAttribute();
        public abstract bool MoveToElement();
        public abstract bool Read();

        public virtual void Close() { }
        public void Dispose() { Dispose(true); }
        protected virtual void Dispose(bool disposing) { Close(); }

        internal XmlException Error(string message) { return new XmlException(message); }

        static bool IsContent(XmlNodeType t)
        {
            return t == XmlNodeType.Element || t == XmlNodeType.EndElement || t == XmlNodeType.Text || t == XmlNodeType.CDATA ||
                   t == XmlNodeType.EntityReference || t == XmlNodeType.EndEntity;
        }

        /// <summary>Skips whitespace, comments, processing instructions and the declaration.</summary>
        public virtual XmlNodeType MoveToContent()
        {
            do
            {
                if (NodeType == XmlNodeType.Attribute) { MoveToElement(); return NodeType; }
                if (IsContent(NodeType)) return NodeType;
            } while (Read());
            return NodeType;
        }

        public virtual bool IsStartElement() { return MoveToContent() == XmlNodeType.Element; }
        public virtual bool IsStartElement(string name) { return MoveToContent() == XmlNodeType.Element && Name == name; }

        public virtual void ReadStartElement()
        {
            if (MoveToContent() != XmlNodeType.Element) throw Error("'" + NodeType + "' is an invalid XmlNodeType.");
            Read();
        }
        public virtual void ReadStartElement(string name)
        {
            if (MoveToContent() != XmlNodeType.Element) throw Error("'" + NodeType + "' is an invalid XmlNodeType.");
            if (Name != name) throw Error("Element '" + name + "' was not found.");
            Read();
        }
        public virtual void ReadEndElement()
        {
            if (MoveToContent() != XmlNodeType.EndElement) throw Error("'" + NodeType + "' is an invalid XmlNodeType.");
            Read();
        }

        /// <summary>The concatenated text, CDATA and whitespace of the current node and its
        /// following siblings (comments and processing instructions are skipped).</summary>
        public virtual string ReadString()
        {
            if (NodeType == XmlNodeType.Attribute) MoveToElement();
            if (NodeType == XmlNodeType.Element)
            {
                if (IsEmptyElement) return "";
                if (!Read()) return "";
                if (NodeType == XmlNodeType.EndElement) return "";
            }
            StringBuilder sb = new StringBuilder();
            while (true)
            {
                XmlNodeType t = NodeType;
                if (t == XmlNodeType.Text || t == XmlNodeType.CDATA || t == XmlNodeType.Whitespace || t == XmlNodeType.SignificantWhitespace) sb.Append(Value);
                else if (t != XmlNodeType.Comment && t != XmlNodeType.ProcessingInstruction) break;
                if (!Read()) break;
            }
            return sb.ToString();
        }

        public virtual string ReadElementString()
        {
            if (MoveToContent() != XmlNodeType.Element) throw Error("'" + NodeType + "' is an invalid XmlNodeType.");
            return ReadElementText();
        }
        public virtual string ReadElementString(string name)
        {
            if (MoveToContent() != XmlNodeType.Element) throw Error("'" + NodeType + "' is an invalid XmlNodeType.");
            if (Name != name) throw Error("Element '" + name + "' was not found.");
            return ReadElementText();
        }
        string ReadElementText()
        {
            if (IsEmptyElement) { Read(); return ""; }
            Read();
            StringBuilder sb = new StringBuilder();
            while (true)
            {
                XmlNodeType t = NodeType;
                if (t == XmlNodeType.Text || t == XmlNodeType.CDATA || t == XmlNodeType.Whitespace || t == XmlNodeType.SignificantWhitespace) sb.Append(Value);
                else if (t != XmlNodeType.Comment && t != XmlNodeType.ProcessingInstruction) break;
                if (!Read()) break;
            }
            string s = sb.ToString();
            if (NodeType == XmlNodeType.Element) throw Error("ReadElementContentAs() methods cannot be called on an element that has child elements.");
            if (NodeType != XmlNodeType.EndElement) throw Error("'" + NodeType + "' is an invalid XmlNodeType.");
            Read();
            return s;
        }

        // like .NET, ReadElementContentAs* do not skip to content: the reader must be on the element
        public virtual string ReadElementContentAsString()
        {
            if (NodeType != XmlNodeType.Element) throw new InvalidOperationException("The ReadElementContentAsString method is not supported on node type " + NodeType + ".");
            return ReadElementText();
        }
        public virtual string ReadElementContentAsString(string localName, string namespaceURI)
        {
            if (NodeType != XmlNodeType.Element) throw new InvalidOperationException("The ReadElementContentAsString method is not supported on node type " + NodeType + ".");
            if (LocalName != localName) throw Error("Element '" + localName + "' was not found.");
            return ReadElementText();
        }
        public virtual int ReadElementContentAsInt() { return int.Parse(ReadElementContentAsString().Trim()); }
        public virtual float ReadElementContentAsFloat() { return float.Parse(ReadElementContentAsString().Trim()); }
        public virtual bool ReadElementContentAsBoolean()
        {
            string s = ReadElementContentAsString().Trim();
            if (s == "true" || s == "1") return true;
            if (s == "false" || s == "0") return false;
            throw new FormatException("The string '" + s + "' is not a valid Boolean value.");
        }
        public virtual string ReadContentAsString() { return ReadString(); }

        /// <summary>Skips the current element with its children.</summary>
        public virtual void Skip()
        {
            if (NodeType == XmlNodeType.Attribute) MoveToElement();
            if (NodeType == XmlNodeType.Element && !IsEmptyElement)
            {
                int depth = Depth;
                while (Read() && !(NodeType == XmlNodeType.EndElement && Depth == depth)) { }
            }
            Read();
        }

        public virtual bool ReadToFollowing(string name)
        {
            while (Read()) if (NodeType == XmlNodeType.Element && Name == name) return true;
            return false;
        }
        public virtual bool ReadToDescendant(string name)
        {
            if (NodeType != XmlNodeType.Element || IsEmptyElement) return false;
            int depth = Depth;
            while (Read() && Depth > depth) if (NodeType == XmlNodeType.Element && Name == name) return true;
            return false;
        }
        public virtual bool ReadToNextSibling(string name)
        {
            int depth = Depth;
            if (NodeType == XmlNodeType.Element && !IsEmptyElement) Skip(); else Read();
            while (!EOF && Depth >= depth)
            {
                if (Depth == depth && NodeType == XmlNodeType.Element && Name == name) return true;
                if (NodeType == XmlNodeType.Element && !IsEmptyElement) Skip(); else Read();
            }
            return false;
        }
    }

    internal sealed class XmlTextReaderImpl : XmlReader
    {
        private readonly string s;
        private int p;
        private readonly bool ignoreWs, ignoreComments, ignorePIs;
        private Stream closeStream;
        private ReadState state = ReadState.Initial;
        private XmlNodeType type = XmlNodeType.None;
        private string name = "", value = "";
        private bool empty;
        private int depth;
        private readonly List<string> open = new List<string>();
        private readonly List<string> attrNames = new List<string>();
        private readonly List<string> attrValues = new List<string>();
        private int attr = -1;                 // current attribute while positioned on one

        internal XmlTextReaderImpl(string text, XmlReaderSettings settings, Stream closeStream)
        {
            s = text;
            if (settings != null) { ignoreWs = settings.IgnoreWhitespace; ignoreComments = settings.IgnoreComments; ignorePIs = settings.IgnoreProcessingInstructions; }
            this.closeStream = closeStream;
        }

        public override XmlNodeType NodeType { get { return attr >= 0 ? XmlNodeType.Attribute : type; } }
        public override string Name { get { return attr >= 0 ? attrNames[attr] : name; } }
        public override string Value { get { return attr >= 0 ? attrValues[attr] : value; } }
        public override int Depth { get { return attr >= 0 ? depth + 1 : depth; } }
        public override bool IsEmptyElement { get { return attr < 0 && type == XmlNodeType.Element && empty; } }
        public override bool EOF { get { return state == ReadState.EndOfFile; } }
        public override ReadState ReadState { get { return state; } }
        public override int AttributeCount { get { return type == XmlNodeType.Element || type == XmlNodeType.XmlDeclaration ? attrNames.Count : 0; } }
        public override string GetAttribute(string n) { int i = attrNames.IndexOf(n); return i < 0 ? null : attrValues[i]; }
        public override string GetAttribute(int i)
        {
            if (i < 0 || i >= attrNames.Count) throw new ArgumentOutOfRangeException("i");
            return attrValues[i];
        }
        public override bool MoveToAttribute(string n) { int i = attrNames.IndexOf(n); if (i < 0) return false; attr = i; return true; }
        public override bool MoveToFirstAttribute() { if (attrNames.Count == 0) return false; attr = 0; return true; }
        public override bool MoveToNextAttribute() { if (attr + 1 >= attrNames.Count) return false; attr++; return true; }
        public override bool MoveToElement() { if (attr < 0) return false; attr = -1; return true; }
        public override void Close()
        {
            state = ReadState.Closed;
            type = XmlNodeType.None;
            if (closeStream != null) { closeStream.Close(); closeStream = null; }
        }

        Exception Fail(string what)
        {
            int ln = 1, col = 1;
            for (int i = 0; i < p && i < s.Length; i++) { if (s[i] == '\n') { ln++; col = 1; } else col++; }
            state = ReadState.Error;
            return new XmlException(what, null, ln, col);
        }

        public override bool Read()
        {
            if (state == ReadState.Closed || state == ReadState.EndOfFile || state == ReadState.Error) return false;
            state = ReadState.Interactive;
            attr = -1;
            attrNames.Clear(); attrValues.Clear();
            while (true)
            {
                if (p >= s.Length)
                {
                    if (open.Count != 0) throw Fail("Unexpected end of file has occurred. The following elements are not closed: " + open[open.Count - 1] + ".");
                    type = XmlNodeType.None; name = ""; value = ""; state = ReadState.EndOfFile; depth = 0;
                    return false;
                }
                depth = open.Count;
                if (s[p] == '<')
                {
                    if (Starts("<!--"))
                    {
                        int e = s.IndexOf("-->", p + 4);
                        if (e < 0) throw Fail("Unexpected end of file while parsing Comment has occurred.");
                        value = s.Substring(p + 4, e - p - 4); p = e + 3;
                        if (ignoreComments) continue;
                        type = XmlNodeType.Comment; name = ""; return true;
                    }
                    if (Starts("<![CDATA["))
                    {
                        int e = s.IndexOf("]]>", p + 9);
                        if (e < 0) throw Fail("Unexpected end of file while parsing CDATA has occurred.");
                        value = s.Substring(p + 9, e - p - 9); p = e + 3;
                        type = XmlNodeType.CDATA; name = ""; return true;
                    }
                    if (Starts("<!"))
                    {
                        // DOCTYPE: skipped (with an internal subset in brackets)
                        int lvl = 0;
                        while (p < s.Length) { char c = s[p++]; if (c == '[') lvl++; else if (c == ']') lvl--; else if (c == '>' && lvl <= 0) break; }
                        continue;
                    }
                    if (Starts("<?"))
                    {
                        int e = s.IndexOf("?>", p + 2);
                        if (e < 0) throw Fail("Unexpected end of file has occurred.");
                        int q = p + 2;
                        string target = ReadName(ref q);
                        string body = s.Substring(q, e - q).Trim();
                        p = e + 2;
                        if (target == "xml")
                        {
                            type = XmlNodeType.XmlDeclaration; name = "xml"; value = body;
                            ParseAttributes(body);
                            return true;
                        }
                        if (ignorePIs) continue;
                        type = XmlNodeType.ProcessingInstruction; name = target; value = body; return true;
                    }
                    if (Starts("</"))
                    {
                        p += 2;
                        string n = ReadName(ref p);
                        SkipWs();
                        if (p >= s.Length || s[p] != '>') throw Fail("Expected '>'.");
                        p++;
                        if (open.Count == 0 || open[open.Count - 1] != n)
                            throw Fail(open.Count == 0 ? "Unexpected end tag." : "The '" + open[open.Count - 1] + "' start tag does not match the end tag of '" + n + "'.");
                        open.RemoveAt(open.Count - 1);
                        depth = open.Count;
                        type = XmlNodeType.EndElement; name = n; value = ""; empty = false;
                        return true;
                    }
                    // start tag
                    p++;
                    string en = ReadName(ref p);
                    if (en.Length == 0) throw Fail("Name cannot begin with the '" + (p < s.Length ? s[p] : ' ') + "' character.");
                    while (true)
                    {
                        SkipWs();
                        if (p >= s.Length) throw Fail("Unexpected end of file has occurred.");
                        if (s[p] == '>') { p++; empty = false; break; }
                        if (s[p] == '/' && p + 1 < s.Length && s[p + 1] == '>') { p += 2; empty = true; break; }
                        string an = ReadName(ref p);
                        if (an.Length == 0) throw Fail("Invalid character in an attribute name.");
                        SkipWs();
                        if (p >= s.Length || s[p] != '=') throw Fail("'=' expected after attribute '" + an + "'.");
                        p++;
                        SkipWs();
                        if (p >= s.Length || (s[p] != '"' && s[p] != '\'')) throw Fail("Attribute values must be quoted.");
                        char quote = s[p++];
                        int e = s.IndexOf(quote, p);
                        if (e < 0) throw Fail("Unexpected end of file has occurred.");
                        attrNames.Add(an);
                        attrValues.Add(Decode(s.Substring(p, e - p), true));
                        p = e + 1;
                    }
                    depth = open.Count;
                    if (!empty) open.Add(en);
                    type = XmlNodeType.Element; name = en; value = "";
                    return true;
                }
                // text up to the next tag
                int lt = s.IndexOf('<', p);
                if (lt < 0) lt = s.Length;
                string raw = s.Substring(p, lt - p);
                p = lt;
                bool ws = true;
                for (int i = 0; i < raw.Length; i++) { char c = raw[i]; if (c != ' ' && c != '\t' && c != '\r' && c != '\n') { ws = false; break; } }
                if (ws)
                {
                    if (ignoreWs) continue;
                    type = XmlNodeType.Whitespace; name = ""; value = raw.Replace("\r\n", "\n"); depth = open.Count; return true;
                }
                if (open.Count == 0) throw Fail("Data at the root level is invalid.");
                type = XmlNodeType.Text; name = ""; value = Decode(raw.Replace("\r\n", "\n"), false); depth = open.Count;
                return true;
            }
        }

        bool Starts(string t) { return string.CompareOrdinal(s, p, t, 0, t.Length) == 0; }
        void SkipWs() { while (p < s.Length && (s[p] == ' ' || s[p] == '\t' || s[p] == '\r' || s[p] == '\n')) p++; }

        string ReadName(ref int q)
        {
            int start = q;
            while (q < s.Length)
            {
                char c = s[q];
                if (c == ' ' || c == '\t' || c == '\r' || c == '\n' || c == '>' || c == '/' || c == '=' || c == '?' || c == '<' || c == '"' || c == '\'') break;
                q++;
            }
            return s.Substring(start, q - start);
        }

        void ParseAttributes(string body)
        {
            int q = 0;
            while (q < body.Length)
            {
                while (q < body.Length && (body[q] == ' ' || body[q] == '\t' || body[q] == '\r' || body[q] == '\n')) q++;
                int ns = q;
                while (q < body.Length && body[q] != '=' && body[q] != ' ') q++;
                string an = body.Substring(ns, q - ns);
                while (q < body.Length && body[q] != '"' && body[q] != '\'') q++;
                if (q >= body.Length) break;
                char quote = body[q++];
                int e = body.IndexOf(quote, q);
                if (e < 0) break;
                attrNames.Add(an); attrValues.Add(body.Substring(q, e - q));
                q = e + 1;
            }
        }

        string Decode(string t, bool attribute)
        {
            if (t.IndexOf('&') < 0 && !(attribute && (t.IndexOf('\n') >= 0 || t.IndexOf('\t') >= 0))) return t;
            StringBuilder sb = new StringBuilder(t.Length);
            for (int i = 0; i < t.Length; i++)
            {
                char c = t[i];
                if (attribute && (c == '\n' || c == '\t' || c == '\r')) { sb.Append(' '); continue; }
                if (c != '&') { sb.Append(c); continue; }
                int semi = t.IndexOf(';', i);
                if (semi < 0) throw Fail("An error occurred while parsing EntityName.");
                string ent = t.Substring(i + 1, semi - i - 1);
                if (ent == "lt") sb.Append('<');
                else if (ent == "gt") sb.Append('>');
                else if (ent == "amp") sb.Append('&');
                else if (ent == "quot") sb.Append('"');
                else if (ent == "apos") sb.Append('\'');
                else if (ent.Length > 1 && ent[0] == '#')
                {
                    int code = 0;
                    bool hex = ent[1] == 'x';
                    for (int k = hex ? 2 : 1; k < ent.Length; k++)
                    {
                        char d = ent[k];
                        int v = d >= '0' && d <= '9' ? d - '0' : hex && d >= 'a' && d <= 'f' ? d - 'a' + 10 : hex && d >= 'A' && d <= 'F' ? d - 'A' + 10 : -1;
                        if (v < 0) throw Fail("Invalid syntax for a " + (hex ? "hexadecimal" : "decimal") + " numeric entity reference.");
                        code = code * (hex ? 16 : 10) + v;
                    }
                    if (code >= 0x10000) { code -= 0x10000; sb.Append((char)(0xD800 + (code >> 10))); sb.Append((char)(0xDC00 + (code & 0x3FF))); }
                    else sb.Append((char)code);
                }
                else throw Fail("Reference to undeclared entity '" + ent + "'.");
                i = semi;
            }
            return sb.ToString();
        }
    }

    public enum ConformanceLevel { Auto = 0, Fragment = 1, Document = 2 }

    public sealed class XmlWriterSettings
    {
        public XmlWriterSettings() { Encoding = Encoding.UTF8; IndentChars = "  "; NewLineChars = "\r\n"; ConformanceLevel = ConformanceLevel.Document; }
        public Encoding Encoding { get; set; }
        public bool Indent { get; set; }
        public string IndentChars { get; set; }
        public string NewLineChars { get; set; }
        public bool OmitXmlDeclaration { get; set; }
        public bool CloseOutput { get; set; }
        public ConformanceLevel ConformanceLevel { get; set; }
    }

    public enum WriteState { Start = 0, Prolog = 1, Element = 2, Attribute = 3, Content = 4, Closed = 5, Error = 6 }

    public abstract class XmlWriter : IDisposable
    {
        public static XmlWriter Create(Stream output) { return Create(output, null); }
        public static XmlWriter Create(Stream output, XmlWriterSettings settings)
        {
            if (output == null) throw new ArgumentNullException("output");
            return new XmlTextWriterImpl(output, null, settings != null ? settings : new XmlWriterSettings(), true);
        }
        public static XmlWriter Create(TextWriter output) { return Create(output, null); }
        public static XmlWriter Create(TextWriter output, XmlWriterSettings settings)
        {
            if (output == null) throw new ArgumentNullException("output");
            return new XmlTextWriterImpl(null, output, settings != null ? settings : new XmlWriterSettings(), false);
        }
        public static XmlWriter Create(StringBuilder output) { return Create(new StringWriter(output), null); }
        public static XmlWriter Create(StringBuilder output, XmlWriterSettings settings) { return Create(new StringWriter(output), settings); }
        public static XmlWriter Create(string outputFileName) { return Create(outputFileName, null); }
        public static XmlWriter Create(string outputFileName, XmlWriterSettings settings)
        {
            XmlWriterSettings st = settings != null ? settings : new XmlWriterSettings();
            st.CloseOutput = true;
            return new XmlTextWriterImpl(File.Create(outputFileName), null, st, true);
        }

        public abstract WriteState WriteState { get; }
        public abstract void WriteStartDocument();
        public virtual void WriteStartDocument(bool standalone) { WriteStartDocument(); }
        public abstract void WriteEndDocument();
        public abstract void WriteStartElement(string prefix, string localName, string ns);
        public void WriteStartElement(string localName) { WriteStartElement(null, localName, null); }
        public void WriteStartElement(string localName, string ns) { WriteStartElement(null, localName, ns); }
        public abstract void WriteEndElement();
        public virtual void WriteFullEndElement() { WriteEndElement(); }
        public abstract void WriteStartAttribute(string prefix, string localName, string ns);
        public void WriteStartAttribute(string localName) { WriteStartAttribute(null, localName, null); }
        public abstract void WriteEndAttribute();
        public void WriteAttributeString(string localName, string value) { WriteStartAttribute(null, localName, null); WriteString(value); WriteEndAttribute(); }
        public void WriteAttributeString(string localName, string ns, string value) { WriteStartAttribute(null, localName, ns); WriteString(value); WriteEndAttribute(); }
        public void WriteElementString(string localName, string value) { WriteElementString(localName, null, value); }
        public void WriteElementString(string localName, string ns, string value)
        {
            WriteStartElement(null, localName, ns);
            if ((object)value != null && value.Length != 0) WriteString(value);
            WriteEndElement();
        }
        public abstract void WriteString(string text);
        public abstract void WriteCData(string text);
        public abstract void WriteComment(string text);
        public abstract void WriteRaw(string data);
        public virtual void WriteValue(string value) { WriteString(value); }
        public virtual void WriteValue(int value) { WriteString(value.ToString()); }
        public virtual void WriteValue(bool value) { WriteString(value ? "true" : "false"); }
        public virtual void WriteValue(float value) { WriteString(value.ToString()); }
        public virtual void WriteValue(object value) { WriteString(value == null ? "" : value.ToString()); }
        public abstract void Flush();
        public virtual void Close() { }
        public void Dispose() { Dispose(true); }
        protected virtual void Dispose(bool disposing) { if (WriteState != WriteState.Closed) Close(); }
    }

    /// <summary>XML text output: the declaration first (conformance Document, unless omitted),
    /// empty elements as &lt;a /&gt;, optional indentation; UTF-8 with a byte order mark on streams.</summary>
    internal sealed class XmlTextWriterImpl : XmlWriter
    {
        private Stream stream;
        private TextWriter tw;
        private readonly StringBuilder buf = new StringBuilder();
        private readonly XmlWriterSettings st;
        private readonly List<string> stack = new List<string>();
        private WriteState ws = WriteState.Start;
        private bool startOpen;              // "<name attrs" written, ">" not yet
        private bool inAttr;
        private bool declWritten, bomWritten, hadContent;
        private readonly bool isStream;

        internal XmlTextWriterImpl(Stream stream, TextWriter tw, XmlWriterSettings settings, bool isStream)
        {
            this.stream = stream; this.tw = tw; st = settings; this.isStream = isStream;
        }

        public override WriteState WriteState { get { return ws; } }

        void Decl()
        {
            if (declWritten) return;
            declWritten = true;
            if (st.ConformanceLevel == ConformanceLevel.Document && !st.OmitXmlDeclaration)
            {
                string enc = isStream ? "utf-8" : "utf-16";
                buf.Append("<?xml version=\"1.0\" encoding=\"" + enc + "\"?>");
                hadContent = true;
            }
        }

        void CloseStart()
        {
            if (inAttr) WriteEndAttribute();
            if (startOpen) { buf.Append('>'); startOpen = false; }
        }

        void NewLine(int level)
        {
            if (!st.Indent || !hadContent) return;
            buf.Append(st.NewLineChars);
            for (int i = 0; i < level; i++) buf.Append(st.IndentChars);
        }

        private readonly List<bool> mixed = new List<bool>();   // per open element: text written inside

        public override void WriteStartDocument() { if (ws != WriteState.Start) throw new InvalidOperationException("WriteStartDocument cannot be called on writers created with ConformanceLevel.Fragment."); Decl(); ws = WriteState.Prolog; }
        public override void WriteEndDocument() { while (stack.Count > 0) WriteEndElement(); ws = WriteState.Start; }

        public override void WriteStartElement(string prefix, string localName, string ns)
        {
            if (localName == null || localName.Length == 0) throw new ArgumentException("The empty string '' is not a valid local name.");
            Decl();
            CloseStart();
            if (stack.Count == 0 || !mixed[mixed.Count - 1]) NewLine(stack.Count);
            string n = (prefix != null && prefix.Length != 0) ? prefix + ":" + localName : localName;
            buf.Append('<').Append(n);
            if (ns != null && ns.Length != 0 && stack.Count == 0) buf.Append(" xmlns=\"").Append(Escape(ns, true, null)).Append('"');
            stack.Add(n);
            mixed.Add(false);
            startOpen = true;
            hadContent = true;
            ws = WriteState.Element;
        }

        public override void WriteEndElement()
        {
            if (stack.Count == 0) throw new InvalidOperationException("There was no XML start tag open.");
            if (inAttr) WriteEndAttribute();
            string n = stack[stack.Count - 1];
            bool m = mixed[mixed.Count - 1];
            stack.RemoveAt(stack.Count - 1);
            mixed.RemoveAt(mixed.Count - 1);
            if (startOpen) { buf.Append(" />"); startOpen = false; }
            else
            {
                if (!m) NewLine(stack.Count);
                buf.Append("</").Append(n).Append('>');
            }
            ws = stack.Count == 0 ? WriteState.Content : WriteState.Content;
            Pump();
        }

        public override void WriteFullEndElement()
        {
            if (startOpen) { buf.Append('>'); startOpen = false; mixed[mixed.Count - 1] = true; }
            WriteEndElement();
        }

        public override void WriteStartAttribute(string prefix, string localName, string ns)
        {
            if (!startOpen) throw new InvalidOperationException("Token StartAttribute in state Content would result in an invalid XML document.");
            if (inAttr) WriteEndAttribute();
            buf.Append(' ');
            if (prefix != null && prefix.Length != 0) buf.Append(prefix).Append(':');
            buf.Append(localName).Append("=\"");
            inAttr = true;
            ws = WriteState.Attribute;
        }

        public override void WriteEndAttribute()
        {
            if (!inAttr) return;
            buf.Append('"');
            inAttr = false;
            ws = WriteState.Element;
        }

        public override void WriteString(string text)
        {
            if (inAttr) { if (text != null) buf.Append(Escape(text, true, null)); return; }
            Decl();
            CloseStart();
            if (mixed.Count > 0) mixed[mixed.Count - 1] = true;
            if (text != null) buf.Append(Escape(text, false, st.NewLineChars));
            ws = WriteState.Content;
        }

        public override void WriteCData(string text)
        {
            Decl();
            CloseStart();
            if (mixed.Count > 0) mixed[mixed.Count - 1] = true;
            buf.Append("<![CDATA[").Append(text).Append("]]>");
            ws = WriteState.Content;
        }

        public override void WriteComment(string text)
        {
            Decl();
            CloseStart();
            if (mixed.Count == 0 || !mixed[mixed.Count - 1]) NewLine(stack.Count);
            buf.Append("<!--").Append(text).Append("-->");
            hadContent = true;
        }

        public override void WriteRaw(string data)
        {
            Decl();
            CloseStart();
            buf.Append(data);
        }

        // NewLineHandling.Replace: line breaks in text become newLine, in attributes character references
        static string Escape(string t, bool attribute, string newLine)
        {
            StringBuilder sb = null;
            for (int i = 0; i < t.Length; i++)
            {
                char c = t[i];
                string r = null;
                if (c == '&') r = "&amp;";
                else if (c == '<') r = "&lt;";
                else if (c == '>') r = "&gt;";
                else if (attribute && c == '"') r = "&quot;";
                else if (attribute && c == '\n') r = "&#xA;";
                else if (attribute && c == '\r') r = "&#xD;";
                else if (attribute && c == '\t') r = "&#x9;";
                else if (!attribute && c == '\n') r = newLine;
                else if (!attribute && c == '\r') { r = newLine; if (i + 1 < t.Length && t[i + 1] == '\n') { if (sb == null) { sb = new StringBuilder(t.Length + 16); sb.Append(t, 0, i); } sb.Append(r); i++; continue; } }
                if (r == null) { if (sb != null) sb.Append(c); continue; }
                if (sb == null) { sb = new StringBuilder(t.Length + 16); sb.Append(t, 0, i); }
                sb.Append(r);
            }
            return sb == null ? t : sb.ToString();
        }

        void Pump()
        {
            if (buf.Length < 8192) return;
            Emit();
        }

        void Emit()
        {
            if (buf.Length == 0 && (!isStream || bomWritten)) return;
            if (isStream)
            {
                if (!bomWritten)
                {
                    bomWritten = true;
                    if (st.Encoding is UTF8Encoding && ((UTF8Encoding)st.Encoding).EmitsBom) stream.Write(new byte[] { 0xEF, 0xBB, 0xBF }, 0, 3);
                }
                byte[] b = Encoding.UTF8.GetBytes(buf.ToString());
                stream.Write(b, 0, b.Length);
            }
            else tw.Write(buf.ToString());
            buf.Length = 0;
        }

        public override void Flush()
        {
            CloseStart();
            Emit();
            if (isStream) stream.Flush(); else tw.Flush();
        }

        public override void Close()
        {
            if (ws == WriteState.Closed) return;
            while (stack.Count > 0) WriteEndElement();
            Flush();
            if (st.CloseOutput) { if (isStream) stream.Close(); else tw.Close(); }
            ws = WriteState.Closed;
        }
    }
}

namespace System.Xml.Serialization
{
    [AttributeUsage(AttributeTargets.Property | AttributeTargets.Field | AttributeTargets.Parameter | AttributeTargets.ReturnValue)]
    public class XmlIgnoreAttribute : Attribute { public XmlIgnoreAttribute() { } }
    [AttributeUsage(AttributeTargets.Property | AttributeTargets.Field | AttributeTargets.Parameter | AttributeTargets.ReturnValue, AllowMultiple = true)]
    public class XmlElementAttribute : Attribute
    {
        public XmlElementAttribute() { }
        public XmlElementAttribute(string elementName) { ElementName = elementName; }
        public string ElementName { get; set; }
    }
    [AttributeUsage(AttributeTargets.Property | AttributeTargets.Field | AttributeTargets.Parameter | AttributeTargets.ReturnValue)]
    public class XmlAttributeAttribute : Attribute
    {
        public XmlAttributeAttribute() { }
        public XmlAttributeAttribute(string attributeName) { AttributeName = attributeName; }
        public string AttributeName { get; set; }
    }
    [AttributeUsage(AttributeTargets.Class | AttributeTargets.Struct | AttributeTargets.Enum | AttributeTargets.Interface | AttributeTargets.ReturnValue)]
    public class XmlRootAttribute : Attribute
    {
        public XmlRootAttribute() { }
        public XmlRootAttribute(string elementName) { ElementName = elementName; }
        public string ElementName { get; set; }
    }
}
