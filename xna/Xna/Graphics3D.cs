// Microsoft.Xna.Framework.Graphics: vertex and index buffers, vertex declarations and the
// standard vertex types, and the GraphicsDevice draw calls. Buffers keep their data in a
// managed array (the vertex structs as they are); a draw hands that array, the declaration's
// attribute offsets and the current effect's packed state to cmgfx_draw3d
// (xna/native/xna_graphics3d.c). Only the built-in effects (BasicEffect, SkinnedEffect) draw
// 3D; a draw with another effect current is skipped.
using System;

namespace Microsoft.Xna.Framework.Graphics
{
    public enum PrimitiveType { TriangleList = 0, TriangleStrip = 1, LineList = 2, LineStrip = 3 }
    public enum BufferUsage { None = 0, WriteOnly = 1 }
    public enum IndexElementSize { SixteenBits = 0, ThirtyTwoBits = 1 }
    [Flags] public enum SetDataOptions { None = 0, Discard = 1, NoOverwrite = 2 }
    public enum VertexElementFormat
    {
        Single = 0, Vector2 = 1, Vector3 = 2, Vector4 = 3, Color = 4, Byte4 = 5, Short2 = 6, Short4 = 7,
        NormalizedShort2 = 8, NormalizedShort4 = 9, HalfVector2 = 10, HalfVector4 = 11
    }
    public enum VertexElementUsage
    {
        Position = 0, Color = 1, TextureCoordinate = 2, Normal = 3, Binormal = 4, Tangent = 5, BlendIndices = 6,
        BlendWeight = 7, Depth = 8, Fog = 9, PointSize = 10, Sample = 11, TessellateFactor = 12
    }

    public struct VertexElement
    {
        private int offset, usageIndex;
        private VertexElementFormat format;
        private VertexElementUsage usage;

        public VertexElement(int offset, VertexElementFormat elementFormat, VertexElementUsage elementUsage, int usageIndex)
        {
            this.offset = offset; format = elementFormat; usage = elementUsage; this.usageIndex = usageIndex;
        }
        public int Offset { get { return offset; } set { offset = value; } }
        public VertexElementFormat VertexElementFormat { get { return format; } set { format = value; } }
        public VertexElementUsage VertexElementUsage { get { return usage; } set { usage = value; } }
        public int UsageIndex { get { return usageIndex; } set { usageIndex = value; } }

        internal static int SizeOf(VertexElementFormat f)
        {
            switch (f)
            {
                case VertexElementFormat.Single: case VertexElementFormat.Color: case VertexElementFormat.Byte4:
                case VertexElementFormat.Short2: case VertexElementFormat.NormalizedShort2: case VertexElementFormat.HalfVector2:
                    return 4;
                case VertexElementFormat.Vector2: case VertexElementFormat.Short4: case VertexElementFormat.NormalizedShort4:
                case VertexElementFormat.HalfVector4:
                    return 8;
                case VertexElementFormat.Vector3: return 12;
                default: return 16;
            }
        }

        public override int GetHashCode() { return offset ^ ((int)format << 8) ^ ((int)usage << 16) ^ (usageIndex << 24); }
        public override bool Equals(object obj) { return obj is VertexElement && this == (VertexElement)obj; }
        public static bool operator ==(VertexElement a, VertexElement b)
        {
            return a.offset == b.offset && a.format == b.format && a.usage == b.usage && a.usageIndex == b.usageIndex;
        }
        public static bool operator !=(VertexElement a, VertexElement b) { return !(a == b); }
        public override string ToString()
        {
            return "{Offset:" + offset.ToString() + " Format:" + format.ToString() + " Usage:" + usage.ToString() + " UsageIndex:" + usageIndex.ToString() + "}";
        }
    }

    public class VertexDeclaration : GraphicsResource
    {
        private readonly VertexElement[] elements;
        private readonly int stride;
        // attribute offsets for cmgfx_draw3d: position offset, position size, normal, colour, texture coordinate
        internal readonly int[] layout = new int[5];

        public VertexDeclaration(params VertexElement[] elements) : this(StrideOf(elements), elements) { }
        public VertexDeclaration(int vertexStride, params VertexElement[] elements)
        {
            if (elements == null || elements.Length == 0) throw new ArgumentNullException("elements", "Elements cannot be empty.");
            this.elements = (VertexElement[])elements.Clone();
            stride = vertexStride;
            layout[0] = -1; layout[1] = 3; layout[2] = -1; layout[3] = -1; layout[4] = -1;
            for (int i = 0; i < elements.Length; i++)
            {
                VertexElement e = elements[i];
                if (e.UsageIndex != 0) continue;
                switch (e.VertexElementUsage)
                {
                    case VertexElementUsage.Position:
                        layout[0] = e.Offset;
                        layout[1] = e.VertexElementFormat == VertexElementFormat.Vector2 ? 2 : e.VertexElementFormat == VertexElementFormat.Vector4 ? 4 : 3;
                        break;
                    case VertexElementUsage.Normal:
                        if (e.VertexElementFormat == VertexElementFormat.Vector3) layout[2] = e.Offset;
                        break;
                    case VertexElementUsage.Color:
                        if (e.VertexElementFormat == VertexElementFormat.Color) layout[3] = e.Offset;
                        break;
                    case VertexElementUsage.TextureCoordinate:
                        if (e.VertexElementFormat == VertexElementFormat.Vector2) layout[4] = e.Offset;
                        break;
                }
            }
        }

        static int StrideOf(VertexElement[] elements)
        {
            if (elements == null) return 0;
            int s = 0;
            for (int i = 0; i < elements.Length; i++)
            {
                int end = elements[i].Offset + VertexElement.SizeOf(elements[i].VertexElementFormat);
                if (end > s) s = end;
            }
            return s;
        }

        public int VertexStride { get { return stride; } }
        public VertexElement[] GetVertexElements() { return (VertexElement[])elements.Clone(); }
    }

    public interface IVertexType
    {
        VertexDeclaration VertexDeclaration { get; }
    }

    public struct VertexPositionColor : IVertexType
    {
        public Vector3 Position;
        public Color Color;
        public static readonly VertexDeclaration VertexDeclaration = new VertexDeclaration(
            new VertexElement(0, VertexElementFormat.Vector3, VertexElementUsage.Position, 0),
            new VertexElement(12, VertexElementFormat.Color, VertexElementUsage.Color, 0));
        public VertexPositionColor(Vector3 position, Color color) { Position = position; Color = color; }
        VertexDeclaration IVertexType.VertexDeclaration { get { return VertexDeclaration; } }
        public override string ToString() { return "{{Position:" + Position.ToString() + " Color:" + Color.ToString() + "}}"; }
    }

    public struct VertexPositionTexture : IVertexType
    {
        public Vector3 Position;
        public Vector2 TextureCoordinate;
        public static readonly VertexDeclaration VertexDeclaration = new VertexDeclaration(
            new VertexElement(0, VertexElementFormat.Vector3, VertexElementUsage.Position, 0),
            new VertexElement(12, VertexElementFormat.Vector2, VertexElementUsage.TextureCoordinate, 0));
        public VertexPositionTexture(Vector3 position, Vector2 textureCoordinate) { Position = position; TextureCoordinate = textureCoordinate; }
        VertexDeclaration IVertexType.VertexDeclaration { get { return VertexDeclaration; } }
    }

    public struct VertexPositionColorTexture : IVertexType
    {
        public Vector3 Position;
        public Color Color;
        public Vector2 TextureCoordinate;
        public static readonly VertexDeclaration VertexDeclaration = new VertexDeclaration(
            new VertexElement(0, VertexElementFormat.Vector3, VertexElementUsage.Position, 0),
            new VertexElement(12, VertexElementFormat.Color, VertexElementUsage.Color, 0),
            new VertexElement(16, VertexElementFormat.Vector2, VertexElementUsage.TextureCoordinate, 0));
        public VertexPositionColorTexture(Vector3 position, Color color, Vector2 textureCoordinate)
        { Position = position; Color = color; TextureCoordinate = textureCoordinate; }
        VertexDeclaration IVertexType.VertexDeclaration { get { return VertexDeclaration; } }
    }

    public struct VertexPositionNormalTexture : IVertexType
    {
        public Vector3 Position;
        public Vector3 Normal;
        public Vector2 TextureCoordinate;
        public static readonly VertexDeclaration VertexDeclaration = new VertexDeclaration(
            new VertexElement(0, VertexElementFormat.Vector3, VertexElementUsage.Position, 0),
            new VertexElement(12, VertexElementFormat.Vector3, VertexElementUsage.Normal, 0),
            new VertexElement(24, VertexElementFormat.Vector2, VertexElementUsage.TextureCoordinate, 0));
        public VertexPositionNormalTexture(Vector3 position, Vector3 normal, Vector2 textureCoordinate)
        { Position = position; Normal = normal; TextureCoordinate = textureCoordinate; }
        VertexDeclaration IVertexType.VertexDeclaration { get { return VertexDeclaration; } }
    }

    /// <summary>The managed copy of a buffer's elements; SetData writes into it.</summary>
    internal static class BufferData
    {
        internal static Array Store<T>(Array store, int capacity, int offsetElements, T[] data, int startIndex, int elementCount)
        {
            if (data == null) throw new ArgumentNullException("data");
            if (startIndex < 0 || elementCount < 0 || startIndex + elementCount > data.Length) throw new ArgumentOutOfRangeException("elementCount");
            T[] s = store as T[];
            if (s == null)
            {
                s = new T[capacity > offsetElements + elementCount ? capacity : offsetElements + elementCount];
            }
            else if (s.Length < offsetElements + elementCount)
            {
                T[] n = new T[offsetElements + elementCount];
                for (int i = 0; i < s.Length; i++) n[i] = s[i];
                s = n;
            }
            for (int i = 0; i < elementCount; i++) s[offsetElements + i] = data[startIndex + i];
            return s;
        }
        internal static void Load<T>(Array store, int offsetElements, T[] data, int startIndex, int elementCount)
        {
            if (data == null) throw new ArgumentNullException("data");
            T[] s = store as T[];
            for (int i = 0; i < elementCount; i++)
                data[startIndex + i] = s != null && offsetElements + i < s.Length ? s[offsetElements + i] : default(T);
        }
    }

    public class VertexBuffer : GraphicsResource
    {
        private VertexDeclaration declaration;
        private readonly int vertexCount;
        private readonly BufferUsage usage;
        internal Array data;

        public VertexBuffer(GraphicsDevice graphicsDevice, VertexDeclaration vertexDeclaration, int vertexCount, BufferUsage usage)
        {
            if (graphicsDevice == null) throw new ArgumentNullException("graphicsDevice", "The GraphicsDevice must not be null when creating new resources.");
            declaration = vertexDeclaration;
            this.vertexCount = vertexCount;
            this.usage = usage;
        }
        /// <summary>The declaration of a vertex type is taken from its IVertexType implementation when
        /// the first data is set (there is no reflection to create an instance here).</summary>
        public VertexBuffer(GraphicsDevice graphicsDevice, Type vertexType, int vertexCount, BufferUsage usage)
            : this(graphicsDevice, KnownDeclaration(vertexType), vertexCount, usage) { }

        internal static VertexDeclaration KnownDeclaration(Type t)
        {
            if (t == typeof(VertexPositionColor)) return VertexPositionColor.VertexDeclaration;
            if (t == typeof(VertexPositionTexture)) return VertexPositionTexture.VertexDeclaration;
            if (t == typeof(VertexPositionColorTexture)) return VertexPositionColorTexture.VertexDeclaration;
            if (t == typeof(VertexPositionNormalTexture)) return VertexPositionNormalTexture.VertexDeclaration;
            return null;
        }
        internal static VertexDeclaration DeclarationOf<T>(T[] data)
        {
            if (data != null && data.Length > 0)
            {
                IVertexType v = (object)data[0] as IVertexType;
                if (v != null) return v.VertexDeclaration;
            }
            return KnownDeclaration(typeof(T));
        }

        public VertexDeclaration VertexDeclaration { get { return declaration; } }
        public int VertexCount { get { return vertexCount; } }
        public BufferUsage BufferUsage { get { return usage; } }

        public void SetData<T>(T[] data) where T : struct { SetData(0, data, 0, data == null ? 0 : data.Length, 0); }
        public void SetData<T>(T[] data, int startIndex, int elementCount) where T : struct { SetData(0, data, startIndex, elementCount, 0); }
        public void SetData<T>(int offsetInBytes, T[] data, int startIndex, int elementCount, int vertexStride) where T : struct
        {
            if (declaration == null) declaration = DeclarationOf(data);
            int stride = vertexStride > 0 ? vertexStride : (declaration != null ? declaration.VertexStride : 1);
            this.data = BufferData.Store(this.data, vertexCount, stride > 0 ? offsetInBytes / stride : 0, data, startIndex, elementCount);
        }
        public void GetData<T>(T[] data) where T : struct { GetData(0, data, 0, data == null ? 0 : data.Length, 0); }
        public void GetData<T>(T[] data, int startIndex, int elementCount) where T : struct { GetData(0, data, startIndex, elementCount, 0); }
        public void GetData<T>(int offsetInBytes, T[] data, int startIndex, int elementCount, int vertexStride) where T : struct
        {
            int stride = vertexStride > 0 ? vertexStride : (declaration != null ? declaration.VertexStride : 1);
            BufferData.Load(this.data, stride > 0 ? offsetInBytes / stride : 0, data, startIndex, elementCount);
        }
    }

    public class DynamicVertexBuffer : VertexBuffer
    {
        public DynamicVertexBuffer(GraphicsDevice graphicsDevice, VertexDeclaration vertexDeclaration, int vertexCount, BufferUsage usage)
            : base(graphicsDevice, vertexDeclaration, vertexCount, usage) { }
        public DynamicVertexBuffer(GraphicsDevice graphicsDevice, Type vertexType, int vertexCount, BufferUsage usage)
            : base(graphicsDevice, vertexType, vertexCount, usage) { }
        public bool IsContentLost { get { return false; } }
        public event EventHandler<EventArgs> ContentLost;
        public void SetData<T>(T[] data, int startIndex, int elementCount, SetDataOptions options) where T : struct { SetData(0, data, startIndex, elementCount, 0); }
        public void SetData<T>(int offsetInBytes, T[] data, int startIndex, int elementCount, int vertexStride, SetDataOptions options) where T : struct
        { SetData(offsetInBytes, data, startIndex, elementCount, vertexStride); }
    }

    public class IndexBuffer : GraphicsResource
    {
        private readonly IndexElementSize size;
        private readonly int indexCount;
        private readonly BufferUsage usage;
        internal Array data;

        public IndexBuffer(GraphicsDevice graphicsDevice, IndexElementSize indexElementSize, int indexCount, BufferUsage usage)
        {
            if (graphicsDevice == null) throw new ArgumentNullException("graphicsDevice", "The GraphicsDevice must not be null when creating new resources.");
            size = indexElementSize;
            this.indexCount = indexCount;
            this.usage = usage;
        }
        public IndexBuffer(GraphicsDevice graphicsDevice, Type indexType, int indexCount, BufferUsage usage)
            : this(graphicsDevice, indexType == typeof(int) || indexType == typeof(uint) ? IndexElementSize.ThirtyTwoBits : IndexElementSize.SixteenBits, indexCount, usage) { }

        public IndexElementSize IndexElementSize { get { return size; } }
        public int IndexCount { get { return indexCount; } }
        public BufferUsage BufferUsage { get { return usage; } }
        internal int ElementBytes { get { return size == IndexElementSize.ThirtyTwoBits ? 4 : 2; } }

        public void SetData<T>(T[] data) where T : struct { SetData(0, data, 0, data == null ? 0 : data.Length); }
        public void SetData<T>(T[] data, int startIndex, int elementCount) where T : struct { SetData(0, data, startIndex, elementCount); }
        public void SetData<T>(int offsetInBytes, T[] data, int startIndex, int elementCount) where T : struct
        {
            this.data = BufferData.Store(this.data, indexCount, offsetInBytes / ElementBytes, data, startIndex, elementCount);
        }
        public void GetData<T>(T[] data) where T : struct { GetData(0, data, 0, data == null ? 0 : data.Length); }
        public void GetData<T>(T[] data, int startIndex, int elementCount) where T : struct { GetData(0, data, startIndex, elementCount); }
        public void GetData<T>(int offsetInBytes, T[] data, int startIndex, int elementCount) where T : struct
        {
            BufferData.Load(this.data, offsetInBytes / ElementBytes, data, startIndex, elementCount);
        }
    }

    public class DynamicIndexBuffer : IndexBuffer
    {
        public DynamicIndexBuffer(GraphicsDevice graphicsDevice, IndexElementSize indexElementSize, int indexCount, BufferUsage usage)
            : base(graphicsDevice, indexElementSize, indexCount, usage) { }
        public DynamicIndexBuffer(GraphicsDevice graphicsDevice, Type indexType, int indexCount, BufferUsage usage)
            : base(graphicsDevice, indexType, indexCount, usage) { }
        public bool IsContentLost { get { return false; } }
        public event EventHandler<EventArgs> ContentLost;
        public void SetData<T>(T[] data, int startIndex, int elementCount, SetDataOptions options) where T : struct { SetData(0, data, startIndex, elementCount); }
    }

    public struct VertexBufferBinding
    {
        private readonly VertexBuffer buffer;
        private readonly int offset, instanceFrequency;
        public VertexBufferBinding(VertexBuffer vertexBuffer) : this(vertexBuffer, 0, 0) { }
        public VertexBufferBinding(VertexBuffer vertexBuffer, int vertexOffset) : this(vertexBuffer, vertexOffset, 0) { }
        public VertexBufferBinding(VertexBuffer vertexBuffer, int vertexOffset, int instanceFrequency)
        { buffer = vertexBuffer; offset = vertexOffset; this.instanceFrequency = instanceFrequency; }
        public VertexBuffer VertexBuffer { get { return buffer; } }
        public int VertexOffset { get { return offset; } }
        public int InstanceFrequency { get { return instanceFrequency; } }
        public static implicit operator VertexBufferBinding(VertexBuffer buffer) { return new VertexBufferBinding(buffer); }
    }

    public partial class GraphicsDevice
    {
        internal Effect currentEffect;
        private VertexBuffer vertexBuffer;
        private int vertexOffset;
        private IndexBuffer indices;
        private readonly int[] drawState = new int[5];
        private static bool loggedNoEffect;

        public IndexBuffer Indices { get { return indices; } set { indices = value; } }
        public void SetVertexBuffer(VertexBuffer vertexBuffer) { SetVertexBuffer(vertexBuffer, 0); }
        public void SetVertexBuffer(VertexBuffer vertexBuffer, int vertexOffset)
        {
            this.vertexBuffer = vertexBuffer;
            this.vertexOffset = vertexOffset;
        }
        public void SetVertexBuffers(params VertexBufferBinding[] vertexBuffers)
        {
            if (vertexBuffers == null || vertexBuffers.Length == 0) SetVertexBuffer(null, 0);
            else SetVertexBuffer(vertexBuffers[0].VertexBuffer, vertexBuffers[0].VertexOffset);
        }
        public VertexBufferBinding[] GetVertexBuffers()
        {
            if (vertexBuffer == null) return new VertexBufferBinding[0];
            return new VertexBufferBinding[] { new VertexBufferBinding(vertexBuffer, vertexOffset) };
        }

        static int VertexCountOf(PrimitiveType type, int primitiveCount)
        {
            switch (type)
            {
                case PrimitiveType.TriangleList: return primitiveCount * 3;
                case PrimitiveType.TriangleStrip: return primitiveCount + 2;
                case PrimitiveType.LineList: return primitiveCount * 2;
                default: return primitiveCount + 1;
            }
        }

        void Draw(PrimitiveType type, int primitiveCount, Array vertices, int vertexByteOffset, VertexDeclaration decl,
                  Array indexData, int indexSize, int startIndex, int startVertex)
        {
            if (primitiveCount <= 0) return;
            if (vertices == null || decl == null) throw new InvalidOperationException("A vertex buffer with data must be set before drawing primitives.");
            Effect3D e = currentEffect as Effect3D;
            if (e == null)
            {
                if (!loggedNoEffect)
                {
                    loggedNoEffect = true;
                    Native.Log("xna: Draw*Primitives with no built-in effect applied (custom 3D effects are not drawn yet)");
                }
                return;
            }
            RasterizerState rs = RasterizerState ?? RasterizerState.CullCounterClockwise;
            DepthStencilState ds = DepthStencilState ?? DepthStencilState.Default;
            drawState[0] = (int)rs.CullMode;
            drawState[1] = rs.FillMode == FillMode.WireFrame ? 1 : 0;
            drawState[2] = ds.DepthBufferEnable ? 1 : 0;
            drawState[3] = ds.DepthBufferWriteEnable ? 1 : 0;
            drawState[4] = (int)ds.DepthBufferFunction;
            NativeGraphics3D.Draw3D(e.Pack(), e.TextureHandle, (int)type, primitiveCount, vertices, vertexByteOffset,
                decl.VertexStride, decl.layout, indexData, indexSize, startIndex, startVertex, drawState);
        }

        public void DrawPrimitives(PrimitiveType primitiveType, int startVertex, int primitiveCount)
        {
            VertexBuffer vb = vertexBuffer;
            if (vb == null) throw new InvalidOperationException("You must set a valid vertex buffer before calling DrawPrimitives.");
            VertexDeclaration d = vb.VertexDeclaration;
            Draw(primitiveType, primitiveCount, vb.data, d != null ? vertexOffset * d.VertexStride : 0, d, null, 0, 0, startVertex);
        }

        public void DrawIndexedPrimitives(PrimitiveType primitiveType, int baseVertex, int minVertexIndex, int numVertices, int startIndex, int primitiveCount)
        {
            VertexBuffer vb = vertexBuffer;
            if (vb == null) throw new InvalidOperationException("You must set a valid vertex buffer before calling DrawIndexedPrimitives.");
            if (indices == null) throw new InvalidOperationException("You must set a valid index buffer before calling DrawIndexedPrimitives.");
            VertexDeclaration d = vb.VertexDeclaration;
            Draw(primitiveType, primitiveCount, vb.data, d != null ? (vertexOffset + baseVertex) * d.VertexStride : 0, d,
                 indices.data, indices.ElementBytes, startIndex, 0);
        }

        public void DrawUserPrimitives<T>(PrimitiveType primitiveType, T[] vertexData, int vertexOffset, int primitiveCount) where T : struct, IVertexType
        {
            DrawUserPrimitives(primitiveType, vertexData, vertexOffset, primitiveCount, VertexBuffer.DeclarationOf(vertexData));
        }
        public void DrawUserPrimitives<T>(PrimitiveType primitiveType, T[] vertexData, int vertexOffset, int primitiveCount, VertexDeclaration vertexDeclaration) where T : struct
        {
            if (vertexData == null) throw new ArgumentNullException("vertexData");
            Draw(primitiveType, primitiveCount, vertexData, 0, vertexDeclaration, null, 0, 0, vertexOffset);
        }

        public void DrawUserIndexedPrimitives<T>(PrimitiveType primitiveType, T[] vertexData, int vertexOffset, int numVertices,
                                                 short[] indexData, int indexOffset, int primitiveCount) where T : struct, IVertexType
        {
            DrawUserIndexedPrimitives(primitiveType, vertexData, vertexOffset, numVertices, indexData, indexOffset, primitiveCount, VertexBuffer.DeclarationOf(vertexData));
        }
        public void DrawUserIndexedPrimitives<T>(PrimitiveType primitiveType, T[] vertexData, int vertexOffset, int numVertices,
                                                 short[] indexData, int indexOffset, int primitiveCount, VertexDeclaration vertexDeclaration) where T : struct
        {
            if (vertexData == null) throw new ArgumentNullException("vertexData");
            if (indexData == null) throw new ArgumentNullException("indexData");
            Draw(primitiveType, primitiveCount, vertexData, vertexDeclaration != null ? vertexOffset * vertexDeclaration.VertexStride : 0,
                 vertexDeclaration, indexData, 2, indexOffset, 0);
        }
        public void DrawUserIndexedPrimitives<T>(PrimitiveType primitiveType, T[] vertexData, int vertexOffset, int numVertices,
                                                 int[] indexData, int indexOffset, int primitiveCount) where T : struct, IVertexType
        {
            DrawUserIndexedPrimitives(primitiveType, vertexData, vertexOffset, numVertices, indexData, indexOffset, primitiveCount, VertexBuffer.DeclarationOf(vertexData));
        }
        public void DrawUserIndexedPrimitives<T>(PrimitiveType primitiveType, T[] vertexData, int vertexOffset, int numVertices,
                                                 int[] indexData, int indexOffset, int primitiveCount, VertexDeclaration vertexDeclaration) where T : struct
        {
            if (vertexData == null) throw new ArgumentNullException("vertexData");
            if (indexData == null) throw new ArgumentNullException("indexData");
            Draw(primitiveType, primitiveCount, vertexData, vertexDeclaration != null ? vertexOffset * vertexDeclaration.VertexStride : 0,
                 vertexDeclaration, indexData, 4, indexOffset, 0);
        }
    }
}
