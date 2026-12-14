// Microsoft.Xna.Framework.Input: Keyboard, KeyboardState, Keys, KeyState, Mouse, MouseState.
// Keys values are XNA's (= Windows virtual-key codes). The native side is
// xna/native/xna_input.c: GetAsyncKeyState/GetCursorPos on the PC while the game window
// has the focus; on the PS3 no keyboard or mouse is reported (as a 360 without a chatpad).
using System;
using System.Collections.Generic;
using Cil2C.Runtime;

namespace Microsoft.Xna.Framework.Input
{
    public enum KeyState { Up = 0, Down = 1 }

    public enum Keys
    {
        None = 0, Back = 8, Tab = 9, Enter = 13, Pause = 19, CapsLock = 20, Kana = 21, Kanji = 25, Escape = 27,
        ImeConvert = 28, ImeNoConvert = 29, Space = 32, PageUp = 33, PageDown = 34, End = 35, Home = 36,
        Left = 37, Up = 38, Right = 39, Down = 40, Select = 41, Print = 42, Execute = 43, PrintScreen = 44,
        Insert = 45, Delete = 46, Help = 47,
        D0 = 48, D1 = 49, D2 = 50, D3 = 51, D4 = 52, D5 = 53, D6 = 54, D7 = 55, D8 = 56, D9 = 57,
        A = 65, B = 66, C = 67, D = 68, E = 69, F = 70, G = 71, H = 72, I = 73, J = 74, K = 75, L = 76, M = 77,
        N = 78, O = 79, P = 80, Q = 81, R = 82, S = 83, T = 84, U = 85, V = 86, W = 87, X = 88, Y = 89, Z = 90,
        LeftWindows = 91, RightWindows = 92, Apps = 93, Sleep = 95,
        NumPad0 = 96, NumPad1 = 97, NumPad2 = 98, NumPad3 = 99, NumPad4 = 100, NumPad5 = 101, NumPad6 = 102,
        NumPad7 = 103, NumPad8 = 104, NumPad9 = 105, Multiply = 106, Add = 107, Separator = 108, Subtract = 109,
        Decimal = 110, Divide = 111,
        F1 = 112, F2 = 113, F3 = 114, F4 = 115, F5 = 116, F6 = 117, F7 = 118, F8 = 119, F9 = 120, F10 = 121,
        F11 = 122, F12 = 123, F13 = 124, F14 = 125, F15 = 126, F16 = 127, F17 = 128, F18 = 129, F19 = 130,
        F20 = 131, F21 = 132, F22 = 133, F23 = 134, F24 = 135,
        NumLock = 144, Scroll = 145, LeftShift = 160, RightShift = 161, LeftControl = 162, RightControl = 163,
        LeftAlt = 164, RightAlt = 165, BrowserBack = 166, BrowserForward = 167, BrowserRefresh = 168,
        BrowserStop = 169, BrowserSearch = 170, BrowserFavorites = 171, BrowserHome = 172, VolumeMute = 173,
        VolumeDown = 174, VolumeUp = 175, MediaNextTrack = 176, MediaPreviousTrack = 177, MediaStop = 178,
        MediaPlayPause = 179, LaunchMail = 180, SelectMedia = 181, LaunchApplication1 = 182, LaunchApplication2 = 183,
        OemSemicolon = 186, OemPlus = 187, OemComma = 188, OemMinus = 189, OemPeriod = 190, OemQuestion = 191,
        OemTilde = 192, ChatPadGreen = 202, ChatPadOrange = 203, OemOpenBrackets = 219, OemPipe = 220,
        OemCloseBrackets = 221, OemQuotes = 222, Oem8 = 223, OemBackslash = 226, ProcessKey = 229, OemCopy = 242,
        OemAuto = 243, OemEnlW = 244, Attn = 246, Crsel = 247, Exsel = 248, EraseEof = 249, Play = 250, Zoom = 251,
        Pa1 = 253, OemClear = 254
    }

    /// <summary>256 key bits, as XNA stores them.</summary>
    public struct KeyboardState
    {
        private uint k0, k1, k2, k3, k4, k5, k6, k7;

        public KeyboardState(params Keys[] keys)
        {
            k0 = k1 = k2 = k3 = k4 = k5 = k6 = k7 = 0;
            if (keys != null) for (int i = 0; i < keys.Length; i++) Set(keys[i]);
        }
        internal KeyboardState(uint[] w)
        {
            k0 = w[0]; k1 = w[1]; k2 = w[2]; k3 = w[3]; k4 = w[4]; k5 = w[5]; k6 = w[6]; k7 = w[7];
        }

        uint Word(int i)
        {
            switch (i)
            {
                case 0: return k0; case 1: return k1; case 2: return k2; case 3: return k3;
                case 4: return k4; case 5: return k5; case 6: return k6; default: return k7;
            }
        }
        void Set(Keys key)
        {
            int k = (int)key;
            if (k < 0 || k > 255) return;
            uint bit = 1u << (k & 31);
            switch (k >> 5)
            {
                case 0: k0 |= bit; break; case 1: k1 |= bit; break; case 2: k2 |= bit; break; case 3: k3 |= bit; break;
                case 4: k4 |= bit; break; case 5: k5 |= bit; break; case 6: k6 |= bit; break; default: k7 |= bit; break;
            }
        }

        public bool IsKeyDown(Keys key)
        {
            int k = (int)key;
            if (k < 0 || k > 255) return false;
            return (Word(k >> 5) & (1u << (k & 31))) != 0;
        }
        public bool IsKeyUp(Keys key) { return !IsKeyDown(key); }
        public KeyState this[Keys key] { get { return IsKeyDown(key) ? KeyState.Down : KeyState.Up; } }

        public Keys[] GetPressedKeys()
        {
            List<Keys> l = new List<Keys>();
            for (int i = 0; i < 8; i++)
            {
                uint w = Word(i);
                if (w == 0) continue;
                for (int b = 0; b < 32; b++) if ((w & (1u << b)) != 0) l.Add((Keys)(i * 32 + b));
            }
            return l.ToArray();
        }

        public override int GetHashCode() { return (int)(k0 ^ k1 ^ k2 ^ k3 ^ k4 ^ k5 ^ k6 ^ k7); }
        public override bool Equals(object obj) { return obj is KeyboardState && this == (KeyboardState)obj; }
        public static bool operator ==(KeyboardState a, KeyboardState b)
        {
            return a.k0 == b.k0 && a.k1 == b.k1 && a.k2 == b.k2 && a.k3 == b.k3 && a.k4 == b.k4 && a.k5 == b.k5 && a.k6 == b.k6 && a.k7 == b.k7;
        }
        public static bool operator !=(KeyboardState a, KeyboardState b) { return !(a == b); }
    }

    public static class Keyboard
    {
        private static readonly uint[] words = new uint[8];

        public static KeyboardState GetState()
        {
            NativeInput.KeyboardGet(words);
            return new KeyboardState(words);
        }
        /// <summary>The chatpad of a player. The PC keyboard counts as player one's.</summary>
        public static KeyboardState GetState(PlayerIndex playerIndex)
        {
            return playerIndex == PlayerIndex.One ? GetState() : new KeyboardState();
        }
    }

    public struct MouseState
    {
        private int x, y, wheel;
        private ButtonState left, middle, right, x1, x2;

        public MouseState(int x, int y, int scrollWheel, ButtonState leftButton, ButtonState middleButton, ButtonState rightButton,
                          ButtonState xButton1, ButtonState xButton2)
        {
            this.x = x; this.y = y; wheel = scrollWheel;
            left = leftButton; middle = middleButton; right = rightButton; x1 = xButton1; x2 = xButton2;
        }

        public int X { get { return x; } }
        public int Y { get { return y; } }
        public int ScrollWheelValue { get { return wheel; } }
        public ButtonState LeftButton { get { return left; } }
        public ButtonState MiddleButton { get { return middle; } }
        public ButtonState RightButton { get { return right; } }
        public ButtonState XButton1 { get { return x1; } }
        public ButtonState XButton2 { get { return x2; } }

        public override int GetHashCode() { return x ^ (y << 16) ^ wheel ^ ((int)left | (int)middle << 1 | (int)right << 2 | (int)x1 << 3 | (int)x2 << 4) << 24; }
        public override bool Equals(object obj) { return obj is MouseState && this == (MouseState)obj; }
        public override string ToString()
        {
            return "{X:" + x.ToString() + " Y:" + y.ToString() + " LeftButton:" + left.ToString() + " MiddleButton:" + middle.ToString() +
                   " RightButton:" + right.ToString() + " XButton1:" + x1.ToString() + " XButton2:" + x2.ToString() + " ScrollWheelValue:" + wheel.ToString() + "}";
        }
        public static bool operator ==(MouseState a, MouseState b)
        {
            return a.x == b.x && a.y == b.y && a.wheel == b.wheel && a.left == b.left && a.middle == b.middle && a.right == b.right && a.x1 == b.x1 && a.x2 == b.x2;
        }
        public static bool operator !=(MouseState a, MouseState b) { return !(a == b); }
    }

    public static class Mouse
    {
        public static IntPtr WindowHandle { get; set; }

        public static MouseState GetState()
        {
            int x, y, wheel;
            uint b;
            NativeInput.MouseGet(out x, out y, out wheel, out b);
            return new MouseState(x, y, wheel,
                (b & 1) != 0 ? ButtonState.Pressed : ButtonState.Released,
                (b & 4) != 0 ? ButtonState.Pressed : ButtonState.Released,
                (b & 2) != 0 ? ButtonState.Pressed : ButtonState.Released,
                (b & 8) != 0 ? ButtonState.Pressed : ButtonState.Released,
                (b & 16) != 0 ? ButtonState.Pressed : ButtonState.Released);
        }
        public static void SetPosition(int x, int y) { NativeInput.MouseSet(x, y); }
    }

    internal static class NativeInput
    {
        [RuntimeImport("xna_kbd_get")] internal static extern bool KeyboardGet(uint[] words);
        [RuntimeImport("xna_mouse_get")] internal static extern bool MouseGet(out int x, out int y, out int wheel, out uint buttons);
        [RuntimeImport("xna_mouse_set")] internal static extern void MouseSet(int x, int y);
    }
}
