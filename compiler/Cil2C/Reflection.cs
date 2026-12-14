using System.Reflection;
using System.Reflection.Metadata;
using System.Text;

namespace Cil2C;

// Serialization metadata (System.Xml.Serialization.XmlSerializer in the corlib).
//
// The runtime keeps no general reflection data. When the program uses XmlSerializer, every
// type the program names with `ldtoken` (typeof) gets an entry in cil_reflect_table, and so do
// the types of its serializable members, transitively: the XML name, a creator (new T() for
// classes with a parameterless constructor), and per member (public non-readonly instance
// fields, then public read/write properties, base class members first; [XmlIgnore] skipped,
// [XmlElement]/[XmlAttribute] names) a getter and a setter thunk that copy the value through
// a pointer. List<T> entries also carry Count / indexer / Add thunks and the item type.
public sealed partial class Compiler
{
    readonly List<TType> tokenTypes = new();
    readonly HashSet<TType> tokenSeen = new();
    bool reflectionWanted;

    sealed class ReflMember
    {
        public string Name, XmlName;
        public TType Type;
        public bool IsAttribute, IsProperty;
        public NamedType Owner;          // declaring type
        public FieldDefInfo Field;
        public MethodInst Getter, Setter;
    }

    sealed class ReflType
    {
        public NamedType Type;
        public string XmlName;
        public MethodInst Ctor;
        public List<ReflMember> Members = new();
        public TType Item;               // List<T>: T
        public MethodInst Add, Count, GetItem;
    }

    readonly List<ReflType> reflOrder = new();
    readonly Dictionary<TType, ReflType> reflByType = new();
    readonly HashSet<TType> reflVisited = new();

    public void NoteTypeToken(TType t)
    {
        if (tokenSeen.Add(t)) tokenTypes.Add(t);
    }

    bool creatableWanted;
    readonly HashSet<TType> creatableSeen = new();

    bool ResolveReflection()
    {
        bool changed = false;
        // Type.GetType(string) / Activator.CreateInstance(Type): every constructed class with a
        // public parameterless constructor gets an entry (name and creator, no members)
        if (!creatableWanted)
            creatableWanted = methodOrder.Any(m => m.Owner.Def.M == TS.Corlib &&
                ((m.Owner.Def.FullName == "System.Type" && m.Def.Name == "GetType" && m.Def.IsStatic) ||
                 (m.Owner.Def.FullName == "System.Activator" && m.Def.Name == "CreateInstance" && m.Def.Arity == 0)));
        if (creatableWanted)
            foreach (var t in tdOrder.ToList())
            {
                if (t is not NamedType n || !(constructed.Contains(n) || tokenSeen.Contains(n)) || !creatableSeen.Add(n)) continue;
                // Activator.CreateInstance(typeof(V)) boxes default(V): the box needs V's vtable
                if (TS.IsValueType(n) && n.Args.Length == 0)
                {
                    if (!constructed.Contains(n)) { Construct(n); changed = true; }
                    continue;
                }
                if (reflByType.ContainsKey(n) || n.Def.IsInterface || n.Def.IsAbstract || TS.IsValueType(n) || n.Args.Length > 0 || IsDelegate(n)) continue;
                if (n.Def.M == TS.Corlib) continue;
                var ctor = n.Def.Methods.FirstOrDefault(m => m.Name == ".ctor" && !m.IsStatic && m.OpenSig.ParameterTypes.Length == 0 &&
                                                             (m.Attr & MethodAttributes.MemberAccessMask) == MethodAttributes.Public);
                if (ctor == null) continue;
                CheckNotEmitting(n.Key);
                var rt = new ReflType { Type = n, XmlName = XmlTypeName(n), Ctor = TS.Method(n, ctor, null) };
                Construct(n);
                RequireMethod(rt.Ctor);
                CctorCheck(n, null, false);
                reflByType[n] = rt;
                reflOrder.Add(rt);
                changed = true;
            }
        if (!reflectionWanted)
        {
            reflectionWanted = methodOrder.Any(m => m.Owner.Def.M == TS.Corlib && m.Owner.Def.FullName == "System.Xml.Serialization.XmlSerializer");
            if (!reflectionWanted) return changed;
        }
        int before = reflVisited.Count;
        foreach (var t in tokenTypes.ToList()) Reflect(t);
        return changed || reflVisited.Count != before;
    }

    bool IsCorlibNamed(NamedType n, string full) => n.Def.M == TS.Corlib && n.Def.FullName == full;

    void Reflect(TType t)
    {
        if (!reflVisited.Add(t)) return;
        CheckNotEmitting(t.Key);
        if (t is ArrayType a)
        {
            Construct(a);
            Reflect(a.Elem);
            return;
        }
        if (t is not NamedType n || n.Def.IsInterface || t is GenParamType) return;
        RequireTD(n);
        if (TS.PrimName(n) != null || n == TString || n == TObject || TS.IsEnum(n))
        {
            if (TS.IsValueType(n)) Construct(n);    // boxed values
            return;
        }
        if (IsDelegate(n) || n.Def.FullName.StartsWith("System.") && !IsCorlibNamed(n, "System.Collections.Generic.List`1")) return;
        if (reflByType.TryGetValue(n, out var old)) { reflOrder.Remove(old); reflByType.Remove(n); }   // creatable-only entry
        var rt = new ReflType { Type = n, XmlName = XmlTypeName(n) };
        reflByType[n] = rt;
        reflOrder.Add(rt);
        if (!n.Def.IsAbstract || TS.IsValueType(n)) Construct(n);
        if (!TS.IsValueType(n) && !n.Def.IsAbstract)
        {
            var ctor = n.Def.Methods.FirstOrDefault(m => m.Name == ".ctor" && !m.IsStatic && m.OpenSig.ParameterTypes.Length == 0 &&
                                                         (m.Attr & MethodAttributes.MemberAccessMask) == MethodAttributes.Public);
            if (ctor != null) { rt.Ctor = TS.Method(n, ctor, null); RequireMethod(rt.Ctor); CctorCheck(n, null, false); }
        }
        if (IsCorlibNamed(n, "System.Collections.Generic.List`1"))
        {
            rt.Item = n.Args[0];
            rt.Add = TS.Method(n, n.Def.Methods.First(m => m.Name == "Add" && !m.IsStatic && m.OpenSig.ParameterTypes.Length == 1), null);
            rt.Count = TS.Method(n, n.Def.Methods.First(m => m.Name == "get_Count" && !m.IsStatic), null);
            rt.GetItem = TS.Method(n, n.Def.Methods.First(m => m.Name == "get_Item" && !m.IsStatic), null);
            RequireMethod(rt.Add); RequireMethod(rt.Count); RequireMethod(rt.GetItem);
            Reflect(rt.Item);
            return;
        }
        // base class members first
        var chain = new List<NamedType>();
        for (var c = n; c != null && c != TObject && c != TValueType && !(c.Def.M == TS.Corlib); c = TS.BaseType(c)) chain.Insert(0, c);
        foreach (var c in chain)
        {
            var md = c.Def.M.MD;
            foreach (var f in c.Def.Fields)
            {
                if (f.IsStatic || f.IsLiteral) continue;
                if ((f.Attr & FieldAttributes.FieldAccessMask) != FieldAttributes.Public) continue;
                if ((f.Attr & FieldAttributes.InitOnly) != 0) continue;
                var attrs = XmlAttrs(c.Def.M, f.Def.GetCustomAttributes());
                if (attrs.ignore) continue;
                var ft = TS.FieldType(c, f);
                rt.Members.Add(new ReflMember { Name = f.Name, XmlName = attrs.name ?? f.Name, Type = ft, IsAttribute = attrs.attribute, Owner = c, Field = f });
            }
            foreach (var ph in c.Def.Def.GetProperties())
            {
                var pd = md.GetPropertyDefinition(ph);
                var acc = pd.GetAccessors();
                if (acc.Getter.IsNil || acc.Setter.IsNil) continue;
                var g = TS.GetMethodDef(c.Def.M, acc.Getter);
                var s = TS.GetMethodDef(c.Def.M, acc.Setter);
                if (g.IsStatic || (g.Attr & MethodAttributes.MemberAccessMask) != MethodAttributes.Public || (s.Attr & MethodAttributes.MemberAccessMask) != MethodAttributes.Public) continue;
                if (g.OpenSig.ParameterTypes.Length != 0) continue;     // indexers
                var attrs = XmlAttrs(c.Def.M, pd.GetCustomAttributes());
                if (attrs.ignore) continue;
                var gi = TS.Method(c, g, null);
                var si = TS.Method(c, s, null);
                string name = md.GetString(pd.Name);
                rt.Members.Add(new ReflMember { Name = name, XmlName = attrs.name ?? name, Type = gi.Sig.ReturnType, IsAttribute = attrs.attribute, IsProperty = true, Owner = c, Getter = gi, Setter = si });
            }
        }
        foreach (var m in rt.Members)
        {
            if (m.Getter != null) { RequireMethod(m.Getter); RequireMethod(m.Setter); }
            CType(m.Type);
            RequireTD(m.Type);
            Reflect(m.Type);
        }
    }

    /// <summary>[XmlIgnore], [XmlElement(name)] / [XmlAttribute(name)] (also ElementName/AttributeName).</summary>
    (bool ignore, bool attribute, string name) XmlAttrs(Module m, CustomAttributeHandleCollection cas)
    {
        var r = m.MD;
        bool ignore = false, attribute = false;
        string name = null;
        foreach (var cah in cas)
        {
            var ca = r.GetCustomAttribute(cah);
            string an = TypeSystem.AttrTypeName(r, ca.Constructor);
            if (an == "System.Xml.Serialization.XmlIgnoreAttribute") ignore = true;
            else if (an == "System.Xml.Serialization.XmlElementAttribute" || an == "System.Xml.Serialization.XmlAttributeAttribute")
            {
                if (an.EndsWith("XmlAttributeAttribute")) attribute = true;
                var br = r.GetBlobReader(ca.Value);
                br.ReadUInt16();
                int nfixed = CtorParamCount(r, ca.Constructor);
                if (nfixed == 1) { var s = br.ReadSerializedString(); if (!string.IsNullOrEmpty(s)) name = s; continue; }
                if (nfixed != 0) continue;
                int nnamed = br.ReadUInt16();
                for (int i = 0; i < nnamed; i++)
                {
                    br.ReadByte();                      // field / property
                    var tcode = (SerializationTypeCode)br.ReadByte();
                    string pn = br.ReadSerializedString();
                    if (tcode != SerializationTypeCode.String) break;
                    string v = br.ReadSerializedString();
                    if ((pn == "ElementName" || pn == "AttributeName") && !string.IsNullOrEmpty(v)) name = v;
                }
            }
        }
        return (ignore, attribute, name);
    }

    static int CtorParamCount(MetadataReader r, EntityHandle ctor)
    {
        BlobHandle sig = ctor.Kind == HandleKind.MethodDefinition ? r.GetMethodDefinition((MethodDefinitionHandle)ctor).Signature
                       : r.GetMemberReference((MemberReferenceHandle)ctor).Signature;
        var br = r.GetBlobReader(sig);
        br.ReadSignatureHeader();
        return br.ReadCompressedInteger();
    }

    static readonly Dictionary<string, string> XmlPrimNames = new()
    {
        ["String"] = "string", ["Int32"] = "int", ["Boolean"] = "boolean", ["Single"] = "float", ["Double"] = "double",
        ["Int64"] = "long", ["Int16"] = "short", ["Byte"] = "unsignedByte", ["SByte"] = "byte", ["UInt16"] = "unsignedShort",
        ["UInt32"] = "unsignedInt", ["UInt64"] = "unsignedLong", ["Char"] = "char", ["Object"] = "anyType",
    };

    string XmlTypeName(TType t)
    {
        switch (t)
        {
            case ArrayType a: return "ArrayOf" + Cap(XmlTypeName(a.Elem));
            case NamedType n:
                if (n.Def.M == TS.Corlib && n.Def.Namespace == "System" && XmlPrimNames.TryGetValue(n.Def.Name, out var p)) return p;
                if (IsCorlibNamed(n, "System.Collections.Generic.List`1")) return "ArrayOf" + Cap(XmlTypeName(n.Args[0]));
                var root = XmlRootName(n);
                if (root != null) return root;
                string name = n.Def.Name;
                int tick = name.IndexOf('`');
                return tick >= 0 ? name.Substring(0, tick) : name;
        }
        return t.Key;
    }

    static string Cap(string s) => s.Length == 0 ? s : char.ToUpperInvariant(s[0]) + s.Substring(1);

    string XmlRootName(NamedType n)
    {
        var r = n.Def.M.MD;
        foreach (var cah in n.Def.Def.GetCustomAttributes())
        {
            var ca = r.GetCustomAttribute(cah);
            if (TypeSystem.AttrTypeName(r, ca.Constructor) != "System.Xml.Serialization.XmlRootAttribute") continue;
            if (CtorParamCount(r, ca.Constructor) != 1) continue;
            var br = r.GetBlobReader(ca.Value);
            br.ReadUInt16();
            var s = br.ReadSerializedString();
            if (!string.IsNullOrEmpty(s)) return s;
        }
        return null;
    }

    void EmitReflection(StringBuilder o)
    {
        o.Append("\n/* ---- serialization metadata (XmlSerializer), see compiler/Cil2C/Reflection.cs ---- */\n");
        int k = 0;
        var entries = new List<string>();
        foreach (var rt in reflOrder)
        {
            var n = rt.Type;
            string mt = Mangle.Type(n);
            bool vt = TS.IsValueType(n);
            string self = vt ? $"({StructName(n)}*)obj" : $"({StructName(n)}*)obj";
            var mems = new List<string>();
            int j = 0;
            foreach (var m in rt.Members)
            {
                string ct = CType(m.Type);
                string g = $"rg_{mt}_{j}", s = $"rs_{mt}_{j}";
                if (m.IsProperty)
                {
                    string ot = TS.IsValueType(m.Owner) ? $"({StructName(m.Owner)}*)obj" : $"({ThisCType(m.Getter)})obj";
                    o.Append($"static void {g}(void* obj, void* out) {{ *({ct}*)out = {MethodName(m.Getter)}({ot}); }}\n");
                    o.Append($"static void {s}(void* obj, const void* in) {{ {MethodName(m.Setter)}({ot}, *(const {ct}*)in); }}\n");
                }
                else
                {
                    string ot = $"(({StructName(m.Owner)}*)obj)->{FieldName(m.Field)}";
                    o.Append($"static void {g}(void* obj, void* out) {{ *({ct}*)out = {ot}; }}\n");
                    o.Append($"static void {s}(void* obj, const void* in) {{ {ot} = *(const {ct}*)in; }}\n");
                }
                mems.Add($"{{ {CStr(m.XmlName)}, &{TD(m.Type)}, {(m.IsAttribute ? 1 : 0) | (m.IsProperty ? 2 : 0)}u, {g}, {s} }}");
                j++;
            }
            if (mems.Count > 0) o.Append($"static const cil_reflect_member rm_{mt}[] = {{ {string.Join(", ", mems)} }};\n");
            string create = "NULL";
            if (rt.Ctor != null)
            {
                var chk = CctorCheck(n, null, false);
                o.Append($"static void* rc_{mt}(void) {{ void* o; {chk ?? ""} o = cil_gc_alloc(&{TD(n)}, sizeof({StructName(n)})); {MethodName(rt.Ctor)}(o); return o; }}\n");
                create = "rc_" + mt;
            }
            string item = "NULL", add = "NULL", count = "NULL", get = "NULL";
            if (rt.Item != null)
            {
                string ict = CType(rt.Item);
                o.Append($"static void ra_{mt}(void* list, const void* in) {{ {MethodName(rt.Add)}(({StructName(n)}*)list, *(const {ict}*)in); }}\n");
                o.Append($"static int32_t rn_{mt}(void* list) {{ return {MethodName(rt.Count)}(({StructName(n)}*)list); }}\n");
                o.Append($"static void ri_{mt}(void* list, int32_t i, void* out) {{ *({ict}*)out = {MethodName(rt.GetItem)}(({StructName(n)}*)list, i); }}\n");
                item = "&" + TD(rt.Item); add = "ra_" + mt; count = "rn_" + mt; get = "ri_" + mt;
            }
            entries.Add($"{{ &{TD(n)}, {CStr(rt.XmlName)}, {create}, {rt.Members.Count}, {(mems.Count > 0 ? "rm_" + mt : "NULL")}, {item}, {add}, {count}, {get} }}");
            k++;
        }
        if (entries.Count > 0)
            o.Append($"static const cil_reflect cil_reflect_entries[] = {{ {string.Join(",\n    ", entries)} }};\nconst cil_reflect* const cil_reflect_table = cil_reflect_entries;\n");
        else
            o.Append("const cil_reflect* const cil_reflect_table = NULL;\n");
        o.Append($"const uint32_t cil_reflect_count = {entries.Count};\n");
    }
}
