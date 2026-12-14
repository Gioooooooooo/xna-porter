// Microsoft.Xna.Framework.Matrix (row vectors, row-major, as XNA 4.0): fields, properties and the
// affine factories. Projections are in Matrix.Projection.cs; arithmetic, inversion and
// decomposition in Matrix.Ops.cs.
using System;

namespace Microsoft.Xna.Framework
{
    public partial struct Matrix : IEquatable<Matrix>
    {
        public float M11, M12, M13, M14;
        public float M21, M22, M23, M24;
        public float M31, M32, M33, M34;
        public float M41, M42, M43, M44;

        public Matrix(float m11, float m12, float m13, float m14, float m21, float m22, float m23, float m24,
                      float m31, float m32, float m33, float m34, float m41, float m42, float m43, float m44)
        {
            M11 = m11; M12 = m12; M13 = m13; M14 = m14;
            M21 = m21; M22 = m22; M23 = m23; M24 = m24;
            M31 = m31; M32 = m32; M33 = m33; M34 = m34;
            M41 = m41; M42 = m42; M43 = m43; M44 = m44;
        }

        public static Matrix Identity { get { return new Matrix(1f, 0f, 0f, 0f, 0f, 1f, 0f, 0f, 0f, 0f, 1f, 0f, 0f, 0f, 0f, 1f); } }

        public Vector3 Up { get { return new Vector3(M21, M22, M23); } set { M21 = value.X; M22 = value.Y; M23 = value.Z; } }
        public Vector3 Down { get { return new Vector3(-M21, -M22, -M23); } set { M21 = -value.X; M22 = -value.Y; M23 = -value.Z; } }
        public Vector3 Right { get { return new Vector3(M11, M12, M13); } set { M11 = value.X; M12 = value.Y; M13 = value.Z; } }
        public Vector3 Left { get { return new Vector3(-M11, -M12, -M13); } set { M11 = -value.X; M12 = -value.Y; M13 = -value.Z; } }
        public Vector3 Forward { get { return new Vector3(-M31, -M32, -M33); } set { M31 = -value.X; M32 = -value.Y; M33 = -value.Z; } }
        public Vector3 Backward { get { return new Vector3(M31, M32, M33); } set { M31 = value.X; M32 = value.Y; M33 = value.Z; } }
        public Vector3 Translation { get { return new Vector3(M41, M42, M43); } set { M41 = value.X; M42 = value.Y; M43 = value.Z; } }

        public static Matrix CreateTranslation(Vector3 position) { Matrix r; CreateTranslation(ref position, out r); return r; }
        public static void CreateTranslation(ref Vector3 position, out Matrix result)
        {
            result = Identity;
            result.M41 = position.X; result.M42 = position.Y; result.M43 = position.Z;
        }
        public static Matrix CreateTranslation(float xPosition, float yPosition, float zPosition) { Matrix r; CreateTranslation(xPosition, yPosition, zPosition, out r); return r; }
        public static void CreateTranslation(float xPosition, float yPosition, float zPosition, out Matrix result)
        {
            result = Identity;
            result.M41 = xPosition; result.M42 = yPosition; result.M43 = zPosition;
        }
        public static Matrix CreateScale(float xScale, float yScale, float zScale) { Matrix r; CreateScale(xScale, yScale, zScale, out r); return r; }
        public static void CreateScale(float xScale, float yScale, float zScale, out Matrix result)
        {
            result = Identity;
            result.M11 = xScale; result.M22 = yScale; result.M33 = zScale;
        }
        public static Matrix CreateScale(Vector3 scales) { Matrix r; CreateScale(scales.X, scales.Y, scales.Z, out r); return r; }
        public static void CreateScale(ref Vector3 scales, out Matrix result) { CreateScale(scales.X, scales.Y, scales.Z, out result); }
        public static Matrix CreateScale(float scale) { Matrix r; CreateScale(scale, scale, scale, out r); return r; }
        public static void CreateScale(float scale, out Matrix result) { CreateScale(scale, scale, scale, out result); }

        public static Matrix CreateRotationX(float radians) { Matrix r; CreateRotationX(radians, out r); return r; }
        public static void CreateRotationX(float radians, out Matrix result)
        {
            float num = (float)Math.Cos(radians);
            float num2 = (float)Math.Sin(radians);
            result = Identity;
            result.M22 = num; result.M23 = num2; result.M32 = -num2; result.M33 = num;
        }
        public static Matrix CreateRotationY(float radians) { Matrix r; CreateRotationY(radians, out r); return r; }
        public static void CreateRotationY(float radians, out Matrix result)
        {
            float num = (float)Math.Cos(radians);
            float num2 = (float)Math.Sin(radians);
            result = Identity;
            result.M11 = num; result.M13 = -num2; result.M31 = num2; result.M33 = num;
        }
        public static Matrix CreateRotationZ(float radians) { Matrix r; CreateRotationZ(radians, out r); return r; }
        public static void CreateRotationZ(float radians, out Matrix result)
        {
            float num = (float)Math.Cos(radians);
            float num2 = (float)Math.Sin(radians);
            result = Identity;
            result.M11 = num; result.M12 = num2; result.M21 = -num2; result.M22 = num;
        }

        public static Matrix CreateFromAxisAngle(Vector3 axis, float angle) { Matrix r; CreateFromAxisAngle(ref axis, angle, out r); return r; }
        public static void CreateFromAxisAngle(ref Vector3 axis, float angle, out Matrix result)
        {
            float x = axis.X, y = axis.Y, z = axis.Z;
            float num = (float)Math.Sin(angle);
            float num2 = (float)Math.Cos(angle);
            float num3 = x * x, num4 = y * y, num5 = z * z;
            float num6 = x * y, num7 = x * z, num8 = y * z;
            result.M11 = num3 + num2 * (1f - num3);
            result.M12 = num6 - num2 * num6 + num * z;
            result.M13 = num7 - num2 * num7 - num * y;
            result.M14 = 0f;
            result.M21 = num6 - num2 * num6 - num * z;
            result.M22 = num4 + num2 * (1f - num4);
            result.M23 = num8 - num2 * num8 + num * x;
            result.M24 = 0f;
            result.M31 = num7 - num2 * num7 + num * y;
            result.M32 = num8 - num2 * num8 - num * x;
            result.M33 = num5 + num2 * (1f - num5);
            result.M34 = 0f;
            result.M41 = 0f; result.M42 = 0f; result.M43 = 0f; result.M44 = 1f;
        }

        public static Matrix CreateFromQuaternion(Quaternion quaternion) { Matrix r; CreateFromQuaternion(ref quaternion, out r); return r; }
        public static void CreateFromQuaternion(ref Quaternion quaternion, out Matrix result)
        {
            float num = quaternion.X * quaternion.X;
            float num2 = quaternion.Y * quaternion.Y;
            float num3 = quaternion.Z * quaternion.Z;
            float num4 = quaternion.X * quaternion.Y;
            float num5 = quaternion.Z * quaternion.W;
            float num6 = quaternion.Z * quaternion.X;
            float num7 = quaternion.Y * quaternion.W;
            float num8 = quaternion.Y * quaternion.Z;
            float num9 = quaternion.X * quaternion.W;
            result.M11 = 1f - 2f * (num2 + num3);
            result.M12 = 2f * (num4 + num5);
            result.M13 = 2f * (num6 - num7);
            result.M14 = 0f;
            result.M21 = 2f * (num4 - num5);
            result.M22 = 1f - 2f * (num3 + num);
            result.M23 = 2f * (num8 + num9);
            result.M24 = 0f;
            result.M31 = 2f * (num6 + num7);
            result.M32 = 2f * (num8 - num9);
            result.M33 = 1f - 2f * (num2 + num);
            result.M34 = 0f;
            result.M41 = 0f; result.M42 = 0f; result.M43 = 0f; result.M44 = 1f;
        }
        public static Matrix CreateFromYawPitchRoll(float yaw, float pitch, float roll) { Matrix r; CreateFromYawPitchRoll(yaw, pitch, roll, out r); return r; }
        public static void CreateFromYawPitchRoll(float yaw, float pitch, float roll, out Matrix result)
        {
            Quaternion q;
            Quaternion.CreateFromYawPitchRoll(yaw, pitch, roll, out q);
            CreateFromQuaternion(ref q, out result);
        }

        public static Matrix CreateWorld(Vector3 position, Vector3 forward, Vector3 up) { Matrix r; CreateWorld(ref position, ref forward, ref up, out r); return r; }
        public static void CreateWorld(ref Vector3 position, ref Vector3 forward, ref Vector3 up, out Matrix result)
        {
            Vector3 vector = Vector3.Normalize(-forward);
            Vector3 vector2 = Vector3.Normalize(Vector3.Cross(up, vector));
            Vector3 vector3 = Vector3.Cross(vector, vector2);
            result.M11 = vector2.X; result.M12 = vector2.Y; result.M13 = vector2.Z; result.M14 = 0f;
            result.M21 = vector3.X; result.M22 = vector3.Y; result.M23 = vector3.Z; result.M24 = 0f;
            result.M31 = vector.X; result.M32 = vector.Y; result.M33 = vector.Z; result.M34 = 0f;
            result.M41 = position.X; result.M42 = position.Y; result.M43 = position.Z; result.M44 = 1f;
        }

        public static Matrix CreateShadow(Vector3 lightDirection, Plane plane) { Matrix r; CreateShadow(ref lightDirection, ref plane, out r); return r; }
        public static void CreateShadow(ref Vector3 lightDirection, ref Plane plane, out Matrix result)
        {
            Plane p = Plane.Normalize(plane);
            float num = p.Normal.X * lightDirection.X + p.Normal.Y * lightDirection.Y + p.Normal.Z * lightDirection.Z;
            float num2 = -p.Normal.X, num3 = -p.Normal.Y, num4 = -p.Normal.Z, num5 = -p.D;
            result.M11 = num2 * lightDirection.X + num;
            result.M21 = num3 * lightDirection.X;
            result.M31 = num4 * lightDirection.X;
            result.M41 = num5 * lightDirection.X;
            result.M12 = num2 * lightDirection.Y;
            result.M22 = num3 * lightDirection.Y + num;
            result.M32 = num4 * lightDirection.Y;
            result.M42 = num5 * lightDirection.Y;
            result.M13 = num2 * lightDirection.Z;
            result.M23 = num3 * lightDirection.Z;
            result.M33 = num4 * lightDirection.Z + num;
            result.M43 = num5 * lightDirection.Z;
            result.M14 = 0f; result.M24 = 0f; result.M34 = 0f; result.M44 = num;
        }
        public static Matrix CreateReflection(Plane value) { Matrix r; CreateReflection(ref value, out r); return r; }
        public static void CreateReflection(ref Plane value, out Matrix result)
        {
            Plane p = Plane.Normalize(value);
            float x = p.Normal.X, y = p.Normal.Y, z = p.Normal.Z;
            float num = -2f * x, num2 = -2f * y, num3 = -2f * z;
            result.M11 = num * x + 1f; result.M12 = num2 * x; result.M13 = num3 * x; result.M14 = 0f;
            result.M21 = num * y; result.M22 = num2 * y + 1f; result.M23 = num3 * y; result.M24 = 0f;
            result.M31 = num * z; result.M32 = num2 * z; result.M33 = num3 * z + 1f; result.M34 = 0f;
            result.M41 = num * p.D; result.M42 = num2 * p.D; result.M43 = num3 * p.D; result.M44 = 1f;
        }
    }
}
