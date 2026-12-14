// Microsoft.Xna.Framework.Vector4: transforms, arithmetic and operators.
using System;

namespace Microsoft.Xna.Framework
{
    public partial struct Vector4
    {
        public static Vector4 Transform(Vector2 position, Matrix matrix) { Vector4 r; Transform(ref position, ref matrix, out r); return r; }
        public static void Transform(ref Vector2 position, ref Matrix matrix, out Vector4 result)
        {
            float num = position.X * matrix.M11 + position.Y * matrix.M21 + matrix.M41;
            float num2 = position.X * matrix.M12 + position.Y * matrix.M22 + matrix.M42;
            float num3 = position.X * matrix.M13 + position.Y * matrix.M23 + matrix.M43;
            float num4 = position.X * matrix.M14 + position.Y * matrix.M24 + matrix.M44;
            result.X = num; result.Y = num2; result.Z = num3; result.W = num4;
        }
        public static Vector4 Transform(Vector3 position, Matrix matrix) { Vector4 r; Transform(ref position, ref matrix, out r); return r; }
        public static void Transform(ref Vector3 position, ref Matrix matrix, out Vector4 result)
        {
            float num = position.X * matrix.M11 + position.Y * matrix.M21 + position.Z * matrix.M31 + matrix.M41;
            float num2 = position.X * matrix.M12 + position.Y * matrix.M22 + position.Z * matrix.M32 + matrix.M42;
            float num3 = position.X * matrix.M13 + position.Y * matrix.M23 + position.Z * matrix.M33 + matrix.M43;
            float num4 = position.X * matrix.M14 + position.Y * matrix.M24 + position.Z * matrix.M34 + matrix.M44;
            result.X = num; result.Y = num2; result.Z = num3; result.W = num4;
        }
        public static Vector4 Transform(Vector4 vector, Matrix matrix) { Vector4 r; Transform(ref vector, ref matrix, out r); return r; }
        public static void Transform(ref Vector4 vector, ref Matrix matrix, out Vector4 result)
        {
            float num = vector.X * matrix.M11 + vector.Y * matrix.M21 + vector.Z * matrix.M31 + vector.W * matrix.M41;
            float num2 = vector.X * matrix.M12 + vector.Y * matrix.M22 + vector.Z * matrix.M32 + vector.W * matrix.M42;
            float num3 = vector.X * matrix.M13 + vector.Y * matrix.M23 + vector.Z * matrix.M33 + vector.W * matrix.M43;
            float num4 = vector.X * matrix.M14 + vector.Y * matrix.M24 + vector.Z * matrix.M34 + vector.W * matrix.M44;
            result.X = num; result.Y = num2; result.Z = num3; result.W = num4;
        }

        // rotation by a quaternion, in XNA's expanded form
        static void Rotate(float x, float y, float z, ref Quaternion rotation, out float rx, out float ry, out float rz)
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
            rx = x * (1f - num10 - num12) + y * (num8 - num6) + z * (num9 + num5);
            ry = x * (num8 + num6) + y * (1f - num7 - num12) + z * (num11 - num4);
            rz = x * (num9 - num5) + y * (num11 + num4) + z * (1f - num7 - num10);
        }
        public static Vector4 Transform(Vector2 value, Quaternion rotation) { Vector4 r; Transform(ref value, ref rotation, out r); return r; }
        public static void Transform(ref Vector2 value, ref Quaternion rotation, out Vector4 result)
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
            float x = value.X * (1f - num10 - num12) + value.Y * (num8 - num6);
            float y = value.X * (num8 + num6) + value.Y * (1f - num7 - num12);
            float z = value.X * (num9 - num5) + value.Y * (num11 + num4);
            result.X = x; result.Y = y; result.Z = z; result.W = 1f;
        }
        public static Vector4 Transform(Vector3 value, Quaternion rotation) { Vector4 r; Transform(ref value, ref rotation, out r); return r; }
        public static void Transform(ref Vector3 value, ref Quaternion rotation, out Vector4 result)
        {
            float x, y, z;
            Rotate(value.X, value.Y, value.Z, ref rotation, out x, out y, out z);
            result.X = x; result.Y = y; result.Z = z; result.W = 1f;
        }
        public static Vector4 Transform(Vector4 value, Quaternion rotation) { Vector4 r; Transform(ref value, ref rotation, out r); return r; }
        public static void Transform(ref Vector4 value, ref Quaternion rotation, out Vector4 result)
        {
            float x, y, z;
            Rotate(value.X, value.Y, value.Z, ref rotation, out x, out y, out z);
            result.X = x; result.Y = y; result.Z = z; result.W = value.W;
        }

        public static void Transform(Vector4[] sourceArray, ref Matrix matrix, Vector4[] destinationArray)
        {
            MathHelper.CheckArrays(sourceArray, destinationArray);
            for (int i = 0; i < sourceArray.Length; i++) Transform(ref sourceArray[i], ref matrix, out destinationArray[i]);
        }
        public static void Transform(Vector4[] sourceArray, int sourceIndex, ref Matrix matrix, Vector4[] destinationArray, int destinationIndex, int length)
        {
            MathHelper.CheckRanges(sourceArray, sourceIndex, destinationArray, destinationIndex, length);
            for (int i = 0; i < length; i++) Transform(ref sourceArray[sourceIndex + i], ref matrix, out destinationArray[destinationIndex + i]);
        }
        public static void Transform(Vector4[] sourceArray, ref Quaternion rotation, Vector4[] destinationArray)
        {
            MathHelper.CheckArrays(sourceArray, destinationArray);
            for (int i = 0; i < sourceArray.Length; i++) Transform(ref sourceArray[i], ref rotation, out destinationArray[i]);
        }
        public static void Transform(Vector4[] sourceArray, int sourceIndex, ref Quaternion rotation, Vector4[] destinationArray, int destinationIndex, int length)
        {
            MathHelper.CheckRanges(sourceArray, sourceIndex, destinationArray, destinationIndex, length);
            for (int i = 0; i < length; i++) Transform(ref sourceArray[sourceIndex + i], ref rotation, out destinationArray[destinationIndex + i]);
        }

        public static Vector4 Negate(Vector4 value) { Vector4 r; Negate(ref value, out r); return r; }
        public static void Negate(ref Vector4 value, out Vector4 result) { result.X = -value.X; result.Y = -value.Y; result.Z = -value.Z; result.W = -value.W; }
        public static Vector4 Add(Vector4 value1, Vector4 value2) { Vector4 r; Add(ref value1, ref value2, out r); return r; }
        public static void Add(ref Vector4 value1, ref Vector4 value2, out Vector4 result)
        { result.X = value1.X + value2.X; result.Y = value1.Y + value2.Y; result.Z = value1.Z + value2.Z; result.W = value1.W + value2.W; }
        public static Vector4 Subtract(Vector4 value1, Vector4 value2) { Vector4 r; Subtract(ref value1, ref value2, out r); return r; }
        public static void Subtract(ref Vector4 value1, ref Vector4 value2, out Vector4 result)
        { result.X = value1.X - value2.X; result.Y = value1.Y - value2.Y; result.Z = value1.Z - value2.Z; result.W = value1.W - value2.W; }
        public static Vector4 Multiply(Vector4 value1, Vector4 value2) { Vector4 r; Multiply(ref value1, ref value2, out r); return r; }
        public static void Multiply(ref Vector4 value1, ref Vector4 value2, out Vector4 result)
        { result.X = value1.X * value2.X; result.Y = value1.Y * value2.Y; result.Z = value1.Z * value2.Z; result.W = value1.W * value2.W; }
        public static Vector4 Multiply(Vector4 value1, float scaleFactor) { Vector4 r; Multiply(ref value1, scaleFactor, out r); return r; }
        public static void Multiply(ref Vector4 value1, float scaleFactor, out Vector4 result)
        { result.X = value1.X * scaleFactor; result.Y = value1.Y * scaleFactor; result.Z = value1.Z * scaleFactor; result.W = value1.W * scaleFactor; }
        public static Vector4 Divide(Vector4 value1, Vector4 value2) { Vector4 r; Divide(ref value1, ref value2, out r); return r; }
        public static void Divide(ref Vector4 value1, ref Vector4 value2, out Vector4 result)
        { result.X = value1.X / value2.X; result.Y = value1.Y / value2.Y; result.Z = value1.Z / value2.Z; result.W = value1.W / value2.W; }
        public static Vector4 Divide(Vector4 value1, float divider) { Vector4 r; Divide(ref value1, divider, out r); return r; }
        public static void Divide(ref Vector4 value1, float divider, out Vector4 result)
        {
            float num = 1f / divider;
            result.X = value1.X * num; result.Y = value1.Y * num; result.Z = value1.Z * num; result.W = value1.W * num;
        }

        public static Vector4 operator -(Vector4 value) { Vector4 r; Negate(ref value, out r); return r; }
        public static bool operator ==(Vector4 value1, Vector4 value2) { return value1.X == value2.X && value1.Y == value2.Y && value1.Z == value2.Z && value1.W == value2.W; }
        public static bool operator !=(Vector4 value1, Vector4 value2) { return value1.X != value2.X || value1.Y != value2.Y || value1.Z != value2.Z || value1.W != value2.W; }
        public static Vector4 operator +(Vector4 value1, Vector4 value2) { Vector4 r; Add(ref value1, ref value2, out r); return r; }
        public static Vector4 operator -(Vector4 value1, Vector4 value2) { Vector4 r; Subtract(ref value1, ref value2, out r); return r; }
        public static Vector4 operator *(Vector4 value1, Vector4 value2) { Vector4 r; Multiply(ref value1, ref value2, out r); return r; }
        public static Vector4 operator *(Vector4 value1, float scaleFactor) { Vector4 r; Multiply(ref value1, scaleFactor, out r); return r; }
        public static Vector4 operator *(float scaleFactor, Vector4 value1) { Vector4 r; Multiply(ref value1, scaleFactor, out r); return r; }
        public static Vector4 operator /(Vector4 value1, Vector4 value2) { Vector4 r; Divide(ref value1, ref value2, out r); return r; }
        public static Vector4 operator /(Vector4 value1, float divider) { Vector4 r; Divide(ref value1, divider, out r); return r; }
    }
}
