// Microsoft.Xna.Framework value types: PlayerIndex, MathHelper, Point, Rectangle. Vector2/3/4,
// Matrix, Quaternion, Color, Plane, Ray and the bounding volumes have their own files. Arithmetic
// follows XNA 4.0 operation for operation, so results match the 360 build bit for bit wherever
// single-precision IEEE arithmetic is used (tests/xna compares them with FNA).
using System;

namespace Microsoft.Xna.Framework
{
    public enum PlayerIndex { One = 0, Two = 1, Three = 2, Four = 3 }

    public static class MathHelper
    {
        public const float E = 2.7182817f;
        public const float Log10E = 0.4342945f;
        public const float Log2E = 1.442695f;
        public const float Pi = 3.1415927f;
        public const float PiOver2 = 1.5707964f;
        public const float PiOver4 = 0.7853982f;
        public const float TwoPi = 6.2831855f;

        public static float ToRadians(float degrees) { return degrees * 0.017453292f; }
        public static float ToDegrees(float radians) { return radians * 57.29578f; }
        public static float Distance(float value1, float value2) { return Math.Abs(value1 - value2); }
        public static float Min(float value1, float value2) { return Math.Min(value1, value2); }
        public static float Max(float value1, float value2) { return Math.Max(value1, value2); }
        public static float Clamp(float value, float min, float max)
        {
            value = (value > max) ? max : value;
            value = (value < min) ? min : value;
            return value;
        }
        public static float Lerp(float value1, float value2, float amount) { return value1 + (value2 - value1) * amount; }
        public static float Barycentric(float value1, float value2, float value3, float amount1, float amount2)
        {
            return value1 + amount1 * (value2 - value1) + amount2 * (value3 - value1);
        }
        public static float SmoothStep(float value1, float value2, float amount)
        {
            float num = Clamp(amount, 0f, 1f);
            return Lerp(value1, value2, num * num * (3f - 2f * num));
        }
        public static float CatmullRom(float value1, float value2, float value3, float value4, float amount)
        {
            float num = amount * amount;
            float num2 = amount * num;
            return 0.5f * (2f * value2 + (-value1 + value3) * amount + (2f * value1 - 5f * value2 + 4f * value3 - value4) * num + (-value1 + 3f * value2 - 3f * value3 + value4) * num2);
        }
        public static float Hermite(float value1, float tangent1, float value2, float tangent2, float amount)
        {
            float num3 = amount;
            float num = num3 * num3;
            float num2 = num3 * num;
            float num7 = 2f * num2 - 3f * num + 1f;
            float num6 = -2f * num2 + 3f * num;
            float num5 = num2 - 2f * num + num3;
            float num4 = num2 - num;
            return value1 * num7 + value2 * num6 + tangent1 * num5 + tangent2 * num4;
        }
        public static float WrapAngle(float angle)
        {
            angle = (float)IEEERemainder(angle, 6.2831854820251465);
            if (angle <= -3.141593f) angle += 6.283185f;
            else if (angle > 3.141593f) angle -= 6.283185f;
            return angle;
        }
        /// <summary>Math.IEEERemainder: x - y * round-half-even(x / y).</summary>
        static double IEEERemainder(double x, double y)
        {
            if (x != x || y != y || y == 0.0 || x == double.PositiveInfinity || x == double.NegativeInfinity) return double.NaN;
            double r = x - y * Math.Round(x / y);
            if (r == 0.0 && x < 0.0) return -0.0;
            return r;
        }

        internal static void CheckArrays(Array sourceArray, Array destinationArray)
        {
            if (sourceArray == null) throw new ArgumentNullException("sourceArray");
            if (destinationArray == null) throw new ArgumentNullException("destinationArray");
            if (destinationArray.Length < sourceArray.Length) throw new ArgumentException("The destination array is smaller than the source array.");
        }
        internal static void CheckRanges(Array sourceArray, int sourceIndex, Array destinationArray, int destinationIndex, int length)
        {
            if (sourceArray == null) throw new ArgumentNullException("sourceArray");
            if (destinationArray == null) throw new ArgumentNullException("destinationArray");
            if ((long)sourceArray.Length < (long)sourceIndex + (long)length) throw new ArgumentException("The source array is too small for the given sourceIndex and length.");
            if ((long)destinationArray.Length < (long)destinationIndex + (long)length) throw new ArgumentException("The destination array is too small for the given destinationIndex and length.");
        }
    }

    public struct Point : IEquatable<Point>
    {
        public int X;
        public int Y;
        public Point(int x, int y) { X = x; Y = y; }
        public static Point Zero { get { return new Point(0, 0); } }
        public bool Equals(Point other) { return X == other.X && Y == other.Y; }
        public override bool Equals(object obj) { return obj is Point && Equals((Point)obj); }
        public override int GetHashCode() { return X.GetHashCode() + Y.GetHashCode(); }
        public static bool operator ==(Point a, Point b) { return a.X == b.X && a.Y == b.Y; }
        public static bool operator !=(Point a, Point b) { return a.X != b.X || a.Y != b.Y; }
        public override string ToString() { return "{X:" + X.ToString() + " Y:" + Y.ToString() + "}"; }
    }

    public struct Rectangle : IEquatable<Rectangle>
    {
        public int X;
        public int Y;
        public int Width;
        public int Height;

        public Rectangle(int x, int y, int width, int height) { X = x; Y = y; Width = width; Height = height; }
        public static Rectangle Empty { get { return new Rectangle(); } }
        public int Left { get { return X; } }
        public int Right { get { return X + Width; } }
        public int Top { get { return Y; } }
        public int Bottom { get { return Y + Height; } }
        public Point Location { get { return new Point(X, Y); } set { X = value.X; Y = value.Y; } }
        public Point Center { get { return new Point(X + Width / 2, Y + Height / 2); } }
        public bool IsEmpty { get { return Width == 0 && Height == 0 && X == 0 && Y == 0; } }

        public bool Contains(int x, int y) { return X <= x && x < X + Width && Y <= y && y < Y + Height; }
        public bool Contains(Point value) { return X <= value.X && value.X < X + Width && Y <= value.Y && value.Y < Y + Height; }
        public void Contains(ref Point value, out bool result) { result = Contains(value); }
        public bool Contains(Rectangle value)
        {
            return X <= value.X && value.X + value.Width <= X + Width && Y <= value.Y && value.Y + value.Height <= Y + Height;
        }
        public void Contains(ref Rectangle value, out bool result) { result = Contains(value); }
        public bool Intersects(Rectangle value)
        {
            return value.X < X + Width && X < value.X + value.Width && value.Y < Y + Height && Y < value.Y + value.Height;
        }
        public void Intersects(ref Rectangle value, out bool result) { result = Intersects(value); }
        public void Offset(Point amount) { X += amount.X; Y += amount.Y; }
        public void Offset(int offsetX, int offsetY) { X += offsetX; Y += offsetY; }
        public void Inflate(int horizontalAmount, int verticalAmount)
        {
            X -= horizontalAmount; Y -= verticalAmount; Width += horizontalAmount * 2; Height += verticalAmount * 2;
        }

        public static Rectangle Intersect(Rectangle value1, Rectangle value2) { Rectangle r; Intersect(ref value1, ref value2, out r); return r; }
        public static void Intersect(ref Rectangle value1, ref Rectangle value2, out Rectangle result)
        {
            int num = value1.X + value1.Width, num2 = value2.X + value2.Width;
            int num3 = value1.Y + value1.Height, num4 = value2.Y + value2.Height;
            int num5 = value1.X > value2.X ? value1.X : value2.X;
            int num6 = value1.Y > value2.Y ? value1.Y : value2.Y;
            int num7 = num < num2 ? num : num2;
            int num8 = num3 < num4 ? num3 : num4;
            if (num7 > num5 && num8 > num6) result = new Rectangle(num5, num6, num7 - num5, num8 - num6);
            else result = new Rectangle(0, 0, 0, 0);
        }
        public static Rectangle Union(Rectangle value1, Rectangle value2) { Rectangle r; Union(ref value1, ref value2, out r); return r; }
        public static void Union(ref Rectangle value1, ref Rectangle value2, out Rectangle result)
        {
            int num = value1.X + value1.Width, num2 = value2.X + value2.Width;
            int num3 = value1.Y + value1.Height, num4 = value2.Y + value2.Height;
            int num5 = value1.X < value2.X ? value1.X : value2.X;
            int num6 = value1.Y < value2.Y ? value1.Y : value2.Y;
            int num7 = num > num2 ? num : num2;
            int num8 = num3 > num4 ? num3 : num4;
            result = new Rectangle(num5, num6, num7 - num5, num8 - num6);
        }

        public bool Equals(Rectangle other) { return X == other.X && Y == other.Y && Width == other.Width && Height == other.Height; }
        public override bool Equals(object obj) { return obj is Rectangle && Equals((Rectangle)obj); }
        public override int GetHashCode() { return X.GetHashCode() + Y.GetHashCode() + Width.GetHashCode() + Height.GetHashCode(); }
        public static bool operator ==(Rectangle a, Rectangle b) { return a.Equals(b); }
        public static bool operator !=(Rectangle a, Rectangle b) { return !a.Equals(b); }
        public override string ToString()
        {
            return "{X:" + X.ToString() + " Y:" + Y.ToString() + " Width:" + Width.ToString() + " Height:" + Height.ToString() + "}";
        }
    }
}
