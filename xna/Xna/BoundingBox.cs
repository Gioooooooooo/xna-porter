// Microsoft.Xna.Framework.BoundingBox and BoundingSphere (XNA 4.0).
using System;
using System.Collections.Generic;

namespace Microsoft.Xna.Framework
{
    public struct BoundingBox : IEquatable<BoundingBox>
    {
        public const int CornerCount = 8;
        public Vector3 Min;
        public Vector3 Max;

        public BoundingBox(Vector3 min, Vector3 max) { Min = min; Max = max; }

        public Vector3[] GetCorners()
        {
            Vector3[] c = new Vector3[8];
            GetCorners(c);
            return c;
        }
        public void GetCorners(Vector3[] corners)
        {
            if (corners == null) throw new ArgumentNullException("corners");
            if (corners.Length < 8) throw new ArgumentOutOfRangeException("corners", "Not enough elements in the array.");
            corners[0] = new Vector3(Min.X, Max.Y, Max.Z);
            corners[1] = new Vector3(Max.X, Max.Y, Max.Z);
            corners[2] = new Vector3(Max.X, Min.Y, Max.Z);
            corners[3] = new Vector3(Min.X, Min.Y, Max.Z);
            corners[4] = new Vector3(Min.X, Max.Y, Min.Z);
            corners[5] = new Vector3(Max.X, Max.Y, Min.Z);
            corners[6] = new Vector3(Max.X, Min.Y, Min.Z);
            corners[7] = new Vector3(Min.X, Min.Y, Min.Z);
        }

        public bool Equals(BoundingBox other) { return Min == other.Min && Max == other.Max; }
        public override bool Equals(object obj) { return obj is BoundingBox && Equals((BoundingBox)obj); }
        public override int GetHashCode() { return Min.GetHashCode() + Max.GetHashCode(); }
        public override string ToString() { return "{Min:" + Min.ToString() + " Max:" + Max.ToString() + "}"; }
        public static bool operator ==(BoundingBox a, BoundingBox b) { return a.Equals(b); }
        public static bool operator !=(BoundingBox a, BoundingBox b) { return !a.Equals(b); }

        public static BoundingBox CreateMerged(BoundingBox original, BoundingBox additional) { BoundingBox r; CreateMerged(ref original, ref additional, out r); return r; }
        public static void CreateMerged(ref BoundingBox original, ref BoundingBox additional, out BoundingBox result)
        {
            Vector3 min, max;
            Vector3.Min(ref original.Min, ref additional.Min, out min);
            Vector3.Max(ref original.Max, ref additional.Max, out max);
            result.Min = min; result.Max = max;
        }
        public static BoundingBox CreateFromSphere(BoundingSphere sphere) { BoundingBox r; CreateFromSphere(ref sphere, out r); return r; }
        public static void CreateFromSphere(ref BoundingSphere sphere, out BoundingBox result)
        {
            result.Min.X = sphere.Center.X - sphere.Radius;
            result.Min.Y = sphere.Center.Y - sphere.Radius;
            result.Min.Z = sphere.Center.Z - sphere.Radius;
            result.Max.X = sphere.Center.X + sphere.Radius;
            result.Max.Y = sphere.Center.Y + sphere.Radius;
            result.Max.Z = sphere.Center.Z + sphere.Radius;
        }
        public static BoundingBox CreateFromPoints(IEnumerable<Vector3> points)
        {
            if (points == null) throw new ArgumentNullException("points");
            bool any = false;
            Vector3 min = new Vector3(float.MaxValue), max = new Vector3(float.MinValue);
            foreach (Vector3 p in points)
            {
                Vector3 v = p;
                Vector3.Min(ref min, ref v, out min);
                Vector3.Max(ref max, ref v, out max);
                any = true;
            }
            if (!any) throw new ArgumentException("You should have at least one point in points.");
            return new BoundingBox(min, max);
        }

        public bool Intersects(BoundingBox box) { bool r; Intersects(ref box, out r); return r; }
        public void Intersects(ref BoundingBox box, out bool result)
        {
            result = !(Max.X < box.Min.X || Min.X > box.Max.X || Max.Y < box.Min.Y || Min.Y > box.Max.Y || Max.Z < box.Min.Z || Min.Z > box.Max.Z);
        }
        public bool Intersects(BoundingSphere sphere) { bool r; Intersects(ref sphere, out r); return r; }
        public void Intersects(ref BoundingSphere sphere, out bool result)
        {
            Vector3 v; float d;
            Vector3.Clamp(ref sphere.Center, ref Min, ref Max, out v);
            Vector3.DistanceSquared(ref sphere.Center, ref v, out d);
            result = d <= sphere.Radius * sphere.Radius;
        }
        public PlaneIntersectionType Intersects(Plane plane) { return plane.Intersects(this); }
        public void Intersects(ref Plane plane, out PlaneIntersectionType result) { result = plane.Intersects(this); }
        public float? Intersects(Ray ray) { return ray.Intersects(this); }
        public void Intersects(ref Ray ray, out float? result) { result = ray.Intersects(this); }
        public bool Intersects(BoundingFrustum frustum)
        {
            if (frustum == null) throw new ArgumentNullException("frustum");
            return frustum.Intersects(this);
        }

        public ContainmentType Contains(BoundingBox box) { ContainmentType r; Contains(ref box, out r); return r; }
        public void Contains(ref BoundingBox box, out ContainmentType result)
        {
            if (Max.X < box.Min.X || Min.X > box.Max.X || Max.Y < box.Min.Y || Min.Y > box.Max.Y || Max.Z < box.Min.Z || Min.Z > box.Max.Z)
                result = ContainmentType.Disjoint;
            else if (Min.X <= box.Min.X && box.Max.X <= Max.X && Min.Y <= box.Min.Y && box.Max.Y <= Max.Y && Min.Z <= box.Min.Z && box.Max.Z <= Max.Z)
                result = ContainmentType.Contains;
            else result = ContainmentType.Intersects;
        }
        public ContainmentType Contains(Vector3 point) { ContainmentType r; Contains(ref point, out r); return r; }
        public void Contains(ref Vector3 point, out ContainmentType result)
        {
            result = (Min.X <= point.X && point.X <= Max.X && Min.Y <= point.Y && point.Y <= Max.Y && Min.Z <= point.Z && point.Z <= Max.Z)
                ? ContainmentType.Contains : ContainmentType.Disjoint;
        }
        public ContainmentType Contains(BoundingSphere sphere) { ContainmentType r; Contains(ref sphere, out r); return r; }
        public void Contains(ref BoundingSphere sphere, out ContainmentType result)
        {
            Vector3 v; float d;
            Vector3.Clamp(ref sphere.Center, ref Min, ref Max, out v);
            Vector3.DistanceSquared(ref sphere.Center, ref v, out d);
            float radius = sphere.Radius;
            if (d > radius * radius) { result = ContainmentType.Disjoint; return; }
            // (XNA compares the X extent twice and never the Z extent; kept as is)
            if (Min.X + radius <= sphere.Center.X && sphere.Center.X <= Max.X - radius && Max.X - Min.X > radius &&
                Min.Y + radius <= sphere.Center.Y && sphere.Center.Y <= Max.Y - radius && Max.Y - Min.Y > radius &&
                Min.Z + radius <= sphere.Center.Z && sphere.Center.Z <= Max.Z - radius && Max.X - Min.X > radius)
                result = ContainmentType.Contains;
            else result = ContainmentType.Intersects;
        }
        public ContainmentType Contains(BoundingFrustum frustum)
        {
            if (frustum == null) throw new ArgumentNullException("frustum");
            if (!frustum.Intersects(this)) return ContainmentType.Disjoint;
            Vector3[] corners = frustum.GetCorners();
            for (int i = 0; i < corners.Length; i++)
                if (Contains(corners[i]) == ContainmentType.Disjoint) return ContainmentType.Intersects;
            return ContainmentType.Contains;
        }
    }

    public struct BoundingSphere : IEquatable<BoundingSphere>
    {
        public Vector3 Center;
        public float Radius;

        public BoundingSphere(Vector3 center, float radius)
        {
            if (radius < 0f) throw new ArgumentException("The radius of a sphere cannot be negative.");
            Center = center; Radius = radius;
        }

        public bool Equals(BoundingSphere other) { return Center == other.Center && Radius == other.Radius; }
        public override bool Equals(object obj) { return obj is BoundingSphere && Equals((BoundingSphere)obj); }
        public override int GetHashCode() { return Center.GetHashCode() + Radius.GetHashCode(); }
        public override string ToString() { return "{Center:" + Center.ToString() + " Radius:" + Radius.ToString() + "}"; }
        public static bool operator ==(BoundingSphere a, BoundingSphere b) { return a.Equals(b); }
        public static bool operator !=(BoundingSphere a, BoundingSphere b) { return !a.Equals(b); }

        public static BoundingSphere CreateMerged(BoundingSphere original, BoundingSphere additional) { BoundingSphere r; CreateMerged(ref original, ref additional, out r); return r; }
        public static void CreateMerged(ref BoundingSphere original, ref BoundingSphere additional, out BoundingSphere result)
        {
            Vector3 vector = additional.Center - original.Center;
            float num = vector.Length();
            float radius = original.Radius, radius2 = additional.Radius;
            if (radius + radius2 >= num)
            {
                if (radius - radius2 >= num) { result = original; return; }
                if (radius2 - radius >= num) { result = additional; return; }
            }
            Vector3 vector2 = vector * (1f / num);
            float num2 = MathHelper.Min(-radius, num - radius2);
            float num3 = (MathHelper.Max(radius, num + radius2) - num2) * 0.5f;
            result.Center = original.Center + vector2 * (num3 + num2);
            result.Radius = num3;
        }
        public static BoundingSphere CreateFromBoundingBox(BoundingBox box) { BoundingSphere r; CreateFromBoundingBox(ref box, out r); return r; }
        public static void CreateFromBoundingBox(ref BoundingBox box, out BoundingSphere result)
        {
            float d;
            Vector3.Lerp(ref box.Min, ref box.Max, 0.5f, out result.Center);
            Vector3.DistanceSquared(ref box.Min, ref box.Max, out d);
            result.Radius = (float)Math.Sqrt(d) * 0.5f;
        }
        public static BoundingSphere CreateFromPoints(IEnumerable<Vector3> points)
        {
            if (points == null) throw new ArgumentNullException("points");
            IEnumerator<Vector3> e = points.GetEnumerator();
            if (!e.MoveNext()) throw new ArgumentException("You should have at least one point in points.");
            Vector3 minX, maxX, minY, maxY, minZ, maxZ;
            minX = maxX = minY = maxY = minZ = maxZ = e.Current;
            foreach (Vector3 p in points)
            {
                if (p.X < minX.X) minX = p;
                if (p.X > maxX.X) maxX = p;
                if (p.Y < minY.Y) minY = p;
                if (p.Y > maxY.Y) maxY = p;
                if (p.Z < minZ.Z) minZ = p;
                if (p.Z > maxZ.Z) maxZ = p;
            }
            float dx, dy, dz;
            Vector3.Distance(ref maxX, ref minX, out dx);
            Vector3.Distance(ref maxY, ref minY, out dy);
            Vector3.Distance(ref maxZ, ref minZ, out dz);
            Vector3 center;
            float radius;
            if (dx > dy)
            {
                if (dx > dz) { Vector3.Lerp(ref maxX, ref minX, 0.5f, out center); radius = dx * 0.5f; }
                else { Vector3.Lerp(ref maxZ, ref minZ, 0.5f, out center); radius = dz * 0.5f; }
            }
            else if (dy > dz) { Vector3.Lerp(ref maxY, ref minY, 0.5f, out center); radius = dy * 0.5f; }
            else { Vector3.Lerp(ref maxZ, ref minZ, 0.5f, out center); radius = dz * 0.5f; }
            foreach (Vector3 p in points)
            {
                Vector3 d;
                d.X = p.X - center.X; d.Y = p.Y - center.Y; d.Z = p.Z - center.Z;
                float len = d.Length();
                if (len > radius)
                {
                    radius = (radius + len) * 0.5f;
                    center += (1f - radius / len) * d;
                }
            }
            BoundingSphere r;
            r.Center = center; r.Radius = radius;
            return r;
        }
        public static BoundingSphere CreateFromFrustum(BoundingFrustum frustum)
        {
            if (frustum == null) throw new ArgumentNullException("frustum");
            return CreateFromPoints(frustum.GetCorners());
        }

        public bool Intersects(BoundingBox box) { bool r; box.Intersects(ref this, out r); return r; }
        public void Intersects(ref BoundingBox box, out bool result) { box.Intersects(ref this, out result); }
        public bool Intersects(BoundingSphere sphere) { bool r; Intersects(ref sphere, out r); return r; }
        public void Intersects(ref BoundingSphere sphere, out bool result)
        {
            float num;
            Vector3.DistanceSquared(ref Center, ref sphere.Center, out num);
            float radius = Radius, radius2 = sphere.Radius;
            result = !(radius * radius + 2f * radius * radius2 + radius2 * radius2 <= num);
        }
        public PlaneIntersectionType Intersects(Plane plane) { return plane.Intersects(this); }
        public void Intersects(ref Plane plane, out PlaneIntersectionType result) { result = plane.Intersects(this); }
        public float? Intersects(Ray ray) { return ray.Intersects(this); }
        public void Intersects(ref Ray ray, out float? result) { result = ray.Intersects(this); }
        public bool Intersects(BoundingFrustum frustum)
        {
            if (frustum == null) throw new ArgumentNullException("frustum");
            return frustum.Intersects(this);
        }

        public ContainmentType Contains(BoundingBox box) { ContainmentType r; Contains(ref box, out r); return r; }
        public void Contains(ref BoundingBox box, out ContainmentType result)
        {
            if (!box.Intersects(this)) { result = ContainmentType.Disjoint; return; }
            float num = Radius * Radius;
            Vector3[] corners = box.GetCorners();
            for (int i = 0; i < 8; i++)
            {
                Vector3 v;
                v.X = Center.X - corners[i].X; v.Y = Center.Y - corners[i].Y; v.Z = Center.Z - corners[i].Z;
                if (v.LengthSquared() > num) { result = ContainmentType.Intersects; return; }
            }
            result = ContainmentType.Contains;
        }
        public ContainmentType Contains(Vector3 point) { ContainmentType r; Contains(ref point, out r); return r; }
        public void Contains(ref Vector3 point, out ContainmentType result)
        {
            float d;
            Vector3.DistanceSquared(ref point, ref Center, out d);
            result = d < Radius * Radius ? ContainmentType.Contains : ContainmentType.Disjoint;
        }
        public ContainmentType Contains(BoundingSphere sphere) { ContainmentType r; Contains(ref sphere, out r); return r; }
        public void Contains(ref BoundingSphere sphere, out ContainmentType result)
        {
            float num;
            Vector3.Distance(ref Center, ref sphere.Center, out num);
            float radius = Radius, radius2 = sphere.Radius;
            if (radius + radius2 < num) result = ContainmentType.Disjoint;
            else if (radius - radius2 < num) result = ContainmentType.Intersects;
            else result = ContainmentType.Contains;
        }
        public ContainmentType Contains(BoundingFrustum frustum)
        {
            if (frustum == null) throw new ArgumentNullException("frustum");
            if (!frustum.Intersects(this)) return ContainmentType.Disjoint;
            float num = Radius * Radius;
            Vector3[] corners = frustum.GetCorners();
            for (int i = 0; i < corners.Length; i++)
            {
                Vector3 v;
                v.X = corners[i].X - Center.X; v.Y = corners[i].Y - Center.Y; v.Z = corners[i].Z - Center.Z;
                if (v.LengthSquared() > num) return ContainmentType.Intersects;
            }
            return ContainmentType.Contains;
        }

        public BoundingSphere Transform(Matrix matrix) { BoundingSphere r; Transform(ref matrix, out r); return r; }
        public void Transform(ref Matrix matrix, out BoundingSphere result)
        {
            Vector3.Transform(ref Center, ref matrix, out result.Center);
            float num4 = matrix.M11 * matrix.M11 + matrix.M12 * matrix.M12 + matrix.M13 * matrix.M13;
            float num3 = matrix.M21 * matrix.M21 + matrix.M22 * matrix.M22 + matrix.M23 * matrix.M23;
            float num2 = matrix.M31 * matrix.M31 + matrix.M32 * matrix.M32 + matrix.M33 * matrix.M33;
            float num = Math.Max(num4, Math.Max(num3, num2));
            result.Radius = Radius * (float)Math.Sqrt(num);
        }
    }
}
