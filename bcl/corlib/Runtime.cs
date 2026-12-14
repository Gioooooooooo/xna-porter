// Runtime services the game needs beyond the core types:
//   * Minimal reflection for the game's five reflection sites: typeof(T) (cil2c lowers
//     `ldtoken <type>` to a RuntimeTypeHandle holding the type descriptor), Type.Assembly,
//     Assembly.GetType(name), Type.GetMethod(name) and MethodBase.Invoke of static methods that a
//     library registered with Cil2C.Runtime.ReflectionTable.Register.
//   * System.Resources.ResourceManager over .resources files (the game's localized strings).
using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using Cil2C.Runtime;

namespace Cil2C.Runtime
{
    public delegate object StaticInvoker(object target, object[] args);

    public static class ReflectionTable
    {
        private static Dictionary<string, StaticInvoker> table;

        /// <summary>Makes typeName.methodName callable through MethodBase.Invoke.</summary>
        public static void Register(string typeName, string methodName, StaticInvoker invoker)
        {
            if (table == null) table = new Dictionary<string, StaticInvoker>();
            table[typeName + "::" + methodName] = invoker;
        }

        internal static bool Has(string typeName, string methodName)
        {
            return table != null && table.ContainsKey(typeName + "::" + methodName);
        }

        internal static object Invoke(string typeName, string methodName, object target, object[] args)
        {
            StaticInvoker f;
            if (table == null || !table.TryGetValue(typeName + "::" + methodName, out f))
                throw new NotSupportedException("Reflection: " + typeName + "." + methodName + " is not registered with the cil2c runtime.");
            return f(target, args);
        }
    }

    internal static class RTX
    {
        [RuntimeImport("cil_type_name_of")] internal static extern string TypeNameOf(IntPtr td);
        [RuntimeImport("cil_object_type_handle")] internal static extern IntPtr TypeHandleOf(object o);
        [RuntimeImport("cil_platform_sleep_ms")] internal static extern void SleepMs(int ms);
        [RuntimeImport("cil_reflect_find_name")] internal static extern IntPtr FindByName(string name);
        [RuntimeImport("cil_reflect_find")] internal static extern IntPtr FindEntry(IntPtr td);
        [RuntimeImport("cil_reflect_create")] internal static extern object Create(IntPtr entry);
        [RuntimeImport("cil_box_zero")] internal static extern object BoxZero(IntPtr td);
        [RuntimeImport("cil_type_flags")] internal static extern uint TypeFlags(IntPtr td);
    }
}

namespace System
{
    public abstract class Type : System.Reflection.MemberInfo
    {
        public abstract string FullName { get; }
        public override Type DeclaringType { get { return null; } }
        public override string Name
        {
            get
            {
                string f = FullName;
                int g = f.IndexOf('[');                  // generic arguments: Foo`1[System.Int32]
                if (g >= 0) f = f.Substring(0, g);
                int i = Math.Max(f.LastIndexOf('.'), f.LastIndexOf('+'));
                return i < 0 ? f : f.Substring(i + 1);
            }
        }
        public virtual string Namespace
        {
            get
            {
                string f = FullName;
                int i = f.LastIndexOf('.');
                return i < 0 ? "" : f.Substring(0, i);
            }
        }
        public virtual System.Reflection.Assembly Assembly { get { return System.Reflection.Assembly.Program; } }
        public virtual string AssemblyQualifiedName { get { return FullName + ", " + Assembly.FullName; } }
        /// <summary>The type descriptor behind this Type (typeof, GetType()), zero for a type known only by name.</summary>
        internal virtual IntPtr TypeHandleValue { get { return IntPtr.Zero; } }
        public RuntimeTypeHandle TypeHandle { get { RuntimeTypeHandle h; h.value = TypeHandleValue; return h; } }
        public bool IsEnum { get { IntPtr td = TypeHandleValue; return td != IntPtr.Zero && RT.IsEnumType(td); } }

        /// <summary>Types with a public parameterless constructor that the program constructs, by
        /// full name (an assembly-qualified name works too); null if unknown. cil2c keeps the name
        /// table only when the program calls Type.GetType(string) or Activator.CreateInstance(Type).</summary>
        public static Type GetType(string typeName)
        {
            if (typeName == null) throw new ArgumentNullException("typeName");
            string n = typeName;
            int depth = 0;
            for (int i = 0; i < n.Length; i++)
            {
                char c = n[i];
                if (c == '[') depth++;
                else if (c == ']') depth--;
                else if (c == ',' && depth == 0) { n = n.Substring(0, i); break; }
            }
            n = n.Trim();
            IntPtr td = RTX.FindByName(n);
            return td == IntPtr.Zero ? null : new RuntimeType(RTX.TypeNameOf(td), td);
        }
        public static Type GetType(string typeName, bool throwOnError)
        {
            Type t = GetType(typeName);
            if (t == null && throwOnError) throw new TypeLoadException("Could not load type '" + typeName + "'.");
            return t;
        }

        public static Type GetTypeFromHandle(RuntimeTypeHandle handle)
        {
            if (handle.value == IntPtr.Zero) return null;
            return new RuntimeType(RTX.TypeNameOf(handle.value), handle.value);
        }

        internal static Type OfObject(object o) { IntPtr td = RTX.TypeHandleOf(o); return new RuntimeType(RTX.TypeNameOf(td), td); }

        public static bool operator ==(Type a, Type b)
        {
            if ((object)a == (object)b) return true;
            if ((object)a == null || (object)b == null) return false;
            return a.Equals(b);
        }
        public static bool operator !=(Type a, Type b) { return !(a == b); }

        public System.Reflection.MethodInfo GetMethod(string name)
        {
            if (name == null) throw new ArgumentNullException("name");
            if (!ReflectionTable.Has(FullName, name)) return null;
            return new System.Reflection.RuntimeMethodInfo(this, name);
        }

        public override string ToString() { return FullName; }
        public override bool Equals(object o) { Type t = o as Type; return t != null && t.FullName == FullName; }
        public override int GetHashCode() { return FullName.GetHashCode(); }
    }

    internal sealed class RuntimeType : Type
    {
        private readonly string name;
        private readonly IntPtr td;
        internal RuntimeType(string name) { this.name = name; }
        internal RuntimeType(string name, IntPtr td) { this.name = name; this.td = td; }
        public override string FullName { get { return name; } }
        internal override IntPtr TypeHandleValue { get { return td; } }
    }

    public struct RuntimeTypeHandle
    {
        internal IntPtr value;
        public IntPtr Value { get { return value; } }
    }
}

namespace System.Reflection
{
    public class Assembly
    {
        internal static readonly Assembly Program = new Assembly();
        internal Assembly() { }
        /// <summary>The whole program is one assembly to the runtime; names resolve without checking
        /// that the type exists (the only use is a registered static member).</summary>
        public virtual Type GetType(string name)
        {
            if (name == null) throw new ArgumentNullException("name");
            return new RuntimeType(name);
        }
        public virtual string FullName { get { return "program"; } }
    }

    public abstract class MemberInfo
    {
        public abstract string Name { get; }
        public abstract Type DeclaringType { get; }
    }

    public abstract class MethodBase : MemberInfo
    {
        public abstract object Invoke(object obj, object[] parameters);
    }

    public abstract class MethodInfo : MethodBase
    {
        public override bool Equals(object obj)
        {
            MethodInfo m = obj as MethodInfo;
            return (object)m != null && m.Name == Name && m.DeclaringType == DeclaringType;
        }
        public override int GetHashCode() { return Name.GetHashCode(); }
        public static bool operator ==(MethodInfo left, MethodInfo right)
        {
            if ((object)left == (object)right) return true;
            if ((object)left == null || (object)right == null) return false;
            return left.Equals(right);
        }
        public static bool operator !=(MethodInfo left, MethodInfo right) { return !(left == right); }
    }

    internal sealed class RuntimeMethodInfo : MethodInfo
    {
        private readonly Type type;
        private readonly string name;
        internal RuntimeMethodInfo(Type type, string name) { this.type = type; this.name = name; }
        public override string Name { get { return name; } }
        public override Type DeclaringType { get { return type; } }
        public override object Invoke(object obj, object[] parameters) { return ReflectionTable.Invoke(type.FullName, name, obj, parameters); }
    }
}

namespace System.Resources
{
    public class MissingManifestResourceException : SystemException
    {
        public MissingManifestResourceException(string message) : base(message) { }
    }

    /// <summary>File-based resource manager: reads &lt;dir&gt;/&lt;baseName&gt;.resources (neutral) and
    /// &lt;dir&gt;/&lt;baseName&gt;.&lt;language&gt;.resources (version 1 and 2 .resources format; only
    /// string resources are kept).</summary>
    public class ResourceManager
    {
        private readonly string baseName;
        private readonly string dir;
        private Dictionary<string, string> neutral;
        private readonly Dictionary<string, Dictionary<string, string>> cultures = new Dictionary<string, Dictionary<string, string>>();

        protected ResourceManager() { }
        /// <summary>A resource manager over an assembly's embedded resources: reads &lt;baseName&gt;.resources
        /// (and &lt;baseName&gt;.&lt;language&gt;.resources) from the title folder, where the porter puts the
        /// manifest resources it extracts.</summary>
        public ResourceManager(string baseName, System.Reflection.Assembly assembly)
        {
            if (baseName == null) throw new ArgumentNullException("baseName");
            if (assembly == null) throw new ArgumentNullException("assembly");
            this.baseName = baseName;
            dir = "";
        }
        private ResourceManager(string baseName, string dir)
        {
            this.baseName = baseName;
            this.dir = dir;
        }

        public string BaseName { get { return baseName; } }

        public static ResourceManager CreateFileBasedResourceManager(string baseName, string resourceDir, Type usingResourceSet)
        {
            if (baseName == null) throw new ArgumentNullException("baseName");
            if (resourceDir == null) throw new ArgumentNullException("resourceDir");
            return new ResourceManager(baseName, resourceDir);
        }

        string FileName(string suffix)
        {
            string f = baseName + suffix + ".resources";
            return dir.Length == 0 ? f : Path.Combine(dir, f);
        }

        public virtual string GetString(string name) { return GetString(name, null); }

        public virtual string GetString(string name, CultureInfo culture)
        {
            if (name == null) throw new ArgumentNullException("name");
            string v;
            if (culture != null)
            {
                string lang = culture.TwoLetterISOLanguageName;
                Dictionary<string, string> t;
                if (!cultures.TryGetValue(lang, out t))
                {
                    string f = FileName("." + lang);
                    t = File.Exists(f) ? ResourceFile.Read(f) : null;
                    cultures[lang] = t;
                }
                if (t != null && t.TryGetValue(name, out v)) return v;
            }
            if (neutral == null)
            {
                string f = FileName("");
                if (!File.Exists(f)) throw new MissingManifestResourceException("Could not find the resource file \"" + f + "\".");
                neutral = ResourceFile.Read(f);
            }
            return neutral.TryGetValue(name, out v) ? v : null;
        }
    }

    internal static class ResourceFile
    {
        internal static Dictionary<string, string> Read(string path)
        {
            byte[] data = File.ReadAllBytes(path);
            MemoryStream ms = new MemoryStream(data);
            BinaryReader br = new BinaryReader(ms);
            if (br.ReadInt32() != unchecked((int)0xBEEFCACE)) throw new ArgumentException("Not a .resources file: " + path);
            br.ReadInt32();                       // resource manager header version
            int skip = br.ReadInt32();            // reader type + resource set type names
            ms.Seek(skip, SeekOrigin.Current);
            int version = br.ReadInt32();
            int count = br.ReadInt32();
            int numTypes = br.ReadInt32();
            string[] types = new string[numTypes];
            for (int i = 0; i < numTypes; i++) types[i] = br.ReadString();
            long pos = ms.Position;
            int pad = (int)(pos & 7);
            if (pad != 0) ms.Seek(8 - pad, SeekOrigin.Current);
            ms.Seek(4L * count, SeekOrigin.Current);          // name hashes
            int[] namePos = new int[count];
            for (int i = 0; i < count; i++) namePos[i] = br.ReadInt32();
            int dataSection = br.ReadInt32();
            long nameSection = ms.Position;

            Dictionary<string, string> result = new Dictionary<string, string>(count);
            for (int i = 0; i < count; i++)
            {
                ms.Position = nameSection + namePos[i];
                int len = br.Read7BitEncodedInt();
                char[] chars = new char[len / 2];
                for (int k = 0; k < chars.Length; k++)
                {
                    int lo = br.ReadByte();
                    int hi = br.ReadByte();
                    chars[k] = (char)(lo | (hi << 8));
                }
                string name = new string(chars);
                int dataPos = br.ReadInt32();
                ms.Position = dataSection + dataPos;
                int code = br.Read7BitEncodedInt();
                bool isString;
                if (version >= 2) isString = code == 1;
                else isString = code >= 0 && code < numTypes && types[code].StartsWith("System.String");
                if (isString) result[name] = br.ReadString();
            }
            return result;
        }
    }
}
