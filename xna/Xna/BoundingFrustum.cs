// Microsoft.Xna.Framework.BoundingFrustum (XNA 4.0). Planes point outwards (Front = outside),
// extracted from the view-projection matrix as XNA does; corners 0-3 on the near plane and 4-7
// on the far plane, each set top-left, top-right, bottom-right, bottom-left. Box, sphere and
// frustum tests use the frustum's planes (XNA uses GJK there; the plane tests agree except
// that a box or sphere just outside a frustum edge can report Intersects).
using System;

namespace Microsoft.Xna.Framework
{
    public class BoundingFrustum : IEquatable<BoundingFrustum>
    {
        public const int CornerCount = 8;
        private Matrix matrix;
        private readonly Plane[] planes = new Plane[6];       // near, far, left, right, top, bottom
        private readonly Vector3[] corners = new Vector3[8];

        public BoundingFrustum(Matrix value) { SetMatrix(ref value); }

        public Matrix Matrix { get { return matrix; } set { SetMatrix(ref value); } }
        public Plane Near { get { return planes[0]; } }
        public Plane Far { get { return planes[1]; } }
        public Plane Left { get { return planes[2]; } }
        public Plane Right { get { return planes[3]; } }
        public Plane Top { get { return planes[4]; } }
        public Plane Bottom { get { return planes[5]; } }

        void SetMatrix(ref Matrix value)
        {
            matrix = value;
            planes[2].Normal.X = -value.M14 - value.M11; planes[2].Normal.Y = -value.M24 - value.M21; planes[2].Normal.Z = -value.M34 - value.M31; planes[2].D = -value.M44 - value.M41;
            planes[3].Normal.X = -value.M14 + value.M11; planes[3].Normal.Y = -value.M24 + value.M21; planes[3].Normal.Z = -value.M34 + value.M31; planes[3].D = -value.M44 + value.M41;
            planes[4].Normal.X = -value.M14 + value.M12; planes[4].Normal.Y = -value.M24 + value.M22; planes[4].Normal.Z = -value.M34 + value.M32; planes[4].D = -value.M44 + value.M42;
            planes[5].Normal.X = -value.M14 - value.M12; planes[5].Normal.Y = -value.M24 - value.M22; planes[5].Normal.Z = -value.M34 - value.M32; planes[5].D = -value.M44 - value.M42;
            planes[0].Normal.X = -value.M13; planes[0].Normal.Y = -value.M23; planes[0].Normal.Z = -value.M33; planes[0].D = -value.M43;
            planes[1].Normal.X = -value.M14 + value.M13; planes[1].Normal.Y = -value.M24 + value.M23; planes[1].Normal.Z = -value.M34 + value.M33; planes[1].D = -value.M44 + value.M43;
            for (int i = 0; i < 6; i++)
            {
                float num = planes[i].Normal.Length();
                planes[i].Normal = planes[i].Normal / num;
                planes[i].D /= num;
            }
            Ray ray = IntersectionLine(ref planes[0], ref planes[2]);
            corners[0] = Intersection(ref planes[4], ref ray);
            corners[3] = Intersection(ref planes[5], ref ray);
            ray = IntersectionLine(ref planes[3], ref planes[0]);
            corners[1] = Intersection(ref planes[4], ref ray);
            corners[2] = Intersection(ref planes[5], ref ray);
            ray = IntersectionLine(ref planes[2], ref planes[1]);
            corners[4] = Intersection(ref planes[4], ref ray);
            corners[7] = Intersection(ref planes[5], ref ray);
            ray = IntersectionLine(ref planes[1], ref planes[3]);
            corners[5] = Intersection(ref planes[4], ref ray);
            corners[6] = Intersection(ref planes[5], ref ray);
        }

        static Ray IntersectionLine(ref Plane p1, ref Plane p2)
        {
            Ray result;
            result.Direction = Vector3.Cross(p1.Normal, p2.Normal);
            float num = result.Direction.LengthSquared();
            result.Position = Vector3.Cross(-p1.D * p2.Normal + p2.D * p1.Normal, result.Direction) / num;
            return result;
        }
        static Vector3 Intersection(ref Plane plane, ref Ray ray)
        {
            float num = (-plane.D - Vector3.Dot(plane.Normal, ray.Position)) / Vector3.Dot(plane.Normal, ray.Direction);
            return ray.Position + ray.Direction * num;
        }

        public Vector3[] GetCorners() { Vector3[] c = new Vector3[8]; GetCorners(c); return c; }
        public void GetCorners(Vector3[] corners)
        {
            if (corners == null) throw new ArgumentNullException("corners");
            if (corners.Length < 8) throw new ArgumentOutOfRangeException("corners", "Not enough elements in the array.");
            for (int i = 0; i < 8; i++) corners[i] = this.corners[i];
        }

        public bool Equals(BoundingFrustum other) { return (object)other != null && matrix == other.matrix; }
        public override bool Equals(object obj) { return Equals(obj as BoundingFrustum); }
        public override int GetHashCode() { return matrix.GetHashCode(); }
        public static bool operator ==(BoundingFrustum a, BoundingFrustum b)
        {
            if ((object)a == null) return (object)b == null;
            return a.Equals(b);
        }
        public static bool operator !=(BoundingFrustum a, BoundingFrustum b) { return !(a == b); }
        public override string ToString()
        {
            return "{Near:" + planes[0].ToString() + " Far:" + planes[1].ToString() + " Left:" + planes[2].ToString() + " Right:" + planes[3].ToString() +
                   " Top:" + planes[4].ToString() + " Bottom:" + planes[5].ToString() + "}";
        }

        public ContainmentType Contains(Vector3 point) { ContainmentType r; Contains(ref point, out r); return r; }
        public void Contains(ref Vector3 point, out ContainmentType result)
        {
            for (int i = 0; i < 6; i++)
            {
                Plane p = planes[i];
                if (p.Normal.X * point.X + p.Normal.Y * point.Y + p.Normal.Z * point.Z + p.D > 1E-05f) { result = ContainmentType.Disjoint; return; }
            }
            result = ContainmentType.Contains;
        }
        public ContainmentType Contains(BoundingBox box) { ContainmentType r; Contains(ref box, out r); return r; }
        public void Contains(ref BoundingBox box, out ContainmentType result)
        {
            bool intersects = false;
            for (int i = 0; i < 6; i++)
            {
                PlaneIntersectionType t;
                planes[i].Intersects(ref box, out t);
                if (t == PlaneIntersectionType.Front) { result = ContainmentType.Disjoint; return; }
                if (t == PlaneIntersectionType.Intersecting) intersects = true;
            }
            result = intersects ? ContainmentType.Intersects : ContainmentType.Contains;
        }
        public ContainmentType Contains(BoundingSphere sphere) { ContainmentType r; Contains(ref sphere, out r); return r; }
        public void Contains(ref BoundingSphere sphere, out ContainmentType result)
        {
            bool intersects = false;
            for (int i = 0; i < 6; i++)
            {
                Plane p = planes[i];
                float num2 = p.Normal.X * sphere.Center.X + p.Normal.Y * sphere.Center.Y + p.Normal.Z * sphere.Center.Z + p.D;
                if (num2 > sphere.Radius) { result = ContainmentType.Disjoint; return; }
                if (num2 > -sphere.Radius) intersects = true;
            }
            result = intersects ? ContainmentType.Intersects : ContainmentType.Contains;
        }
        public ContainmentType Contains(BoundingFrustum frustum)
        {
            if (frustum == null) throw new ArgumentNullException("frustum");
            if (frustum == this) return ContainmentType.Contains;
            bool intersects = false;
            for (int i = 0; i < 6; i++)
            {
                PlaneIntersectionType t = frustum.Intersects(planes[i]);
                if (t == PlaneIntersectionType.Front) return ContainmentType.Disjoint;
                if (t == PlaneIntersectionType.Intersecting) intersects = true;
            }
            return intersects ? ContainmentType.Intersects : ContainmentType.Contains;
        }

        public bool Intersects(BoundingBox box) { bool r; Intersects(ref box, out r); return r; }
        public void Intersects(ref BoundingBox box, out bool result) { ContainmentType c; Contains(ref box, out c); result = c != ContainmentType.Disjoint; }
        public bool Intersects(BoundingSphere sphere) { bool r; Intersects(ref sphere, out r); return r; }
        public void Intersects(ref BoundingSphere sphere, out bool result) { ContainmentType c; Contains(ref sphere, out c); result = c != ContainmentType.Disjoint; }
        public bool Intersects(BoundingFrustum frustum) { return Contains(frustum) != ContainmentType.Disjoint; }
        public PlaneIntersectionType Intersects(Plane plane) { PlaneIntersectionType r; Intersects(ref plane, out r); return r; }
        public void Intersects(ref Plane plane, out PlaneIntersectionType result)
        {
            int num = 0;
            for (int i = 0; i < 8; i++)
            {
                float d = corners[i].X * plane.Normal.X + corners[i].Y * plane.Normal.Y + corners[i].Z * plane.Normal.Z;
                if (d + plane.D > 0f) num |= 1; else num |= 2;
                if (num == 3) { result = PlaneIntersectionType.Intersecting; return; }
            }
            result = num == 1 ? PlaneIntersectionType.Front : PlaneIntersectionType.Back;
        }
        public float? Intersects(Ray ray) { float? r; Intersects(ref ray, out r); return r; }
        public void Intersects(ref Ray ray, out float? result)
        {
            ContainmentType c;
            Contains(ref ray.Position, out c);
            if (c == ContainmentType.Contains) { result = 0f; return; }
            float num = float.MinValue, num2 = float.MaxValue;
            result = null;
            for (int i = 0; i < 6; i++)
            {
                Plane p = planes[i];
                float num3 = Vector3.Dot(p.Normal, ray.Direction);
                float num4 = Vector3.Dot(p.Normal, ray.Position) + p.D;
                if (Math.Abs(num3) < 1E-05f)
                {
                    if (num4 > 0f) return;
                }
                else
                {
                    float num5 = -num4 / num3;
                    if (num3 < 0f)
                    {
                        if (num5 > num2) return;
                        if (num5 > num) num = num5;
                    }
                    else
                    {
                        if (num5 < num) return;
                        if (num5 < num2) num2 = num5;
                    }
                }
            }
            float num6 = num >= 0f ? num : num2;
            if (num6 >= 0f) result = num6;
        }
    }
}
