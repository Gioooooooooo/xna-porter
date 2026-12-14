// Microsoft.Xna.Framework.Plane, Ray, ContainmentType and PlaneIntersectionType (XNA 4.0).
using System;

namespace Microsoft.Xna.Framework
{
    public enum ContainmentType { Disjoint = 0, Contains = 1, Intersects = 2 }
    public enum PlaneIntersectionType { Front = 0, Back = 1, Intersecting = 2 }

    public struct Plane : IEquatable<Plane>
    {
        public Vector3 Normal;
        public float D;

        public Plane(float a, float b, float c, float d) { Normal.X = a; Normal.Y = b; Normal.Z = c; D = d; }
        public Plane(Vector3 normal, float d) { Normal = normal; D = d; }
        public Plane(Vector4 value) { Normal.X = value.X; Normal.Y = value.Y; Normal.Z = value.Z; D = value.W; }
        public Plane(Vector3 point1, Vector3 point2, Vector3 point3)
        {
            float num10 = point2.X - point1.X, num9 = point2.Y - point1.Y, num8 = point2.Z - point1.Z;
            float num7 = point3.X - point1.X, num6 = point3.Y - point1.Y, num5 = point3.Z - point1.Z;
            float num4 = num9 * num5 - num8 * num6;
            float num3 = num8 * num7 - num10 * num5;
            float num2 = num10 * num6 - num9 * num7;
            float num11 = num4 * num4 + num3 * num3 + num2 * num2;
            float num = 1f / (float)Math.Sqrt(num11);
            Normal.X = num4 * num; Normal.Y = num3 * num; Normal.Z = num2 * num;
            D = -(Normal.X * point1.X + Normal.Y * point1.Y + Normal.Z * point1.Z);
        }

        public bool Equals(Plane other) { return Normal.X == other.Normal.X && Normal.Y == other.Normal.Y && Normal.Z == other.Normal.Z && D == other.D; }
        public override bool Equals(object obj) { return obj is Plane && Equals((Plane)obj); }
        public override int GetHashCode() { return Normal.GetHashCode() + D.GetHashCode(); }
        public override string ToString() { return "{Normal:" + Normal.ToString() + " D:" + D.ToString() + "}"; }
        public static bool operator ==(Plane lhs, Plane rhs) { return lhs.Equals(rhs); }
        public static bool operator !=(Plane lhs, Plane rhs) { return !lhs.Equals(rhs); }

        public void Normalize()
        {
            float num2 = Normal.X * Normal.X + Normal.Y * Normal.Y + Normal.Z * Normal.Z;
            if (Math.Abs(num2 - 1f) < 1.1920929E-07f) return;
            float num = 1f / (float)Math.Sqrt(num2);
            Normal.X *= num; Normal.Y *= num; Normal.Z *= num; D *= num;
        }
        public static Plane Normalize(Plane value) { Plane r; Normalize(ref value, out r); return r; }
        public static void Normalize(ref Plane value, out Plane result)
        {
            float num2 = value.Normal.X * value.Normal.X + value.Normal.Y * value.Normal.Y + value.Normal.Z * value.Normal.Z;
            if (Math.Abs(num2 - 1f) < 1.1920929E-07f) { result = value; return; }
            float num = 1f / (float)Math.Sqrt(num2);
            result.Normal.X = value.Normal.X * num; result.Normal.Y = value.Normal.Y * num; result.Normal.Z = value.Normal.Z * num;
            result.D = value.D * num;
        }

        public static Plane Transform(Plane plane, Matrix matrix) { Plane r; Transform(ref plane, ref matrix, out r); return r; }
        public static void Transform(ref Plane plane, ref Matrix matrix, out Plane result)
        {
            Matrix m;
            Matrix.Invert(ref matrix, out m);
            float x = plane.Normal.X, y = plane.Normal.Y, z = plane.Normal.Z, d = plane.D;
            result.Normal.X = x * m.M11 + y * m.M12 + z * m.M13 + d * m.M14;
            result.Normal.Y = x * m.M21 + y * m.M22 + z * m.M23 + d * m.M24;
            result.Normal.Z = x * m.M31 + y * m.M32 + z * m.M33 + d * m.M34;
            result.D = x * m.M41 + y * m.M42 + z * m.M43 + d * m.M44;
        }
        public static Plane Transform(Plane plane, Quaternion rotation) { Plane r; Transform(ref plane, ref rotation, out r); return r; }
        public static void Transform(ref Plane plane, ref Quaternion rotation, out Plane result)
        {
            Vector3 n = plane.Normal;
            Vector3.Transform(ref n, ref rotation, out result.Normal);
            result.D = plane.D;
        }

        public float Dot(Vector4 value) { return Normal.X * value.X + Normal.Y * value.Y + Normal.Z * value.Z + D * value.W; }
        public void Dot(ref Vector4 value, out float result) { result = Normal.X * value.X + Normal.Y * value.Y + Normal.Z * value.Z + D * value.W; }
        public float DotCoordinate(Vector3 value) { return Normal.X * value.X + Normal.Y * value.Y + Normal.Z * value.Z + D; }
        public void DotCoordinate(ref Vector3 value, out float result) { result = Normal.X * value.X + Normal.Y * value.Y + Normal.Z * value.Z + D; }
        public float DotNormal(Vector3 value) { return Normal.X * value.X + Normal.Y * value.Y + Normal.Z * value.Z; }
        public void DotNormal(ref Vector3 value, out float result) { result = Normal.X * value.X + Normal.Y * value.Y + Normal.Z * value.Z; }

        public PlaneIntersectionType Intersects(BoundingBox box) { PlaneIntersectionType r; Intersects(ref box, out r); return r; }
        public void Intersects(ref BoundingBox box, out PlaneIntersectionType result)
        {
            Vector3 vector, vector2;
            vector2.X = Normal.X >= 0f ? box.Min.X : box.Max.X;
            vector2.Y = Normal.Y >= 0f ? box.Min.Y : box.Max.Y;
            vector2.Z = Normal.Z >= 0f ? box.Min.Z : box.Max.Z;
            vector.X = Normal.X >= 0f ? box.Max.X : box.Min.X;
            vector.Y = Normal.Y >= 0f ? box.Max.Y : box.Min.Y;
            vector.Z = Normal.Z >= 0f ? box.Max.Z : box.Min.Z;
            float num = Normal.X * vector2.X + Normal.Y * vector2.Y + Normal.Z * vector2.Z;
            if (num + D > 0f) { result = PlaneIntersectionType.Front; return; }
            num = Normal.X * vector.X + Normal.Y * vector.Y + Normal.Z * vector.Z;
            if (num + D < 0f) { result = PlaneIntersectionType.Back; return; }
            result = PlaneIntersectionType.Intersecting;
        }
        public PlaneIntersectionType Intersects(BoundingSphere sphere) { PlaneIntersectionType r; Intersects(ref sphere, out r); return r; }
        public void Intersects(ref BoundingSphere sphere, out PlaneIntersectionType result)
        {
            float num2 = sphere.Center.X * Normal.X + sphere.Center.Y * Normal.Y + sphere.Center.Z * Normal.Z + D;
            if (num2 > sphere.Radius) result = PlaneIntersectionType.Front;
            else if (num2 < -sphere.Radius) result = PlaneIntersectionType.Back;
            else result = PlaneIntersectionType.Intersecting;
        }
        public PlaneIntersectionType Intersects(BoundingFrustum frustum)
        {
            if (frustum == null) throw new ArgumentNullException("frustum");
            return frustum.Intersects(this);
        }
    }

    public struct Ray : IEquatable<Ray>
    {
        public Vector3 Position;
        public Vector3 Direction;

        public Ray(Vector3 position, Vector3 direction) { Position = position; Direction = direction; }

        public bool Equals(Ray other) { return Position == other.Position && Direction == other.Direction; }
        public override bool Equals(object obj) { return obj is Ray && Equals((Ray)obj); }
        public override int GetHashCode() { return Position.GetHashCode() + Direction.GetHashCode(); }
        public override string ToString() { return "{Position:" + Position.ToString() + " Direction:" + Direction.ToString() + "}"; }
        public static bool operator ==(Ray a, Ray b) { return a.Equals(b); }
        public static bool operator !=(Ray a, Ray b) { return !a.Equals(b); }

        public float? Intersects(BoundingBox box) { float? r; Intersects(ref box, out r); return r; }
        public void Intersects(ref BoundingBox box, out float? result)
        {
            result = null;
            float num = 0f, num2 = float.MaxValue;
            if (!Slab(Position.X, Direction.X, box.Min.X, box.Max.X, ref num, ref num2)) return;
            if (!Slab(Position.Y, Direction.Y, box.Min.Y, box.Max.Y, ref num, ref num2)) return;
            if (!Slab(Position.Z, Direction.Z, box.Min.Z, box.Max.Z, ref num, ref num2)) return;
            result = num;
        }
        static bool Slab(float position, float direction, float min, float max, ref float near, ref float far)
        {
            if (Math.Abs(direction) < 1E-06f) return !(position < min || position > max);
            float num3 = 1f / direction;
            float num4 = (min - position) * num3;
            float num5 = (max - position) * num3;
            if (num4 > num5) { float t = num4; num4 = num5; num5 = t; }
            near = MathHelper.Max(num4, near);
            far = MathHelper.Min(num5, far);
            return !(near > far);
        }
        public float? Intersects(Plane plane) { float? r; Intersects(ref plane, out r); return r; }
        public void Intersects(ref Plane plane, out float? result)
        {
            float num = plane.Normal.X * Direction.X + plane.Normal.Y * Direction.Y + plane.Normal.Z * Direction.Z;
            if (Math.Abs(num) < 1E-05f) { result = null; return; }
            float num2 = plane.Normal.X * Position.X + plane.Normal.Y * Position.Y + plane.Normal.Z * Position.Z;
            float num3 = (-plane.D - num2) / num;
            if (num3 < 0f)
            {
                if (num3 < -1E-05f) { result = null; return; }
                result = 0f;
                return;
            }
            result = num3;
        }
        public float? Intersects(BoundingSphere sphere) { float? r; Intersects(ref sphere, out r); return r; }
        public void Intersects(ref BoundingSphere sphere, out float? result)
        {
            float num = sphere.Center.X - Position.X, num2 = sphere.Center.Y - Position.Y, num3 = sphere.Center.Z - Position.Z;
            float num4 = num * num + num2 * num2 + num3 * num3;
            float num5 = sphere.Radius * sphere.Radius;
            if (num4 <= num5) { result = 0f; return; }
            result = null;
            float num6 = num * Direction.X + num2 * Direction.Y + num3 * Direction.Z;
            if (num6 < 0f) return;
            float num7 = num4 - num6 * num6;
            if (num7 > num5) return;
            float num8 = (float)Math.Sqrt(num5 - num7);
            result = num6 - num8;
        }
        public float? Intersects(BoundingFrustum frustum)
        {
            if (frustum == null) throw new ArgumentNullException("frustum");
            return frustum.Intersects(this);
        }
    }
}
