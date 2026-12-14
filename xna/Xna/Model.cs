// Microsoft.Xna.Framework.Graphics: Model and its bones, meshes and mesh parts, with XNA's
// read-only collections and their struct enumerators. ModelMesh.Draw draws every part with
// its effect through GraphicsDevice.DrawIndexedPrimitives. (Loading models from content
// needs a model reader in the ContentManager; models built in code work.)
using System;
using System.Collections.Generic;
using System.Collections.ObjectModel;

namespace Microsoft.Xna.Framework.Graphics
{
    public sealed class ModelBone
    {
        private readonly string name;
        private readonly int index;
        internal ModelBone parent;
        internal readonly List<ModelBone> children = new List<ModelBone>();
        private Matrix transform;

        public ModelBone(string name, Matrix transform, int index)
        {
            this.name = name; this.transform = transform; this.index = index;
        }
        public string Name { get { return name; } }
        public int Index { get { return index; } }
        public ModelBone Parent { get { return parent; } }
        public ModelBoneCollection Children { get { return new ModelBoneCollection(children); } }
        public Matrix Transform { get { return transform; } set { transform = value; } }
        internal void AddChild(ModelBone child) { child.parent = this; children.Add(child); }
    }

    public sealed class ModelBoneCollection : ReadOnlyCollection<ModelBone>
    {
        internal ModelBoneCollection(IList<ModelBone> list) : base(list) { }
        public ModelBone this[string boneName]
        {
            get
            {
                ModelBone b;
                if (!TryGetValue(boneName, out b)) throw new KeyNotFoundException();
                return b;
            }
        }
        public bool TryGetValue(string boneName, out ModelBone value)
        {
            for (int i = 0; i < Count; i++)
                if (this[i].Name == boneName) { value = this[i]; return true; }
            value = null;
            return false;
        }
        public new Enumerator GetEnumerator() { return new Enumerator(this); }

        public struct Enumerator : IEnumerator<ModelBone>
        {
            private readonly ModelBoneCollection c;
            private int position;
            internal Enumerator(ModelBoneCollection c) { this.c = c; position = -1; }
            public ModelBone Current { get { return c[position]; } }
            object System.Collections.IEnumerator.Current { get { return c[position]; } }
            public bool MoveNext() { position++; return position < c.Count; }
            void System.Collections.IEnumerator.Reset() { position = -1; }
            public void Dispose() { }
        }
    }

    public sealed class ModelMeshPart
    {
        internal ModelMesh parent;
        private Effect effect;

        public ModelMeshPart() { }
        public VertexBuffer VertexBuffer { get; set; }
        public IndexBuffer IndexBuffer { get; set; }
        public int VertexOffset { get; set; }
        public int NumVertices { get; set; }
        public int StartIndex { get; set; }
        public int PrimitiveCount { get; set; }
        public object Tag { get; set; }
        public Effect Effect
        {
            get { return effect; }
            set
            {
                if (value == effect) return;
                effect = value;
                if (parent != null) parent.RebuildEffects();
            }
        }
    }

    public sealed class ModelMeshPartCollection : ReadOnlyCollection<ModelMeshPart>
    {
        internal ModelMeshPartCollection(IList<ModelMeshPart> list) : base(list) { }
        public new Enumerator GetEnumerator() { return new Enumerator(this); }

        public struct Enumerator : IEnumerator<ModelMeshPart>
        {
            private readonly ModelMeshPartCollection c;
            private int position;
            internal Enumerator(ModelMeshPartCollection c) { this.c = c; position = -1; }
            public ModelMeshPart Current { get { return c[position]; } }
            object System.Collections.IEnumerator.Current { get { return c[position]; } }
            public bool MoveNext() { position++; return position < c.Count; }
            void System.Collections.IEnumerator.Reset() { position = -1; }
            public void Dispose() { }
        }
    }

    public sealed class ModelEffectCollection : ReadOnlyCollection<Effect>
    {
        internal readonly List<Effect> effects;
        internal ModelEffectCollection(List<Effect> list) : base(list) { effects = list; }
        public new Enumerator GetEnumerator() { return new Enumerator(this); }

        public struct Enumerator : IEnumerator<Effect>
        {
            private readonly ModelEffectCollection c;
            private int position;
            internal Enumerator(ModelEffectCollection c) { this.c = c; position = -1; }
            public Effect Current { get { return c[position]; } }
            object System.Collections.IEnumerator.Current { get { return c[position]; } }
            public bool MoveNext() { position++; return position < c.Count; }
            void System.Collections.IEnumerator.Reset() { position = -1; }
            public void Dispose() { }
        }
    }

    public sealed class ModelMesh
    {
        private readonly string name;
        private readonly ModelBone parentBone;
        private readonly BoundingSphere boundingSphere;
        private readonly ModelMeshPartCollection parts;
        private readonly ModelEffectCollection effects = new ModelEffectCollection(new List<Effect>());

        public ModelMesh(string name, ModelBone parentBone, BoundingSphere boundingSphere, ModelMeshPart[] meshParts)
        {
            this.name = name;
            this.parentBone = parentBone;
            this.boundingSphere = boundingSphere;
            List<ModelMeshPart> l = new List<ModelMeshPart>();
            if (meshParts != null) for (int i = 0; i < meshParts.Length; i++) { meshParts[i].parent = this; l.Add(meshParts[i]); }
            parts = new ModelMeshPartCollection(l);
            RebuildEffects();
        }

        public string Name { get { return name; } }
        public ModelBone ParentBone { get { return parentBone; } }
        public BoundingSphere BoundingSphere { get { return boundingSphere; } }
        public ModelMeshPartCollection MeshParts { get { return parts; } }
        public ModelEffectCollection Effects { get { return effects; } }
        public object Tag { get; set; }

        /// <summary>The distinct effects of the parts, in part order.</summary>
        internal void RebuildEffects()
        {
            effects.effects.Clear();
            for (int i = 0; i < parts.Count; i++)
            {
                Effect e = parts[i].Effect;
                if (e != null && !effects.effects.Contains(e)) effects.effects.Add(e);
            }
        }

        public void Draw()
        {
            GraphicsDevice device = GraphicsDevice.Instance;
            if (device == null) return;
            for (int i = 0; i < parts.Count; i++)
            {
                ModelMeshPart part = parts[i];
                Effect effect = part.Effect;
                if (effect == null || part.PrimitiveCount <= 0) continue;
                device.SetVertexBuffer(part.VertexBuffer);
                device.Indices = part.IndexBuffer;
                EffectPassCollection passes = effect.CurrentTechnique.Passes;
                for (int p = 0; p < passes.Count; p++)
                {
                    passes[p].Apply();
                    device.DrawIndexedPrimitives(PrimitiveType.TriangleList, part.VertexOffset, 0, part.NumVertices, part.StartIndex, part.PrimitiveCount);
                }
            }
        }
    }

    public sealed class ModelMeshCollection : ReadOnlyCollection<ModelMesh>
    {
        internal ModelMeshCollection(IList<ModelMesh> list) : base(list) { }
        public ModelMesh this[string meshName]
        {
            get
            {
                ModelMesh m;
                if (!TryGetValue(meshName, out m)) throw new KeyNotFoundException();
                return m;
            }
        }
        public bool TryGetValue(string meshName, out ModelMesh value)
        {
            for (int i = 0; i < Count; i++)
                if (this[i].Name == meshName) { value = this[i]; return true; }
            value = null;
            return false;
        }
        public new Enumerator GetEnumerator() { return new Enumerator(this); }

        public struct Enumerator : IEnumerator<ModelMesh>
        {
            private readonly ModelMeshCollection c;
            private int position;
            internal Enumerator(ModelMeshCollection c) { this.c = c; position = -1; }
            public ModelMesh Current { get { return c[position]; } }
            object System.Collections.IEnumerator.Current { get { return c[position]; } }
            public bool MoveNext() { position++; return position < c.Count; }
            void System.Collections.IEnumerator.Reset() { position = -1; }
            public void Dispose() { }
        }
    }

    public sealed class Model
    {
        private readonly ModelBoneCollection bones;
        private readonly ModelMeshCollection meshes;
        private readonly ModelBone root;

        public Model(GraphicsDevice graphicsDevice, List<ModelBone> bones, List<ModelMesh> meshes)
        {
            this.bones = new ModelBoneCollection(bones ?? new List<ModelBone>());
            this.meshes = new ModelMeshCollection(meshes ?? new List<ModelMesh>());
            root = this.bones.Count > 0 ? this.bones[0] : null;
        }

        public ModelBoneCollection Bones { get { return bones; } }
        public ModelMeshCollection Meshes { get { return meshes; } }
        public ModelBone Root { get { return root; } }
        public object Tag { get; set; }

        public void CopyAbsoluteBoneTransformsTo(Matrix[] destinationBoneTransforms)
        {
            if (destinationBoneTransforms == null) throw new ArgumentNullException("destinationBoneTransforms");
            if (destinationBoneTransforms.Length < bones.Count) throw new ArgumentOutOfRangeException("destinationBoneTransforms");
            // bones are stored parents first
            for (int i = 0; i < bones.Count; i++)
            {
                ModelBone b = bones[i];
                destinationBoneTransforms[i] = b.Parent == null ? b.Transform : b.Transform * destinationBoneTransforms[b.Parent.Index];
            }
        }
        public void CopyBoneTransformsFrom(Matrix[] sourceBoneTransforms)
        {
            if (sourceBoneTransforms == null) throw new ArgumentNullException("sourceBoneTransforms");
            if (sourceBoneTransforms.Length < bones.Count) throw new ArgumentOutOfRangeException("sourceBoneTransforms");
            for (int i = 0; i < bones.Count; i++) bones[i].Transform = sourceBoneTransforms[i];
        }
        public void CopyBoneTransformsTo(Matrix[] destinationBoneTransforms)
        {
            if (destinationBoneTransforms == null) throw new ArgumentNullException("destinationBoneTransforms");
            if (destinationBoneTransforms.Length < bones.Count) throw new ArgumentOutOfRangeException("destinationBoneTransforms");
            for (int i = 0; i < bones.Count; i++) destinationBoneTransforms[i] = bones[i].Transform;
        }

        public void Draw(Matrix world, Matrix view, Matrix projection)
        {
            Matrix[] abs = new Matrix[bones.Count];
            CopyAbsoluteBoneTransformsTo(abs);
            for (int m = 0; m < meshes.Count; m++)
            {
                ModelMesh mesh = meshes[m];
                Matrix w = mesh.ParentBone != null ? abs[mesh.ParentBone.Index] * world : world;
                for (int e = 0; e < mesh.Effects.Count; e++)
                {
                    IEffectMatrices em = mesh.Effects[e] as IEffectMatrices;
                    if (em == null) throw new InvalidOperationException("Model.Draw needs effects that implement IEffectMatrices.");
                    em.World = w; em.View = view; em.Projection = projection;
                }
                mesh.Draw();
            }
        }
    }
}
