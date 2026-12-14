// Microsoft.Xna.Framework.Vector3, the complete XNA 4.0 surface (see Vector2.cs for the rules).
using System;

namespace Microsoft.Xna.Framework
{
    public struct Vector3 : IEquatable<Vector3>
    {
        public float X;
        public float Y;
        public float Z;

        public Vector3(float x, float y, float z) { X = x; Y = y; Z = z; }
        public Vector3(float value) { X = value; Y = value; Z = value; }
        public Vector3(Vector2 value, float z) { X = value.X; Y = value.Y; Z = z; }

        public static Vector3 Zero { get { return new Vector3(0f, 0f, 0f); } }
        public static Vector3 One { get { return new Vector3(1f, 1f, 1f); } }
        public static Vector3 UnitX { get { return new Vector3(1f, 0f, 0f); } }
        public static Vector3 UnitY { get { return new Vector3(0f, 1f, 0f); } }
        public static Vector3 UnitZ { get { return new Vector3(0f, 0f, 1f); } }
        public static Vector3 Up { get { return new Vector3(0f, 1f, 0f); } }
        public static Vector3 Down { get { return new Vector3(0f, -1f, 0f); } }
        public static Vector3 Right { get { return new Vector3(1f, 0f, 0f); } }
        public static Vector3 Left { get { return new Vector3(-1f, 0f, 0f); } }
        public static Vector3 Forward { get { return new Vector3(0f, 0f, -1f); } }
        public static Vector3 Backward { get { return new Vector3(0f, 0f, 1f); } }

        public override string ToString() { return "{X:" + X.ToString() + " Y:" + Y.ToString() + " Z:" + Z.ToString() + "}"; }
        public bool Equals(Vector3 other) { return X == other.X && Y == other.Y && Z == other.Z; }
        public override bool Equals(object obj) { return obj is Vector3 && Equals((Vector3)obj); }
        public override int GetHashCode() { return X.GetHashCode() + Y.GetHashCode() + Z.GetHashCode(); }

        public float Length() { float num = X * X + Y * Y + Z * Z; return (float)Math.Sqrt(num); }
        public float LengthSquared() { return X * X + Y * Y + Z * Z; }
        public void Normalize()
        {
            float num = X * X + Y * Y + Z * Z;
            float num2 = 1f / (float)Math.Sqrt(num);
            X *= num2; Y *= num2; Z *= num2;
        }

        public static float Distance(Vector3 value1, Vector3 value2) { float r; Distance(ref value1, ref value2, out r); return r; }
        public static void Distance(ref Vector3 value1, ref Vector3 value2, out float result)
        {
            float num = value1.X - value2.X, num2 = value1.Y - value2.Y, num3 = value1.Z - value2.Z;
            float num4 = num * num + num2 * num2 + num3 * num3;
            result = (float)Math.Sqrt(num4);
        }
        public static float DistanceSquared(Vector3 value1, Vector3 value2) { float r; DistanceSquared(ref value1, ref value2, out r); return r; }
        public static void DistanceSquared(ref Vector3 value1, ref Vector3 value2, out float result)
        {
            float num = value1.X - value2.X, num2 = value1.Y - value2.Y, num3 = value1.Z - value2.Z;
            result = num * num + num2 * num2 + num3 * num3;
        }
        public static float Dot(Vector3 vector1, Vector3 vector2) { return vector1.X * vector2.X + vector1.Y * vector2.Y + vector1.Z * vector2.Z; }
        public static void Dot(ref Vector3 vector1, ref Vector3 vector2, out float result) { result = vector1.X * vector2.X + vector1.Y * vector2.Y + vector1.Z * vector2.Z; }

        public static Vector3 Normalize(Vector3 value) { Vector3 r; Normalize(ref value, out r); return r; }
        public static void Normalize(ref Vector3 value, out Vector3 result)
        {
            float num = value.X * value.X + value.Y * value.Y + value.Z * value.Z;
            float num2 = 1f / (float)Math.Sqrt(num);
            result.X = value.X * num2; result.Y = value.Y * num2; result.Z = value.Z * num2;
        }
        public static Vector3 Cross(Vector3 vector1, Vector3 vector2) { Vector3 r; Cross(ref vector1, ref vector2, out r); return r; }
        public static void Cross(ref Vector3 vector1, ref Vector3 vector2, out Vector3 result)
        {
            float x = vector1.Y * vector2.Z - vector1.Z * vector2.Y;
            float y = vector1.Z * vector2.X - vector1.X * vector2.Z;
            float z = vector1.X * vector2.Y - vector1.Y * vector2.X;
            result.X = x; result.Y = y; result.Z = z;
        }
        public static Vector3 Reflect(Vector3 vector, Vector3 normal) { Vector3 r; Reflect(ref vector, ref normal, out r); return r; }
        public static void Reflect(ref Vector3 vector, ref Vector3 normal, out Vector3 result)
        {
            float num = vector.X * normal.X + vector.Y * normal.Y + vector.Z * normal.Z;
            result.X = vector.X - 2f * num * normal.X;
            result.Y = vector.Y - 2f * num * normal.Y;
            result.Z = vector.Z - 2f * num * normal.Z;
        }
        public static Vector3 Min(Vector3 value1, Vector3 value2) { Vector3 r; Min(ref value1, ref value2, out r); return r; }
        public static void Min(ref Vector3 value1, ref Vector3 value2, out Vector3 result)
        {
            result.X = value1.X < value2.X ? value1.X : value2.X;
            result.Y = value1.Y < value2.Y ? value1.Y : value2.Y;
            result.Z = value1.Z < value2.Z ? value1.Z : value2.Z;
        }
        public static Vector3 Max(Vector3 value1, Vector3 value2) { Vector3 r; Max(ref value1, ref value2, out r); return r; }
        public static void Max(ref Vector3 value1, ref Vector3 value2, out Vector3 result)
        {
            result.X = value1.X > value2.X ? value1.X : value2.X;
            result.Y = value1.Y > value2.Y ? value1.Y : value2.Y;
            result.Z = value1.Z > value2.Z ? value1.Z : value2.Z;
        }
        public static Vector3 Clamp(Vector3 value1, Vector3 min, Vector3 max) { Vector3 r; Clamp(ref value1, ref min, ref max, out r); return r; }
        public static void Clamp(ref Vector3 value1, ref Vector3 min, ref Vector3 max, out Vector3 result)
        {
            float x = value1.X; x = x > max.X ? max.X : x; x = x < min.X ? min.X : x;
            float y = value1.Y; y = y > max.Y ? max.Y : y; y = y < min.Y ? min.Y : y;
            float z = value1.Z; z = z > max.Z ? max.Z : z; z = z < min.Z ? min.Z : z;
            result.X = x; result.Y = y; result.Z = z;
        }
        public static Vector3 Lerp(Vector3 value1, Vector3 value2, float amount) { Vector3 r; Lerp(ref value1, ref value2, amount, out r); return r; }
        public static void Lerp(ref Vector3 value1, ref Vector3 value2, float amount, out Vector3 result)
        {
            result.X = value1.X + (value2.X - value1.X) * amount;
            result.Y = value1.Y + (value2.Y - value1.Y) * amount;
            result.Z = value1.Z + (value2.Z - value1.Z) * amount;
        }
        public static Vector3 Barycentric(Vector3 value1, Vector3 value2, Vector3 value3, float amount1, float amount2)
        { Vector3 r; Barycentric(ref value1, ref value2, ref value3, amount1, amount2, out r); return r; }
        public static void Barycentric(ref Vector3 value1, ref Vector3 value2, ref Vector3 value3, float amount1, float amount2, out Vector3 result)
        {
            result.X = value1.X + amount1 * (value2.X - value1.X) + amount2 * (value3.X - value1.X);
            result.Y = value1.Y + amount1 * (value2.Y - value1.Y) + amount2 * (value3.Y - value1.Y);
            result.Z = value1.Z + amount1 * (value2.Z - value1.Z) + amount2 * (value3.Z - value1.Z);
        }
        public static Vector3 SmoothStep(Vector3 value1, Vector3 value2, float amount) { Vector3 r; SmoothStep(ref value1, ref value2, amount, out r); return r; }
        public static void SmoothStep(ref Vector3 value1, ref Vector3 value2, float amount, out Vector3 result)
        {
            amount = amount > 1f ? 1f : (amount < 0f ? 0f : amount);
            amount = amount * amount * (3f - 2f * amount);
            result.X = value1.X + (value2.X - value1.X) * amount;
            result.Y = value1.Y + (value2.Y - value1.Y) * amount;
            result.Z = value1.Z + (value2.Z - value1.Z) * amount;
        }
        public static Vector3 CatmullRom(Vector3 value1, Vector3 value2, Vector3 value3, Vector3 value4, float amount)
        { Vector3 r; CatmullRom(ref value1, ref value2, ref value3, ref value4, amount, out r); return r; }
        public static void CatmullRom(ref Vector3 value1, ref Vector3 value2, ref Vector3 value3, ref Vector3 value4, float amount, out Vector3 result)
        {
            float num = amount * amount;
            float num2 = amount * num;
            result.X = 0.5f * (2f * value2.X + (-value1.X + value3.X) * amount + (2f * value1.X - 5f * value2.X + 4f * value3.X - value4.X) * num + (-value1.X + 3f * value2.X - 3f * value3.X + value4.X) * num2);
            result.Y = 0.5f * (2f * value2.Y + (-value1.Y + value3.Y) * amount + (2f * value1.Y - 5f * value2.Y + 4f * value3.Y - value4.Y) * num + (-value1.Y + 3f * value2.Y - 3f * value3.Y + value4.Y) * num2);
            result.Z = 0.5f * (2f * value2.Z + (-value1.Z + value3.Z) * amount + (2f * value1.Z - 5f * value2.Z + 4f * value3.Z - value4.Z) * num + (-value1.Z + 3f * value2.Z - 3f * value3.Z + value4.Z) * num2);
        }
        public static Vector3 Hermite(Vector3 value1, Vector3 tangent1, Vector3 value2, Vector3 tangent2, float amount)
        { Vector3 r; Hermite(ref value1, ref tangent1, ref value2, ref tangent2, amount, out r); return r; }
        public static void Hermite(ref Vector3 value1, ref Vector3 tangent1, ref Vector3 value2, ref Vector3 tangent2, float amount, out Vector3 result)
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
        }

        public static Vector3 Transform(Vector3 position, Matrix matrix) { Vector3 r; Transform(ref position, ref matrix, out r); return r; }
        public static void Transform(ref Vector3 position, ref Matrix matrix, out Vector3 result)
        {
            float num = position.X * matrix.M11 + position.Y * matrix.M21 + position.Z * matrix.M31 + matrix.M41;
            float num2 = position.X * matrix.M12 + position.Y * matrix.M22 + position.Z * matrix.M32 + matrix.M42;
            float num3 = position.X * matrix.M13 + position.Y * matrix.M23 + position.Z * matrix.M33 + matrix.M43;
            result.X = num; result.Y = num2; result.Z = num3;
        }
        public static Vector3 TransformNormal(Vector3 normal, Matrix matrix) { Vector3 r; TransformNormal(ref normal, ref matrix, out r); return r; }
        public static void TransformNormal(ref Vector3 normal, ref Matrix matrix, out Vector3 result)
        {
            float num = normal.X * matrix.M11 + normal.Y * matrix.M21 + normal.Z * matrix.M31;
            float num2 = normal.X * matrix.M12 + normal.Y * matrix.M22 + normal.Z * matrix.M32;
            float num3 = normal.X * matrix.M13 + normal.Y * matrix.M23 + normal.Z * matrix.M33;
            result.X = num; result.Y = num2; result.Z = num3;
        }
        public static Vector3 Transform(Vector3 value, Quaternion rotation) { Vector3 r; Transform(ref value, ref rotation, out r); return r; }
        public static void Transform(ref Vector3 value, ref Quaternion rotation, out Vector3 result)
        {
            float num = rotation.X + rotation.X;
            float num2 = rotation.Y + rotation.Y;
            float num3 = rotation.Z + rotation.Z;
            float num4 = rotation.W * num;
            float num5 = rotation.W * num2;
            float num6 = rotation.W * num3;
            float num7 = rotation.X * num;
            float num8 = rotation.X * num2;
            float num9 = rotation.X * num3;
            float num10 = rotation.Y * num2;
            float num11 = rotation.Y * num3;
            float num12 = rotation.Z * num3;
            float x = value.X * (1f - num10 - num12) + value.Y * (num8 - num6) + value.Z * (num9 + num5);
            float y = value.X * (num8 + num6) + value.Y * (1f - num7 - num12) + value.Z * (num11 - num4);
            float z = value.X * (num9 - num5) + value.Y * (num11 + num4) + value.Z * (1f - num7 - num10);
            result.X = x; result.Y = y; result.Z = z;
        }

        public static void Transform(Vector3[] sourceArray, ref Matrix matrix, Vector3[] destinationArray)
        {
            MathHelper.CheckArrays(sourceArray, destinationArray);
            for (int i = 0; i < sourceArray.Length; i++) Transform(ref sourceArray[i], ref matrix, out destinationArray[i]);
        }
        public static void Transform(Vector3[] sourceArray, int sourceIndex, ref Matrix matrix, Vector3[] destinationArray, int destinationIndex, int length)
        {
            MathHelper.CheckRanges(sourceArray, sourceIndex, destinationArray, destinationIndex, length);
            for (int i = 0; i < length; i++) Transform(ref sourceArray[sourceIndex + i], ref matrix, out destinationArray[destinationIndex + i]);
        }
        public static void TransformNormal(Vector3[] sourceArray, ref Matrix matrix, Vector3[] destinationArray)
        {
            MathHelper.CheckArrays(sourceArray, destinationArray);
            for (int i = 0; i < sourceArray.Length; i++) TransformNormal(ref sourceArray[i], ref matrix, out destinationArray[i]);
        }
        public static void TransformNormal(Vector3[] sourceArray, int sourceIndex, ref Matrix matrix, Vector3[] destinationArray, int destinationIndex, int length)
        {
            MathHelper.CheckRanges(sourceArray, sourceIndex, destinationArray, destinationIndex, length);
            for (int i = 0; i < length; i++) TransformNormal(ref sourceArray[sourceIndex + i], ref matrix, out destinationArray[destinationIndex + i]);
        }
        public static void Transform(Vector3[] sourceArray, ref Quaternion rotation, Vector3[] destinationArray)
        {
            MathHelper.CheckArrays(sourceArray, destinationArray);
            for (int i = 0; i < sourceArray.Length; i++) Transform(ref sourceArray[i], ref rotation, out destinationArray[i]);
        }
        public static void Transform(Vector3[] sourceArray, int sourceIndex, ref Quaternion rotation, Vector3[] destinationArray, int destinationIndex, int length)
        {
            MathHelper.CheckRanges(sourceArray, sourceIndex, destinationArray, destinationIndex, length);
            for (int i = 0; i < length; i++) Transform(ref sourceArray[sourceIndex + i], ref rotation, out destinationArray[destinationIndex + i]);
        }

        public static Vector3 Negate(Vector3 value) { Vector3 r; r.X = -value.X; r.Y = -value.Y; r.Z = -value.Z; return r; }
        public static void Negate(ref Vector3 value, out Vector3 result) { result.X = -value.X; result.Y = -value.Y; result.Z = -value.Z; }
        public static Vector3 Add(Vector3 value1, Vector3 value2) { Vector3 r; Add(ref value1, ref value2, out r); return r; }
        public static void Add(ref Vector3 value1, ref Vector3 value2, out Vector3 result) { result.X = value1.X + value2.X; result.Y = value1.Y + value2.Y; result.Z = value1.Z + value2.Z; }
        public static Vector3 Subtract(Vector3 value1, Vector3 value2) { Vector3 r; Subtract(ref value1, ref value2, out r); return r; }
        public static void Subtract(ref Vector3 value1, ref Vector3 value2, out Vector3 result) { result.X = value1.X - value2.X; result.Y = value1.Y - value2.Y; result.Z = value1.Z - value2.Z; }
        public static Vector3 Multiply(Vector3 value1, Vector3 value2) { Vector3 r; Multiply(ref value1, ref value2, out r); return r; }
        public static void Multiply(ref Vector3 value1, ref Vector3 value2, out Vector3 result) { result.X = value1.X * value2.X; result.Y = value1.Y * value2.Y; result.Z = value1.Z * value2.Z; }
        public static Vector3 Multiply(Vector3 value1, float scaleFactor) { Vector3 r; Multiply(ref value1, scaleFactor, out r); return r; }
        public static void Multiply(ref Vector3 value1, float scaleFactor, out Vector3 result) { result.X = value1.X * scaleFactor; result.Y = value1.Y * scaleFactor; result.Z = value1.Z * scaleFactor; }
        public static Vector3 Divide(Vector3 value1, Vector3 value2) { Vector3 r; Divide(ref value1, ref value2, out r); return r; }
        public static void Divide(ref Vector3 value1, ref Vector3 value2, out Vector3 result) { result.X = value1.X / value2.X; result.Y = value1.Y / value2.Y; result.Z = value1.Z / value2.Z; }
        public static Vector3 Divide(Vector3 value1, float value2) { Vector3 r; Divide(ref value1, value2, out r); return r; }
        public static void Divide(ref Vector3 value1, float value2, out Vector3 result)
        {
            float num = 1f / value2;
            result.X = value1.X * num; result.Y = value1.Y * num; result.Z = value1.Z * num;
        }

        public static Vector3 operator -(Vector3 value) { Vector3 r; r.X = -value.X; r.Y = -value.Y; r.Z = -value.Z; return r; }
        public static bool operator ==(Vector3 value1, Vector3 value2) { return value1.X == value2.X && value1.Y == value2.Y && value1.Z == value2.Z; }
        public static bool operator !=(Vector3 value1, Vector3 value2) { return value1.X != value2.X || value1.Y != value2.Y || value1.Z != value2.Z; }
        public static Vector3 operator +(Vector3 value1, Vector3 value2) { Vector3 r; r.X = value1.X + value2.X; r.Y = value1.Y + value2.Y; r.Z = value1.Z + value2.Z; return r; }
        public static Vector3 operator -(Vector3 value1, Vector3 value2) { Vector3 r; r.X = value1.X - value2.X; r.Y = value1.Y - value2.Y; r.Z = value1.Z - value2.Z; return r; }
        public static Vector3 operator *(Vector3 value1, Vector3 value2) { Vector3 r; r.X = value1.X * value2.X; r.Y = value1.Y * value2.Y; r.Z = value1.Z * value2.Z; return r; }
        public static Vector3 operator *(Vector3 value, float scaleFactor) { Vector3 r; r.X = value.X * scaleFactor; r.Y = value.Y * scaleFactor; r.Z = value.Z * scaleFactor; return r; }
        public static Vector3 operator *(float scaleFactor, Vector3 value) { Vector3 r; r.X = value.X * scaleFactor; r.Y = value.Y * scaleFactor; r.Z = value.Z * scaleFactor; return r; }
        public static Vector3 operator /(Vector3 value1, Vector3 value2) { Vector3 r; r.X = value1.X / value2.X; r.Y = value1.Y / value2.Y; r.Z = value1.Z / value2.Z; return r; }
        public static Vector3 operator /(Vector3 value, float divider)
        {
            float num = 1f / divider;
            Vector3 r; r.X = value.X * num; r.Y = value.Y * num; r.Z = value.Z * num; return r;
        }
    }
}
