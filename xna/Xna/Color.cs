// Microsoft.Xna.Framework.Color (XNA 4.0): packed R8G8B8A8 with R in the low byte, premultiplied
// alpha by convention. Float constructors clamp, scale by 255 and round with Math.Round (as XNA's
// PackUtils); Lerp and the scalar multiply work on integers in 16.16 fixed point as XNA does.
// The named colors are XNA's (the web colors, Transparent = 0).
using System;

namespace Microsoft.Xna.Framework
{
    public struct Color : IEquatable<Color>
    {
        private uint packedValue;

        public Color(int r, int g, int b, int a)
        {
            if (((r | g | b | a) & -256) != 0)
            {
                r = ClampToByte32(r); g = ClampToByte32(g); b = ClampToByte32(b); a = ClampToByte32(a);
            }
            g <<= 8; b <<= 16; a <<= 24;
            packedValue = (uint)(r | g | b | a);
        }
        public Color(int r, int g, int b) : this(r, g, b, 255) { }
        public Color(float r, float g, float b, float a) { packedValue = PackHelper(r, g, b, a); }
        public Color(float r, float g, float b) { packedValue = PackHelper(r, g, b, 1f); }
        public Color(Vector4 vector) { packedValue = PackHelper(vector.X, vector.Y, vector.Z, vector.W); }
        public Color(Vector3 vector) { packedValue = PackHelper(vector.X, vector.Y, vector.Z, 1f); }

        static int ClampToByte32(int value) { if (value < 0) return 0; if (value > 255) return 255; return value; }
        static int ClampToByte64(long value) { if (value < 0L) return 0; if (value > 255L) return 255; return (int)value; }
        static uint PackHelper(float x, float y, float z, float w)
        {
            uint num = PackUNorm(255f, x);
            uint num2 = PackUNorm(255f, y) << 8;
            uint num3 = PackUNorm(255f, z) << 16;
            uint num4 = PackUNorm(255f, w) << 24;
            return num | num2 | num3 | num4;
        }
        static uint PackUNorm(float bitmask, float value)
        {
            value *= bitmask;
            return (uint)ClampAndRound(value, 0f, bitmask);
        }
        static double ClampAndRound(float value, float min, float max)
        {
            if (value != value) return 0.0;
            if (value > 3.4028235e38f) return max;
            if (value < -3.4028235e38f) return min;
            if (value < min) return min;
            if (value > max) return max;
            return Math.Round(value);
        }
        static Color Packed(uint v) { Color c; c.packedValue = v; return c; }

        public uint PackedValue { get { return packedValue; } set { packedValue = value; } }
        public byte R { get { return (byte)packedValue; } set { packedValue = (packedValue & 0xFFFFFF00u) | value; } }
        public byte G { get { return (byte)(packedValue >> 8); } set { packedValue = (packedValue & 0xFFFF00FFu) | ((uint)value << 8); } }
        public byte B { get { return (byte)(packedValue >> 16); } set { packedValue = (packedValue & 0xFF00FFFFu) | ((uint)value << 16); } }
        public byte A { get { return (byte)(packedValue >> 24); } set { packedValue = (packedValue & 0x00FFFFFFu) | ((uint)value << 24); } }

        public Vector3 ToVector3() { return new Vector3((float)R / 255f, (float)G / 255f, (float)B / 255f); }
        public Vector4 ToVector4() { return new Vector4((float)R / 255f, (float)G / 255f, (float)B / 255f, (float)A / 255f); }

        public static Color FromNonPremultiplied(Vector4 vector) { return new Color(vector.X * vector.W, vector.Y * vector.W, vector.Z * vector.W, vector.W); }
        public static Color FromNonPremultiplied(int r, int g, int b, int a)
        {
            r = ClampToByte64((long)r * (long)a / 255L);
            g = ClampToByte64((long)g * (long)a / 255L);
            b = ClampToByte64((long)b * (long)a / 255L);
            a = ClampToByte32(a);
            return Packed((uint)(r | g << 8 | b << 16 | a << 24));
        }

        public static Color Lerp(Color value1, Color value2, float amount)
        {
            uint p = value1.packedValue, q = value2.packedValue;
            int r1 = (byte)p, g1 = (byte)(p >> 8), b1 = (byte)(p >> 16), a1 = (byte)(p >> 24);
            int r2 = (byte)q, g2 = (byte)(q >> 8), b2 = (byte)(q >> 16), a2 = (byte)(q >> 24);
            int t = (int)PackUNorm(65536f, amount);
            int r = r1 + ((r2 - r1) * t >> 16);
            int g = g1 + ((g2 - g1) * t >> 16);
            int b = b1 + ((b2 - b1) * t >> 16);
            int a = a1 + ((a2 - a1) * t >> 16);
            return Packed((uint)(r | g << 8 | b << 16 | a << 24));
        }
        public static Color Multiply(Color value, float scale)
        {
            uint p = value.packedValue;
            uint r = (byte)p, g = (byte)(p >> 8), b = (byte)(p >> 16), a = (byte)(p >> 24);
            scale *= 65536f;
            uint s = scale < 0f ? 0u : (scale > 16777215f ? 16777215u : (uint)scale);
            r = r * s >> 16; g = g * s >> 16; b = b * s >> 16; a = a * s >> 16;
            if (r > 255) r = 255;
            if (g > 255) g = 255;
            if (b > 255) b = 255;
            if (a > 255) a = 255;
            return Packed(r | (g << 8) | (b << 16) | (a << 24));
        }
        public static Color operator *(Color value, float scale) { return Multiply(value, scale); }

        public bool Equals(Color other) { return packedValue == other.packedValue; }
        public override bool Equals(object obj) { return obj is Color && Equals((Color)obj); }
        public override int GetHashCode() { return packedValue.GetHashCode(); }
        public static bool operator ==(Color a, Color b) { return a.packedValue == b.packedValue; }
        public static bool operator !=(Color a, Color b) { return a.packedValue != b.packedValue; }
        public override string ToString()
        {
            return "{R:" + R.ToString() + " G:" + G.ToString() + " B:" + B.ToString() + " A:" + A.ToString() + "}";
        }

        public static Color Transparent { get { return Packed(0u); } }
        public static Color AliceBlue { get { return Packed(0xFFFFF8F0u); } }
        public static Color AntiqueWhite { get { return Packed(0xFFD7EBFAu); } }
        public static Color Aqua { get { return Packed(0xFFFFFF00u); } }
        public static Color Aquamarine { get { return Packed(0xFFD4FF7Fu); } }
        public static Color Azure { get { return Packed(0xFFFFFFF0u); } }
        public static Color Beige { get { return Packed(0xFFDCF5F5u); } }
        public static Color Bisque { get { return Packed(0xFFC4E4FFu); } }
        public static Color Black { get { return Packed(0xFF000000u); } }
        public static Color BlanchedAlmond { get { return Packed(0xFFCDEBFFu); } }
        public static Color Blue { get { return Packed(0xFFFF0000u); } }
        public static Color BlueViolet { get { return Packed(0xFFE22B8Au); } }
        public static Color Brown { get { return Packed(0xFF2A2AA5u); } }
        public static Color BurlyWood { get { return Packed(0xFF87B8DEu); } }
        public static Color CadetBlue { get { return Packed(0xFFA09E5Fu); } }
        public static Color Chartreuse { get { return Packed(0xFF00FF7Fu); } }
        public static Color Chocolate { get { return Packed(0xFF1E69D2u); } }
        public static Color Coral { get { return Packed(0xFF507FFFu); } }
        public static Color CornflowerBlue { get { return Packed(0xFFED9564u); } }
        public static Color Cornsilk { get { return Packed(0xFFDCF8FFu); } }
        public static Color Crimson { get { return Packed(0xFF3C14DCu); } }
        public static Color Cyan { get { return Packed(0xFFFFFF00u); } }
        public static Color DarkBlue { get { return Packed(0xFF8B0000u); } }
        public static Color DarkCyan { get { return Packed(0xFF8B8B00u); } }
        public static Color DarkGoldenrod { get { return Packed(0xFF0B86B8u); } }
        public static Color DarkGray { get { return Packed(0xFFA9A9A9u); } }
        public static Color DarkGreen { get { return Packed(0xFF006400u); } }
        public static Color DarkKhaki { get { return Packed(0xFF6BB7BDu); } }
        public static Color DarkMagenta { get { return Packed(0xFF8B008Bu); } }
        public static Color DarkOliveGreen { get { return Packed(0xFF2F6B55u); } }
        public static Color DarkOrange { get { return Packed(0xFF008CFFu); } }
        public static Color DarkOrchid { get { return Packed(0xFFCC3299u); } }
        public static Color DarkRed { get { return Packed(0xFF00008Bu); } }
        public static Color DarkSalmon { get { return Packed(0xFF7A96E9u); } }
        public static Color DarkSeaGreen { get { return Packed(0xFF8BBC8Fu); } }
        public static Color DarkSlateBlue { get { return Packed(0xFF8B3D48u); } }
        public static Color DarkSlateGray { get { return Packed(0xFF4F4F2Fu); } }
        public static Color DarkTurquoise { get { return Packed(0xFFD1CE00u); } }
        public static Color DarkViolet { get { return Packed(0xFFD30094u); } }
        public static Color DeepPink { get { return Packed(0xFF9314FFu); } }
        public static Color DeepSkyBlue { get { return Packed(0xFFFFBF00u); } }
        public static Color DimGray { get { return Packed(0xFF696969u); } }
        public static Color DodgerBlue { get { return Packed(0xFFFF901Eu); } }
        public static Color Firebrick { get { return Packed(0xFF2222B2u); } }
        public static Color FloralWhite { get { return Packed(0xFFF0FAFFu); } }
        public static Color ForestGreen { get { return Packed(0xFF228B22u); } }
        public static Color Fuchsia { get { return Packed(0xFFFF00FFu); } }
        public static Color Gainsboro { get { return Packed(0xFFDCDCDCu); } }
        public static Color GhostWhite { get { return Packed(0xFFFFF8F8u); } }
        public static Color Gold { get { return Packed(0xFF00D7FFu); } }
        public static Color Goldenrod { get { return Packed(0xFF20A5DAu); } }
        public static Color Gray { get { return Packed(0xFF808080u); } }
        public static Color Green { get { return Packed(0xFF008000u); } }
        public static Color GreenYellow { get { return Packed(0xFF2FFFADu); } }
        public static Color Honeydew { get { return Packed(0xFFF0FFF0u); } }
        public static Color HotPink { get { return Packed(0xFFB469FFu); } }
        public static Color IndianRed { get { return Packed(0xFF5C5CCDu); } }
        public static Color Indigo { get { return Packed(0xFF82004Bu); } }
        public static Color Ivory { get { return Packed(0xFFF0FFFFu); } }
        public static Color Khaki { get { return Packed(0xFF8CE6F0u); } }
        public static Color Lavender { get { return Packed(0xFFFAE6E6u); } }
        public static Color LavenderBlush { get { return Packed(0xFFF5F0FFu); } }
        public static Color LawnGreen { get { return Packed(0xFF00FC7Cu); } }
        public static Color LemonChiffon { get { return Packed(0xFFCDFAFFu); } }
        public static Color LightBlue { get { return Packed(0xFFE6D8ADu); } }
        public static Color LightCoral { get { return Packed(0xFF8080F0u); } }
        public static Color LightCyan { get { return Packed(0xFFFFFFE0u); } }
        public static Color LightGoldenrodYellow { get { return Packed(0xFFD2FAFAu); } }
        public static Color LightGray { get { return Packed(0xFFD3D3D3u); } }
        public static Color LightGreen { get { return Packed(0xFF90EE90u); } }
        public static Color LightPink { get { return Packed(0xFFC1B6FFu); } }
        public static Color LightSalmon { get { return Packed(0xFF7AA0FFu); } }
        public static Color LightSeaGreen { get { return Packed(0xFFAAB220u); } }
        public static Color LightSkyBlue { get { return Packed(0xFFFACE87u); } }
        public static Color LightSlateGray { get { return Packed(0xFF998877u); } }
        public static Color LightSteelBlue { get { return Packed(0xFFDEC4B0u); } }
        public static Color LightYellow { get { return Packed(0xFFE0FFFFu); } }
        public static Color Lime { get { return Packed(0xFF00FF00u); } }
        public static Color LimeGreen { get { return Packed(0xFF32CD32u); } }
        public static Color Linen { get { return Packed(0xFFE6F0FAu); } }
        public static Color Magenta { get { return Packed(0xFFFF00FFu); } }
        public static Color Maroon { get { return Packed(0xFF000080u); } }
        public static Color MediumAquamarine { get { return Packed(0xFFAACD66u); } }
        public static Color MediumBlue { get { return Packed(0xFFCD0000u); } }
        public static Color MediumOrchid { get { return Packed(0xFFD355BAu); } }
        public static Color MediumPurple { get { return Packed(0xFFDB7093u); } }
        public static Color MediumSeaGreen { get { return Packed(0xFF71B33Cu); } }
        public static Color MediumSlateBlue { get { return Packed(0xFFEE687Bu); } }
        public static Color MediumSpringGreen { get { return Packed(0xFF9AFA00u); } }
        public static Color MediumTurquoise { get { return Packed(0xFFCCD148u); } }
        public static Color MediumVioletRed { get { return Packed(0xFF8515C7u); } }
        public static Color MidnightBlue { get { return Packed(0xFF701919u); } }
        public static Color MintCream { get { return Packed(0xFFFAFFF5u); } }
        public static Color MistyRose { get { return Packed(0xFFE1E4FFu); } }
        public static Color Moccasin { get { return Packed(0xFFB5E4FFu); } }
        public static Color NavajoWhite { get { return Packed(0xFFADDEFFu); } }
        public static Color Navy { get { return Packed(0xFF800000u); } }
        public static Color OldLace { get { return Packed(0xFFE6F5FDu); } }
        public static Color Olive { get { return Packed(0xFF008080u); } }
        public static Color OliveDrab { get { return Packed(0xFF238E6Bu); } }
        public static Color Orange { get { return Packed(0xFF00A5FFu); } }
        public static Color OrangeRed { get { return Packed(0xFF0045FFu); } }
        public static Color Orchid { get { return Packed(0xFFD670DAu); } }
        public static Color PaleGoldenrod { get { return Packed(0xFFAAE8EEu); } }
        public static Color PaleGreen { get { return Packed(0xFF98FB98u); } }
        public static Color PaleTurquoise { get { return Packed(0xFFEEEEAFu); } }
        public static Color PaleVioletRed { get { return Packed(0xFF9370DBu); } }
        public static Color PapayaWhip { get { return Packed(0xFFD5EFFFu); } }
        public static Color PeachPuff { get { return Packed(0xFFB9DAFFu); } }
        public static Color Peru { get { return Packed(0xFF3F85CDu); } }
        public static Color Pink { get { return Packed(0xFFCBC0FFu); } }
        public static Color Plum { get { return Packed(0xFFDDA0DDu); } }
        public static Color PowderBlue { get { return Packed(0xFFE6E0B0u); } }
        public static Color Purple { get { return Packed(0xFF800080u); } }
        public static Color Red { get { return Packed(0xFF0000FFu); } }
        public static Color RosyBrown { get { return Packed(0xFF8F8FBCu); } }
        public static Color RoyalBlue { get { return Packed(0xFFE16941u); } }
        public static Color SaddleBrown { get { return Packed(0xFF13458Bu); } }
        public static Color Salmon { get { return Packed(0xFF7280FAu); } }
        public static Color SandyBrown { get { return Packed(0xFF60A4F4u); } }
        public static Color SeaGreen { get { return Packed(0xFF578B2Eu); } }
        public static Color SeaShell { get { return Packed(0xFFEEF5FFu); } }
        public static Color Sienna { get { return Packed(0xFF2D52A0u); } }
        public static Color Silver { get { return Packed(0xFFC0C0C0u); } }
        public static Color SkyBlue { get { return Packed(0xFFEBCE87u); } }
        public static Color SlateBlue { get { return Packed(0xFFCD5A6Au); } }
        public static Color SlateGray { get { return Packed(0xFF908070u); } }
        public static Color Snow { get { return Packed(0xFFFAFAFFu); } }
        public static Color SpringGreen { get { return Packed(0xFF7FFF00u); } }
        public static Color SteelBlue { get { return Packed(0xFFB48246u); } }
        public static Color Tan { get { return Packed(0xFF8CB4D2u); } }
        public static Color Teal { get { return Packed(0xFF808000u); } }
        public static Color Thistle { get { return Packed(0xFFD8BFD8u); } }
        public static Color Tomato { get { return Packed(0xFF4763FFu); } }
        public static Color Turquoise { get { return Packed(0xFFD0E040u); } }
        public static Color Violet { get { return Packed(0xFFEE82EEu); } }
        public static Color Wheat { get { return Packed(0xFFB3DEF5u); } }
        public static Color White { get { return Packed(0xFFFFFFFFu); } }
        public static Color WhiteSmoke { get { return Packed(0xFFF5F5F5u); } }
        public static Color Yellow { get { return Packed(0xFF00FFFFu); } }
        public static Color YellowGreen { get { return Packed(0xFF32CD9Au); } }
    }
}
