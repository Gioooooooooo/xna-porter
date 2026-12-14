// Microsoft.Xna.Framework.Vector4, the complete XNA 4.0 surface (see Vector2.cs for the rules).
using System;

namespace Microsoft.Xna.Framework
{
    public partial struct Vector4 : IEquatable<Vector4>
    {
        public float X;
        public float Y;
        public float Z;
        public float W;

        public Vector4(float x, float y, float z, float w) { X = x; Y = y; Z = z; W = w; }
        public Vector4(Vector2 value, float z, float w) { X = value.X; Y = value.Y; Z = z; W = w; }
        public Vector4(Vector3 value, float w) { X = value.X; Y = value.Y; Z = value.Z; W = w; }
        public Vector4(float value) { X = value; Y = value; Z = value; W = value; }

        public static Vector4 Zero { get { return new Vector4(0f, 0f, 0f, 0f); } }
        public static Vector4 One { get { return new Vector4(1f, 1f, 1f, 1f); } }
        public static Vector4 UnitX { get { return new Vector4(1f, 0f, 0f, 0f); } }
        public static Vector4 UnitY { get { return new Vector4(0f, 1f, 0f, 0f); } }
        public static Vector4 UnitZ { get { return new Vector4(0f, 0f, 1f, 0f); } }
        public static Vector4 UnitW { get { return new Vector4(0f, 0f, 0f, 1f); } }

        public override string ToString() { return "{X:" + X.ToString() + " Y:" + Y.ToString() + " Z:" + Z.ToString() + " W:" + W.ToString() + "}"; }
        public bool Equals(Vector4 other) { return X == other.X && Y == other.Y && Z == other.Z && W == other.W; }
        public override bool Equals(object obj) { return obj is Vector4 && Equals((Vector4)obj); }
        public override int GetHashCode() { return X.GetHashCode() + Y.GetHashCode() + Z.GetHashCode() + W.GetHashCode(); }

        public float Length() { float num = X * X + Y * Y + Z * Z + W * W; return (float)Math.Sqrt(num); }
        public float LengthSquared() { return X * X + Y * Y + Z * Z + W * W; }
        public void Normalize()
        {
            float num = X * X + Y * Y + Z * Z + W * W;
            float num2 = 1f / (float)Math.Sqrt(num);
            X *= num2; Y *= num2; Z *= num2; W *= num2;
        }

        public static float Distance(Vector4 value1, Vector4 value2) { float r; Distance(ref value1, ref value2, out r); return r; }
        public static void Distance(ref Vector4 value1, ref Vector4 value2, out float result)
        {
            float num = value1.X - value2.X, num2 = value1.Y - value2.Y, num3 = value1.Z - value2.Z, num4 = value1.W - value2.W;
            float num5 = num * num + num2 * num2 + num3 * num3 + num4 * num4;
            result = (float)Math.Sqrt(num5);
        }
        public static float DistanceSquared(Vector4 value1, Vector4 value2) { float r; DistanceSquared(ref value1, ref value2, out r); return r; }
        public static void DistanceSquared(ref Vector4 value1, ref Vector4 value2, out float result)
        {
            float num = value1.X - value2.X, num2 = value1.Y - value2.Y, num3 = value1.Z - value2.Z, num4 = value1.W - value2.W;
            result = num * num + num2 * num2 + num3 * num3 + num4 * num4;
        }
        public static float Dot(Vector4 vector1, Vector4 vector2) { return vector1.X * vector2.X + vector1.Y * vector2.Y + vector1.Z * vector2.Z + vector1.W * vector2.W; }
        public static void Dot(ref Vector4 vector1, ref Vector4 vector2, out float result) { result = vector1.X * vector2.X + vector1.Y * vector2.Y + vector1.Z * vector2.Z + vector1.W * vector2.W; }

        public static Vector4 Normalize(Vector4 vector) { Vector4 r; Normalize(ref vector, out r); return r; }
        public static void Normalize(ref Vector4 vector, out Vector4 result)
        {
            float num = vector.X * vector.X + vector.Y * vector.Y + vector.Z * vector.Z + vector.W * vector.W;
            float num2 = 1f / (float)Math.Sqrt(num);
            result.X = vector.X * num2; result.Y = vector.Y * num2; result.Z = vector.Z * num2; result.W = vector.W * num2;
        }
        public static Vector4 Min(Vector4 value1, Vector4 value2) { Vector4 r; Min(ref value1, ref value2, out r); return r; }
        public static void Min(ref Vector4 value1, ref Vector4 value2, out Vector4 result)
        {
            result.X = value1.X < value2.X ? value1.X : value2.X;
            result.Y = value1.Y < value2.Y ? value1.Y : value2.Y;
            result.Z = value1.Z < value2.Z ? value1.Z : value2.Z;
            result.W = value1.W < value2.W ? value1.W : value2.W;
        }
        public static Vector4 Max(Vector4 value1, Vector4 value2) { Vector4 r; Max(ref value1, ref value2, out r); return r; }
        public static void Max(ref Vector4 value1, ref Vector4 value2, out Vector4 result)
        {
            result.X = value1.X > value2.X ? value1.X : value2.X;
            result.Y = value1.Y > value2.Y ? value1.Y : value2.Y;
            result.Z = value1.Z > value2.Z ? value1.Z : value2.Z;
            result.W = value1.W > value2.W ? value1.W : value2.W;
        }
        public static Vector4 Clamp(Vector4 value1, Vector4 min, Vector4 max) { Vector4 r; Clamp(ref value1, ref min, ref max, out r); return r; }
        public static void Clamp(ref Vector4 value1, ref Vector4 min, ref Vector4 max, out Vector4 result)
        {
            float x = value1.X; x = x > max.X ? max.X : x; x = x < min.X ? min.X : x;
            float y = value1.Y; y = y > max.Y ? max.Y : y; y = y < min.Y ? min.Y : y;
            float z = value1.Z; z = z > max.Z ? max.Z : z; z = z < min.Z ? min.Z : z;
            float w = value1.W; w = w > max.W ? max.W : w; w = w < min.W ? min.W : w;
            result.X = x; result.Y = y; result.Z = z; result.W = w;
        }
        public static Vector4 Lerp(Vector4 value1, Vector4 value2, float amount) { Vector4 r; Lerp(ref value1, ref value2, amount, out r); return r; }
        public static void Lerp(ref Vector4 value1, ref Vector4 value2, float amount, out Vector4 result)
        {
            result.X = value1.X + (value2.X - value1.X) * amount;
            result.Y = value1.Y + (value2.Y - value1.Y) * amount;
            result.Z = value1.Z + (value2.Z - value1.Z) * amount;
            result.W = value1.W + (value2.W - value1.W) * amount;
        }
        public static Vector4 Barycentric(Vector4 value1, Vector4 value2, Vector4 value3, float amount1, float amount2)
        { Vector4 r; Barycentric(ref value1, ref value2, ref value3, amount1, amount2, out r); return r; }
        public static void Barycentric(ref Vector4 value1, ref Vector4 value2, ref Vector4 value3, float amount1, float amount2, out Vector4 result)
        {
            result.X = value1.X + amount1 * (value2.X - value1.X) + amount2 * (value3.X - value1.X);
            result.Y = value1.Y + amount1 * (value2.Y - value1.Y) + amount2 * (value3.Y - value1.Y);
            result.Z = value1.Z + amount1 * (value2.Z - value1.Z) + amount2 * (value3.Z - value1.Z);
            result.W = value1.W + amount1 * (value2.W - value1.W) + amount2 * (value3.W - value1.W);
        }
        public static Vector4 SmoothStep(Vector4 value1, Vector4 value2, float amount) { Vector4 r; SmoothStep(ref value1, ref value2, amount, out r); return r; }
        public static void SmoothStep(ref Vector4 value1, ref Vector4 value2, float amount, out Vector4 result)
        {
            amount = amount > 1f ? 1f : (amount < 0f ? 0f : amount);
            amount = amount * amount * (3f - 2f * amount);
            result.X = value1.X + (value2.X - value1.X) * amount;
            result.Y = value1.Y + (value2.Y - value1.Y) * amount;
            result.Z = value1.Z + (value2.Z - value1.Z) * amount;
            result.W = value1.W + (value2.W - value1.W) * amount;
        }
        public static Vector4 CatmullRom(Vector4 value1, Vector4 value2, Vector4 value3, Vector4 value4, float amount)
        { Vector4 r; CatmullRom(ref value1, ref value2, ref value3, ref value4, amount, out r); return r; }
        public static void CatmullRom(ref Vector4 value1, ref Vector4 value2, ref Vector4 value3, ref Vector4 value4, float amount, out Vector4 result)
        {
            float num = amount * amount;
            float num2 = amount * num;
            result.X = 0.5f * (2f * value2.X + (-value1.X + value3.X) * amount + (2f * value1.X - 5f * value2.X + 4f * value3.X - value4.X) * num + (-value1.X + 3f * value2.X - 3f * value3.X + value4.X) * num2);
            result.Y = 0.5f * (2f * value2.Y + (-value1.Y + value3.Y) * amount + (2f * value1.Y - 5f * value2.Y + 4f * value3.Y - value4.Y) * num + (-value1.Y + 3f * value2.Y - 3f * value3.Y + value4.Y) * num2);
            result.Z = 0.5f * (2f * value2.Z + (-value1.Z + value3.Z) * amount + (2f * value1.Z - 5f * value2.Z + 4f * value3.Z - value4.Z) * num + (-value1.Z + 3f * value2.Z - 3f * value3.Z + value4.Z) * num2);
            result.W = 0.5f * (2f * value2.W + (-value1.W + value3.W) * amount + (2f * value1.W - 5f * value2.W + 4f * value3.W - value4.W) * num + (-value1.W + 3f * value2.W - 3f * value3.W + value4.W) * num2);
        }
        public static Vector4 Hermite(Vector4 value1, Vector4 tangent1, Vector4 value2, Vector4 tangent2, float amount)
        { Vector4 r; Hermite(ref value1, ref tangent1, ref value2, ref tangent2, amount, out r); return r; }
        public static void Hermite(ref Vector4 value1, ref Vector4 tangent1, ref Vector4 value2, ref Vector4 tangent2, float amount, out Vector4 result)
        {
            float num = amount * amount;
            float num2 = amount * num;
            float num3 = 2f * num2 - 3f * num + 1f;
            float num4 = -2f * num2 + 3f * num;
            float num5 = num2 - 2f * num + amount;
            float num6 = num2 - num;
            result.X = value1.X * num3 + value2.X * num4 + tangent1.X * num5 + tangent2.X * num6;
            result.Y = value1.Y * num3 + value2.Y * num4 + tangent1.Y * num5 + tangent2.Y * num6;
            result.Z = value1.Z * num3 + value2.Z * num4 + tangent1.Z * num5 + tangent2.Z * num6;
            result.W = value1.W * num3 + value2.W * num4 + tangent1.W * num5 + tangent2.W * num6;
        }
    }
}
