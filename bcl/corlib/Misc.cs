// Assembly-level attributes the game carries, time, culture, ObjectModel collections.
using System.Collections;
using System.Collections.Generic;
using Cil2C.Runtime;

namespace System
{
    public interface IServiceProvider { object GetService(Type serviceType); }

    public struct TimeSpan : IComparable<TimeSpan>, IEquatable<TimeSpan>
    {
        public const long TicksPerMillisecond = 10000;
        public const long TicksPerSecond = 10000000;
        public const long TicksPerMinute = 600000000;
        public const long TicksPerHour = 36000000000;
        public const long TicksPerDay = 864000000000;
        public static readonly TimeSpan Zero = new TimeSpan(0);
        private long _ticks;
        public TimeSpan(long ticks) { _ticks = ticks; }
        public TimeSpan(int hours, int minutes, int seconds) { _ticks = hours * TicksPerHour + minutes * TicksPerMinute + seconds * TicksPerSecond; }
        public TimeSpan(int days, int hours, int minutes, int seconds) : this(days, hours, minutes, seconds, 0) { }
        public TimeSpan(int days, int hours, int minutes, int seconds, int milliseconds)
        {
            _ticks = days * TicksPerDay + hours * TicksPerHour + minutes * TicksPerMinute + seconds * TicksPerSecond + milliseconds * TicksPerMillisecond;
        }
        public static readonly TimeSpan MaxValue = new TimeSpan(long.MaxValue);
        public static readonly TimeSpan MinValue = new TimeSpan(long.MinValue);
        public double TotalDays { get { return (double)_ticks / TicksPerDay; } }
        // .NET Core 3.0+ semantics: full tick precision, truncated toward zero
        static TimeSpan Interval(double value, long scale)
        {
            if (value != value) throw new ArgumentException("TimeSpan does not accept floating point Not-a-Number values.");
            double ticks = value * scale;
            if (ticks > long.MaxValue || ticks < long.MinValue) throw new OverflowException("TimeSpan overflowed because the duration is too long.");
            return new TimeSpan((long)ticks);
        }
        public static TimeSpan FromMinutes(double v) { return Interval(v, TicksPerMinute); }
        public static TimeSpan FromHours(double v) { return Interval(v, TicksPerHour); }
        public static TimeSpan FromDays(double v) { return Interval(v, TicksPerDay); }
        public TimeSpan Add(TimeSpan ts) { return new TimeSpan(_ticks + ts._ticks); }
        public TimeSpan Subtract(TimeSpan ts) { return new TimeSpan(_ticks - ts._ticks); }
        public TimeSpan Negate() { return new TimeSpan(-_ticks); }
        public TimeSpan Duration() { return new TimeSpan(_ticks < 0 ? -_ticks : _ticks); }
        public static TimeSpan operator -(TimeSpan t) { return new TimeSpan(-t._ticks); }
        public static int Compare(TimeSpan a, TimeSpan b) { return a.CompareTo(b); }
        public override string ToString()
        {
            // [-][d.]hh:mm:ss[.fffffff], like .NET's constant ("c") format
            long t = _ticks;
            var sb = new System.Text.StringBuilder();
            ulong u = t < 0 ? (ulong)(-(t + 1)) + 1 : (ulong)t;
            if (t < 0) sb.Append('-');
            ulong days = u / (ulong)TicksPerDay;
            ulong rem = u % (ulong)TicksPerDay;
            if (days != 0) { sb.Append(days.ToString()); sb.Append('.'); }
            Two(sb, (int)(rem / (ulong)TicksPerHour)); sb.Append(':');
            Two(sb, (int)(rem / (ulong)TicksPerMinute % 60)); sb.Append(':');
            Two(sb, (int)(rem / (ulong)TicksPerSecond % 60));
            int frac = (int)(rem % (ulong)TicksPerSecond);
            if (frac != 0)
            {
                sb.Append('.');
                string f = frac.ToString();
                for (int i = f.Length; i < 7; i++) sb.Append('0');
                sb.Append(f);
            }
            return sb.ToString();
        }
        static void Two(System.Text.StringBuilder sb, int v) { sb.Append((char)('0' + v / 10)); sb.Append((char)('0' + v % 10)); }
        public long Ticks { get { return _ticks; } }
        public int Milliseconds { get { return (int)((_ticks / TicksPerMillisecond) % 1000); } }
        public int Seconds { get { return (int)((_ticks / TicksPerSecond) % 60); } }
        public int Minutes { get { return (int)((_ticks / TicksPerMinute) % 60); } }
        public int Hours { get { return (int)((_ticks / TicksPerHour) % 24); } }
        public int Days { get { return (int)(_ticks / TicksPerDay); } }
        public double TotalMilliseconds { get { return (double)_ticks / TicksPerMillisecond; } }
        public double TotalSeconds { get { return (double)_ticks / TicksPerSecond; } }
        public double TotalMinutes { get { return (double)_ticks / TicksPerMinute; } }
        public double TotalHours { get { return (double)_ticks / TicksPerHour; } }
        public static TimeSpan FromMilliseconds(double v) { return new TimeSpan((long)(v * TicksPerMillisecond)); }
        public static TimeSpan FromSeconds(double v) { return new TimeSpan((long)(v * TicksPerSecond)); }
        public static TimeSpan FromTicks(long v) { return new TimeSpan(v); }
        public static TimeSpan operator +(TimeSpan a, TimeSpan b) { return new TimeSpan(a._ticks + b._ticks); }
        public static TimeSpan operator -(TimeSpan a, TimeSpan b) { return new TimeSpan(a._ticks - b._ticks); }
        public static bool operator ==(TimeSpan a, TimeSpan b) { return a._ticks == b._ticks; }
        public static bool operator !=(TimeSpan a, TimeSpan b) { return a._ticks != b._ticks; }
        public static bool operator <(TimeSpan a, TimeSpan b) { return a._ticks < b._ticks; }
        public static bool operator >(TimeSpan a, TimeSpan b) { return a._ticks > b._ticks; }
        public static bool operator <=(TimeSpan a, TimeSpan b) { return a._ticks <= b._ticks; }
        public static bool operator >=(TimeSpan a, TimeSpan b) { return a._ticks >= b._ticks; }
        public int CompareTo(TimeSpan o) { return _ticks < o._ticks ? -1 : (_ticks > o._ticks ? 1 : 0); }
        public bool Equals(TimeSpan o) { return _ticks == o._ticks; }
        public override bool Equals(object o) { return o is TimeSpan && ((TimeSpan)o)._ticks == _ticks; }
        public override int GetHashCode() { return (int)_ticks ^ (int)(_ticks >> 32); }
    }

    public struct DateTime
    {
        private long _ticks;
        public DateTime(long ticks) { _ticks = ticks; }
        public long Ticks { get { return _ticks; } }
        // Monotonic host clock in 100 ns ticks (the game only measures intervals).
        public static DateTime UtcNow { get { return new DateTime(RT.Ticks()); } }
        public static DateTime Now { get { return new DateTime(RT.Ticks()); } }
        public static TimeSpan operator -(DateTime a, DateTime b) { return new TimeSpan(a._ticks - b._ticks); }
        public static bool operator ==(DateTime a, DateTime b) { return a._ticks == b._ticks; }
        public static bool operator !=(DateTime a, DateTime b) { return a._ticks != b._ticks; }
        public static bool operator <(DateTime a, DateTime b) { return a._ticks < b._ticks; }
        public static bool operator >(DateTime a, DateTime b) { return a._ticks > b._ticks; }
        public static bool operator <=(DateTime a, DateTime b) { return a._ticks <= b._ticks; }
        public static bool operator >=(DateTime a, DateTime b) { return a._ticks >= b._ticks; }
        public static DateTime operator +(DateTime d, TimeSpan t) { return new DateTime(d._ticks + t.Ticks); }
        public static DateTime operator -(DateTime d, TimeSpan t) { return new DateTime(d._ticks - t.Ticks); }
        public DateTime Add(TimeSpan value) { return new DateTime(_ticks + value.Ticks); }
        public DateTime AddTicks(long value) { return new DateTime(_ticks + value); }
        // .NET 7+ semantics: whole units, then the fraction, at tick precision
        DateTime AddScaled(double value, long ticksPerUnit)
        {
            double whole = Math.Truncate(value);
            long ticks = (long)whole * ticksPerUnit + (long)((value - whole) * ticksPerUnit);
            return new DateTime(_ticks + ticks);
        }
        public DateTime AddMilliseconds(double value) { return AddScaled(value, TimeSpan.TicksPerMillisecond); }
        public DateTime AddSeconds(double value) { return AddScaled(value, TimeSpan.TicksPerSecond); }
        public DateTime AddMinutes(double value) { return AddScaled(value, TimeSpan.TicksPerMinute); }
        public DateTime AddHours(double value) { return AddScaled(value, TimeSpan.TicksPerHour); }
        public DateTime AddDays(double value) { return AddScaled(value, TimeSpan.TicksPerDay); }
        public TimeSpan Subtract(DateTime value) { return new TimeSpan(_ticks - value._ticks); }
        public DateTime Subtract(TimeSpan value) { return new DateTime(_ticks - value.Ticks); }
        public int CompareTo(DateTime value) { return _ticks < value._ticks ? -1 : (_ticks > value._ticks ? 1 : 0); }
        public static int Compare(DateTime a, DateTime b) { return a.CompareTo(b); }
        public override bool Equals(object o) { return o is DateTime && ((DateTime)o)._ticks == _ticks; }
        public override int GetHashCode() { return (int)_ticks ^ (int)(_ticks >> 32); }
    }

    public enum PlatformID { Win32S = 0, Win32Windows = 1, Win32NT = 2, WinCE = 3, Unix = 4, Xbox = 5, MacOSX = 6 }

    public sealed class Version
    {
        private readonly int major, minor, build, revision;
        public Version(int major, int minor) : this(major, minor, -1, -1) { }
        public Version(int major, int minor, int build) : this(major, minor, build, -1) { }
        public Version(int major, int minor, int build, int revision) { this.major = major; this.minor = minor; this.build = build; this.revision = revision; }
        public int Major { get { return major; } }
        public int Minor { get { return minor; } }
        public int Build { get { return build; } }
        public int Revision { get { return revision; } }
        public override string ToString()
        {
            string s = major.ToString() + "." + minor.ToString();
            if (build >= 0) { s += "." + build.ToString(); if (revision >= 0) s += "." + revision.ToString(); }
            return s;
        }
    }

    /// <summary>The ported games were built for the Xbox 360 and keep taking their Xbox code paths:
    /// Environment.OSVersion reports PlatformID.Xbox (2.0.0.0, the 360's .NET Compact Framework).</summary>
    public sealed class OperatingSystem
    {
        private readonly PlatformID platform;
        private readonly Version version;
        public OperatingSystem(PlatformID platform, Version version) { this.platform = platform; this.version = version; }
        public PlatformID Platform { get { return platform; } }
        public Version Version { get { return version; } }
        public override string ToString() { return (platform == PlatformID.Xbox ? "Microsoft Xbox " : "Unknown ") + version.ToString(); }
    }
}

namespace System.Globalization
{
    public class CultureInfo : IFormatProvider
    {
        private static readonly CultureInfo invariant = new CultureInfo("");
        private string name;
        public CultureInfo(string name) { this.name = name; }
        public static CultureInfo CurrentCulture { get { return invariant; } }
        public static CultureInfo CurrentUICulture { get { return invariant; } }
        public static CultureInfo InvariantCulture { get { return invariant; } }
        public string Name { get { return name; } }
        public string TwoLetterISOLanguageName { get { return name.Length >= 2 ? name.Substring(0, 2) : "iv"; } }
    }
}

namespace System.Collections.ObjectModel
{
    public class Collection<T> : IList<T>, IReadOnlyList<T>
    {
        private readonly List<T> items;
        public Collection() { items = new List<T>(); }
        public Collection(IList<T> list) { items = new List<T>(list); }
        public int Count { get { return items.Count; } }
        public bool IsReadOnly { get { return false; } }
        public T this[int index] { get { return items[index]; } set { SetItem(index, value); } }
        public void Add(T item) { InsertItem(items.Count, item); }
        public void Clear() { ClearItems(); }
        public bool Contains(T item) { return items.Contains(item); }
        public void CopyTo(T[] array, int index) { items.CopyTo(array, index); }
        public int IndexOf(T item) { return items.IndexOf(item); }
        public void Insert(int index, T item) { InsertItem(index, item); }
        public bool Remove(T item) { int i = items.IndexOf(item); if (i < 0) return false; RemoveItem(i); return true; }
        public void RemoveAt(int index) { RemoveItem(index); }
        protected IList<T> Items { get { return items; } }
        protected virtual void ClearItems() { items.Clear(); }
        protected virtual void InsertItem(int index, T item) { items.Insert(index, item); }
        protected virtual void RemoveItem(int index) { items.RemoveAt(index); }
        protected virtual void SetItem(int index, T item) { items[index] = item; }
        public IEnumerator<T> GetEnumerator() { return ((IEnumerable<T>)items).GetEnumerator(); }
        IEnumerator IEnumerable.GetEnumerator() { return GetEnumerator(); }
    }

    public class ReadOnlyCollection<T> : IList<T>, IReadOnlyList<T>
    {
        private readonly IList<T> list;
        public ReadOnlyCollection(IList<T> list) { if (list == null) throw new ArgumentNullException("list"); this.list = list; }
        public int Count { get { return list.Count; } }
        public bool IsReadOnly { get { return true; } }
        public T this[int index] { get { return list[index]; } set { throw new NotSupportedException("Collection is read-only."); } }
        public bool Contains(T item) { return list.Contains(item); }
        public void CopyTo(T[] array, int index) { list.CopyTo(array, index); }
        public int IndexOf(T item) { return list.IndexOf(item); }
        void ICollection<T>.Add(T item) { throw new NotSupportedException("Collection is read-only."); }
        void ICollection<T>.Clear() { throw new NotSupportedException("Collection is read-only."); }
        void IList<T>.Insert(int index, T item) { throw new NotSupportedException("Collection is read-only."); }
        bool ICollection<T>.Remove(T item) { throw new NotSupportedException("Collection is read-only."); }
        void IList<T>.RemoveAt(int index) { throw new NotSupportedException("Collection is read-only."); }
        public IEnumerator<T> GetEnumerator() { return list.GetEnumerator(); }
        IEnumerator IEnumerable.GetEnumerator() { return GetEnumerator(); }
    }
}

// ---- attributes that only carry metadata
namespace System.Reflection
{
    [AttributeUsage(AttributeTargets.Assembly)] public sealed class AssemblyCompanyAttribute : Attribute { public AssemblyCompanyAttribute(string company) { } }
    [AttributeUsage(AttributeTargets.Assembly)] public sealed class AssemblyCopyrightAttribute : Attribute { public AssemblyCopyrightAttribute(string copyright) { } }
    [AttributeUsage(AttributeTargets.Assembly)] public sealed class AssemblyCultureAttribute : Attribute { public AssemblyCultureAttribute(string culture) { } }
    [AttributeUsage(AttributeTargets.Assembly)] public sealed class AssemblyDescriptionAttribute : Attribute { public AssemblyDescriptionAttribute(string description) { } }
    [AttributeUsage(AttributeTargets.Assembly)] public sealed class AssemblyProductAttribute : Attribute { public AssemblyProductAttribute(string product) { } }
    [AttributeUsage(AttributeTargets.Assembly)] public sealed class AssemblyTitleAttribute : Attribute { public AssemblyTitleAttribute(string title) { } }
    [AttributeUsage(AttributeTargets.Assembly)] public sealed class AssemblyTrademarkAttribute : Attribute { public AssemblyTrademarkAttribute(string trademark) { } }
    [AttributeUsage(AttributeTargets.Assembly)] public sealed class AssemblyVersionAttribute : Attribute { public AssemblyVersionAttribute(string version) { } }
}
namespace System.Runtime.CompilerServices
{
    [AttributeUsage(AttributeTargets.Assembly)] public class CompilationRelaxationsAttribute : Attribute { public CompilationRelaxationsAttribute(int relaxations) { } }
    [AttributeUsage(AttributeTargets.Assembly)] public sealed class RuntimeCompatibilityAttribute : Attribute { public RuntimeCompatibilityAttribute() { } public bool WrapNonExceptionThrows { get; set; } }
}
namespace System.Runtime.InteropServices
{
    public enum LayoutKind { Sequential = 0, Explicit = 2, Auto = 3 }
    [AttributeUsage(AttributeTargets.All)] public sealed class ComVisibleAttribute : Attribute { public ComVisibleAttribute(bool visibility) { } }
    [AttributeUsage(AttributeTargets.All)] public sealed class GuidAttribute : Attribute { public GuidAttribute(string guid) { } }
    [AttributeUsage(AttributeTargets.Parameter)] public sealed class OutAttribute : Attribute { }
    [AttributeUsage(AttributeTargets.Class | AttributeTargets.Struct)] public sealed class StructLayoutAttribute : Attribute { public StructLayoutAttribute(LayoutKind layoutKind) { } public int Pack; public int Size; }
}
namespace System.Diagnostics
{
    [AttributeUsage(AttributeTargets.Assembly | AttributeTargets.Module)]
    public sealed class DebuggableAttribute : Attribute
    {
        [Flags] public enum DebuggingModes { None = 0, Default = 1, DisableOptimizations = 256, IgnoreSymbolStoreSequencePoints = 2, EnableEditAndContinue = 4 }
        public DebuggableAttribute(DebuggingModes modes) { }
        public DebuggableAttribute(bool isJITTrackingEnabled, bool isJITOptimizerDisabled) { }
    }
    [AttributeUsage(AttributeTargets.All)] public sealed class DebuggerNonUserCodeAttribute : Attribute { }
}
namespace System.CodeDom.Compiler
{
    [AttributeUsage(AttributeTargets.All)] public sealed class GeneratedCodeAttribute : Attribute { public GeneratedCodeAttribute(string tool, string version) { } }
}
namespace System.ComponentModel
{
    public enum EditorBrowsableState { Always = 0, Never = 1, Advanced = 2 }
    [AttributeUsage(AttributeTargets.All)] public sealed class EditorBrowsableAttribute : Attribute { public EditorBrowsableAttribute(EditorBrowsableState state) { } }
}
