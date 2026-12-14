// Text I/O and the file system beyond single files: TextReader/StreamReader/StringReader,
// TextWriter/StreamWriter/StringWriter, Directory, FileSystemInfo/FileInfo/DirectoryInfo and
// System.IO.IsolatedStorage (a folder under the title folder). Directory work is done by
// runtime/cil_io.c (cil_path_kind, cil_dir_list, ...).
using System.Collections.Generic;
using System.Text;
using Cil2C.Runtime;

namespace System.IO
{
    internal static class DirRT
    {
        [RuntimeImport("cil_path_kind")] internal static extern int PathKind(string path);
        [RuntimeImport("cil_file_size")] internal static extern long FileSize(string path);
        [RuntimeImport("cil_file_delete")] internal static extern bool DeleteFile(string path);
        [RuntimeImport("cil_dir_delete")] internal static extern bool DeleteDir(string path);
        [RuntimeImport("cil_dir_create")] internal static extern bool CreateDir(string path);
        [RuntimeImport("cil_dir_list")] internal static extern string List(string path, int kind);

        /// <summary>Entry names of a directory (kind 1: files, 2: directories) that match a
        /// Windows-style wildcard pattern (* and ?, case-insensitive), sorted ordinally.</summary>
        internal static string[] Names(string path, string pattern, int kind)
        {
            string all = List(path.Length == 0 ? "." : path, kind);
            if ((object)all == null) throw new DirectoryNotFoundException("Could not find a part of the path '" + path + "'.");
            List<string> r = new List<string>();
            if (all.Length != 0)
                foreach (string n in all.Split('\n'))
                    if (Matches(n, pattern)) r.Add(n);
            string[] a = r.ToArray();
            Array.Sort(a, string.CompareOrdinal);
            return a;
        }

        internal static bool Matches(string name, string pattern)
        {
            if ((object)pattern == null || pattern == "*" || pattern == "*.*") return true;
            return Match(name, 0, pattern, 0);
        }

        static bool Match(string s, int i, string p, int j)
        {
            while (j < p.Length)
            {
                char c = p[j];
                if (c == '*')
                {
                    while (j < p.Length && p[j] == '*') j++;
                    if (j == p.Length) return true;
                    for (int k = i; k <= s.Length; k++) if (Match(s, k, p, j)) return true;
                    return false;
                }
                if (i >= s.Length) return false;
                if (c != '?' && char.ToUpperInvariant(c) != char.ToUpperInvariant(s[i])) return false;
                i++; j++;
            }
            return i == s.Length;
        }

        internal static string Join(string dir, string name) { return dir.Length == 0 ? name : Path.Combine(dir, name); }
    }

    public class DirectoryNotFoundException : IOException
    {
        public DirectoryNotFoundException() : base("Attempted to access a path that is not on the disk.") { }
        public DirectoryNotFoundException(string message) : base(message) { }
    }

    public static class Directory
    {
        public static bool Exists(string path) { return (object)path != null && path.Length != 0 && DirRT.PathKind(path) == 2; }
        public static DirectoryInfo CreateDirectory(string path)
        {
            if (path == null) throw new ArgumentNullException("path");
            if (path.Length == 0) throw new ArgumentException("The path is empty.", "path");
            if (!DirRT.CreateDir(path)) throw new IOException("Could not create the directory '" + path + "'.");
            return new DirectoryInfo(path);
        }
        public static void Delete(string path)
        {
            if (path == null) throw new ArgumentNullException("path");
            if (DirRT.PathKind(path) != 2) throw new DirectoryNotFoundException("Could not find a part of the path '" + path + "'.");
            if (!DirRT.DeleteDir(path)) throw new IOException("The directory is not empty: '" + path + "'.");
        }
        public static string[] GetFiles(string path) { return GetFiles(path, "*"); }
        public static string[] GetFiles(string path, string searchPattern) { return Full(path, DirRT.Names(Check(path), searchPattern, 1)); }
        public static string[] GetDirectories(string path) { return GetDirectories(path, "*"); }
        public static string[] GetDirectories(string path, string searchPattern) { return Full(path, DirRT.Names(Check(path), searchPattern, 2)); }
        static string Check(string path) { if (path == null) throw new ArgumentNullException("path"); return path; }
        static string[] Full(string dir, string[] names)
        {
            for (int i = 0; i < names.Length; i++) names[i] = DirRT.Join(dir, names[i]);
            return names;
        }
    }

    public abstract class FileSystemInfo
    {
        protected string FullPath;
        protected string OriginalPath;
        public virtual string FullName { get { return FullPath; } }
        public abstract string Name { get; }
        public abstract bool Exists { get; }
        public abstract void Delete();
        public string Extension { get { return Path.GetExtension(FullPath); } }
        public override string ToString() { return OriginalPath; }
    }

    public sealed class FileInfo : FileSystemInfo
    {
        public FileInfo(string fileName)
        {
            if (fileName == null) throw new ArgumentNullException("fileName");
            OriginalPath = fileName;
            FullPath = fileName;
        }
        public override string Name { get { return Path.GetFileName(FullPath); } }
        public override bool Exists { get { return DirRT.PathKind(FullPath) == 1; } }
        public long Length
        {
            get
            {
                long n = DirRT.FileSize(FullPath);
                if (n < 0) throw new FileNotFoundException("Could not find file '" + FullPath + "'.");
                return n;
            }
        }
        public string DirectoryName { get { return Path.GetDirectoryName(FullPath); } }
        public DirectoryInfo Directory { get { return new DirectoryInfo(DirectoryName); } }
        public FileStream OpenRead() { return File.OpenRead(FullPath); }
        public FileStream Open(FileMode mode) { return new FileStream(FullPath, mode); }
        public FileStream Open(FileMode mode, FileAccess access) { return new FileStream(FullPath, mode, access); }
        public FileStream Create() { return File.Create(FullPath); }
        public StreamReader OpenText() { return new StreamReader(FullPath); }
        public override void Delete() { DirRT.DeleteFile(FullPath); }
    }

    public sealed class DirectoryInfo : FileSystemInfo
    {
        public DirectoryInfo(string path)
        {
            if (path == null) throw new ArgumentNullException("path");
            OriginalPath = path;
            FullPath = path;
        }
        public override string Name
        {
            get
            {
                string p = FullPath;
                while (p.Length > 1 && (p[p.Length - 1] == '/' || p[p.Length - 1] == '\\')) p = p.Substring(0, p.Length - 1);
                return Path.GetFileName(p);
            }
        }
        public override bool Exists { get { return FullPath.Length != 0 && DirRT.PathKind(FullPath) == 2; } }
        public void Create() { System.IO.Directory.CreateDirectory(FullPath); }
        public DirectoryInfo CreateSubdirectory(string path) { return System.IO.Directory.CreateDirectory(DirRT.Join(FullPath, path)); }
        public override void Delete() { System.IO.Directory.Delete(FullPath); }
        public FileInfo[] GetFiles() { return GetFiles("*"); }
        public FileInfo[] GetFiles(string searchPattern)
        {
            string[] n = DirRT.Names(FullPath, searchPattern, 1);
            FileInfo[] r = new FileInfo[n.Length];
            for (int i = 0; i < n.Length; i++) r[i] = new FileInfo(DirRT.Join(FullPath, n[i]));
            return r;
        }
        public DirectoryInfo[] GetDirectories() { return GetDirectories("*"); }
        public DirectoryInfo[] GetDirectories(string searchPattern)
        {
            string[] n = DirRT.Names(FullPath, searchPattern, 2);
            DirectoryInfo[] r = new DirectoryInfo[n.Length];
            for (int i = 0; i < n.Length; i++) r[i] = new DirectoryInfo(DirRT.Join(FullPath, n[i]));
            return r;
        }
        public DirectoryInfo Parent
        {
            get
            {
                string d = Path.GetDirectoryName(FullPath);
                return (object)d == null || d.Length == 0 ? null : new DirectoryInfo(d);
            }
        }
    }

    public abstract class TextReader : IDisposable
    {
        public static readonly TextReader Null = new StringReader("");
        public virtual int Peek() { return -1; }
        public virtual int Read() { return -1; }
        public virtual int Read(char[] buffer, int index, int count)
        {
            if (buffer == null) throw new ArgumentNullException("buffer");
            if (index < 0 || count < 0 || index > buffer.Length - count) throw new ArgumentOutOfRangeException(index < 0 ? "index" : "count");
            int n = 0;
            for (; n < count; n++)
            {
                int c = Read();
                if (c < 0) break;
                buffer[index + n] = (char)c;
            }
            return n;
        }
        public virtual string ReadLine()
        {
            StringBuilder sb = new StringBuilder();
            while (true)
            {
                int c = Read();
                if (c < 0) return sb.Length == 0 ? null : sb.ToString();
                if (c == '\r') { if (Peek() == '\n') Read(); return sb.ToString(); }
                if (c == '\n') return sb.ToString();
                sb.Append((char)c);
            }
        }
        public virtual string ReadToEnd()
        {
            StringBuilder sb = new StringBuilder();
            int c;
            while ((c = Read()) >= 0) sb.Append((char)c);
            return sb.ToString();
        }
        public virtual void Close() { Dispose(true); }
        public void Dispose() { Dispose(true); }
        protected virtual void Dispose(bool disposing) { }
    }

    public class StringReader : TextReader
    {
        private string s; private int pos;
        public StringReader(string s) { if (s == null) throw new ArgumentNullException("s"); this.s = s; }
        public override int Peek() { Check(); return pos < s.Length ? s[pos] : -1; }
        public override int Read() { Check(); return pos < s.Length ? s[pos++] : -1; }
        public override string ReadToEnd() { Check(); string r = pos == 0 ? s : s.Substring(pos); pos = s.Length; return r; }
        public override string ReadLine()
        {
            Check();
            if (pos >= s.Length) return null;
            int i = pos;
            while (i < s.Length && s[i] != '\r' && s[i] != '\n') i++;
            string r = s.Substring(pos, i - pos);
            if (i < s.Length) { if (s[i] == '\r' && i + 1 < s.Length && s[i + 1] == '\n') i++; i++; }
            pos = i;
            return r;
        }
        void Check() { if ((object)s == null) throw new ObjectDisposedException(null, "Cannot read from a closed TextReader."); }
        protected override void Dispose(bool disposing) { s = null; }
    }

    /// <summary>Reads the whole stream on first use and decodes it (UTF-8, or UTF-16/UTF-8 by byte
    /// order mark); enough for the configuration and level files games read line by line.</summary>
    public class StreamReader : TextReader
    {
        private Stream stream;
        private string text;
        private int pos;
        private readonly Encoding encoding;
        private readonly bool detect;

        public StreamReader(Stream stream) : this(stream, Encoding.UTF8, true) { }
        public StreamReader(Stream stream, bool detectEncodingFromByteOrderMarks) : this(stream, Encoding.UTF8, detectEncodingFromByteOrderMarks) { }
        public StreamReader(Stream stream, Encoding encoding) : this(stream, encoding, true) { }
        public StreamReader(Stream stream, Encoding encoding, bool detectEncodingFromByteOrderMarks)
        {
            if (stream == null) throw new ArgumentNullException("stream");
            if (encoding == null) throw new ArgumentNullException("encoding");
            if (!stream.CanRead) throw new ArgumentException("Stream was not readable.");
            this.stream = stream;
            this.encoding = encoding;
            detect = detectEncodingFromByteOrderMarks;
        }
        public StreamReader(string path) : this(File.OpenRead(path)) { }
        public StreamReader(string path, Encoding encoding) : this(File.OpenRead(path), encoding, true) { }

        public virtual Stream BaseStream { get { return stream; } }
        public virtual Encoding CurrentEncoding { get { return encoding; } }
        public bool EndOfStream { get { Fill(); return pos >= text.Length; } }

        void Fill()
        {
            if ((object)text != null) return;
            if (stream == null) throw new ObjectDisposedException(null, "Cannot read from a closed TextReader.");
            byte[] buf = new byte[4096];
            MemoryStream ms = new MemoryStream();
            int n;
            while ((n = stream.Read(buf, 0, buf.Length)) > 0) ms.Write(buf, 0, n);
            byte[] b = ms.ToArray();
            int len = b.Length;
            if (detect && len >= 2 && b[0] == 0xFF && b[1] == 0xFE) text = Utf16(b, 2, false);
            else if (detect && len >= 2 && b[0] == 0xFE && b[1] == 0xFF) text = Utf16(b, 2, true);
            else if (len >= 3 && b[0] == 0xEF && b[1] == 0xBB && b[2] == 0xBF) text = encoding.GetString(b, 3, len - 3);
            else text = encoding.GetString(b, 0, len);
        }

        static string Utf16(byte[] b, int start, bool bigEndian)
        {
            char[] c = new char[(b.Length - start) / 2];
            for (int i = 0; i < c.Length; i++)
            {
                int x = b[start + 2 * i], y = b[start + 2 * i + 1];
                c[i] = (char)(bigEndian ? (x << 8) | y : x | (y << 8));
            }
            return new string(c);
        }

        public override int Peek() { Fill(); return pos < text.Length ? text[pos] : -1; }
        public override int Read() { Fill(); return pos < text.Length ? text[pos++] : -1; }
        public override string ReadToEnd() { Fill(); string r = pos == 0 ? text : text.Substring(pos); pos = text.Length; return r; }
        public override string ReadLine()
        {
            Fill();
            if (pos >= text.Length) return null;
            int i = pos;
            while (i < text.Length && text[i] != '\r' && text[i] != '\n') i++;
            string r = text.Substring(pos, i - pos);
            if (i < text.Length) { if (text[i] == '\r' && i + 1 < text.Length && text[i + 1] == '\n') i++; i++; }
            pos = i;
            return r;
        }
        protected override void Dispose(bool disposing)
        {
            if (stream != null) { stream.Close(); stream = null; }
        }
    }

    public abstract class TextWriter : IDisposable
    {
        public static readonly TextWriter Null = new StringWriter();
        private string newLine = "\r\n";
        public virtual string NewLine { get { return newLine; } set { newLine = (object)value == null ? "\r\n" : value; } }
        public virtual Encoding Encoding { get { return Encoding.UTF8; } }
        public abstract void Write(char value);
        public virtual void Write(char[] buffer) { if (buffer != null) Write(buffer, 0, buffer.Length); }
        public virtual void Write(char[] buffer, int index, int count) { for (int i = 0; i < count; i++) Write(buffer[index + i]); }
        public virtual void Write(string value) { if ((object)value != null) for (int i = 0; i < value.Length; i++) Write(value[i]); }
        public virtual void Write(object value) { if (value != null) Write(value.ToString()); }
        public virtual void Write(bool value) { Write(value ? "True" : "False"); }
        public virtual void Write(int value) { Write(value.ToString()); }
        public virtual void Write(uint value) { Write(value.ToString()); }
        public virtual void Write(long value) { Write(value.ToString()); }
        public virtual void Write(ulong value) { Write(value.ToString()); }
        public virtual void Write(float value) { Write(value.ToString()); }
        public virtual void Write(double value) { Write(value.ToString()); }
        public virtual void Write(string format, object arg0) { Write(string.Format(format, arg0)); }
        public virtual void Write(string format, object arg0, object arg1) { Write(string.Format(format, arg0, arg1)); }
        public virtual void Write(string format, params object[] arg) { Write(string.Format(format, arg)); }
        public virtual void WriteLine() { Write(NewLine); }
        public virtual void WriteLine(string value) { Write(value); WriteLine(); }
        public virtual void WriteLine(object value) { Write(value); WriteLine(); }
        public virtual void WriteLine(char value) { Write(value); WriteLine(); }
        public virtual void WriteLine(bool value) { Write(value); WriteLine(); }
        public virtual void WriteLine(int value) { Write(value); WriteLine(); }
        public virtual void WriteLine(long value) { Write(value); WriteLine(); }
        public virtual void WriteLine(float value) { Write(value); WriteLine(); }
        public virtual void WriteLine(double value) { Write(value); WriteLine(); }
        public virtual void WriteLine(string format, object arg0) { WriteLine(string.Format(format, arg0)); }
        public virtual void WriteLine(string format, object arg0, object arg1) { WriteLine(string.Format(format, arg0, arg1)); }
        public virtual void WriteLine(string format, params object[] arg) { WriteLine(string.Format(format, arg)); }
        public virtual void Flush() { }
        public virtual void Close() { Dispose(true); }
        public void Dispose() { Dispose(true); }
        protected virtual void Dispose(bool disposing) { }
    }

    public class StringWriter : TextWriter
    {
        private readonly StringBuilder sb;
        public StringWriter() { sb = new StringBuilder(); }
        public StringWriter(StringBuilder sb) { if (sb == null) throw new ArgumentNullException("sb"); this.sb = sb; }
        public override void Write(char value) { sb.Append(value); }
        public override void Write(string value) { if ((object)value != null) sb.Append(value); }
        public virtual StringBuilder GetStringBuilder() { return sb; }
        public override string ToString() { return sb.ToString(); }
    }

    /// <summary>UTF-8 text writer (no byte order mark, as .NET's default StreamWriter).</summary>
    public class StreamWriter : TextWriter
    {
        private Stream stream;
        private readonly StringBuilder pending = new StringBuilder();
        public StreamWriter(Stream stream)
        {
            if (stream == null) throw new ArgumentNullException("stream");
            if (!stream.CanWrite) throw new ArgumentException("Stream was not writable.");
            this.stream = stream;
        }
        public StreamWriter(string path) : this(path, false) { }
        public StreamWriter(string path, bool append) : this(new FileStream(path, append ? FileMode.Append : FileMode.Create, FileAccess.Write)) { }
        public bool AutoFlush { get; set; }
        public virtual Stream BaseStream { get { return stream; } }
        public override void Write(char value) { pending.Append(value); if (AutoFlush || pending.Length >= 4096) Flush(); }
        public override void Write(string value) { if ((object)value != null) { pending.Append(value); if (AutoFlush || pending.Length >= 4096) Flush(); } }
        public override void Flush()
        {
            if (stream == null) throw new ObjectDisposedException(null, "Cannot write to a closed TextWriter.");
            if (pending.Length != 0)
            {
                byte[] b = Encoding.UTF8.GetBytes(pending.ToString());
                stream.Write(b, 0, b.Length);
                pending.Length = 0;
            }
            stream.Flush();
        }
        protected override void Dispose(bool disposing)
        {
            if (stream != null) { Flush(); stream.Close(); stream = null; }
        }
    }
}

namespace System.IO.IsolatedStorage
{
    public class IsolatedStorageException : Exception
    {
        public IsolatedStorageException() : base("Operation not permitted.") { }
        public IsolatedStorageException(string message) : base(message) { }
    }

    /// <summary>The application's isolated store: the folder "IsolatedStorage" in the title folder
    /// (relative paths resolve against it, see runtime/cil_io.c). Every store is the same one.</summary>
    public sealed class IsolatedStorageFile : IDisposable
    {
        internal const string Root = "IsolatedStorage";
        private bool closed;

        private IsolatedStorageFile() { }
        public static IsolatedStorageFile GetUserStoreForApplication() { return Open(); }
        public static IsolatedStorageFile GetUserStoreForDomain() { return Open(); }
        public static IsolatedStorageFile GetUserStoreForAssembly() { return Open(); }
        static IsolatedStorageFile Open()
        {
            if (!Directory.Exists(Root) && !DirRT.CreateDir(Root)) throw new IsolatedStorageException("Unable to create the store directory.");
            return new IsolatedStorageFile();
        }

        internal string Map(string path)
        {
            if (closed) throw new ObjectDisposedException(null, "The isolated store has been closed.");
            if (path == null) throw new ArgumentNullException("path");
            string p = path.Replace('\\', '/');
            while (p.StartsWith("/")) p = p.Substring(1);
            foreach (string part in p.Split('/'))
                if (part == "..") throw new IsolatedStorageException("Operation not permitted.");
            return p.Length == 0 ? Root : Root + "/" + p;
        }

        public long AvailableFreeSpace { get { return long.MaxValue; } }
        public long Quota { get { return long.MaxValue; } }
        public bool IncreaseQuotaTo(long newQuotaSize) { return true; }

        public bool FileExists(string path) { return DirRT.PathKind(Map(path)) == 1; }
        public bool DirectoryExists(string path) { return DirRT.PathKind(Map(path)) == 2; }
        public void CreateDirectory(string dir)
        {
            if (!DirRT.CreateDir(Map(dir))) throw new IsolatedStorageException("Unable to create directory.");
        }
        public void DeleteFile(string file)
        {
            if (!DirRT.DeleteFile(Map(file))) throw new IsolatedStorageException("Unable to delete file.");
        }
        public void DeleteDirectory(string dir)
        {
            if (!DirRT.DeleteDir(Map(dir))) throw new IsolatedStorageException("Unable to delete directory.");
        }
        public string[] GetFileNames() { return GetFileNames("*"); }
        public string[] GetFileNames(string searchPattern) { return Names(searchPattern, 1); }
        public string[] GetDirectoryNames() { return GetDirectoryNames("*"); }
        public string[] GetDirectoryNames(string searchPattern) { return Names(searchPattern, 2); }
        string[] Names(string searchPattern, int kind)
        {
            if (searchPattern == null) throw new ArgumentNullException("searchPattern");
            string p = searchPattern.Replace('\\', '/');
            int s = p.LastIndexOf('/');
            string dir = s < 0 ? "" : p.Substring(0, s);
            string pat = s < 0 ? p : p.Substring(s + 1);
            string m = Map(dir);
            if (DirRT.PathKind(m) != 2) return new string[0];
            return DirRT.Names(m, pat.Length == 0 ? "*" : pat, kind);
        }
        public IsolatedStorageFileStream CreateFile(string path) { return new IsolatedStorageFileStream(path, FileMode.Create, FileAccess.ReadWrite, this); }
        public IsolatedStorageFileStream OpenFile(string path, FileMode mode) { return new IsolatedStorageFileStream(path, mode, this); }
        public IsolatedStorageFileStream OpenFile(string path, FileMode mode, FileAccess access) { return new IsolatedStorageFileStream(path, mode, access, this); }
        public void Remove() { }
        public void Close() { closed = true; }
        public void Dispose() { closed = true; }
    }

    public class IsolatedStorageFileStream : FileStream
    {
        public IsolatedStorageFileStream(string path, FileMode mode, IsolatedStorageFile isf)
            : this(path, mode, mode == FileMode.Append ? FileAccess.Write : FileAccess.ReadWrite, isf) { }
        public IsolatedStorageFileStream(string path, FileMode mode, FileAccess access, IsolatedStorageFile isf)
            : base(Store(isf).Map(path), mode, access) { }
        public IsolatedStorageFileStream(string path, FileMode mode)
            : this(path, mode, IsolatedStorageFile.GetUserStoreForApplication()) { }
        public IsolatedStorageFileStream(string path, FileMode mode, FileAccess access)
            : this(path, mode, access, IsolatedStorageFile.GetUserStoreForApplication()) { }
        static IsolatedStorageFile Store(IsolatedStorageFile isf) { return isf != null ? isf : IsolatedStorageFile.GetUserStoreForApplication(); }
    }
}
