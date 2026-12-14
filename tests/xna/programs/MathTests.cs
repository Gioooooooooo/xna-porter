// Numeric test of the XNA 4.0 math types. The same compiled program runs twice: on .NET 9
// against FNA (the oracle) and through cil2c against xna/Xna; tests/xna/run_tests.py compares
// the two outputs. Every float is printed as its IEEE-754 bit pattern, so the comparison is
// exact (the runner reports exact, close and differing values separately).
using System;
using System.Collections.Generic;
using Microsoft.Xna.Framework;

static class MathTests
{
    static uint seed = 2463534242u;
    static uint Next() { seed ^= seed << 13; seed ^= seed >> 17; seed ^= seed << 5; return seed; }
    static float F() { return (float)(int)(Next() % 2000001u) / 1000f - 1000f; }        // [-1000, 1000]
    static float S() { return (float)(int)(Next() % 20001u) / 1000f - 10f; }            // [-10, 10]
    static float U() { return (float)(int)(Next() % 10001u) / 10000f; }                // [0, 1]
    static float Ang() { return (float)(int)(Next() % 25133u) / 1000f - 12.566f; }      // about [-4pi, 4pi]
    static float Pos() { return (float)(int)(Next() % 100000u + 1u) / 1000f; }          // (0, 100]
    static Vector2 V2() { return new Vector2(S(), S()); }
    static Vector3 V3() { return new Vector3(S(), S(), S()); }
    static Vector4 V4() { return new Vector4(S(), S(), S(), S()); }
    static Vector3 Unit3() { Vector3 v = V3(); if (v.LengthSquared() < 1e-3f) v = Vector3.UnitX; return Vector3.Normalize(v); }
    static Quaternion Q() { return Quaternion.Normalize(new Quaternion(S(), S(), S(), S() + 0.5f)); }
    static Matrix Trs()
    {
        return Matrix.CreateScale(Pos() / 10f + 0.1f, Pos() / 10f + 0.1f, Pos() / 10f + 0.1f) *
               Matrix.CreateFromQuaternion(Q()) * Matrix.CreateTranslation(V3());
    }
    static Matrix M()
    {
        return new Matrix(S(), S(), S(), S(), S(), S(), S(), S(), S(), S(), S(), S(), S(), S(), S(), S());
    }

    static unsafe string H(float f) { int b = *(int*)&f; return b.ToString("X8"); }
    static int lines;
    static void O(string name, string text) { Console.WriteLine(name + "|" + text); lines++; }
    static void O(string name, float f) { O(name, H(f)); }
    static void O(string name, Vector2 v) { O(name, H(v.X) + " " + H(v.Y)); }
    static void O(string name, Vector3 v) { O(name, H(v.X) + " " + H(v.Y) + " " + H(v.Z)); }
    static void O(string name, Vector4 v) { O(name, H(v.X) + " " + H(v.Y) + " " + H(v.Z) + " " + H(v.W)); }
    static void O(string name, Quaternion v) { O(name, H(v.X) + " " + H(v.Y) + " " + H(v.Z) + " " + H(v.W)); }
    static void O(string name, Plane p) { O(name, H(p.Normal.X) + " " + H(p.Normal.Y) + " " + H(p.Normal.Z) + " " + H(p.D)); }
    static void O(string name, Matrix m)
    {
        O(name, H(m.M11) + " " + H(m.M12) + " " + H(m.M13) + " " + H(m.M14) + " " + H(m.M21) + " " + H(m.M22) + " " + H(m.M23) + " " + H(m.M24) + " " +
                H(m.M31) + " " + H(m.M32) + " " + H(m.M33) + " " + H(m.M34) + " " + H(m.M41) + " " + H(m.M42) + " " + H(m.M43) + " " + H(m.M44));
    }
    static void O(string name, float? f) { O(name, f.HasValue ? H(f.GetValueOrDefault()) : "null"); }
    static void O(string name, Color c) { O(name, c.PackedValue.ToString("X8")); }
    static void O(string name, bool b) { O(name, b ? "true" : "false"); }
    static void O(string name, int i) { O(name, i.ToString()); }
    static void O(string name, Rectangle r) { O(name, r.X.ToString() + " " + r.Y.ToString() + " " + r.Width.ToString() + " " + r.Height.ToString()); }

    static void MathHelperTests()
    {
        for (int i = 0; i < 40; i++)
        {
            float a = F(), b = F(), c = F(), d = F(), t = U(), t2 = U(), ang = Ang();
            O("MathHelper.Clamp", MathHelper.Clamp(a, -100f, 100f));
            O("MathHelper.Lerp", MathHelper.Lerp(a, b, t));
            O("MathHelper.SmoothStep", MathHelper.SmoothStep(a, b, t * 1.4f - 0.2f));
            O("MathHelper.Barycentric", MathHelper.Barycentric(a, b, c, t, t2));
            O("MathHelper.CatmullRom", MathHelper.CatmullRom(a, b, c, d, t));
            O("MathHelper.Hermite", MathHelper.Hermite(a, b, c, d, t));
            O("MathHelper.Distance", MathHelper.Distance(a, b));
            O("MathHelper.Min", MathHelper.Min(a, b));
            O("MathHelper.Max", MathHelper.Max(a, b));
            O("MathHelper.ToRadians", MathHelper.ToRadians(a));
            O("MathHelper.ToDegrees", MathHelper.ToDegrees(ang));
            O("MathHelper.WrapAngle", MathHelper.WrapAngle(ang));
            O("MathHelper.WrapAngle.big", MathHelper.WrapAngle(a));
        }
        O("MathHelper.consts", H(MathHelper.Pi) + " " + H(MathHelper.TwoPi) + " " + H(MathHelper.PiOver2) + " " + H(MathHelper.PiOver4) + " " + H(MathHelper.E) + " " + H(MathHelper.Log10E) + " " + H(MathHelper.Log2E));
    }

    static void Vector2Tests()
    {
        for (int i = 0; i < 30; i++)
        {
            Vector2 a = V2(), b = V2(), c = V2(), d = V2();
            float s = S(), t = U(), t2 = U();
            Matrix m = Trs();
            Quaternion q = Q();
            O("Vector2.Length", a.Length());
            O("Vector2.LengthSquared", a.LengthSquared());
            O("Vector2.Distance", Vector2.Distance(a, b));
            O("Vector2.DistanceSquared", Vector2.DistanceSquared(a, b));
            O("Vector2.Dot", Vector2.Dot(a, b));
            O("Vector2.Normalize", Vector2.Normalize(a));
            Vector2 n = a; n.Normalize(); O("Vector2.Normalize()", n);
            O("Vector2.Reflect", Vector2.Reflect(a, Vector2.Normalize(b)));
            O("Vector2.Min", Vector2.Min(a, b));
            O("Vector2.Max", Vector2.Max(a, b));
            O("Vector2.Clamp", Vector2.Clamp(a, new Vector2(-2f, -3f), new Vector2(4f, 1f)));
            O("Vector2.Lerp", Vector2.Lerp(a, b, t));
            O("Vector2.Barycentric", Vector2.Barycentric(a, b, c, t, t2));
            O("Vector2.SmoothStep", Vector2.SmoothStep(a, b, t));
            O("Vector2.CatmullRom", Vector2.CatmullRom(a, b, c, d, t));
            O("Vector2.Hermite", Vector2.Hermite(a, b, c, d, t));
            O("Vector2.Transform.M", Vector2.Transform(a, m));
            O("Vector2.TransformNormal", Vector2.TransformNormal(a, m));
            O("Vector2.Transform.Q", Vector2.Transform(a, q));
            O("Vector2.ops", a + b - c * s);
            O("Vector2.div", a / (s + 20f));
            O("Vector2.divv", a / new Vector2(s + 20f, t + 1f));
            O("Vector2.mulv", a * b);
            O("Vector2.neg", -a);
            O("Vector2.eq", a == b || a == a);
            Vector2 r; Vector2.Multiply(ref a, s, out r); O("Vector2.Multiply.ref", r);
            Vector2.Divide(ref a, s + 20f, out r); O("Vector2.Divide.ref", r);
        }
        Vector2[] src = new Vector2[] { V2(), V2(), V2(), V2() };
        Vector2[] dst = new Vector2[4];
        Matrix mm = Trs();
        Vector2.Transform(src, ref mm, dst);
        for (int i = 0; i < 4; i++) O("Vector2.Transform[]", dst[i]);
        Vector2.TransformNormal(src, 1, ref mm, dst, 0, 2);
        for (int i = 0; i < 4; i++) O("Vector2.TransformNormal[]", dst[i]);
        O("Vector2.ToString", new Vector2(1.5f, -2f).ToString());
    }

    static void Vector3Tests()
    {
        for (int i = 0; i < 30; i++)
        {
            Vector3 a = V3(), b = V3(), c = V3(), d = V3();
            float s = S(), t = U(), t2 = U();
            Matrix m = Trs();
            Quaternion q = Q();
            O("Vector3.Length", a.Length());
            O("Vector3.LengthSquared", a.LengthSquared());
            O("Vector3.Distance", Vector3.Distance(a, b));
            O("Vector3.DistanceSquared", Vector3.DistanceSquared(a, b));
            O("Vector3.Dot", Vector3.Dot(a, b));
            O("Vector3.Cross", Vector3.Cross(a, b));
            O("Vector3.Normalize", Vector3.Normalize(a));
            Vector3 n = a; n.Normalize(); O("Vector3.Normalize()", n);
            O("Vector3.Reflect", Vector3.Reflect(a, Vector3.Normalize(b)));
            O("Vector3.Min", Vector3.Min(a, b));
            O("Vector3.Max", Vector3.Max(a, b));
            O("Vector3.Clamp", Vector3.Clamp(a, new Vector3(-2f, -3f, -1f), new Vector3(4f, 1f, 2f)));
            O("Vector3.Lerp", Vector3.Lerp(a, b, t));
            O("Vector3.Barycentric", Vector3.Barycentric(a, b, c, t, t2));
            O("Vector3.SmoothStep", Vector3.SmoothStep(a, b, t));
            O("Vector3.CatmullRom", Vector3.CatmullRom(a, b, c, d, t));
            O("Vector3.Hermite", Vector3.Hermite(a, b, c, d, t));
            O("Vector3.Transform.M", Vector3.Transform(a, m));
            O("Vector3.TransformNormal", Vector3.TransformNormal(a, m));
            O("Vector3.Transform.Q", Vector3.Transform(a, q));
            O("Vector3.ops", a + b - c * s);
            O("Vector3.div", a / (s + 20f));
            O("Vector3.mulv", a * b);
            O("Vector3.neg", -a);
            Vector3 r; Vector3.Cross(ref a, ref b, out r); O("Vector3.Cross.ref", r);
        }
        Vector3[] src = new Vector3[] { V3(), V3(), V3() };
        Vector3[] dst = new Vector3[3];
        Quaternion qq = Q();
        Vector3.Transform(src, ref qq, dst);
        for (int i = 0; i < 3; i++) O("Vector3.Transform[]Q", dst[i]);
        O("Vector3.statics", Vector3.Up + Vector3.Down * 2f + Vector3.Left * 3f + Vector3.Right * 5f + Vector3.Forward * 7f + Vector3.Backward * 11f + Vector3.UnitX + Vector3.UnitY + Vector3.UnitZ + Vector3.One);
        O("Vector3.ToString", new Vector3(1.5f, -2f, 0.25f).ToString());
    }

    static void Vector4Tests()
    {
        for (int i = 0; i < 30; i++)
        {
            Vector4 a = V4(), b = V4(), c = V4(), d = V4();
            float s = S(), t = U();
            Matrix m = M();
            Quaternion q = Q();
            O("Vector4.Length", a.Length());
            O("Vector4.Dot", Vector4.Dot(a, b));
            O("Vector4.Normalize", Vector4.Normalize(a));
            O("Vector4.Distance", Vector4.Distance(a, b));
            O("Vector4.Lerp", Vector4.Lerp(a, b, t));
            O("Vector4.CatmullRom", Vector4.CatmullRom(a, b, c, d, t));
            O("Vector4.Hermite", Vector4.Hermite(a, b, c, d, t));
            O("Vector4.Clamp", Vector4.Clamp(a, -Vector4.One, Vector4.One * 2f));
            O("Vector4.Transform.V4M", Vector4.Transform(a, m));
            O("Vector4.Transform.V3M", Vector4.Transform(new Vector3(a.X, a.Y, a.Z), m));
            O("Vector4.Transform.V2M", Vector4.Transform(new Vector2(a.X, a.Y), m));
            O("Vector4.Transform.V4Q", Vector4.Transform(a, q));
            O("Vector4.Transform.V3Q", Vector4.Transform(new Vector3(a.X, a.Y, a.Z), q));
            O("Vector4.Transform.V2Q", Vector4.Transform(new Vector2(a.X, a.Y), q));
            O("Vector4.ops", a + b - c * s);
            O("Vector4.div", a / (s + 20f));
        }
    }

    static void MatrixTests()
    {
        for (int i = 0; i < 25; i++)
        {
            Matrix a = M(), b = M(), trs = Trs();
            Vector3 p = V3(), tgt = V3() + new Vector3(30f, 0f, 0f), up = Unit3(), ax = Unit3();
            float ang = Ang(), s = S(), t = U();
            O("Matrix.Multiply", a * b);
            O("Matrix.Add", a + b);
            O("Matrix.Sub", a - b);
            O("Matrix.Scale", a * s);
            O("Matrix.Div", a / (s + 20f));
            O("Matrix.Neg", -a);
            O("Matrix.Lerp", Matrix.Lerp(a, b, t));
            O("Matrix.Transpose", Matrix.Transpose(a));
            O("Matrix.Determinant", a.Determinant());
            O("Matrix.Invert", Matrix.Invert(a));
            O("Matrix.Invert.trs", Matrix.Invert(trs));
            O("Matrix.RotationX", Matrix.CreateRotationX(ang));
            O("Matrix.RotationY", Matrix.CreateRotationY(ang));
            O("Matrix.RotationZ", Matrix.CreateRotationZ(ang));
            O("Matrix.AxisAngle", Matrix.CreateFromAxisAngle(ax, ang));
            O("Matrix.FromQuaternion", Matrix.CreateFromQuaternion(Q()));
            O("Matrix.YawPitchRoll", Matrix.CreateFromYawPitchRoll(Ang(), Ang(), Ang()));
            O("Matrix.Translation", Matrix.CreateTranslation(p));
            O("Matrix.Scale3", Matrix.CreateScale(p));
            O("Matrix.LookAt", Matrix.CreateLookAt(p, tgt, up));
            O("Matrix.World", Matrix.CreateWorld(p, Unit3(), up));
            O("Matrix.PerspectiveFov", Matrix.CreatePerspectiveFieldOfView(0.2f + U() * 2.5f, 0.5f + U() * 2f, 0.1f + U(), 50f + Pos()));
            O("Matrix.Perspective", Matrix.CreatePerspective(Pos(), Pos(), 0.5f, 200f));
            O("Matrix.PerspectiveOffCenter", Matrix.CreatePerspectiveOffCenter(-Pos(), Pos(), -Pos(), Pos(), 1f, 100f));
            O("Matrix.Orthographic", Matrix.CreateOrthographic(Pos(), Pos(), -U(), 10f + U()));
            O("Matrix.OrthographicOffCenter", Matrix.CreateOrthographicOffCenter(0f, 1280f, 720f, 0f, 0f, 1f));
            O("Matrix.Billboard", Matrix.CreateBillboard(p, tgt, up, null));
            O("Matrix.Billboard.fwd", Matrix.CreateBillboard(p, p, up, Unit3()));
            O("Matrix.ConstrainedBillboard", Matrix.CreateConstrainedBillboard(p, tgt, up, null, null));
            Plane pl = new Plane(Unit3(), S());
            O("Matrix.Shadow", Matrix.CreateShadow(Unit3(), pl));
            O("Matrix.Reflection", Matrix.CreateReflection(pl));
            O("Matrix.Transform.Q", Matrix.Transform(a, Q()));
            Vector3 sc, tr; Quaternion rot;
            bool ok = trs.Decompose(out sc, out rot, out tr);
            O("Matrix.Decompose.ok", ok);
            O("Matrix.Decompose.scale", sc);
            O("Matrix.Decompose.rotation", rot);
            O("Matrix.Decompose.translation", tr);
            O("Matrix.props", trs.Up + trs.Down * 2f + trs.Left * 3f + trs.Right * 5f + trs.Forward * 7f + trs.Backward * 11f + trs.Translation * 13f);
            O("Matrix.eq", a == b || a == a);
        }
        O("Matrix.ToString", Matrix.CreateScale(2f).ToString());
    }

    static void QuaternionTests()
    {
        for (int i = 0; i < 30; i++)
        {
            Quaternion a = Q(), b = Q();
            Quaternion raw = new Quaternion(S(), S(), S(), S());
            float t = U(), ang = Ang(), s = S();
            O("Quaternion.Multiply", a * b);
            O("Quaternion.Concatenate", Quaternion.Concatenate(a, b));
            O("Quaternion.Divide", raw / a);
            O("Quaternion.Add", a + b);
            O("Quaternion.Sub", a - b);
            O("Quaternion.Scale", a * s);
            O("Quaternion.Neg", -a);
            O("Quaternion.Length", raw.Length());
            O("Quaternion.Normalize", Quaternion.Normalize(raw));
            O("Quaternion.Conjugate", Quaternion.Conjugate(raw));
            O("Quaternion.Inverse", Quaternion.Inverse(raw));
            O("Quaternion.Dot", Quaternion.Dot(a, b));
            O("Quaternion.Slerp", Quaternion.Slerp(a, b, t));
            O("Quaternion.Slerp.same", Quaternion.Slerp(a, a, t));
            O("Quaternion.Lerp", Quaternion.Lerp(a, b, t));
            O("Quaternion.AxisAngle", Quaternion.CreateFromAxisAngle(Unit3(), ang));
            O("Quaternion.YawPitchRoll", Quaternion.CreateFromYawPitchRoll(Ang(), Ang(), Ang()));
            O("Quaternion.FromMatrix", Quaternion.CreateFromRotationMatrix(Matrix.CreateFromQuaternion(a)));
            O("Quaternion.FromMatrix.rx", Quaternion.CreateFromRotationMatrix(Matrix.CreateRotationX(ang)));
            O("Quaternion.FromMatrix.ry", Quaternion.CreateFromRotationMatrix(Matrix.CreateRotationY(ang)));
            O("Quaternion.FromMatrix.rz", Quaternion.CreateFromRotationMatrix(Matrix.CreateRotationZ(ang)));
        }
    }

    static void ColorTests()
    {
        for (int i = 0; i < 40; i++)
        {
            int r = (int)(Next() % 300u) - 20, g = (int)(Next() % 300u) - 20, b = (int)(Next() % 300u) - 20, a = (int)(Next() % 300u) - 20;
            float fr = U() * 1.2f - 0.1f, fg = U() * 1.2f - 0.1f, fb = U() * 1.2f - 0.1f, fa = U() * 1.2f - 0.1f;
            Color c1 = new Color(r, g, b, a), c2 = new Color(fr, fg, fb, fa);
            O("Color.ctor.int", c1);
            O("Color.ctor.int3", new Color(r, g, b));
            O("Color.ctor.float", c2);
            O("Color.ctor.float3", new Color(fr, fg, fb));
            O("Color.ctor.v4", new Color(new Vector4(fr, fg, fb, fa)));
            O("Color.ctor.v3", new Color(new Vector3(fr, fg, fb)));
            O("Color.ToVector4", c1.ToVector4());
            O("Color.ToVector3", c2.ToVector3());
            O("Color.Multiply", c1 * (U() * 3f - 0.5f));
            O("Color.FromNonPremultiplied.int", Color.FromNonPremultiplied(r, g, b, a));
            O("Color.FromNonPremultiplied.v4", Color.FromNonPremultiplied(new Vector4(fr, fg, fb, fa)));
            O("Color.Lerp", Color.Lerp(c1, c2, U()));
            O("Color.RGBA", c1.R.ToString() + " " + c1.G.ToString() + " " + c1.B.ToString() + " " + c1.A.ToString());
        }
        O("Color.named", Color.CornflowerBlue.PackedValue.ToString("X8") + " " + Color.Transparent.PackedValue.ToString("X8") + " " + Color.AliceBlue.PackedValue.ToString("X8") + " " +
                         Color.YellowGreen.PackedValue.ToString("X8") + " " + Color.DarkRed.PackedValue.ToString("X8") + " " + Color.Green.PackedValue.ToString("X8") + " " +
                         Color.Aqua.PackedValue.ToString("X8") + " " + Color.Beige.PackedValue.ToString("X8") + " " + Color.DarkGray.PackedValue.ToString("X8"));
        O("Color.ToString", Color.Orange.ToString());
    }

    static void GeometryTests()
    {
        for (int i = 0; i < 40; i++)
        {
            Vector3 p1 = V3(), p2 = V3(), p3 = V3(), pt = V3();
            Plane pl = new Plane(p1, p2, p3);
            O("Plane.3points", pl);
            O("Plane.Normalize", Plane.Normalize(new Plane(V3(), S())));
            O("Plane.DotCoordinate", pl.DotCoordinate(pt));
            O("Plane.DotNormal", pl.DotNormal(pt));
            O("Plane.Dot", pl.Dot(V4()));
            O("Plane.Transform.M", Plane.Transform(pl, Trs()));
            O("Plane.Transform.Q", Plane.Transform(pl, Q()));
            BoundingBox box = new BoundingBox(Vector3.Min(p1, p2), Vector3.Max(p1, p2));
            BoundingBox box2 = new BoundingBox(Vector3.Min(p3, pt), Vector3.Max(p3, pt));
            BoundingSphere sph = new BoundingSphere(V3(), Pos() / 20f);
            BoundingSphere sph2 = new BoundingSphere(V3(), Pos() / 20f);
            O("Plane.Intersects.box", (int)pl.Intersects(box));
            O("Plane.Intersects.sphere", (int)pl.Intersects(sph));
            Ray ray = new Ray(V3(), Unit3());
            O("Ray.Intersects.box", ray.Intersects(box));
            O("Ray.Intersects.sphere", ray.Intersects(sph));
            O("Ray.Intersects.plane", ray.Intersects(pl));
            O("Box.Intersects.box", box.Intersects(box2));
            O("Box.Intersects.sphere", box.Intersects(sph));
            O("Box.Contains.box", (int)box.Contains(box2));
            O("Box.Contains.point", (int)box.Contains(pt));
            O("Box.Contains.sphere", (int)box.Contains(sph));
            BoundingBox merged = BoundingBox.CreateMerged(box, box2);
            O("Box.Merged", merged.Min); O("Box.Merged", merged.Max);
            BoundingBox fromSphere = BoundingBox.CreateFromSphere(sph);
            O("Box.FromSphere", fromSphere.Min); O("Box.FromSphere", fromSphere.Max);
            BoundingBox fromPoints = BoundingBox.CreateFromPoints(new Vector3[] { p1, p2, p3, pt });
            O("Box.FromPoints", fromPoints.Min); O("Box.FromPoints", fromPoints.Max);
            Vector3[] corners = box.GetCorners();
            for (int k = 0; k < 8; k++) O("Box.Corners", corners[k]);
            O("Sphere.Intersects.sphere", sph.Intersects(sph2));
            O("Sphere.Contains.sphere", (int)sph.Contains(sph2));
            O("Sphere.Contains.point", (int)sph.Contains(pt));
            O("Sphere.Contains.box", (int)sph.Contains(box));
            BoundingSphere ms = BoundingSphere.CreateMerged(sph, sph2);
            O("Sphere.Merged", ms.Center); O("Sphere.Merged.r", ms.Radius);
            BoundingSphere fb = BoundingSphere.CreateFromBoundingBox(box);
            O("Sphere.FromBox", fb.Center); O("Sphere.FromBox.r", fb.Radius);
            BoundingSphere fp = BoundingSphere.CreateFromPoints(new List<Vector3>(new Vector3[] { p1, p2, p3, pt, V3() }));
            O("Sphere.FromPoints", fp.Center); O("Sphere.FromPoints.r", fp.Radius);
            BoundingSphere ts = sph.Transform(Trs());
            O("Sphere.Transform", ts.Center); O("Sphere.Transform.r", ts.Radius);

            Matrix view = Matrix.CreateLookAt(V3() + new Vector3(0f, 0f, 40f), V3(), Vector3.Up);
            Matrix proj = Matrix.CreatePerspectiveFieldOfView(MathHelper.PiOver4, 16f / 9f, 1f, 100f);
            BoundingFrustum fr = new BoundingFrustum(view * proj);
            O("Frustum.Near", fr.Near); O("Frustum.Far", fr.Far); O("Frustum.Left", fr.Left);
            O("Frustum.Right", fr.Right); O("Frustum.Top", fr.Top); O("Frustum.Bottom", fr.Bottom);
            Vector3[] fc = fr.GetCorners();
            for (int k = 0; k < 8; k++) O("Frustum.Corners", fc[k]);
            O("Frustum.Contains.point", (int)fr.Contains(pt));
            O("Frustum.Contains.sphere", (int)fr.Contains(sph));
            O("Frustum.Contains.box", (int)fr.Contains(box));
            O("Frustum.Intersects.plane", (int)fr.Intersects(pl));
            O("Frustum.Intersects.ray", fr.Intersects(ray));
        }
    }

    static void RectangleTests()
    {
        for (int i = 0; i < 40; i++)
        {
            Rectangle a = new Rectangle((int)(Next() % 200u) - 100, (int)(Next() % 200u) - 100, (int)(Next() % 120u), (int)(Next() % 120u));
            Rectangle b = new Rectangle((int)(Next() % 200u) - 100, (int)(Next() % 200u) - 100, (int)(Next() % 120u), (int)(Next() % 120u));
            Point p = new Point((int)(Next() % 200u) - 100, (int)(Next() % 200u) - 100);
            O("Rectangle.Intersects", a.Intersects(b));
            O("Rectangle.Contains.rect", a.Contains(b));
            O("Rectangle.Contains.point", a.Contains(p));
            O("Rectangle.Intersect", Rectangle.Intersect(a, b));
            O("Rectangle.Union", Rectangle.Union(a, b));
            O("Rectangle.Center", a.Center.X.ToString() + " " + a.Center.Y.ToString());
            Rectangle c = a; c.Inflate(3, -2); c.Offset(p); O("Rectangle.InflateOffset", c);
            O("Rectangle.hash", a.GetHashCode() == b.GetHashCode());
        }
        O("Rectangle.ToString", new Rectangle(1, 2, 3, 4).ToString());
        O("Point.ToString", new Point(-5, 7).ToString());
    }

    static int Main()
    {
        MathHelperTests();
        Vector2Tests();
        Vector3Tests();
        Vector4Tests();
        MatrixTests();
        QuaternionTests();
        ColorTests();
        GeometryTests();
        RectangleTests();
        Console.WriteLine("lines|" + lines.ToString());
        return 0;
    }
}
