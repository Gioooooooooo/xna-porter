// Microsoft.Xna.Framework.Graphics: Effect and its parameters, techniques and passes.
// An Effect loaded from content is a translated pixel shader (tools/build_effects.py): its
// parameters map to constants of the translated program ("<asset>.params"), and sprites drawn
// with it use it instead of the default sprite shader. Without a translated program for the
// current backend (program == 0) the effect draws like the default sprite shader.
// BasicEffect and SkinnedEffect (BasicEffect.cs) derive from Effect and draw 3D through
// GraphicsDevice.Draw*Primitives; EffectPass.Apply makes the effect current (OnApply).
using System;
using System.Collections;
using System.Collections.Generic;

namespace Microsoft.Xna.Framework.Graphics
{
    public enum EffectParameterClass { Scalar = 0, Vector = 1, Matrix = 2, Object = 3, Struct = 4 }
    public enum EffectParameterType { Void = 0, Bool = 1, Int32 = 2, Single = 3, String = 4, Texture = 5, Texture1D = 6, Texture2D = 7, Texture3D = 8, TextureCube = 9 }

    public sealed class EffectParameter
    {
        private readonly Effect effect;
        private readonly string name;
        private readonly int element;            // -1: the parameter itself; >= 0: an element of an array parameter
        private int index = -2;
        private float value;
        private object data;                     // the last value set (Vector2/3/4, Matrix, Texture, arrays)
        private EffectParameterCollection elements;

        internal EffectParameter(Effect effect, string name) : this(effect, name, -1) { }
        internal EffectParameter(Effect effect, string name, int element) { this.effect = effect; this.name = name; this.element = element; }
        public string Name { get { return element < 0 ? name : name + "[" + element.ToString() + "]"; } }
        public string Semantic { get { return ""; } }
        public EffectParameterClass ParameterClass { get { return data is Matrix ? EffectParameterClass.Matrix : data is Texture ? EffectParameterClass.Object : data is float || data == null ? EffectParameterClass.Scalar : EffectParameterClass.Vector; } }
        public EffectParameterType ParameterType { get { return data is Texture ? EffectParameterType.Texture2D : EffectParameterType.Single; } }

        /// <summary>The elements of an array parameter, created on demand (the translated program
        /// does not describe the array's length).</summary>
        public EffectParameterCollection Elements
        {
            get
            {
                if (elements == null) elements = new EffectParameterCollection(effect, name);
                return elements;
            }
        }

        // ---- the native constants of the translated program
        int Element { get { return element < 0 ? 0 : element; } }

        void SetVector(int elementIndex, float x, float y, float z, float w)
        {
            IntPtr p = effect.program;
            if (p == IntPtr.Zero) return;
            List<int> consts = effect.ConstantsOf(name, elementIndex);
            if (consts != null)
            {
                for (int i = 0; i < consts.Count; i++) Native.ProgramSetVector(p, consts[i], x, y, z, w);
                return;
            }
            int h;
            if (element < 0 && elementIndex == 0)
            {
                if (index == -2) index = Native.ProgramFindParam(p, name);
                h = index;
            }
            else h = Native.ProgramFindParam(p, name + "[" + elementIndex.ToString() + "]");
            if (h >= 0) Native.ProgramSetVector(p, h, x, y, z, w);
        }

        public void SetValue(float value)
        {
            this.value = value;
            data = value;
            IntPtr p = effect.program;
            if (p == IntPtr.Zero) return;
            List<int> consts = effect.ConstantsOf(name, Element);
            if (consts != null)
            {
                // a scalar lives in .x of its Xenos float4 register
                for (int i = 0; i < consts.Count; i++) Native.ProgramSetVector(p, consts[i], value, 0f, 0f, 0f);
                return;
            }
            if (element >= 0) { SetVector(element, value, 0f, 0f, 0f); return; }
            if (index == -2) index = Native.ProgramFindParam(p, name);
            if (index >= 0) Native.ProgramSetFloat(p, index, value);
        }
        public void SetValue(bool value) { SetValue(value ? 1f : 0f); data = value; }
        public void SetValue(int value) { SetValue((float)value); data = value; }
        public void SetValue(Vector2 value) { data = value; SetVector(Element, value.X, value.Y, 0f, 0f); }
        public void SetValue(Vector3 value) { data = value; SetVector(Element, value.X, value.Y, value.Z, 0f); }
        public void SetValue(Vector4 value) { data = value; SetVector(Element, value.X, value.Y, value.Z, value.W); }
        public void SetValue(Quaternion value) { data = value; SetVector(Element, value.X, value.Y, value.Z, value.W); }
        /// <summary>A matrix takes four registers, one per row (as the 360's effect compiler lays out
        /// a row_major float4x4).</summary>
        public void SetValue(Matrix value)
        {
            data = value;
            int b = Element * 4;
            SetVector(b, value.M11, value.M12, value.M13, value.M14);
            SetVector(b + 1, value.M21, value.M22, value.M23, value.M24);
            SetVector(b + 2, value.M31, value.M32, value.M33, value.M34);
            SetVector(b + 3, value.M41, value.M42, value.M43, value.M44);
        }
        public void SetValueTranspose(Matrix value) { SetValue(Matrix.Transpose(value)); }
        public void SetValue(float[] value)
        {
            if (value == null) throw new ArgumentNullException("value");
            data = value;
            for (int i = 0; i < value.Length; i++) SetVector(Element + i, value[i], 0f, 0f, 0f);
        }
        public void SetValue(Vector2[] value)
        {
            if (value == null) throw new ArgumentNullException("value");
            data = value;
            for (int i = 0; i < value.Length; i++) SetVector(Element + i, value[i].X, value[i].Y, 0f, 0f);
        }
        public void SetValue(Vector3[] value)
        {
            if (value == null) throw new ArgumentNullException("value");
            data = value;
            for (int i = 0; i < value.Length; i++) SetVector(Element + i, value[i].X, value[i].Y, value[i].Z, 0f);
        }
        public void SetValue(Vector4[] value)
        {
            if (value == null) throw new ArgumentNullException("value");
            data = value;
            for (int i = 0; i < value.Length; i++) SetVector(Element + i, value[i].X, value[i].Y, value[i].Z, value[i].W);
        }
        public void SetValue(Matrix[] value)
        {
            if (value == null) throw new ArgumentNullException("value");
            data = value;
            for (int i = 0; i < value.Length; i++)
            {
                Matrix m = value[i];
                int b = (Element + i) * 4;
                SetVector(b, m.M11, m.M12, m.M13, m.M14);
                SetVector(b + 1, m.M21, m.M22, m.M23, m.M24);
                SetVector(b + 2, m.M31, m.M32, m.M33, m.M34);
                SetVector(b + 3, m.M41, m.M42, m.M43, m.M44);
            }
        }
        /// <summary>Binds the texture to the sampler's unit of the translated program (unit 1 when the
        /// program does not name it: unit 0 is the sprite's own texture).</summary>
        public void SetValue(Texture value)
        {
            data = value;
            int unit = 1;
            if (effect.program != IntPtr.Zero)
            {
                int u = NativeGraphics3D.ProgramFindSampler(effect.program, name);
                if (u >= 0) unit = u;
            }
            GraphicsDevice d = GraphicsDevice.Instance;
            if (d != null && unit > 0) d.Textures[unit] = value;
        }
        public void SetValue(string value) { data = value; }

        public float GetValueSingle() { return data is float ? (float)data : value; }
        public bool GetValueBoolean() { return data is bool ? (bool)data : value != 0f; }
        public int GetValueInt32() { return data is int ? (int)data : (int)value; }
        public Vector2 GetValueVector2() { return data is Vector2 ? (Vector2)data : Vector2.Zero; }
        public Vector3 GetValueVector3() { return data is Vector3 ? (Vector3)data : Vector3.Zero; }
        public Vector4 GetValueVector4() { return data is Vector4 ? (Vector4)data : Vector4.Zero; }
        public Matrix GetValueMatrix() { return data is Matrix ? (Matrix)data : new Matrix(); }
        public Texture2D GetValueTexture2D() { return data as Texture2D; }
        public string GetValueString() { return data as string; }
    }

    public sealed class EffectParameterCollection : IEnumerable<EffectParameter>
    {
        private readonly Effect effect;
        private readonly string arrayName;       // non-null: the elements of this array parameter
        private readonly Dictionary<string, EffectParameter> parameters = new Dictionary<string, EffectParameter>();
        private readonly List<EffectParameter> list = new List<EffectParameter>();
        internal EffectParameterCollection(Effect effect) { this.effect = effect; }
        internal EffectParameterCollection(Effect effect, string arrayName) { this.effect = effect; this.arrayName = arrayName; }
        public int Count { get { return list.Count; } }
        public EffectParameter this[string name]
        {
            get
            {
                EffectParameter p;
                if (!parameters.TryGetValue(name, out p))
                {
                    p = new EffectParameter(effect, name);
                    parameters.Add(name, p);
                    list.Add(p);
                }
                return p;
            }
        }
        public EffectParameter this[int index]
        {
            get
            {
                if (arrayName == null)
                {
                    if (index < 0 || index >= list.Count) throw new ArgumentOutOfRangeException("index");
                    return list[index];
                }
                if (index < 0) throw new ArgumentOutOfRangeException("index");
                while (list.Count <= index) list.Add(new EffectParameter(effect, arrayName, list.Count));
                return list[index];
            }
        }
        public EffectParameter GetParameterBySemantic(string semantic) { return null; }
        public IEnumerator<EffectParameter> GetEnumerator() { return list.GetEnumerator(); }
        IEnumerator IEnumerable.GetEnumerator() { return list.GetEnumerator(); }
    }

    public sealed class EffectPass
    {
        private readonly Effect effect;
        private readonly string name;
        internal EffectPass(Effect effect, string name) { this.effect = effect; this.name = name; }
        public string Name { get { return name; } }
        public EffectAnnotationCollection Annotations { get { return EffectAnnotationCollection.Empty; } }
        public void Apply()
        {
            effect.OnApply();
            GraphicsDevice d = GraphicsDevice.Instance;
            if (d != null) d.currentEffect = effect;
            Native.SetProgram(effect.program);
        }
    }

    public sealed class EffectPassCollection : IEnumerable<EffectPass>
    {
        private readonly List<EffectPass> passes;
        internal EffectPassCollection(List<EffectPass> passes) { this.passes = passes; }
        public int Count { get { return passes.Count; } }
        public EffectPass this[int index] { get { return passes[index]; } }
        public EffectPass this[string name]
        {
            get
            {
                for (int i = 0; i < passes.Count; i++) if (passes[i].Name == name) return passes[i];
                return null;
            }
        }
        public List<EffectPass>.Enumerator GetEnumerator() { return passes.GetEnumerator(); }
        IEnumerator<EffectPass> IEnumerable<EffectPass>.GetEnumerator() { return passes.GetEnumerator(); }
        IEnumerator IEnumerable.GetEnumerator() { return passes.GetEnumerator(); }
    }

    public sealed class EffectAnnotationCollection : IEnumerable<object>
    {
        internal static readonly EffectAnnotationCollection Empty = new EffectAnnotationCollection();
        public int Count { get { return 0; } }
        public IEnumerator<object> GetEnumerator() { return new List<object>().GetEnumerator(); }
        IEnumerator IEnumerable.GetEnumerator() { return new List<object>().GetEnumerator(); }
    }

    public sealed class EffectTechnique
    {
        private readonly EffectPassCollection passes;
        private readonly string name;
        internal EffectTechnique(Effect effect, string name)
        {
            this.name = name;
            List<EffectPass> l = new List<EffectPass>();
            l.Add(new EffectPass(effect, "P0"));
            passes = new EffectPassCollection(l);
        }
        public string Name { get { return name; } }
        public EffectPassCollection Passes { get { return passes; } }
        public EffectAnnotationCollection Annotations { get { return EffectAnnotationCollection.Empty; } }
    }

    public sealed class EffectTechniqueCollection : IEnumerable<EffectTechnique>
    {
        private readonly List<EffectTechnique> techniques = new List<EffectTechnique>();
        internal EffectTechniqueCollection(EffectTechnique technique) { techniques.Add(technique); }
        public int Count { get { return techniques.Count; } }
        public EffectTechnique this[int index] { get { return techniques[index]; } }
        /// <summary>A translated effect has one technique: every name finds it.</summary>
        public EffectTechnique this[string name] { get { return techniques[0]; } }
        public IEnumerator<EffectTechnique> GetEnumerator() { return techniques.GetEnumerator(); }
        IEnumerator IEnumerable.GetEnumerator() { return techniques.GetEnumerator(); }
    }

    /// <summary>A translated pixel shader. Without a translated program for the current
    /// backend (program == 0) sprites drawn with the effect use the default sprite shader.</summary>
    public class Effect : GraphicsResource
    {
        internal IntPtr program;
        private readonly EffectParameterCollection parameters;
        private EffectTechnique technique;
        private readonly EffectTechniqueCollection techniques;

        // parameter name + element -> native constant handles of the translated program
        private readonly Dictionary<string, List<int>> constants = new Dictionary<string, List<int>>();

        internal Effect(IntPtr program, string name)
        {
            this.program = program;
            Name = name;
            parameters = new EffectParameterCollection(this);
            technique = new EffectTechnique(this, name);
            techniques = new EffectTechniqueCollection(technique);
        }

        /// <summary>A copy of another effect (Effect.Clone): the same program and parameter map,
        /// new parameter objects.</summary>
        protected Effect(Effect cloneSource) : this(cloneSource.program, cloneSource.Name)
        {
            foreach (KeyValuePair<string, List<int>> kv in cloneSource.constants) constants.Add(kv.Key, kv.Value);
        }

        public virtual Effect Clone() { return new Effect(this); }

        /// <summary>Called by EffectPass.Apply before the pass is made current: built-in effects
        /// hand their state to the device here.</summary>
        protected internal virtual void OnApply() { }

        internal List<int> ConstantsOf(string parameter, int element)
        {
            List<int> l;
            return constants.TryGetValue(parameter + "#" + element.ToString(), out l) ? l : null;
        }

        /// <summary>Reads a tools/build_effects.py ".params" description: "map &lt;param&gt; &lt;element&gt;
        /// &lt;constant&gt;" lines bind effect parameters to program constants, "default &lt;constant&gt; x y z w"
        /// lines give the effect file's initial values.</summary>
        internal void ApplyParameterMap(string text)
        {
            if (program == IntPtr.Zero) return;
            string[] lines = text.Split(new char[] { '\n' });
            for (int i = 0; i < lines.Length; i++)
            {
                string line = lines[i].Trim();
                if (line.Length == 0 || line[0] == '#') continue;
                string[] t = line.Split(new char[] { ' ' });
                if (t[0] == "map" && t.Length >= 4)
                {
                    int handle = Native.ProgramFindParam(program, t[3]);
                    if (handle < 0) continue;
                    string key = t[1] + "#" + t[2];
                    List<int> l;
                    if (!constants.TryGetValue(key, out l)) { l = new List<int>(); constants.Add(key, l); }
                    l.Add(handle);
                }
                else if (t[0] == "default" && t.Length >= 6)
                {
                    int handle = Native.ProgramFindParam(program, t[1]);
                    if (handle < 0) continue;
                    Native.ProgramSetVector(program, handle, float.Parse(t[2]), float.Parse(t[3]), float.Parse(t[4]), float.Parse(t[5]));
                }
            }
        }

        public EffectParameterCollection Parameters { get { return parameters; } }
        public EffectTechniqueCollection Techniques { get { return techniques; } }
        public EffectTechnique CurrentTechnique { get { return technique; } set { if (value != null) technique = value; } }
    }

    internal static class NativeGraphics3D
    {
        [Cil2C.Runtime.RuntimeImport("xna_program_find_sampler")]
        internal static extern int ProgramFindSampler(IntPtr program, string name);
        [Cil2C.Runtime.RuntimeImport("xna_draw3d")]
        internal static extern void Draw3D(float[] effect, IntPtr texture, int primitive, int primitiveCount,
            Array vertices, int vertexByteOffset, int stride, int[] layout,
            Array indices, int indexSize, int startIndex, int startVertex, int[] state);
        [Cil2C.Runtime.RuntimeImport("xna_tex_create_color")]
        internal static extern IntPtr CreateColorTexture(int width, int height, uint[] packed, out int err);
        [Cil2C.Runtime.RuntimeImport("xna_tex_read_color")]
        internal static extern int ReadColorTexture(IntPtr tex, uint[] packed);
    }
}
