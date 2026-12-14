// Microsoft.Xna.Framework.Vector2, the complete XNA 4.0 surface. Each operation is evaluated in
// the order XNA 4.0 evaluates it (single precision, divisions by a scalar as a multiplication by
// the reciprocal), so results match XNA bit for bit where IEEE single arithmetic is used.
// The by-value overloads call the ref/out overloads; both compute the same expressions.
using System;
using System.Collections.Generic;

namespace Microsoft.Xna.Framework
{
    public struct Vector2 : IEquatable<Vector2>
    {
        public float X;
        public float Y;

        public Vector2(float x, float y) { X = x; Y = y; }
        public Vector2(float value) { X = value; Y = value; }

        public static Vector2 Zero { get { return new Vector2(0f, 0f); } }
        public static Vector2 One { get { return new Vector2(1f, 1f); } }
        public static Vector2 UnitX { get { return new Vector2(1f, 0f); } }
        public static Vector2 UnitY { get { return new Vector2(0f, 1f); } }

        public override string ToString() { return "{X:" + X.ToString() + " Y:" + Y.ToString() + "}"; }
        public bool Equals(Vector2 other) { return X == other.X && Y == other.Y; }
        public override bool Equals(object obj) { return obj is Vector2 && Equals((Vector2)obj); }
        public override int GetHashCode() { return X.GetHashCode() + Y.GetHashCode(); }

        public float Length() { float num = X * X + Y * Y; return (float)Math.Sqrt(num); }
        public float LengthSquared() { return X * X + Y * Y; }
        public void Normalize()
        {
            float num = X * X + Y * Y;
            float num2 = 1f / (float)Math.Sqrt(num);
            X *= num2; Y *= num2;
        }

        public static float Distance(Vector2 value1, Vector2 value2) { float r; Distance(ref value1, ref value2, out r); return r; }
        public static void Distance(ref Vector2 value1, ref Vector2 value2, out float result)
        {
            float num = value1.X - value2.X, num2 = value1.Y - value2.Y;
            float num3 = num * num + num2 * num2;
            result = (float)Math.Sqrt(num3);
        }
        public static float DistanceSquared(Vector2 value1, Vector2 value2) { float r; DistanceSquared(ref value1, ref value2, out r); return r; }
        public static void DistanceSquared(ref Vector2 value1, ref Vector2 value2, out float result)
        {
            float num = value1.X - value2.X, num2 = value1.Y - value2.Y;
            result = num * num + num2 * num2;
        }
        public static float Dot(Vector2 value1, Vector2 value2) { return value1.X * value2.X + value1.Y * value2.Y; }
        public static void Dot(ref Vector2 value1, ref Vector2 value2, out float result) { result = value1.X * value2.X + value1.Y * value2.Y; }

        public static Vector2 Normalize(Vector2 value) { Vector2 r; Normalize(ref value, out r); return r; }
        public static void Normalize(ref Vector2 value, out Vector2 result)
        {
            float num = value.X * value.X + value.Y * value.Y;
            float num2 = 1f / (float)Math.Sqrt(num);
            result.X = value.X * num2; result.Y = value.Y * num2;
        }
        public static Vector2 Reflect(Vector2 vector, Vector2 normal) { Vector2 r; Reflect(ref vector, ref normal, out r); return r; }
        public static void Reflect(ref Vector2 vector, ref Vector2 normal, out Vector2 result)
        {
            float num = vector.X * normal.X + vector.Y * normal.Y;
            result.X = vector.X - 2f * num * normal.X;
            result.Y = vector.Y - 2f * num * normal.Y;
        }
        public static Vector2 Min(Vector2 value1, Vector2 value2) { Vector2 r; Min(ref value1, ref value2, out r); return r; }
        public static void Min(ref Vector2 value1, ref Vector2 value2, out Vector2 result)
        {
            result.X = value1.X < value2.X ? value1.X : value2.X;
            result.Y = value1.Y < value2.Y ? value1.Y : value2.Y;
        }
        public static Vector2 Max(Vector2 value1, Vector2 value2) { Vector2 r; Max(ref value1, ref value2, out r); return r; }
        public static void Max(ref Vector2 value1, ref Vector2 value2, out Vector2 result)
        {
            result.X = value1.X > value2.X ? value1.X : value2.X;
            result.Y = value1.Y > value2.Y ? value1.Y : value2.Y;
        }
        public static Vector2 Clamp(Vector2 value1, Vector2 min, Vector2 max) { Vector2 r; Clamp(ref value1, ref min, ref max, out r); return r; }
        public static void Clamp(ref Vector2 value1, ref Vector2 min, ref Vector2 max, out Vector2 result)
        {
            float x = value1.X; x = x > max.X ? max.X : x; x = x < min.X ? min.X : x;
            float y = value1.Y; y = y > max.Y ? max.Y : y; y = y < min.Y ? min.Y : y;
            result.X = x; result.Y = y;
        }
        public static Vector2 Lerp(Vector2 value1, Vector2 value2, float amount) { Vector2 r; Lerp(ref value1, ref value2, amount, out r); return r; }
        public static void Lerp(ref Vector2 value1, ref Vector2 value2, float amount, out Vector2 result)
        {
            result.X = value1.X + (value2.X - value1.X) * amount;
            result.Y = value1.Y + (value2.Y - value1.Y) * amount;
        }
        public static Vector2 Barycentric(Vector2 value1, Vector2 value2, Vector2 value3, float amount1, float amount2)
        { Vector2 r; Barycentric(ref value1, ref value2, ref value3, amount1, amount2, out r); return r; }
        public static void Barycentric(ref Vector2 value1, ref Vector2 value2, ref Vector2 value3, float amount1, float amount2, out Vector2 result)
        {
            result.X = value1.X + amount1 * (value2.X - value1.X) + amount2 * (value3.X - value1.X);
            result.Y = value1.Y + amount1 * (value2.Y - value1.Y) + amount2 * (value3.Y - value1.Y);
        }
        public static Vector2 SmoothStep(Vector2 value1, Vector2 value2, float amount) { Vector2 r; SmoothStep(ref value1, ref value2, amount, out r); return r; }
        public static void SmoothStep(ref Vector2 value1, ref Vector2 value2, float amount, out Vector2 result)
        {
            amount = amount > 1f ? 1f : (amount < 0f ? 0f : amount);
            amount = amount * amount * (3f - 2f * amount);
            result.X = value1.X + (value2.X - value1.X) * amount;
            result.Y = value1.Y + (value2.Y - value1.Y) * amount;
        }
        public static Vector2 CatmullRom(Vector2 value1, Vector2 value2, Vector2 value3, Vector2 value4, float amount)
        { Vector2 r; CatmullRom(ref value1, ref value2, ref value3, ref value4, amount, out r); return r; }
        public static void CatmullRom(ref Vector2 value1, ref Vector2 value2, ref Vector2 value3, ref Vector2 value4, float amount, out Vector2 result)
        {
            float num = amount * amount;
            float num2 = amount * num;
            result.X = 0.5f * (2f * value2.X + (-value1.X + value3.X) * amount + (2f * value1.X - 5f * value2.X + 4f * value3.X - value4.X) * num + (-value1.X + 3f * value2.X - 3f * value3.X + value4.X) * num2);
            result.Y = 0.5f * (2f * value2.Y + (-value1.Y + value3.Y) * amount + (2f * value1.Y - 5f * value2.Y + 4f * value3.Y - value4.Y) * num + (-value1.Y + 3f * value2.Y - 3f * value3.Y + value4.Y) * num2);
        }
        public static Vector2 Hermite(Vector2 value1, Vector2 tangent1, Vector2 value2, Vector2 tangent2, float amount)
        { Vector2 r; Hermite(ref value1, ref tangent1, ref value2, ref tangent2, amount, out r); return r; }
        public static void Hermite(ref Vector2 value1, ref Vector2 tangent1, ref Vector2 value2, ref Vector2 tangent2, float amount, out Vector2 result)
        {
            float num = amount * amount;
            float num2 = amount * num;
            float num3 = 2f * num2 - 3f * num + 1f;
            float num4 = -2f * num2 + 3f * num;
            float num5 = num2 - 2f * num + amount;
            float num6 = num2 - num;
            result.X = value1.X * num3 + value2.X * num4 + tangent1.X * num5 + tangent2.X * num6;
            result.Y = value1.Y * num3 + value2.Y * num4 + tangent1.Y * num5 + tangent2.Y * num6;
        }

        public static Vector2 Transform(Vector2 position, Matrix matrix) { Vector2 r; Transform(ref position, ref matrix, out r); return r; }
        public static void Transform(ref Vector2 position, ref Matrix matrix, out Vector2 result)
        {
            float num = position.X * matrix.M11 + position.Y * matrix.M21 + matrix.M41;
            float num2 = position.X * matrix.M12 + position.Y * matrix.M22 + matrix.M42;
            result.X = num; result.Y = num2;
        }
        public static Vector2 TransformNormal(Vector2 normal, Matrix matrix) { Vector2 r; TransformNormal(ref normal, ref matrix, out r); return r; }
        public static void TransformNormal(ref Vector2 normal, ref Matrix matrix, out Vector2 result)
        {
            float num = normal.X * matrix.M11 + normal.Y * matrix.M21;
            float num2 = normal.X * matrix.M12 + normal.Y * matrix.M22;
            result.X = num; result.Y = num2;
        }
        public static Vector2 Transform(Vector2 value, Quaternion rotation) { Vector2 r; Transform(ref value, ref rotation, out r); return r; }
        public static void Transform(ref Vector2 value, ref Quaternion rotation, out Vector2 result)
        {
            float num = rotation.X + rotation.X;
            float num2 = rotation.Y + rotation.Y;
            float num3 = rotation.Z + rotation.Z;
            float num4 = rotation.W * num3;
            float num5 = rotation.X * num;
            float num6 = rotation.X * num2;
            float num7 = rotation.Y * num2;
            float num8 = rotation.Z * num3;
            float x = value.X * (1f - num7 - num8) + value.Y * (num6 - num4);
            float y = value.X * (num6 + num4) + value.Y * (1f - num5 - num8);
            result.X = x; result.Y = y;
        }

        public static void Transform(Vector2[] sourceArray, ref Matrix matrix, Vector2[] destinationArray)
        {
            MathHelper.CheckArrays(sourceArray, destinationArray);
            for (int i = 0; i < sourceArray.Length; i++) Transform(ref sourceArray[i], ref matrix, out destinationArray[i]);
        }
        public static void Transform(Vector2[] sourceArray, int sourceIndex, ref Matrix matrix, Vector2[] destinationArray, int destinationIndex, int length)
        {
            MathHelper.CheckRanges(sourceArray, sourceIndex, destinationArray, destinationIndex, length);
            for (int i = 0; i < length; i++) Transform(ref sourceArray[sourceIndex + i], ref matrix, out destinationArray[destinationIndex + i]);
        }
        public static void TransformNormal(Vector2[] sourceArray, ref Matrix matrix, Vector2[] destinationArray)
        {
            MathHelper.CheckArrays(sourceArray, destinationArray);
            for (int i = 0; i < sourceArray.Length; i++) TransformNormal(ref sourceArray[i], ref matrix, out destinationArray[i]);
        }
        public static void TransformNormal(Vector2[] sourceArray, int sourceIndex, ref Matrix matrix, Vector2[] destinationArray, int destinationIndex, int length)
        {
            MathHelper.CheckRanges(sourceArray, sourceIndex, destinationArray, destinationIndex, length);
            for (int i = 0; i < length; i++) TransformNormal(ref sourceArray[sourceIndex + i], ref matrix, out destinationArray[destinationIndex + i]);
        }
        public static void Transform(Vector2[] sourceArray, ref Quaternion rotation, Vector2[] destinationArray)
        {
            MathHelper.CheckArrays(sourceArray, destinationArray);
            for (int i = 0; i < sourceArray.Length; i++) Transform(ref sourceArray[i], ref rotation, out destinationArray[i]);
        }
        public static void Transform(Vector2[] sourceArray, int sourceIndex, ref Quaternion rotation, Vector2[] destinationArray, int destinationIndex, int length)
        {
            MathHelper.CheckRanges(sourceArray, sourceIndex, destinationArray, destinationIndex, length);
            for (int i = 0; i < length; i++) Transform(ref sourceArray[sourceIndex + i], ref rotation, out destinationArray[destinationIndex + i]);
        }

        public static Vector2 Negate(Vector2 value) { Vector2 r; r.X = -value.X; r.Y = -value.Y; return r; }
        public static void Negate(ref Vector2 value, out Vector2 result) { result.X = -value.X; result.Y = -value.Y; }
        public static Vector2 Add(Vector2 value1, Vector2 value2) { Vector2 r; r.X = value1.X + value2.X; r.Y = value1.Y + value2.Y; return r; }
        public static void Add(ref Vector2 value1, ref Vector2 value2, out Vector2 result) { result.X = value1.X + value2.X; result.Y = value1.Y + value2.Y; }
        public static Vector2 Subtract(Vector2 value1, Vector2 value2) { Vector2 r; r.X = value1.X - value2.X; r.Y = value1.Y - value2.Y; return r; }
        public static void Subtract(ref Vector2 value1, ref Vector2 value2, out Vector2 result) { result.X = value1.X - value2.X; result.Y = value1.Y - value2.Y; }
        public static Vector2 Multiply(Vector2 value1, Vector2 value2) { Vector2 r; r.X = value1.X * value2.X; r.Y = value1.Y * value2.Y; return r; }
        public static void Multiply(ref Vector2 value1, ref Vector2 value2, out Vector2 result) { result.X = value1.X * value2.X; result.Y = value1.Y * value2.Y; }
        public static Vector2 Multiply(Vector2 value1, float scaleFactor) { Vector2 r; r.X = value1.X * scaleFactor; r.Y = value1.Y * scaleFactor; return r; }
        public static void Multiply(ref Vector2 value1, float scaleFactor, out Vector2 result) { result.X = value1.X * scaleFactor; result.Y = value1.Y * scaleFactor; }
        public static Vector2 Divide(Vector2 value1, Vector2 value2) { Vector2 r; r.X = value1.X / value2.X; r.Y = value1.Y / value2.Y; return r; }
        public static void Divide(ref Vector2 value1, ref Vector2 value2, out Vector2 result) { result.X = value1.X / value2.X; result.Y = value1.Y / value2.Y; }
        public static Vector2 Divide(Vector2 value1, float divider) { float num = 1f / divider; Vector2 r; r.X = value1.X * num; r.Y = value1.Y * num; return r; }
        public static void Divide(ref Vector2 value1, float divider, out Vector2 result) { float num = 1f / divider; result.X = value1.X * num; result.Y = value1.Y * num; }

        public static Vector2 operator -(Vector2 value) { Vector2 r; r.X = -value.X; r.Y = -value.Y; return r; }
        public static bool operator ==(Vector2 value1, Vector2 value2) { return value1.X == value2.X && value1.Y == value2.Y; }
        public static bool operator !=(Vector2 value1, Vector2 value2) { return value1.X != value2.X || value1.Y != value2.Y; }
        public static Vector2 operator +(Vector2 value1, Vector2 value2) { Vector2 r; r.X = value1.X + value2.X; r.Y = value1.Y + value2.Y; return r; }
        public static Vector2 operator -(Vector2 value1, Vector2 value2) { Vector2 r; r.X = value1.X - value2.X; r.Y = value1.Y - value2.Y; return r; }
        public static Vector2 operator *(Vector2 value1, Vector2 value2) { Vector2 r; r.X = value1.X * value2.X; r.Y = value1.Y * value2.Y; return r; }
        public static Vector2 operator *(Vector2 value, float scaleFactor) { Vector2 r; r.X = value.X * scaleFactor; r.Y = value.Y * scaleFactor; return r; }
        public static Vector2 operator *(float scaleFactor, Vector2 value) { Vector2 r; r.X = value.X * scaleFactor; r.Y = value.Y * scaleFactor; return r; }
        public static Vector2 operator /(Vector2 value1, Vector2 value2) { Vector2 r; r.X = value1.X / value2.X; r.Y = value1.Y / value2.Y; return r; }
        public static Vector2 operator /(Vector2 value1, float divider) { float num = 1f / divider; Vector2 r; r.X = value1.X * num; r.Y = value1.Y * num; return r; }
    }
}
