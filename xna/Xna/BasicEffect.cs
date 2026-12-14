// Microsoft.Xna.Framework.Graphics: the built-in effects that draw 3D (BasicEffect,
// SkinnedEffect), DirectionalLight and the IEffect* interfaces. Their state is packed into
// one float[] that GraphicsDevice.Draw*Primitives hands to cmgfx_draw3d (xna_graphics3d.c).
// The PC backend draws through the fixed-function pipeline; the RSX backend does not draw 3D
// yet (docs/RSX-BACKEND.md). SkinnedEffect draws the mesh in its bind pose.
using System;

namespace Microsoft.Xna.Framework.Graphics
{
    public interface IEffectMatrices
    {
        Matrix Projection { get; set; }
        Matrix View { get; set; }
        Matrix World { get; set; }
    }

    public interface IEffectLights
    {
        Vector3 AmbientLightColor { get; set; }
        DirectionalLight DirectionalLight0 { get; }
        DirectionalLight DirectionalLight1 { get; }
        DirectionalLight DirectionalLight2 { get; }
        bool LightingEnabled { get; set; }
        void EnableDefaultLighting();
    }

    public interface IEffectFog
    {
        Vector3 FogColor { get; set; }
        bool FogEnabled { get; set; }
        float FogEnd { get; set; }
        float FogStart { get; set; }
    }

    public sealed class DirectionalLight
    {
        private Vector3 direction, diffuse, specular;
        private bool enabled;

        public DirectionalLight(EffectParameter directionParameter, EffectParameter diffuseColorParameter,
                                EffectParameter specularColorParameter, DirectionalLight cloneSource)
        {
            if (cloneSource != null)
            {
                direction = cloneSource.direction; diffuse = cloneSource.diffuse; specular = cloneSource.specular;
                enabled = cloneSource.enabled;
            }
            else
            {
                direction = new Vector3(0f, -1f, 0f);
                diffuse = Vector3.One;
                specular = Vector3.Zero;
            }
        }
        internal DirectionalLight() : this(null, null, null, null) { }

        public Vector3 Direction { get { return direction; } set { direction = value; } }
        public Vector3 DiffuseColor { get { return diffuse; } set { diffuse = value; } }
        public Vector3 SpecularColor { get { return specular; } set { specular = value; } }
        public bool Enabled { get { return enabled; } set { enabled = value; } }

        internal void Pack(float[] f, int at)
        {
            f[at] = enabled ? 1f : 0f;
            f[at + 1] = direction.X; f[at + 2] = direction.Y; f[at + 3] = direction.Z;
            f[at + 4] = diffuse.X; f[at + 5] = diffuse.Y; f[at + 6] = diffuse.Z;
            f[at + 7] = specular.X; f[at + 8] = specular.Y; f[at + 9] = specular.Z;
        }
    }

    /// <summary>The state shared by the built-in 3D effects.</summary>
    public abstract class Effect3D : Effect, IEffectMatrices, IEffectLights, IEffectFog
    {
        internal const int PackedSize = 94;
        internal Matrix world = Matrix.Identity, view = Matrix.Identity, projection = Matrix.Identity;
        internal Vector3 diffuse = Vector3.One, emissive = Vector3.Zero, specular = Vector3.One, ambient = Vector3.Zero;
        internal Vector3 fogColor = Vector3.Zero;
        internal float specularPower = 16f, alpha = 1f, fogStart, fogEnd = 1f;
        internal bool lighting, fog, perPixel;
        internal DirectionalLight light0, light1, light2;
        internal Texture2D texture;
        internal readonly float[] packed = new float[PackedSize];

        internal Effect3D(GraphicsDevice device, string name) : base(IntPtr.Zero, name)
        {
            if (device == null) throw new ArgumentNullException("graphicsDevice");
            light0 = new DirectionalLight(); light1 = new DirectionalLight(); light2 = new DirectionalLight();
            light0.Enabled = true;
        }
        internal Effect3D(Effect3D cloneSource) : base(cloneSource)
        {
            world = cloneSource.world; view = cloneSource.view; projection = cloneSource.projection;
            diffuse = cloneSource.diffuse; emissive = cloneSource.emissive; specular = cloneSource.specular;
            ambient = cloneSource.ambient; fogColor = cloneSource.fogColor; specularPower = cloneSource.specularPower;
            alpha = cloneSource.alpha; fogStart = cloneSource.fogStart; fogEnd = cloneSource.fogEnd;
            lighting = cloneSource.lighting; fog = cloneSource.fog; perPixel = cloneSource.perPixel;
            texture = cloneSource.texture;
            light0 = new DirectionalLight(null, null, null, cloneSource.light0);
            light1 = new DirectionalLight(null, null, null, cloneSource.light1);
            light2 = new DirectionalLight(null, null, null, cloneSource.light2);
        }

        public Matrix World { get { return world; } set { world = value; } }
        public Matrix View { get { return view; } set { view = value; } }
        public Matrix Projection { get { return projection; } set { projection = value; } }
        public Vector3 DiffuseColor { get { return diffuse; } set { diffuse = value; } }
        public Vector3 EmissiveColor { get { return emissive; } set { emissive = value; } }
        public Vector3 SpecularColor { get { return specular; } set { specular = value; } }
        public float SpecularPower { get { return specularPower; } set { specularPower = value; } }
        public float Alpha { get { return alpha; } set { alpha = value; } }
        public Vector3 AmbientLightColor { get { return ambient; } set { ambient = value; } }
        public bool PreferPerPixelLighting { get { return perPixel; } set { perPixel = value; } }
        public DirectionalLight DirectionalLight0 { get { return light0; } }
        public DirectionalLight DirectionalLight1 { get { return light1; } }
        public DirectionalLight DirectionalLight2 { get { return light2; } }
        public bool FogEnabled { get { return fog; } set { fog = value; } }
        public float FogStart { get { return fogStart; } set { fogStart = value; } }
        public float FogEnd { get { return fogEnd; } set { fogEnd = value; } }
        public Vector3 FogColor { get { return fogColor; } set { fogColor = value; } }
        public Texture2D Texture { get { return texture; } set { texture = value; } }
        public virtual bool LightingEnabled { get { return lighting; } set { lighting = value; } }

        /// <summary>XNA's standard three-light rig (the values of BasicEffect.EnableDefaultLighting).</summary>
        public void EnableDefaultLighting()
        {
            LightingEnabled = true;
            ambient = new Vector3(0.05333332f, 0.09882354f, 0.1819608f);
            light0.Direction = new Vector3(-0.5265408f, -0.5735765f, -0.6275069f);
            light0.DiffuseColor = new Vector3(1f, 0.9607844f, 0.8078432f);
            light0.SpecularColor = new Vector3(1f, 0.9607844f, 0.8078432f);
            light0.Enabled = true;
            light1.Direction = new Vector3(0.7198464f, 0.3420201f, 0.6040227f);
            light1.DiffuseColor = new Vector3(0.9647059f, 0.7607844f, 0.4078432f);
            light1.SpecularColor = Vector3.Zero;
            light1.Enabled = true;
            light2.Direction = new Vector3(0.4545195f, -0.7660444f, 0.4545195f);
            light2.DiffuseColor = new Vector3(0.3231373f, 0.3607844f, 0.3937255f);
            light2.SpecularColor = new Vector3(0.3231373f, 0.3607844f, 0.3937255f);
            light2.Enabled = true;
        }

        internal abstract bool UsesVertexColor { get; }
        internal abstract bool UsesTexture { get; }

        static void PackMatrix(float[] f, int at, Matrix m)
        {
            f[at] = m.M11; f[at + 1] = m.M12; f[at + 2] = m.M13; f[at + 3] = m.M14;
            f[at + 4] = m.M21; f[at + 5] = m.M22; f[at + 6] = m.M23; f[at + 7] = m.M24;
            f[at + 8] = m.M31; f[at + 9] = m.M32; f[at + 10] = m.M33; f[at + 11] = m.M34;
            f[at + 12] = m.M41; f[at + 13] = m.M42; f[at + 14] = m.M43; f[at + 15] = m.M44;
        }
        static void Pack3(float[] f, int at, Vector3 v) { f[at] = v.X; f[at + 1] = v.Y; f[at + 2] = v.Z; }

        /// <summary>The packed state for xna_draw3d (layout in xna/native/xna_graphics3d.h).</summary>
        internal float[] Pack()
        {
            float[] f = packed;
            PackMatrix(f, 0, world);
            PackMatrix(f, 16, view);
            PackMatrix(f, 32, projection);
            Pack3(f, 48, diffuse);
            Pack3(f, 51, emissive);
            Pack3(f, 54, specular);
            Pack3(f, 57, ambient);
            f[60] = specularPower;
            f[61] = alpha;
            f[62] = lighting ? 1f : 0f;
            f[63] = UsesVertexColor ? 1f : 0f;
            light0.Pack(f, 64);
            light1.Pack(f, 74);
            light2.Pack(f, 84);
            return f;
        }
        internal IntPtr TextureHandle { get { return UsesTexture && texture != null ? texture.handle : IntPtr.Zero; } }
    }

    public class BasicEffect : Effect3D
    {
        private bool vertexColor, textureEnabled;

        public BasicEffect(GraphicsDevice device) : base(device, "BasicEffect") { }
        protected BasicEffect(BasicEffect cloneSource) : base(cloneSource)
        {
            vertexColor = cloneSource.vertexColor;
            textureEnabled = cloneSource.textureEnabled;
        }
        public override Effect Clone() { return new BasicEffect(this); }

        public bool VertexColorEnabled { get { return vertexColor; } set { vertexColor = value; } }
        public bool TextureEnabled { get { return textureEnabled; } set { textureEnabled = value; } }
        internal override bool UsesVertexColor { get { return vertexColor; } }
        internal override bool UsesTexture { get { return textureEnabled; } }
    }

    public class SkinnedEffect : Effect3D
    {
        public const int MaxBones = 72;
        private readonly Matrix[] bones = new Matrix[MaxBones];
        private int weightsPerVertex = 4;

        public SkinnedEffect(GraphicsDevice device) : base(device, "SkinnedEffect")
        {
            lighting = true;
            for (int i = 0; i < MaxBones; i++) bones[i] = Matrix.Identity;
            EnableDefaultLighting();
        }
        protected SkinnedEffect(SkinnedEffect cloneSource) : base(cloneSource)
        {
            Array.Copy(cloneSource.bones, bones, MaxBones);
            weightsPerVertex = cloneSource.weightsPerVertex;
        }
        public override Effect Clone() { return new SkinnedEffect(this); }

        /// <summary>SkinnedEffect always lights its vertices.</summary>
        public override bool LightingEnabled { get { return true; } set { } }
        public int WeightsPerVertex
        {
            get { return weightsPerVertex; }
            set
            {
                if (value != 1 && value != 2 && value != 4) throw new ArgumentOutOfRangeException("value");
                weightsPerVertex = value;
            }
        }
        public void SetBoneTransforms(Matrix[] boneTransforms)
        {
            if (boneTransforms == null || boneTransforms.Length > MaxBones) throw new ArgumentException("boneTransforms");
            for (int i = 0; i < boneTransforms.Length; i++) bones[i] = boneTransforms[i];
        }
        public Matrix[] GetBoneTransforms(int count)
        {
            if (count <= 0 || count > MaxBones) throw new ArgumentOutOfRangeException("count");
            Matrix[] r = new Matrix[count];
            for (int i = 0; i < count; i++) r[i] = bones[i];
            return r;
        }
        internal override bool UsesVertexColor { get { return false; } }
        internal override bool UsesTexture { get { return true; } }
    }
}
