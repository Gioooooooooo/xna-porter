// Microsoft.Xna.Framework.Quaternion, the complete XNA 4.0 surface (see Vector2.cs for the rules).
using System;

namespace Microsoft.Xna.Framework
{
    public struct Quaternion : IEquatable<Quaternion>
    {
        public float X;
        public float Y;
        public float Z;
        public float W;

        public Quaternion(float x, float y, float z, float w) { X = x; Y = y; Z = z; W = w; }
        public Quaternion(Vector3 vectorPart, float scalarPart) { X = vectorPart.X; Y = vectorPart.Y; Z = vectorPart.Z; W = scalarPart; }

        public static Quaternion Identity { get { return new Quaternion(0f, 0f, 0f, 1f); } }

        public override string ToString() { return "{X:" + X.ToString() + " Y:" + Y.ToString() + " Z:" + Z.ToString() + " W:" + W.ToString() + "}"; }
        public bool Equals(Quaternion other) { return X == other.X && Y == other.Y && Z == other.Z && W == other.W; }
        public override bool Equals(object obj) { return obj is Quaternion && Equals((Quaternion)obj); }
        public override int GetHashCode() { return X.GetHashCode() + Y.GetHashCode() + Z.GetHashCode() + W.GetHashCode(); }

        public float LengthSquared() { return X * X + Y * Y + Z * Z + W * W; }
        public float Length() { float num = X * X + Y * Y + Z * Z + W * W; return (float)Math.Sqrt(num); }
        public void Normalize()
        {
            float num = X * X + Y * Y + Z * Z + W * W;
            float num2 = 1f / (float)Math.Sqrt(num);
            X *= num2; Y *= num2; Z *= num2; W *= num2;
        }
        public static Quaternion Normalize(Quaternion quaternion) { Quaternion r; Normalize(ref quaternion, out r); return r; }
        public static void Normalize(ref Quaternion quaternion, out Quaternion result)
        {
            float num = quaternion.X * quaternion.X + quaternion.Y * quaternion.Y + quaternion.Z * quaternion.Z + quaternion.W * quaternion.W;
            float num2 = 1f / (float)Math.Sqrt(num);
            result.X = quaternion.X * num2; result.Y = quaternion.Y * num2; result.Z = quaternion.Z * num2; result.W = quaternion.W * num2;
        }
        public void Conjugate() { X = -X; Y = -Y; Z = -Z; }
        public static Quaternion Conjugate(Quaternion value) { Quaternion r; Conjugate(ref value, out r); return r; }
        public static void Conjugate(ref Quaternion value, out Quaternion result) { result.X = -value.X; result.Y = -value.Y; result.Z = -value.Z; result.W = value.W; }
        public static Quaternion Inverse(Quaternion quaternion) { Quaternion r; Inverse(ref quaternion, out r); return r; }
        public static void Inverse(ref Quaternion quaternion, out Quaternion result)
        {
            float num = quaternion.X * quaternion.X + quaternion.Y * quaternion.Y + quaternion.Z * quaternion.Z + quaternion.W * quaternion.W;
            float num2 = 1f / num;
            result.X = -quaternion.X * num2; result.Y = -quaternion.Y * num2; result.Z = -quaternion.Z * num2; result.W = quaternion.W * num2;
        }

        public static Quaternion CreateFromAxisAngle(Vector3 axis, float angle) { Quaternion r; CreateFromAxisAngle(ref axis, angle, out r); return r; }
        public static void CreateFromAxisAngle(ref Vector3 axis, float angle, out Quaternion result)
        {
            float num = angle * 0.5f;
            float num2 = (float)Math.Sin(num);
            float w = (float)Math.Cos(num);
            result.X = axis.X * num2; result.Y = axis.Y * num2; result.Z = axis.Z * num2; result.W = w;
        }
        public static Quaternion CreateFromYawPitchRoll(float yaw, float pitch, float roll) { Quaternion r; CreateFromYawPitchRoll(yaw, pitch, roll, out r); return r; }
        public static void CreateFromYawPitchRoll(float yaw, float pitch, float roll, out Quaternion result)
        {
            float num = roll * 0.5f;
            float num2 = (float)Math.Sin(num);
            float num3 = (float)Math.Cos(num);
            float num4 = pitch * 0.5f;
            float num5 = (float)Math.Sin(num4);
            float num6 = (float)Math.Cos(num4);
            float num7 = yaw * 0.5f;
            float num8 = (float)Math.Sin(num7);
            float num9 = (float)Math.Cos(num7);
            result.X = num9 * num5 * num3 + num8 * num6 * num2;
            result.Y = num8 * num6 * num3 - num9 * num5 * num2;
            result.Z = num9 * num6 * num2 - num8 * num5 * num3;
            result.W = num9 * num6 * num3 + num8 * num5 * num2;
        }
        public static Quaternion CreateFromRotationMatrix(Matrix matrix) { Quaternion r; CreateFromRotationMatrix(ref matrix, out r); return r; }
        public static void CreateFromRotationMatrix(ref Matrix matrix, out Quaternion result)
        {
            float num = matrix.M11 + matrix.M22 + matrix.M33;
            if (num > 0f)
            {
                float num2 = (float)Math.Sqrt(num + 1f);
                result.W = num2 * 0.5f;
                num2 = 0.5f / num2;
                result.X = (matrix.M23 - matrix.M32) * num2;
                result.Y = (matrix.M31 - matrix.M13) * num2;
                result.Z = (matrix.M12 - matrix.M21) * num2;
            }
            else if (matrix.M11 >= matrix.M22 && matrix.M11 >= matrix.M33)
            {
                float num3 = (float)Math.Sqrt(1f + matrix.M11 - matrix.M22 - matrix.M33);
                float num4 = 0.5f / num3;
                result.X = 0.5f * num3;
                result.Y = (matrix.M12 + matrix.M21) * num4;
                result.Z = (matrix.M13 + matrix.M31) * num4;
                result.W = (matrix.M23 - matrix.M32) * num4;
            }
            else if (matrix.M22 > matrix.M33)
            {
                float num5 = (float)Math.Sqrt(1f + matrix.M22 - matrix.M11 - matrix.M33);
                float num6 = 0.5f / num5;
                result.X = (matrix.M21 + matrix.M12) * num6;
                result.Y = 0.5f * num5;
                result.Z = (matrix.M32 + matrix.M23) * num6;
                result.W = (matrix.M31 - matrix.M13) * num6;
            }
            else
            {
                float num7 = (float)Math.Sqrt(1f + matrix.M33 - matrix.M11 - matrix.M22);
                float num8 = 0.5f / num7;
                result.X = (matrix.M31 + matrix.M13) * num8;
                result.Y = (matrix.M32 + matrix.M23) * num8;
                result.Z = 0.5f * num7;
                result.W = (matrix.M12 - matrix.M21) * num8;
            }
        }

        public static float Dot(Quaternion quaternion1, Quaternion quaternion2) { return quaternion1.X * quaternion2.X + quaternion1.Y * quaternion2.Y + quaternion1.Z * quaternion2.Z + quaternion1.W * quaternion2.W; }
        public static void Dot(ref Quaternion quaternion1, ref Quaternion quaternion2, out float result) { result = quaternion1.X * quaternion2.X + quaternion1.Y * quaternion2.Y + quaternion1.Z * quaternion2.Z + quaternion1.W * quaternion2.W; }

        public static Quaternion Slerp(Quaternion quaternion1, Quaternion quaternion2, float amount) { Quaternion r; Slerp(ref quaternion1, ref quaternion2, amount, out r); return r; }
        public static void Slerp(ref Quaternion quaternion1, ref Quaternion quaternion2, float amount, out Quaternion result)
        {
            float num = amount;
            float num2 = quaternion1.X * quaternion2.X + quaternion1.Y * quaternion2.Y + quaternion1.Z * quaternion2.Z + quaternion1.W * quaternion2.W;
            bool flag = false;
            if (num2 < 0f) { flag = true; num2 = -num2; }
            float num3, num4;
            if (num2 > 0.999999f)
            {
                num3 = 1f - num;
                num4 = flag ? -num : num;
            }
            else
            {
                float num5 = (float)Math.Acos(num2);
                float num6 = (float)(1.0 / Math.Sin(num5));
                num3 = (float)Math.Sin((1f - num) * num5) * num6;
                num4 = flag ? (float)(-Math.Sin(num * num5)) * num6 : (float)Math.Sin(num * num5) * num6;
            }
            result.X = num3 * quaternion1.X + num4 * quaternion2.X;
            result.Y = num3 * quaternion1.Y + num4 * quaternion2.Y;
            result.Z = num3 * quaternion1.Z + num4 * quaternion2.Z;
            result.W = num3 * quaternion1.W + num4 * quaternion2.W;
        }
        public static Quaternion Lerp(Quaternion quaternion1, Quaternion quaternion2, float amount) { Quaternion r; Lerp(ref quaternion1, ref quaternion2, amount, out r); return r; }
        public static void Lerp(ref Quaternion quaternion1, ref Quaternion quaternion2, float amount, out Quaternion result)
        {
            float num = amount;
            float num2 = 1f - num;
            float num5 = quaternion1.X * quaternion2.X + quaternion1.Y * quaternion2.Y + quaternion1.Z * quaternion2.Z + quaternion1.W * quaternion2.W;
            Quaternion q;
            if (num5 >= 0f)
            {
                q.X = num2 * quaternion1.X + num * quaternion2.X;
                q.Y = num2 * quaternion1.Y + num * quaternion2.Y;
                q.Z = num2 * quaternion1.Z + num * quaternion2.Z;
                q.W = num2 * quaternion1.W + num * quaternion2.W;
            }
            else
            {
                q.X = num2 * quaternion1.X - num * quaternion2.X;
                q.Y = num2 * quaternion1.Y - num * quaternion2.Y;
                q.Z = num2 * quaternion1.Z - num * quaternion2.Z;
                q.W = num2 * quaternion1.W - num * quaternion2.W;
            }
            float num4 = q.X * q.X + q.Y * q.Y + q.Z * q.Z + q.W * q.W;
            float num3 = 1f / (float)Math.Sqrt(num4);
            result.X = q.X * num3; result.Y = q.Y * num3; result.Z = q.Z * num3; result.W = q.W * num3;
        }

        public static Quaternion Concatenate(Quaternion value1, Quaternion value2) { Quaternion r; Concatenate(ref value1, ref value2, out r); return r; }
        public static void Concatenate(ref Quaternion value1, ref Quaternion value2, out Quaternion result)
        {
            float x = value2.X, y = value2.Y, z = value2.Z, w = value2.W;
            float x2 = value1.X, y2 = value1.Y, z2 = value1.Z, w2 = value1.W;
            float num = y * z2 - z * y2;
            float num2 = z * x2 - x * z2;
            float num3 = x * y2 - y * x2;
            float num4 = x * x2 + y * y2 + z * z2;
            result.X = x * w2 + x2 * w + num;
            result.Y = y * w2 + y2 * w + num2;
            result.Z = z * w2 + z2 * w + num3;
            result.W = w * w2 - num4;
        }

        public static Quaternion Negate(Quaternion quaternion) { Quaternion r; Negate(ref quaternion, out r); return r; }
        public static void Negate(ref Quaternion quaternion, out Quaternion result) { result.X = -quaternion.X; result.Y = -quaternion.Y; result.Z = -quaternion.Z; result.W = -quaternion.W; }
        public static Quaternion Add(Quaternion quaternion1, Quaternion quaternion2) { Quaternion r; Add(ref quaternion1, ref quaternion2, out r); return r; }
        public static void Add(ref Quaternion a, ref Quaternion b, out Quaternion result) { result.X = a.X + b.X; result.Y = a.Y + b.Y; result.Z = a.Z + b.Z; result.W = a.W + b.W; }
        public static Quaternion Subtract(Quaternion quaternion1, Quaternion quaternion2) { Quaternion r; Subtract(ref quaternion1, ref quaternion2, out r); return r; }
        public static void Subtract(ref Quaternion a, ref Quaternion b, out Quaternion result) { result.X = a.X - b.X; result.Y = a.Y - b.Y; result.Z = a.Z - b.Z; result.W = a.W - b.W; }
        public static Quaternion Multiply(Quaternion quaternion1, Quaternion quaternion2) { Quaternion r; Multiply(ref quaternion1, ref quaternion2, out r); return r; }
        public static void Multiply(ref Quaternion quaternion1, ref Quaternion quaternion2, out Quaternion result)
        {
            float x = quaternion1.X, y = quaternion1.Y, z = quaternion1.Z, w = quaternion1.W;
            float num4 = quaternion2.X, num3 = quaternion2.Y, num2 = quaternion2.Z, num = quaternion2.W;
            float num12 = y * num2 - z * num3;
            float num11 = z * num4 - x * num2;
            float num10 = x * num3 - y * num4;
            float num9 = x * num4 + y * num3 + z * num2;
            result.X = x * num + num4 * w + num12;
            result.Y = y * num + num3 * w + num11;
            result.Z = z * num + num2 * w + num10;
            result.W = w * num - num9;
        }
        public static Quaternion Multiply(Quaternion quaternion1, float scaleFactor) { Quaternion r; Multiply(ref quaternion1, scaleFactor, out r); return r; }
        public static void Multiply(ref Quaternion q, float scaleFactor, out Quaternion result)
        { result.X = q.X * scaleFactor; result.Y = q.Y * scaleFactor; result.Z = q.Z * scaleFactor; result.W = q.W * scaleFactor; }
        public static Quaternion Divide(Quaternion quaternion1, Quaternion quaternion2) { Quaternion r; Divide(ref quaternion1, ref quaternion2, out r); return r; }
        public static void Divide(ref Quaternion quaternion1, ref Quaternion quaternion2, out Quaternion result)
        {
            float x = quaternion1.X, y = quaternion1.Y, z = quaternion1.Z, w = quaternion1.W;
            float num14 = quaternion2.X * quaternion2.X + quaternion2.Y * quaternion2.Y + quaternion2.Z * quaternion2.Z + quaternion2.W * quaternion2.W;
            float num5 = 1f / num14;
            float num4 = -quaternion2.X * num5;
            float num3 = -quaternion2.Y * num5;
            float num2 = -quaternion2.Z * num5;
            float num = quaternion2.W * num5;
            float num13 = y * num2 - z * num3;
            float num12 = z * num4 - x * num2;
            float num11 = x * num3 - y * num4;
            float num10 = x * num4 + y * num3 + z * num2;
            result.X = x * num + num4 * w + num13;
            result.Y = y * num + num3 * w + num12;
            result.Z = z * num + num2 * w + num11;
            result.W = w * num - num10;
        }

        public static Quaternion operator -(Quaternion quaternion) { Quaternion r; Negate(ref quaternion, out r); return r; }
        public static bool operator ==(Quaternion a, Quaternion b) { return a.X == b.X && a.Y == b.Y && a.Z == b.Z && a.W == b.W; }
        public static bool operator !=(Quaternion a, Quaternion b) { return a.X != b.X || a.Y != b.Y || a.Z != b.Z || a.W != b.W; }
        public static Quaternion operator +(Quaternion a, Quaternion b) { Quaternion r; Add(ref a, ref b, out r); return r; }
        public static Quaternion operator -(Quaternion a, Quaternion b) { Quaternion r; Subtract(ref a, ref b, out r); return r; }
        public static Quaternion operator *(Quaternion a, Quaternion b) { Quaternion r; Multiply(ref a, ref b, out r); return r; }
        public static Quaternion operator *(Quaternion a, float scaleFactor) { Quaternion r; Multiply(ref a, scaleFactor, out r); return r; }
        public static Quaternion operator /(Quaternion a, Quaternion b) { Quaternion r; Divide(ref a, ref b, out r); return r; }
    }
}
