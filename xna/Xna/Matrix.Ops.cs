// Microsoft.Xna.Framework.Matrix: arithmetic, transpose, determinant, inverse, decomposition.
using System;

namespace Microsoft.Xna.Framework
{
    public partial struct Matrix
    {
        public static Matrix Multiply(Matrix matrix1, Matrix matrix2) { Matrix r; Multiply(ref matrix1, ref matrix2, out r); return r; }
        public static void Multiply(ref Matrix matrix1, ref Matrix matrix2, out Matrix result)
        {
            float m11 = matrix1.M11 * matrix2.M11 + matrix1.M12 * matrix2.M21 + matrix1.M13 * matrix2.M31 + matrix1.M14 * matrix2.M41;
            float m12 = matrix1.M11 * matrix2.M12 + matrix1.M12 * matrix2.M22 + matrix1.M13 * matrix2.M32 + matrix1.M14 * matrix2.M42;
            float m13 = matrix1.M11 * matrix2.M13 + matrix1.M12 * matrix2.M23 + matrix1.M13 * matrix2.M33 + matrix1.M14 * matrix2.M43;
            float m14 = matrix1.M11 * matrix2.M14 + matrix1.M12 * matrix2.M24 + matrix1.M13 * matrix2.M34 + matrix1.M14 * matrix2.M44;
            float m21 = matrix1.M21 * matrix2.M11 + matrix1.M22 * matrix2.M21 + matrix1.M23 * matrix2.M31 + matrix1.M24 * matrix2.M41;
            float m22 = matrix1.M21 * matrix2.M12 + matrix1.M22 * matrix2.M22 + matrix1.M23 * matrix2.M32 + matrix1.M24 * matrix2.M42;
            float m23 = matrix1.M21 * matrix2.M13 + matrix1.M22 * matrix2.M23 + matrix1.M23 * matrix2.M33 + matrix1.M24 * matrix2.M43;
            float m24 = matrix1.M21 * matrix2.M14 + matrix1.M22 * matrix2.M24 + matrix1.M23 * matrix2.M34 + matrix1.M24 * matrix2.M44;
            float m31 = matrix1.M31 * matrix2.M11 + matrix1.M32 * matrix2.M21 + matrix1.M33 * matrix2.M31 + matrix1.M34 * matrix2.M41;
            float m32 = matrix1.M31 * matrix2.M12 + matrix1.M32 * matrix2.M22 + matrix1.M33 * matrix2.M32 + matrix1.M34 * matrix2.M42;
            float m33 = matrix1.M31 * matrix2.M13 + matrix1.M32 * matrix2.M23 + matrix1.M33 * matrix2.M33 + matrix1.M34 * matrix2.M43;
            float m34 = matrix1.M31 * matrix2.M14 + matrix1.M32 * matrix2.M24 + matrix1.M33 * matrix2.M34 + matrix1.M34 * matrix2.M44;
            float m41 = matrix1.M41 * matrix2.M11 + matrix1.M42 * matrix2.M21 + matrix1.M43 * matrix2.M31 + matrix1.M44 * matrix2.M41;
            float m42 = matrix1.M41 * matrix2.M12 + matrix1.M42 * matrix2.M22 + matrix1.M43 * matrix2.M32 + matrix1.M44 * matrix2.M42;
            float m43 = matrix1.M41 * matrix2.M13 + matrix1.M42 * matrix2.M23 + matrix1.M43 * matrix2.M33 + matrix1.M44 * matrix2.M43;
            float m44 = matrix1.M41 * matrix2.M14 + matrix1.M42 * matrix2.M24 + matrix1.M43 * matrix2.M34 + matrix1.M44 * matrix2.M44;
            result.M11 = m11; result.M12 = m12; result.M13 = m13; result.M14 = m14;
            result.M21 = m21; result.M22 = m22; result.M23 = m23; result.M24 = m24;
            result.M31 = m31; result.M32 = m32; result.M33 = m33; result.M34 = m34;
            result.M41 = m41; result.M42 = m42; result.M43 = m43; result.M44 = m44;
        }
        public static Matrix Multiply(Matrix matrix1, float scaleFactor) { Matrix r; Multiply(ref matrix1, scaleFactor, out r); return r; }
        public static void Multiply(ref Matrix matrix1, float scaleFactor, out Matrix result)
        {
            float s = scaleFactor;
            result.M11 = matrix1.M11 * s; result.M12 = matrix1.M12 * s; result.M13 = matrix1.M13 * s; result.M14 = matrix1.M14 * s;
            result.M21 = matrix1.M21 * s; result.M22 = matrix1.M22 * s; result.M23 = matrix1.M23 * s; result.M24 = matrix1.M24 * s;
            result.M31 = matrix1.M31 * s; result.M32 = matrix1.M32 * s; result.M33 = matrix1.M33 * s; result.M34 = matrix1.M34 * s;
            result.M41 = matrix1.M41 * s; result.M42 = matrix1.M42 * s; result.M43 = matrix1.M43 * s; result.M44 = matrix1.M44 * s;
        }
        public static Matrix Add(Matrix matrix1, Matrix matrix2) { Matrix r; Add(ref matrix1, ref matrix2, out r); return r; }
        public static void Add(ref Matrix a, ref Matrix b, out Matrix result)
        {
            result.M11 = a.M11 + b.M11; result.M12 = a.M12 + b.M12; result.M13 = a.M13 + b.M13; result.M14 = a.M14 + b.M14;
            result.M21 = a.M21 + b.M21; result.M22 = a.M22 + b.M22; result.M23 = a.M23 + b.M23; result.M24 = a.M24 + b.M24;
            result.M31 = a.M31 + b.M31; result.M32 = a.M32 + b.M32; result.M33 = a.M33 + b.M33; result.M34 = a.M34 + b.M34;
            result.M41 = a.M41 + b.M41; result.M42 = a.M42 + b.M42; result.M43 = a.M43 + b.M43; result.M44 = a.M44 + b.M44;
        }
        public static Matrix Subtract(Matrix matrix1, Matrix matrix2) { Matrix r; Subtract(ref matrix1, ref matrix2, out r); return r; }
        public static void Subtract(ref Matrix a, ref Matrix b, out Matrix result)
        {
            result.M11 = a.M11 - b.M11; result.M12 = a.M12 - b.M12; result.M13 = a.M13 - b.M13; result.M14 = a.M14 - b.M14;
            result.M21 = a.M21 - b.M21; result.M22 = a.M22 - b.M22; result.M23 = a.M23 - b.M23; result.M24 = a.M24 - b.M24;
            result.M31 = a.M31 - b.M31; result.M32 = a.M32 - b.M32; result.M33 = a.M33 - b.M33; result.M34 = a.M34 - b.M34;
            result.M41 = a.M41 - b.M41; result.M42 = a.M42 - b.M42; result.M43 = a.M43 - b.M43; result.M44 = a.M44 - b.M44;
        }
        public static Matrix Negate(Matrix matrix) { Matrix r; Negate(ref matrix, out r); return r; }
        public static void Negate(ref Matrix a, out Matrix result)
        {
            result.M11 = -a.M11; result.M12 = -a.M12; result.M13 = -a.M13; result.M14 = -a.M14;
            result.M21 = -a.M21; result.M22 = -a.M22; result.M23 = -a.M23; result.M24 = -a.M24;
            result.M31 = -a.M31; result.M32 = -a.M32; result.M33 = -a.M33; result.M34 = -a.M34;
            result.M41 = -a.M41; result.M42 = -a.M42; result.M43 = -a.M43; result.M44 = -a.M44;
        }
        public static Matrix Divide(Matrix matrix1, Matrix matrix2) { Matrix r; Divide(ref matrix1, ref matrix2, out r); return r; }
        public static void Divide(ref Matrix a, ref Matrix b, out Matrix result)
        {
            result.M11 = a.M11 / b.M11; result.M12 = a.M12 / b.M12; result.M13 = a.M13 / b.M13; result.M14 = a.M14 / b.M14;
            result.M21 = a.M21 / b.M21; result.M22 = a.M22 / b.M22; result.M23 = a.M23 / b.M23; result.M24 = a.M24 / b.M24;
            result.M31 = a.M31 / b.M31; result.M32 = a.M32 / b.M32; result.M33 = a.M33 / b.M33; result.M34 = a.M34 / b.M34;
            result.M41 = a.M41 / b.M41; result.M42 = a.M42 / b.M42; result.M43 = a.M43 / b.M43; result.M44 = a.M44 / b.M44;
        }
        public static Matrix Divide(Matrix matrix1, float divider) { Matrix r; Divide(ref matrix1, divider, out r); return r; }
        public static void Divide(ref Matrix matrix1, float divider, out Matrix result) { float num = 1f / divider; Multiply(ref matrix1, num, out result); }

        public static Matrix Lerp(Matrix matrix1, Matrix matrix2, float amount) { Matrix r; Lerp(ref matrix1, ref matrix2, amount, out r); return r; }
        public static void Lerp(ref Matrix a, ref Matrix b, float amount, out Matrix result)
        {
            result.M11 = a.M11 + (b.M11 - a.M11) * amount; result.M12 = a.M12 + (b.M12 - a.M12) * amount;
            result.M13 = a.M13 + (b.M13 - a.M13) * amount; result.M14 = a.M14 + (b.M14 - a.M14) * amount;
            result.M21 = a.M21 + (b.M21 - a.M21) * amount; result.M22 = a.M22 + (b.M22 - a.M22) * amount;
            result.M23 = a.M23 + (b.M23 - a.M23) * amount; result.M24 = a.M24 + (b.M24 - a.M24) * amount;
            result.M31 = a.M31 + (b.M31 - a.M31) * amount; result.M32 = a.M32 + (b.M32 - a.M32) * amount;
            result.M33 = a.M33 + (b.M33 - a.M33) * amount; result.M34 = a.M34 + (b.M34 - a.M34) * amount;
            result.M41 = a.M41 + (b.M41 - a.M41) * amount; result.M42 = a.M42 + (b.M42 - a.M42) * amount;
            result.M43 = a.M43 + (b.M43 - a.M43) * amount; result.M44 = a.M44 + (b.M44 - a.M44) * amount;
        }

        public static Matrix Transpose(Matrix matrix) { Matrix r; Transpose(ref matrix, out r); return r; }
        public static void Transpose(ref Matrix m, out Matrix result)
        {
            Matrix t;
            t.M11 = m.M11; t.M12 = m.M21; t.M13 = m.M31; t.M14 = m.M41;
            t.M21 = m.M12; t.M22 = m.M22; t.M23 = m.M32; t.M24 = m.M42;
            t.M31 = m.M13; t.M32 = m.M23; t.M33 = m.M33; t.M34 = m.M43;
            t.M41 = m.M14; t.M42 = m.M24; t.M43 = m.M34; t.M44 = m.M44;
            result = t;
        }

        public float Determinant()
        {
            float num = M33 * M44 - M34 * M43;
            float num2 = M32 * M44 - M34 * M42;
            float num3 = M32 * M43 - M33 * M42;
            float num4 = M31 * M44 - M34 * M41;
            float num5 = M31 * M43 - M33 * M41;
            float num6 = M31 * M42 - M32 * M41;
            return M11 * (M22 * num - M23 * num2 + M24 * num3) - M12 * (M21 * num - M23 * num4 + M24 * num5)
                 + M13 * (M21 * num2 - M22 * num4 + M24 * num6) - M14 * (M21 * num3 - M22 * num5 + M23 * num6);
        }

        public static Matrix Invert(Matrix matrix) { Matrix r; Invert(ref matrix, out r); return r; }
        public static void Invert(ref Matrix matrix, out Matrix result)
        {
            float m11 = matrix.M11, m12 = matrix.M12, m13 = matrix.M13, m14 = matrix.M14;
            float m21 = matrix.M21, m22 = matrix.M22, m23 = matrix.M23, m24 = matrix.M24;
            float m31 = matrix.M31, m32 = matrix.M32, m33 = matrix.M33, m34 = matrix.M34;
            float m41 = matrix.M41, m42 = matrix.M42, m43 = matrix.M43, m44 = matrix.M44;
            float num17 = m33 * m44 - m34 * m43;
            float num18 = m32 * m44 - m34 * m42;
            float num19 = m32 * m43 - m33 * m42;
            float num20 = m31 * m44 - m34 * m41;
            float num21 = m31 * m43 - m33 * m41;
            float num22 = m31 * m42 - m32 * m41;
            float num23 = m22 * num17 - m23 * num18 + m24 * num19;
            float num24 = -(m21 * num17 - m23 * num20 + m24 * num21);
            float num25 = m21 * num18 - m22 * num20 + m24 * num22;
            float num26 = -(m21 * num19 - m22 * num21 + m23 * num22);
            float num27 = 1f / (m11 * num23 + m12 * num24 + m13 * num25 + m14 * num26);
            Matrix r;
            r.M11 = num23 * num27;
            r.M21 = num24 * num27;
            r.M31 = num25 * num27;
            r.M41 = num26 * num27;
            r.M12 = -(m12 * num17 - m13 * num18 + m14 * num19) * num27;
            r.M22 = (m11 * num17 - m13 * num20 + m14 * num21) * num27;
            r.M32 = -(m11 * num18 - m12 * num20 + m14 * num22) * num27;
            r.M42 = (m11 * num19 - m12 * num21 + m13 * num22) * num27;
            float num28 = m23 * m44 - m24 * m43;
            float num29 = m22 * m44 - m24 * m42;
            float num30 = m22 * m43 - m23 * m42;
            float num31 = m21 * m44 - m24 * m41;
            float num32 = m21 * m43 - m23 * m41;
            float num33 = m21 * m42 - m22 * m41;
            r.M13 = (m12 * num28 - m13 * num29 + m14 * num30) * num27;
            r.M23 = -(m11 * num28 - m13 * num31 + m14 * num32) * num27;
            r.M33 = (m11 * num29 - m12 * num31 + m14 * num33) * num27;
            r.M43 = -(m11 * num30 - m12 * num32 + m13 * num33) * num27;
            float num34 = m23 * m34 - m24 * m33;
            float num35 = m22 * m34 - m24 * m32;
            float num36 = m22 * m33 - m23 * m32;
            float num37 = m21 * m34 - m24 * m31;
            float num38 = m21 * m33 - m23 * m31;
            float num39 = m21 * m32 - m22 * m31;
            r.M14 = -(m12 * num34 - m13 * num35 + m14 * num36) * num27;
            r.M24 = (m11 * num34 - m13 * num37 + m14 * num38) * num27;
            r.M34 = -(m11 * num35 - m12 * num37 + m14 * num39) * num27;
            r.M44 = (m11 * num36 - m12 * num38 + m13 * num39) * num27;
            result = r;
        }

        public static Matrix Transform(Matrix value, Quaternion rotation) { Matrix r; Transform(ref value, ref rotation, out r); return r; }
        public static void Transform(ref Matrix value, ref Quaternion rotation, out Matrix result)
        {
            float num = rotation.X + rotation.X, num2 = rotation.Y + rotation.Y, num3 = rotation.Z + rotation.Z;
            float num4 = rotation.W * num, num5 = rotation.W * num2, num6 = rotation.W * num3;
            float num7 = rotation.X * num, num8 = rotation.X * num2, num9 = rotation.X * num3;
            float num10 = rotation.Y * num2, num11 = rotation.Y * num3, num12 = rotation.Z * num3;
            float num13 = 1f - num10 - num12, num14 = num8 - num6, num15 = num9 + num5;
            float num16 = num8 + num6, num17 = 1f - num7 - num12, num18 = num11 - num4;
            float num19 = num9 - num5, num20 = num11 + num4, num21 = 1f - num7 - num10;
            Matrix r;
            r.M11 = value.M11 * num13 + value.M12 * num14 + value.M13 * num15;
            r.M12 = value.M11 * num16 + value.M12 * num17 + value.M13 * num18;
            r.M13 = value.M11 * num19 + value.M12 * num20 + value.M13 * num21;
            r.M14 = value.M14;
            r.M21 = value.M21 * num13 + value.M22 * num14 + value.M23 * num15;
            r.M22 = value.M21 * num16 + value.M22 * num17 + value.M23 * num18;
            r.M23 = value.M21 * num19 + value.M22 * num20 + value.M23 * num21;
            r.M24 = value.M24;
            r.M31 = value.M31 * num13 + value.M32 * num14 + value.M33 * num15;
            r.M32 = value.M31 * num16 + value.M32 * num17 + value.M33 * num18;
            r.M33 = value.M31 * num19 + value.M32 * num20 + value.M33 * num21;
            r.M34 = value.M34;
            r.M41 = value.M41 * num13 + value.M42 * num14 + value.M43 * num15;
            r.M42 = value.M41 * num16 + value.M42 * num17 + value.M43 * num18;
            r.M43 = value.M41 * num19 + value.M42 * num20 + value.M43 * num21;
            r.M44 = value.M44;
            result = r;
        }

        /// <summary>Scale, rotation and translation of an affine matrix. As XNA: rows are
        /// orthonormalised in order of decreasing scale; a degenerate row is rebuilt from the
        /// canonical basis; false (and the identity rotation) when the rows are not a rotation.</summary>
        public bool Decompose(out Vector3 scale, out Quaternion rotation, out Vector3 translation)
        {
            translation.X = M41; translation.Y = M42; translation.Z = M43;
            Vector3[] rows = new Vector3[] { new Vector3(M11, M12, M13), new Vector3(M21, M22, M23), new Vector3(M31, M32, M33) };
            Vector3[] canonical = new Vector3[] { new Vector3(1f, 0f, 0f), new Vector3(0f, 1f, 0f), new Vector3(0f, 0f, 1f) };
            float[] s = new float[] { rows[0].Length(), rows[1].Length(), rows[2].Length() };
            int a, b, c;   // indices of the largest, middle and smallest scale
            if (s[0] < s[1])
            {
                if (s[1] < s[2]) { a = 2; b = 1; c = 0; }
                else { a = 1; if (s[0] < s[2]) { b = 2; c = 0; } else { b = 0; c = 2; } }
            }
            else
            {
                if (s[0] < s[2]) { a = 2; b = 0; c = 1; }
                else { a = 0; if (s[1] < s[2]) { b = 2; c = 1; } else { b = 1; c = 2; } }
            }
            if (s[a] < 0.0001f) rows[a] = canonical[a];
            rows[a] = Vector3.Normalize(rows[a]);
            if (s[b] < 0.0001f)
            {
                float ax = Math.Abs(rows[a].X), ay = Math.Abs(rows[a].Y), az = Math.Abs(rows[a].Z);
                int k;
                if (ax < ay) { if (ay < az) k = 0; else k = ax < az ? 0 : 2; }
                else { if (ax < az) k = 1; else k = ay < az ? 1 : 2; }
                Vector3.Cross(ref rows[a], ref canonical[k], out rows[b]);
            }
            rows[b] = Vector3.Normalize(rows[b]);
            if (s[c] < 0.0001f) Vector3.Cross(ref rows[a], ref rows[b], out rows[c]);
            rows[c] = Vector3.Normalize(rows[c]);
            Matrix m = Identity;
            m.M11 = rows[0].X; m.M12 = rows[0].Y; m.M13 = rows[0].Z;
            m.M21 = rows[1].X; m.M22 = rows[1].Y; m.M23 = rows[1].Z;
            m.M31 = rows[2].X; m.M32 = rows[2].Y; m.M33 = rows[2].Z;
            float det = m.Determinant();
            if (det < 0f)
            {
                s[a] = -s[a];
                rows[a] = -rows[a];
                if (a == 0) { m.M11 = rows[0].X; m.M12 = rows[0].Y; m.M13 = rows[0].Z; }
                else if (a == 1) { m.M21 = rows[1].X; m.M22 = rows[1].Y; m.M23 = rows[1].Z; }
                else { m.M31 = rows[2].X; m.M32 = rows[2].Y; m.M33 = rows[2].Z; }
                det = -det;
            }
            scale.X = s[0]; scale.Y = s[1]; scale.Z = s[2];
            det -= 1f;
            det *= det;
            if (0.0001f < det) { rotation = Quaternion.Identity; return false; }
            Quaternion.CreateFromRotationMatrix(ref m, out rotation);
            return true;
        }

        public static Matrix operator -(Matrix matrix1) { Matrix r; Negate(ref matrix1, out r); return r; }
        public static Matrix operator +(Matrix matrix1, Matrix matrix2) { Matrix r; Add(ref matrix1, ref matrix2, out r); return r; }
        public static Matrix operator -(Matrix matrix1, Matrix matrix2) { Matrix r; Subtract(ref matrix1, ref matrix2, out r); return r; }
        public static Matrix operator *(Matrix matrix1, Matrix matrix2) { Matrix r; Multiply(ref matrix1, ref matrix2, out r); return r; }
        public static Matrix operator *(Matrix matrix, float scaleFactor) { Matrix r; Multiply(ref matrix, scaleFactor, out r); return r; }
        public static Matrix operator *(float scaleFactor, Matrix matrix) { Matrix r; Multiply(ref matrix, scaleFactor, out r); return r; }
        public static Matrix operator /(Matrix matrix1, Matrix matrix2) { Matrix r; Divide(ref matrix1, ref matrix2, out r); return r; }
        public static Matrix operator /(Matrix matrix1, float divider) { Matrix r; Divide(ref matrix1, divider, out r); return r; }

        public bool Equals(Matrix o)
        {
            return M11 == o.M11 && M22 == o.M22 && M33 == o.M33 && M44 == o.M44 && M12 == o.M12 && M13 == o.M13 && M14 == o.M14 && M21 == o.M21 &&
                   M23 == o.M23 && M24 == o.M24 && M31 == o.M31 && M32 == o.M32 && M34 == o.M34 && M41 == o.M41 && M42 == o.M42 && M43 == o.M43;
        }
        public override bool Equals(object obj) { return obj is Matrix && Equals((Matrix)obj); }
        public override int GetHashCode()
        {
            return M11.GetHashCode() + M12.GetHashCode() + M13.GetHashCode() + M14.GetHashCode() + M21.GetHashCode() + M22.GetHashCode() +
                   M23.GetHashCode() + M24.GetHashCode() + M31.GetHashCode() + M32.GetHashCode() + M33.GetHashCode() + M34.GetHashCode() +
                   M41.GetHashCode() + M42.GetHashCode() + M43.GetHashCode() + M44.GetHashCode();
        }
        public static bool operator ==(Matrix a, Matrix b) { return a.Equals(b); }
        public static bool operator !=(Matrix a, Matrix b) { return !a.Equals(b); }
        public override string ToString()
        {
            return "{ {M11:" + M11.ToString() + " M12:" + M12.ToString() + " M13:" + M13.ToString() + " M14:" + M14.ToString() + "} " +
                   "{M21:" + M21.ToString() + " M22:" + M22.ToString() + " M23:" + M23.ToString() + " M24:" + M24.ToString() + "} " +
                   "{M31:" + M31.ToString() + " M32:" + M32.ToString() + " M33:" + M33.ToString() + " M34:" + M34.ToString() + "} " +
                   "{M41:" + M41.ToString() + " M42:" + M42.ToString() + " M43:" + M43.ToString() + " M44:" + M44.ToString() + "} }";
        }
    }
}
