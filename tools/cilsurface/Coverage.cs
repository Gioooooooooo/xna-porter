using System.Collections.Immutable;
using System.Reflection.Metadata;
using System.Reflection.Metadata.Ecma335;
using System.Text;
using System.Text.Encodings.Web;
using System.Text.Json;
using System.Text.RegularExpressions;
using Cil2C;

namespace CilSurface;

/// <summary>
/// `cilsurface coverage`: for every game of a corpus (tests/games/corpus.json), which of its
/// framework references bind to the replacement libraries (xna/Xna, bcl/corlib). Binding uses
/// cil2c's own TypeSystem, so "bound" means exactly what cil2c accepts: a TypeRef resolves by
/// name, a MemberRef resolves by name and signature (base types included) to a member with a
/// body, a [RuntimeImport] or an abstract slot. Also checked: game methods that override a
/// framework virtual (an override whose slot is missing would silently never be called) and,
/// optionally, every non-generic game method body compiled to C on its own.
///
/// The Markdown report contains framework names and counts only; game-defined types are masked
/// as "&lt;game type&gt;", so it can be committed for commercial games.
/// </summary>
public static class Coverage
{
    public sealed class GameSpec
    {
        public string Id { get; set; } = "";
        public string Title { get; set; } = "";
        public string Kind { get; set; } = "";
        public string Source { get; set; } = "";
        public string License { get; set; } = "";
        public string Status { get; set; } = "";
        public List<string> Assemblies { get; set; } = new();
    }

    public sealed class Corpus { public List<GameSpec> Games { get; set; } = new(); }

    public sealed class RefRow
    {
        public string Group { get; set; } = "";    // XNA, BCL or Other
        public string Assembly { get; set; } = "";  // the referenced assembly
        public string Type { get; set; } = "";      // declaring type (generic arguments dropped)
        public string Member { get; set; } = "";    // display name, generic arguments dropped (aggregation key)
        public string Name { get; set; } = "";      // display name with generic arguments
        public bool IsType { get; set; }
        public bool Bound { get; set; }
        public bool Blocked { get; set; }           // unbound only because a type argument from another assembly is missing
        public string? Why { get; set; }
        public int Sites { get; set; }
    }

    public sealed class OverrideRow
    {
        public string Group { get; set; } = "";
        public string Name { get; set; } = "";
        public bool Bound { get; set; }
        public int GameMethods { get; set; }
    }

    public sealed class GameResult
    {
        public GameSpec Spec { get; set; } = new();
        public string? Error { get; set; }
        public List<string> MissingFiles { get; set; } = new();
        public List<RefRow> Refs { get; set; } = new();
        public List<OverrideRow> Overrides { get; set; } = new();
        public bool BodiesChecked { get; set; }
        public int BodiesOk { get; set; }
        public int BodiesFailed { get; set; }
        public int BodiesGeneric { get; set; }
        public Dictionary<string, int> BodyErrors { get; set; } = new();
        public long ILBytes { get; set; }
        public int Methods { get; set; }
    }

    public sealed class LibInfo
    {
        public string Path { get; set; } = "";
        public int PublicTypes { get; set; }
        public int PublicMembers { get; set; }
    }

    const string Usage =
@"usage: cilsurface coverage --corpus <corpus.json> --lib <Cil2C.Xna.dll> --lib <Cil2C.Corlib.dll>
                         [--var name=value ...] [--only id,id] [--no-bodies]
                         [--md <API-COVERAGE.md>] [--json <coverage.json>]

  Assembly paths in the corpus may use {name} (from --var) and %ENV% variables.";

    public static int Run(string[] args)
    {
        string? corpusPath = null, md = null, json = null;
        var libs = new List<string>();
        var vars = new Dictionary<string, string>(StringComparer.OrdinalIgnoreCase);
        var only = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
        bool bodies = true;
        for (int i = 1; i < args.Length; i++)
        {
            switch (args[i])
            {
                case "--corpus": corpusPath = args[++i]; break;
                case "--lib": libs.Add(args[++i]); break;
                case "--md": md = args[++i]; break;
                case "--json": json = args[++i]; break;
                case "--no-bodies": bodies = false; break;
                case "--only": foreach (var s in args[++i].Split(',')) only.Add(s.Trim()); break;
                case "--var":
                    {
                        var kv = args[++i]; int eq = kv.IndexOf('=');
                        if (eq <= 0) { Console.Error.WriteLine(Usage); return 2; }
                        vars[kv.Substring(0, eq)] = kv.Substring(eq + 1);
                        break;
                    }
                default: Console.Error.WriteLine(Usage); return 2;
            }
        }
        if (corpusPath == null || libs.Count == 0) { Console.Error.WriteLine(Usage); return 2; }

        var opts = new JsonSerializerOptions { PropertyNameCaseInsensitive = true, ReadCommentHandling = JsonCommentHandling.Skip, AllowTrailingCommas = true };
        var corpus = JsonSerializer.Deserialize<Corpus>(File.ReadAllText(corpusPath), opts) ?? new Corpus();
        var results = new List<GameResult>();
        foreach (var g in corpus.Games)
        {
            if (only.Count > 0 && !only.Contains(g.Id)) continue;
            var r = new GameResult { Spec = g };
            var paths = g.Assemblies.Select(a => Expand(a, vars)).ToList();
            foreach (var p in paths) if (!File.Exists(p)) r.MissingFiles.Add(Path.GetFileName(p));
            if (r.MissingFiles.Count == 0)
            {
                try { Analyze(r, paths, libs, bodies); }
                catch (Exception e) { r.Error = e.GetType().Name + ": " + e.Message; }
            }
            results.Add(r);
            Console.WriteLine(r.MissingFiles.Count > 0 ? $"{g.Id}: not present ({string.Join(", ", r.MissingFiles)})"
                : r.Error != null ? $"{g.Id}: error: {r.Error}"
                : $"{g.Id}: XNA members {r.Refs.Count(x => x.Group == "XNA" && !x.IsType && x.Bound)}/{r.Refs.Count(x => x.Group == "XNA" && !x.IsType)} bound, " +
                  $"BCL members {r.Refs.Count(x => x.Group == "BCL" && !x.IsType && x.Bound)}/{r.Refs.Count(x => x.Group == "BCL" && !x.IsType)}, " +
                  $"bodies {r.BodiesOk}/{r.BodiesOk + r.BodiesFailed}");
        }
        var libInfo = libs.Select(LibStats).ToList();
        if (json != null)
        {
            var o = new JsonSerializerOptions { WriteIndented = true, Encoder = JavaScriptEncoder.UnsafeRelaxedJsonEscaping };
            File.WriteAllText(json, JsonSerializer.Serialize(new { Libraries = libInfo, Games = results }, o));
            Console.WriteLine($"wrote {json}");
        }
        if (md != null)
        {
            File.WriteAllText(md, Render(results, libInfo));
            Console.WriteLine($"wrote {md}");
        }
        return 0;
    }

    static string Expand(string p, Dictionary<string, string> vars)
    {
        p = Regex.Replace(p, @"\{(\w+)\}", m => vars.TryGetValue(m.Groups[1].Value, out var v) ? v : m.Value);
        p = Environment.ExpandEnvironmentVariables(p);
        return Path.GetFullPath(p.Replace('/', Path.DirectorySeparatorChar));
    }

    public static string GroupOf(string asm)
    {
        if (asm.StartsWith("Microsoft.Xna.Framework", StringComparison.OrdinalIgnoreCase)) return "XNA";
        if (asm == "mscorlib" || asm == "netstandard" || asm.StartsWith("System", StringComparison.Ordinal) || asm == "Microsoft.CSharp" || asm == "Microsoft.VisualBasic")
            return "BCL";
        return "Other";
    }

    // ------------------------------------------------------------------ analysis

    static void Analyze(GameResult r, List<string> paths, List<string> libs, bool bodies)
    {
        var ts = new TypeSystem(paths.Concat(libs).ToList());
        var gameMods = ts.Modules.Take(paths.Count).ToList();
        var gameAsms = new HashSet<string>(gameMods.Select(m => m.Name), StringComparer.OrdinalIgnoreCase);
        var rows = new Dictionary<string, RefRow>(StringComparer.Ordinal);

        foreach (var m in gameMods)
        {
            var md = m.MD;
            var names = new NameProvider(md, gameAsms, false);
            var shortNames = new NameProvider(md, gameAsms, true);
            foreach (var h in md.TypeReferences)
            {
                var tr = md.GetTypeReference(h);
                string asm = ScopeName(md, tr.ResolutionScope);
                if (gameAsms.Contains(asm)) continue;
                string n = names.TypeRefName(h);
                if (rows.ContainsKey("T " + n)) continue;
                var row = new RefRow { IsType = true, Assembly = asm, Group = GroupOf(asm), Name = n, Member = n, Type = n };
                try { ts.ResolveRef(md, h); row.Bound = true; }
                catch (CompileError e) { row.Why = e.Message; }
                rows["T " + n] = row;
            }

            var info = new Dictionary<MemberReferenceHandle, RefRow>();
            foreach (var h in md.MemberReferences)
            {
                var mr = md.GetMemberReference(h);
                string? asm = ParentAssembly(md, mr.Parent, gameAsms);
                if (asm == null || gameAsms.Contains(asm)) continue;
                string mname = md.GetString(mr.Name);
                bool isMethod = mr.GetKind() == MemberReferenceKind.Method;
                string full = MemberName(md, mr, names, mname, isMethod);
                string shrt = MemberName(md, mr, shortNames, mname, isMethod);
                if (rows.TryGetValue("M " + full, out var existing)) { info[h] = existing; continue; }
                string ptype;
                try { ptype = shortNames.ParentName(mr.Parent); } catch (Exception) { ptype = "?"; }
                var row = new RefRow { Assembly = asm, Group = GroupOf(asm), Name = full, Member = shrt, Type = ptype };
                try
                {
                    if (mr.Parent.Kind == HandleKind.TypeSpecification && ts.DecodeTypeHandle(m, mr.Parent, GenCtx.Open) is MDArrayType && isMethod
                        && mname is ".ctor" or "Get" or "Set" or "Address")
                        row.Bound = true;   // multi-dimensional array accessors are lowered by cil2c
                    else if (isMethod)
                    {
                        var mi = ts.ResolveMethod(m, h, GenCtx.Open);
                        row.Bound = mi.Def.HasBody || mi.Def.RuntimeImport != null || mi.Def.IsAbstract || IsDelegateRuntime(ts, mi)
                            || (mi.Def.Owner.FullName == "System.String" && mname == ".ctor")
                            || (mi.Def.Owner.FullName == "System.Runtime.CompilerServices.RuntimeHelpers" && mname == "InitializeArray");
                        if (!row.Bound) row.Why = "declared but has no body";
                    }
                    else { ts.ResolveField(m, h, GenCtx.Open); row.Bound = true; }
                }
                catch (CompileError e) { row.Why = e.Message; }
                // blocked: only a type argument from another group of assemblies is missing (List<VertexPositionColor>::Add)
                var from = row.Why == null ? null : Regex.Match(row.Why, @"from \[([\w.]+)\]");
                if (!row.Bound && from != null && from.Success && GroupOf(from.Groups[1].Value) != row.Group) row.Blocked = true;
                rows["M " + full] = row;
                info[h] = row;
            }

            foreach (var mh in md.MethodDefinitions)
            {
                var def = md.GetMethodDefinition(mh);
                r.Methods++;
                if (def.RelativeVirtualAddress == 0) continue;
                var body = m.PE.GetMethodBody(def.RelativeVirtualAddress);
                r.ILBytes += body.Size;
                foreach (var ins in ILDecoder.Decode(body.GetILBytes()))
                {
                    int table = (int)((uint)ins.Token >> 24);
                    if (table != 0x0A && table != 0x2B) continue;
                    var eh = MetadataTokens.EntityHandle(ins.Token);
                    if (eh.Kind == HandleKind.MethodSpecification) eh = md.GetMethodSpecification((MethodSpecificationHandle)eh).Method;
                    if (eh.Kind == HandleKind.MemberReference && info.TryGetValue((MemberReferenceHandle)eh, out var row)) row.Sites++;
                }
            }
        }
        r.Refs = rows.Values.OrderBy(x => x.Group, StringComparer.Ordinal).ThenBy(x => x.Name, StringComparer.Ordinal).ToList();
        CheckOverrides(r, ts, gameMods);
        if (bodies) CheckBodies(r, ts, gameMods);
    }

    static string MemberName(MetadataReader md, MemberReference mr, NameProvider names, string mname, bool isMethod)
    {
        string pname;
        try { pname = names.ParentName(mr.Parent); } catch (Exception) { pname = "?"; }
        if (isMethod)
        {
            var sig = mr.DecodeMethodSignature(names, null);
            string gen = sig.GenericParameterCount > 0 ? "<" + sig.GenericParameterCount + ">" : "";
            return $"{(sig.Header.IsInstance ? "" : "static ")}{sig.ReturnType} {pname}::{mname}{gen}({string.Join(", ", sig.ParameterTypes)})";
        }
        return $"{mr.DecodeFieldSignature(names, null)} {pname}::{mname}";
    }

    /// <summary>Game methods that override a virtual method of a framework base class.</summary>
    static void CheckOverrides(GameResult r, TypeSystem ts, List<Module> gameMods)
    {
        var gameSet = new HashSet<Module>(gameMods);
        var rows = new Dictionary<string, OverrideRow>(StringComparer.Ordinal);
        foreach (var m in gameMods)
        {
            foreach (var h in m.MD.TypeDefinitions)
            {
                var d = ts.GetDef(m, h);
                if (d.IsInterface) continue;
                TypeDefInfo? fw = null;
                try
                {
                    for (var b = ts.BaseDefOf(d); b != null; b = ts.BaseDefOf(b))
                        if (!gameSet.Contains(b.M)) { fw = b; break; }
                }
                catch (CompileError) { continue; }   // a missing base type is reported as a TypeRef
                if (fw == null) continue;
                foreach (var md in d.Methods)
                {
                    if (!md.IsVirtual || md.IsNewSlot) continue;
                    string key;
                    try { key = md.OpenKey; } catch (CompileError) { continue; }
                    bool inGame = false;
                    for (var b = ts.BaseDefOf(d); b != null && gameSet.Contains(b.M) && !inGame; b = ts.BaseDefOf(b))
                        // by name and arity: a generic game base class declares the slot with !0 parameters
                        inGame = b.Methods.Any(x => x.Name == md.Name && x.IsVirtual && ParamCount(x) == ParamCount(md));
                    if (inGame) continue;
                    MethodDefInfo? target = null;
                    for (var b = fw; b != null && target == null; b = SafeBase(ts, b))
                        target = b.Methods.FirstOrDefault(x => x.Name == md.Name && x.IsVirtual && SafeKey(x) == key);
                    var owner = target?.Owner ?? fw;
                    string name;
                    try { name = owner.FullName + "::" + md.Name + "(" + string.Join(", ", md.OpenSig.ParameterTypes.Select(p => Disp(p, gameSet))) + ")"; }
                    catch (CompileError) { continue; }
                    if (!rows.TryGetValue(name, out var row))
                    {
                        row = new OverrideRow { Name = name, Group = owner.Namespace.StartsWith("Microsoft.Xna") ? "XNA" : "BCL", Bound = target != null };
                        rows[name] = row;
                    }
                    row.GameMethods++;
                }
            }
        }
        r.Overrides = rows.Values.OrderBy(x => x.Name, StringComparer.Ordinal).ToList();
    }

    static TypeDefInfo? SafeBase(TypeSystem ts, TypeDefInfo d)
    {
        try { return ts.BaseDefOf(d); } catch (CompileError) { return null; }
    }

    static int ParamCount(MethodDefInfo m)
    {
        try { return m.OpenSig.ParameterTypes.Length; } catch (CompileError) { return -1; }
    }

    static string? SafeKey(MethodDefInfo m)
    {
        try { return m.OpenKey; } catch (CompileError) { return null; }
    }

    /// <summary>A type for display: framework types by full name, game-defined types masked.</summary>
    static string Disp(TType t, HashSet<Module> game) => t switch
    {
        NamedType n when game.Contains(n.Def.M) => "<game type>",
        NamedType n => ShortName(n.Def.FullName) + (n.Args != null && n.Args.Length > 0 ? "<" + string.Join(", ", n.Args.Select(a => Disp(a, game))) + ">" : ""),
        ArrayType a => Disp(a.Elem, game) + "[]",
        MDArrayType a => Disp(a.Elem, game) + "[" + new string(',', a.Rank - 1) + "]",
        ByRefType b => Disp(b.Elem, game) + "&",
        PtrType p => Disp(p.Elem, game) + "*",
        _ => t.Key,
    };

    static string ShortName(string full) => full switch
    {
        "System.Void" => "void", "System.Boolean" => "bool", "System.Char" => "char", "System.SByte" => "sbyte", "System.Byte" => "byte",
        "System.Int16" => "short", "System.UInt16" => "ushort", "System.Int32" => "int", "System.UInt32" => "uint", "System.Int64" => "long",
        "System.UInt64" => "ulong", "System.Single" => "float", "System.Double" => "double", "System.Object" => "object", "System.String" => "string",
        _ => full,
    };

    static void CheckBodies(GameResult r, TypeSystem ts, List<Module> gameMods)
    {
        r.BodiesChecked = true;
        var c = new Compiler(ts);
        var progNames = gameMods.SelectMany(m => m.MD.TypeDefinitions.Select(h => ts.GetDef(m, h).FullName))
            .Where(n => n.Length > 2 && n != "<Module>").OrderByDescending(n => n.Length).ToList();
        string Mask(string s)
        {
            foreach (var n in progNames) if (s.Contains(n)) s = s.Replace(n, "<game type>");
            return s;
        }
        foreach (var m in gameMods)
        {
            foreach (var h in m.MD.TypeDefinitions)
            {
                var d = ts.GetDef(m, h);
                bool generic = false;
                for (var e = d; e != null; e = e.Enclosing) if (e.Arity > 0) generic = true;
                foreach (var md in d.Methods)
                {
                    if (!md.HasBody) continue;
                    if (generic || md.Arity > 0) { r.BodiesGeneric++; continue; }
                    string? bucket = null;
                    try { new MethodCompiler(c, ts.Method(ts.Inst(d, null), md, null)).Compile(); }
                    catch (CompileError e) { bucket = Classify(e.Message, Mask); }
                    catch (Exception e) { bucket = "cil2c internal error: " + e.GetType().Name; }
                    if (bucket == null) { r.BodiesOk++; continue; }
                    r.BodiesFailed++;
                    r.BodyErrors[bucket] = r.BodyErrors.GetValueOrDefault(bucket) + 1;
                }
            }
        }
    }

    static string Classify(string msg, Func<string, string> mask)
    {
        var mm = Regex.Matches(msg, @"IL_[0-9A-F]{4} \w+: ");
        string tail = mm.Count > 0 ? msg.Substring(mm[mm.Count - 1].Index + mm[mm.Count - 1].Length) : msg;
        var t = Regex.Match(tail, @"unresolved type ([\w.`+]+) \(referenced by [^)]* from \[([\w.]+)\]");
        if (t.Success) return "missing type `" + mask(t.Groups[1].Value) + "`";
        var f = Regex.Match(tail, @"method ([\w.`+]+)::(\S+) .* not found");
        if (f.Success) return "missing member `" + mask(f.Groups[1].Value) + "::" + f.Groups[2].Value + "`";
        var fl = Regex.Match(tail, @"field ([\w.`+]+)::(\S+) not found");
        if (fl.Success) return "missing field `" + mask(fl.Groups[1].Value) + "::" + fl.Groups[2].Value + "`";
        tail = mask(tail);
        return tail.Length > 160 ? tail.Substring(0, 160) + "..." : tail;
    }

    static bool IsDelegateRuntime(TypeSystem ts, MethodInst mi)
    {
        var b = ts.BaseType(mi.Owner);
        return b != null && b.Def.FullName == "System.MulticastDelegate" && (mi.Def.Name == "Invoke" || mi.Def.Name == ".ctor");
    }

    static string ScopeName(MetadataReader md, EntityHandle scope)
    {
        switch (scope.Kind)
        {
            case HandleKind.AssemblyReference: return md.GetString(md.GetAssemblyReference((AssemblyReferenceHandle)scope).Name);
            case HandleKind.TypeReference: return ScopeName(md, md.GetTypeReference((TypeReferenceHandle)scope).ResolutionScope);
            case HandleKind.ModuleDefinition: return md.IsAssembly ? md.GetString(md.GetAssemblyDefinition().Name) : "(module)";
            default: return "(" + scope.Kind + ")";
        }
    }

    static string? ParentAssembly(MetadataReader md, EntityHandle parent, HashSet<string> gameAsms)
    {
        switch (parent.Kind)
        {
            case HandleKind.TypeReference: return ScopeName(md, md.GetTypeReference((TypeReferenceHandle)parent).ResolutionScope);
            case HandleKind.TypeSpecification:
                {
                    var br = md.GetBlobReader(md.GetTypeSpecification((TypeSpecificationHandle)parent).Signature);
                    var code = br.ReadSignatureTypeCode();
                    if (code == SignatureTypeCode.GenericTypeInstance)
                    {
                        br.ReadSignatureTypeCode();
                        var th = br.ReadTypeHandle();
                        return th.Kind == HandleKind.TypeReference ? ScopeName(md, md.GetTypeReference((TypeReferenceHandle)th).ResolutionScope) : null;
                    }
                    return "(arrays)";
                }
            default: return null;
        }
    }

    static LibInfo LibStats(string path)
    {
        var li = new LibInfo { Path = Path.GetFileName(path) };
        using var pe = new System.Reflection.PortableExecutable.PEReader(File.OpenRead(path));
        var md = pe.GetMetadataReader();
        foreach (var h in md.TypeDefinitions)
        {
            var td = md.GetTypeDefinition(h);
            var vis = td.Attributes & System.Reflection.TypeAttributes.VisibilityMask;
            if (vis != System.Reflection.TypeAttributes.Public && vis != System.Reflection.TypeAttributes.NestedPublic) continue;
            li.PublicTypes++;
            foreach (var mh in td.GetMethods())
            {
                var a = md.GetMethodDefinition(mh).Attributes & System.Reflection.MethodAttributes.MemberAccessMask;
                if (a == System.Reflection.MethodAttributes.Public || a == System.Reflection.MethodAttributes.Family || a == System.Reflection.MethodAttributes.FamORAssem) li.PublicMembers++;
            }
            foreach (var fh in td.GetFields())
            {
                var a = md.GetFieldDefinition(fh).Attributes & System.Reflection.FieldAttributes.FieldAccessMask;
                if (a == System.Reflection.FieldAttributes.Public || a == System.Reflection.FieldAttributes.Family) li.PublicMembers++;
            }
        }
        return li;
    }

    /// <summary>Signature types as display names; game-defined types are masked. With
    /// dropGenericArgs, a generic instantiation is shown as its definition (List`1).</summary>
    sealed class NameProvider : ISignatureTypeProvider<string, object?>
    {
        readonly MetadataReader md; readonly HashSet<string> gameAsms; readonly bool dropArgs;
        public NameProvider(MetadataReader md, HashSet<string> gameAsms, bool dropGenericArgs) { this.md = md; this.gameAsms = gameAsms; dropArgs = dropGenericArgs; }
        public string TypeRefName(TypeReferenceHandle h)
        {
            var tr = md.GetTypeReference(h);
            string n = md.GetString(tr.Name), ns = md.GetString(tr.Namespace);
            if (tr.ResolutionScope.Kind == HandleKind.TypeReference) return TypeRefName((TypeReferenceHandle)tr.ResolutionScope) + "/" + n;
            return ns.Length > 0 ? ns + "." + n : n;
        }
        public string ParentName(EntityHandle h) => h.Kind switch
        {
            HandleKind.TypeReference => GetTypeFromReference(md, (TypeReferenceHandle)h, 0),
            HandleKind.TypeSpecification => md.GetTypeSpecification((TypeSpecificationHandle)h).DecodeSignature(this, null),
            _ => "<game type>",
        };
        public string GetArrayType(string e, ArrayShape s) => e + "[" + new string(',', s.Rank - 1) + "]";
        public string GetByReferenceType(string e) => e + "&";
        public string GetFunctionPointerType(MethodSignature<string> s) => "fnptr";
        public string GetGenericInstantiation(string g, ImmutableArray<string> args) => dropArgs ? g : g + "<" + string.Join(", ", args) + ">";
        public string GetGenericMethodParameter(object? c, int i) => "!!" + i;
        public string GetGenericTypeParameter(object? c, int i) => "!" + i;
        public string GetModifiedType(string mod, string t, bool req) => t;
        public string GetPinnedType(string e) => e;
        public string GetPointerType(string e) => e + "*";
        public string GetPrimitiveType(PrimitiveTypeCode c) => c switch
        {
            PrimitiveTypeCode.Boolean => "bool", PrimitiveTypeCode.Char => "char", PrimitiveTypeCode.SByte => "sbyte", PrimitiveTypeCode.Byte => "byte",
            PrimitiveTypeCode.Int16 => "short", PrimitiveTypeCode.UInt16 => "ushort", PrimitiveTypeCode.Int32 => "int", PrimitiveTypeCode.UInt32 => "uint",
            PrimitiveTypeCode.Int64 => "long", PrimitiveTypeCode.UInt64 => "ulong", PrimitiveTypeCode.Single => "float", PrimitiveTypeCode.Double => "double",
            PrimitiveTypeCode.IntPtr => "IntPtr", PrimitiveTypeCode.UIntPtr => "UIntPtr", PrimitiveTypeCode.Object => "object", PrimitiveTypeCode.String => "string",
            PrimitiveTypeCode.Void => "void", PrimitiveTypeCode.TypedReference => "TypedReference", _ => c.ToString(),
        };
        public string GetSZArrayType(string e) => e + "[]";
        public string GetTypeFromDefinition(MetadataReader r, TypeDefinitionHandle h, byte k) => "<game type>";
        public string GetTypeFromReference(MetadataReader r, TypeReferenceHandle h, byte k)
        {
            var tr = md.GetTypeReference(h);
            return gameAsms.Contains(ScopeName(md, tr.ResolutionScope)) ? "<game type>" : TypeRefName(h);
        }
        public string GetTypeFromSpecification(MetadataReader r, object? c, TypeSpecificationHandle h, byte k) => r.GetTypeSpecification(h).DecodeSignature(this, c);
    }

    // ------------------------------------------------------------------ report

    static string Pct(int a, int b) => b == 0 ? "-" : (100.0 * a / b).ToString("0.0") + " %";
    static string Frac(int a, int b) => $"{a:N0} / {b:N0}";
    static string Esc(string s) => s.Replace("|", "\\|").Replace("<", "&lt;").Replace(">", "&gt;");
    static string Code(string s) => "`" + s.Replace("`", "'") + "`";

    static string Render(List<GameResult> results, List<LibInfo> libs)
    {
        var b = new StringBuilder();
        void L(string s = "") => b.AppendLine(s);
        var ok = results.Where(r => r.MissingFiles.Count == 0 && r.Error == null).ToList();
        string Ids(IEnumerable<GameResult> rs) => string.Join(", ", rs.Select(r => r.Spec.Id));

        L("# XNA API coverage");
        L();
        L("Which XNA Framework 4.0 (and core library) APIs the games of the test corpus use, and which of");
        L("them the replacement layers implement. Generated by `tools/cilsurface` (`cilsurface coverage`,");
        L("driver `tests/games/coverage.ps1`) from the corpus in `tests/games/corpus.json`; do not edit the");
        L("generated sections by hand (per-game status lives in the corpus file).");
        L();
        L("*Bound* uses cil2c's own type system: a type reference binds by namespace + name, a member");
        L("reference by name + signature (base types included) to a member that has a body, a");
        L("`[RuntimeImport]` or an abstract slot. *IL sites* counts call/newobj/ldfld/... instructions.");
        L("*Overrides* are game methods that override a virtual of a framework base class (an override");
        L("whose virtual is missing compiles, but is never called). *Bodies* compiles every non-generic");
        L("game method to C on its own. Game-defined types are shown as `<game type>`.");
        L();
        L("Libraries: " + string.Join(", ", libs.Select(l => $"`{l.Path}` ({l.PublicTypes:N0} public types, {l.PublicMembers:N0} public/protected methods and fields)")) + ".");
        L();

        // ---- corpus table
        L("## Corpus");
        L();
        L("| Game | Kind | Source / license | XNA types | XNA members | XNA IL sites | Overrides | BCL members | Method bodies | Status |");
        L("| --- | --- | --- | ---: | ---: | ---: | ---: | ---: | ---: | --- |");
        foreach (var r in results)
        {
            var s = r.Spec;
            string src = s.License + (s.Source.Length > 0 ? (s.Source.StartsWith("http") ? $" ([source]({s.Source}))" : " (" + s.Source + ")") : "");
            if (r.MissingFiles.Count > 0 || r.Error != null)
            {
                string why = r.MissingFiles.Count > 0 ? "not built on this machine" : "analysis failed: " + r.Error;
                L($"| **{s.Id}** {Esc(s.Title)} | {Esc(s.Kind)} | {Esc(src)} | | | | | | | {Esc(why)} |");
                continue;
            }
            var xt = r.Refs.Where(x => x.Group == "XNA" && x.IsType).ToList();
            var xm = r.Refs.Where(x => x.Group == "XNA" && !x.IsType).ToList();
            var bm = r.Refs.Where(x => x.Group == "BCL" && !x.IsType).ToList();
            var ov = r.Overrides.Where(x => x.Group == "XNA").ToList();
            string bodies = r.BodiesChecked ? Pct(r.BodiesOk, r.BodiesOk + r.BodiesFailed) : "-";
            L($"| **{s.Id}** {Esc(s.Title)} | {Esc(s.Kind)} | {Esc(src)} | {Frac(xt.Count(x => x.Bound), xt.Count)} | {Frac(xm.Count(x => x.Bound), xm.Count)} | " +
              $"{Frac(xm.Where(x => x.Bound).Sum(x => x.Sites), xm.Sum(x => x.Sites))} | {Frac(ov.Count(x => x.Bound), ov.Count)} | {Frac(bm.Count(x => x.Bound), bm.Count)} | {bodies} | {Esc(s.Status)} |");
        }
        L();
        if (ok.Count == 0) return b.ToString();

        // ---- missing XNA members across the corpus
        var xnaMissing = ok.SelectMany(r => r.Refs.Where(x => x.Group == "XNA" && !x.Bound && !x.Blocked).Select(x => (r, x)))
            .GroupBy(p => (p.x.IsType, p.x.Member))
            .Select(g => (g.Key.IsType, g.Key.Member, Games: g.Select(p => p.r).Distinct().ToList(), Sites: g.Sum(p => p.x.Sites), Type: g.First().x.Type))
            .OrderByDescending(e => e.Games.Count).ThenBy(e => e.IsType ? 0 : 1).ThenByDescending(e => e.Sites).ThenBy(e => e.Member, StringComparer.Ordinal).ToList();
        L("## Missing XNA types and members, by number of games");
        L();
        L($"{xnaMissing.Count(e => e.IsType)} types and {xnaMissing.Count(e => !e.IsType)} members are referenced by at least one game and not bound.");
        L("Members of a missing type are listed too. Ordered by the number of games that need them, then IL sites.");
        L();
        if (xnaMissing.Count > 0)
        {
            L("| Type or member | Games | IL sites | Used by |");
            L("| --- | ---: | ---: | --- |");
            foreach (var e in xnaMissing)
                L($"| {(e.IsType ? "type " : "")}{Code(e.Member)} | {e.Games.Count} | {e.Sites:N0} | {Ids(e.Games)} |");
            L();
        }

        // ---- overrides
        var ovMissing = ok.SelectMany(r => r.Overrides.Where(x => !x.Bound).Select(x => (r, x))).GroupBy(p => p.x.Name)
            .Select(g => (Name: g.Key, Games: g.Select(p => p.r).Distinct().ToList(), N: g.Sum(p => p.x.GameMethods)))
            .OrderByDescending(e => e.Games.Count).ThenBy(e => e.Name, StringComparer.Ordinal).ToList();
        L("## Framework virtuals the games override that do not exist");
        L();
        if (ovMissing.Count == 0) L("None: every override in the corpus has its virtual method in the replacement libraries.");
        else
        {
            L("| Overridden method (first framework base type) | Games | Game methods | Used by |");
            L("| --- | ---: | ---: | --- |");
            foreach (var e in ovMissing) L($"| {Code(e.Name)} | {e.Games.Count} | {e.N} | {Ids(e.Games)} |");
        }
        L();

        // ---- per type summary of XNA use
        var byType = ok.SelectMany(r => r.Refs.Where(x => x.Group == "XNA" && !x.IsType).Select(x => (r, x)))
            .GroupBy(p => p.x.Type)
            .Select(g => (Type: g.Key, Games: g.Select(p => p.r).Distinct().Count(),
                          Members: g.Select(p => p.x.Member).Distinct().Count(),
                          Bound: g.GroupBy(p => p.x.Member).Count(mg => mg.All(p => p.x.Bound)),
                          Sites: g.Sum(p => p.x.Sites)))
            .OrderByDescending(e => e.Games).ThenByDescending(e => e.Sites).ThenBy(e => e.Type, StringComparer.Ordinal).ToList();
        L("## XNA types: members used and bound");
        L();
        L("Per referenced XNA type: how many games use its members, how many distinct members the corpus uses, and how many of those bind in every game.");
        L();
        L("| Type | Games | Members used | Bound | IL sites |");
        L("| --- | ---: | ---: | ---: | ---: |");
        foreach (var e in byType) L($"| {Code(e.Type)} | {e.Games} | {e.Members} | {e.Bound} | {e.Sites:N0} |");
        L();

        // ---- BCL
        var bclMissing = ok.SelectMany(r => r.Refs.Where(x => x.Group != "XNA" && !x.Bound && !x.Blocked).Select(x => (r, x)))
            .GroupBy(p => (p.x.IsType, p.x.Member))
            .Select(g => (g.Key.IsType, g.Key.Member, Games: g.Select(p => p.r).Distinct().ToList(), Sites: g.Sum(p => p.x.Sites), Asm: g.First().x.Assembly))
            .OrderByDescending(e => e.Games.Count).ThenBy(e => e.IsType ? 0 : 1).ThenByDescending(e => e.Sites).ThenBy(e => e.Member, StringComparer.Ordinal).ToList();
        L("## Missing core library (BCL) types and members");
        L();
        L($"For the corlib (`bcl/corlib`): {bclMissing.Count(e => e.IsType)} types and {bclMissing.Count(e => !e.IsType)} members referenced by the corpus are not bound.");
        L();
        if (bclMissing.Count > 0)
        {
            L("| Type or member | Assembly | Games | IL sites | Used by |");
            L("| --- | --- | ---: | ---: | --- |");
            foreach (var e in bclMissing)
                L($"| {(e.IsType ? "type " : "")}{Code(e.Member)} | {e.Asm} | {e.Games.Count} | {e.Sites:N0} | {Ids(e.Games)} |");
            L();
        }

        // ---- bodies
        L("## Method bodies cil2c cannot compile");
        L();
        L("Each game's non-generic methods compiled to C one by one (callees not followed); the first error per method. Missing types and members are listed above.");
        L();
        L("| Game | Compile | Fail | Generic (not checked) | Errors other than missing types/members |");
        L("| --- | ---: | ---: | ---: | --- |");
        foreach (var r in ok.Where(r => r.BodiesChecked))
        {
            var other = r.BodyErrors.Where(k => !k.Key.StartsWith("missing ")).OrderByDescending(k => k.Value).Select(k => $"{Esc(k.Key)} ({k.Value})");
            L($"| {r.Spec.Id} | {r.BodiesOk:N0} | {r.BodiesFailed:N0} | {r.BodiesGeneric:N0} | {string.Join("; ", other)} |");
        }
        L();
        return b.ToString();
    }
}
