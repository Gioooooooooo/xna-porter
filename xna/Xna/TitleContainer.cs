// Microsoft.Xna.Framework.TitleContainer: read-only access to the title's files. Names are
// relative to the title folder, as on the Xbox 360 (the runtime resolves them, runtime/cil_io.c).
using System;
using System.IO;

namespace Microsoft.Xna.Framework
{
    public static class TitleContainer
    {
        public static Stream OpenStream(string name)
        {
            if (name == null) throw new ArgumentNullException("name");
            string path = name.Replace('\\', '/');
            if (path.StartsWith("/") || path.IndexOf(':') >= 0)
                throw new ArgumentException("Invalid filename. TitleContainer.OpenStream requires a relative URI.", "name");
            if (!File.Exists(path)) throw new FileNotFoundException("The title file \"" + name + "\" was not found.");
            return File.OpenRead(path);
        }
    }
}
