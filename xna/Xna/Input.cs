// Microsoft.Xna.Framework.Input: GamePad over the native pad layer (ioPad on the PS3 with the
// DualShock 3 mapped to the 360 layout; XInput or the keyboard on the PC). Dead zones and
// trigger thresholds are applied here as XNA 4.0 does (GamePadDeadZone.IndependentAxes).
using System;

namespace Microsoft.Xna.Framework.Input
{
    public enum ButtonState { Released = 0, Pressed = 1 }

    [Flags]
    public enum Buttons
    {
        DPadUp = 1, DPadDown = 2, DPadLeft = 4, DPadRight = 8, Start = 16, Back = 32,
        LeftStick = 64, RightStick = 128, LeftShoulder = 256, RightShoulder = 512, BigButton = 2048,
        A = 4096, B = 8192, X = 16384, Y = 32768,
        LeftThumbstickLeft = 2097152, RightTrigger = 4194304, LeftTrigger = 8388608,
        RightThumbstickUp = 16777216, RightThumbstickDown = 33554432, RightThumbstickRight = 67108864,
        RightThumbstickLeft = 134217728, LeftThumbstickUp = 268435456, LeftThumbstickDown = 536870912,
        LeftThumbstickRight = 1073741824
    }

    public enum GamePadDeadZone { None = 0, IndependentAxes = 1, Circular = 2 }

    public enum GamePadType
    {
        Unknown = 0, GamePad = 1, Wheel = 2, ArcadeStick = 3, FlightStick = 4, DancePad = 5, Guitar = 6,
        AlternateGuitar = 7, DrumKit = 8, BigButtonPad = 768
    }

    /// <summary>A connected pad is reported as a standard Xbox 360 controller (the DualShock 3 is mapped to it).</summary>
    public struct GamePadCapabilities
    {
        private bool connected;
        internal GamePadCapabilities(bool connected) { this.connected = connected; }
        public bool IsConnected { get { return connected; } }
        public GamePadType GamePadType { get { return connected ? GamePadType.GamePad : GamePadType.Unknown; } }
        public bool HasAButton { get { return connected; } }
        public bool HasBButton { get { return connected; } }
        public bool HasXButton { get { return connected; } }
        public bool HasYButton { get { return connected; } }
        public bool HasBackButton { get { return connected; } }
        public bool HasStartButton { get { return connected; } }
        public bool HasBigButton { get { return false; } }
        public bool HasDPadUpButton { get { return connected; } }
        public bool HasDPadDownButton { get { return connected; } }
        public bool HasDPadLeftButton { get { return connected; } }
        public bool HasDPadRightButton { get { return connected; } }
        public bool HasLeftShoulderButton { get { return connected; } }
        public bool HasRightShoulderButton { get { return connected; } }
        public bool HasLeftStickButton { get { return connected; } }
        public bool HasRightStickButton { get { return connected; } }
        public bool HasLeftTrigger { get { return connected; } }
        public bool HasRightTrigger { get { return connected; } }
        public bool HasLeftXThumbStick { get { return connected; } }
        public bool HasLeftYThumbStick { get { return connected; } }
        public bool HasRightXThumbStick { get { return connected; } }
        public bool HasRightYThumbStick { get { return connected; } }
        public bool HasLeftVibrationMotor { get { return connected; } }
        public bool HasRightVibrationMotor { get { return connected; } }
        public bool HasVoiceSupport { get { return false; } }
    }

    public struct GamePadButtons
    {
        internal Buttons buttons;
        public GamePadButtons(Buttons buttons) { this.buttons = buttons; }
        ButtonState S(Buttons b) { return (buttons & b) == b ? ButtonState.Pressed : ButtonState.Released; }
        public ButtonState A { get { return S(Buttons.A); } }
        public ButtonState B { get { return S(Buttons.B); } }
        public ButtonState X { get { return S(Buttons.X); } }
        public ButtonState Y { get { return S(Buttons.Y); } }
        public ButtonState Back { get { return S(Buttons.Back); } }
        public ButtonState Start { get { return S(Buttons.Start); } }
        public ButtonState LeftShoulder { get { return S(Buttons.LeftShoulder); } }
        public ButtonState RightShoulder { get { return S(Buttons.RightShoulder); } }
        public ButtonState LeftStick { get { return S(Buttons.LeftStick); } }
        public ButtonState RightStick { get { return S(Buttons.RightStick); } }
        public ButtonState BigButton { get { return S(Buttons.BigButton); } }
        public override int GetHashCode() { return (int)buttons; }
        public override bool Equals(object obj) { return obj is GamePadButtons && this == (GamePadButtons)obj; }
        public static bool operator ==(GamePadButtons left, GamePadButtons right) { return left.buttons == right.buttons; }
        public static bool operator !=(GamePadButtons left, GamePadButtons right) { return left.buttons != right.buttons; }
    }

    public struct GamePadDPad
    {
        private ButtonState up, down, left, right;
        public GamePadDPad(ButtonState upValue, ButtonState downValue, ButtonState leftValue, ButtonState rightValue)
        { up = upValue; down = downValue; left = leftValue; right = rightValue; }
        public ButtonState Up { get { return up; } }
        public ButtonState Down { get { return down; } }
        public ButtonState Left { get { return left; } }
        public ButtonState Right { get { return right; } }
        public override int GetHashCode() { return (int)up | (int)down << 1 | (int)left << 2 | (int)right << 3; }
        public override bool Equals(object obj) { return obj is GamePadDPad && this == (GamePadDPad)obj; }
        public static bool operator ==(GamePadDPad a, GamePadDPad b) { return a.up == b.up && a.down == b.down && a.left == b.left && a.right == b.right; }
        public static bool operator !=(GamePadDPad a, GamePadDPad b) { return !(a == b); }
    }

    public struct GamePadThumbSticks
    {
        private Vector2 left, right;
        public GamePadThumbSticks(Vector2 leftThumbstick, Vector2 rightThumbstick) { left = leftThumbstick; right = rightThumbstick; }
        public Vector2 Left { get { return left; } }
        public Vector2 Right { get { return right; } }
        public override int GetHashCode() { return left.GetHashCode() + right.GetHashCode(); }
        public override bool Equals(object obj) { return obj is GamePadThumbSticks && this == (GamePadThumbSticks)obj; }
        public static bool operator ==(GamePadThumbSticks a, GamePadThumbSticks b) { return a.left == b.left && a.right == b.right; }
        public static bool operator !=(GamePadThumbSticks a, GamePadThumbSticks b) { return !(a == b); }
    }

    public struct GamePadTriggers
    {
        private float left, right;
        public GamePadTriggers(float leftTrigger, float rightTrigger) { left = leftTrigger; right = rightTrigger; }
        public float Left { get { return left; } }
        public float Right { get { return right; } }
        public override int GetHashCode() { return left.GetHashCode() + right.GetHashCode(); }
        public override bool Equals(object obj) { return obj is GamePadTriggers && this == (GamePadTriggers)obj; }
        public static bool operator ==(GamePadTriggers a, GamePadTriggers b) { return a.left == b.left && a.right == b.right; }
        public static bool operator !=(GamePadTriggers a, GamePadTriggers b) { return !(a == b); }
    }

    public struct GamePadState
    {
        private bool connected;
        private int packet;
        private GamePadButtons buttons;
        private GamePadDPad dpad;
        private GamePadThumbSticks sticks;
        private GamePadTriggers triggers;

        public GamePadState(GamePadThumbSticks thumbSticks, GamePadTriggers triggers, GamePadButtons buttons, GamePadDPad dPad)
        {
            connected = true; packet = 0;
            sticks = thumbSticks; this.triggers = triggers; this.buttons = buttons; dpad = dPad;
        }

        internal GamePadState(bool connected, int packet, Buttons b, Vector2 left, Vector2 right, float lt, float rt)
        {
            this.connected = connected;
            this.packet = packet;
            buttons = new GamePadButtons(b);
            dpad = new GamePadDPad(
                (b & Microsoft.Xna.Framework.Input.Buttons.DPadUp) != 0 ? ButtonState.Pressed : ButtonState.Released,
                (b & Microsoft.Xna.Framework.Input.Buttons.DPadDown) != 0 ? ButtonState.Pressed : ButtonState.Released,
                (b & Microsoft.Xna.Framework.Input.Buttons.DPadLeft) != 0 ? ButtonState.Pressed : ButtonState.Released,
                (b & Microsoft.Xna.Framework.Input.Buttons.DPadRight) != 0 ? ButtonState.Pressed : ButtonState.Released);
            sticks = new GamePadThumbSticks(left, right);
            triggers = new GamePadTriggers(lt, rt);
        }

        public bool IsConnected { get { return connected; } }
        public int PacketNumber { get { return packet; } }
        public GamePadButtons Buttons { get { return buttons; } }
        public GamePadDPad DPad { get { return dpad; } }
        public GamePadThumbSticks ThumbSticks { get { return sticks; } }
        public GamePadTriggers Triggers { get { return triggers; } }
        public GamePadState(Vector2 leftThumbStick, Vector2 rightThumbStick, float leftTrigger, float rightTrigger, params Buttons[] buttons)
            : this(true, 0, Combine(buttons), leftThumbStick, rightThumbStick, leftTrigger, rightTrigger) { }
        static Buttons Combine(Buttons[] buttons)
        {
            Buttons b = 0;
            if (buttons != null) for (int i = 0; i < buttons.Length; i++) b |= buttons[i];
            return b;
        }
        public bool IsButtonDown(Buttons button) { return (buttons.buttons & button) == button; }
        public bool IsButtonUp(Buttons button) { return (buttons.buttons & button) != button; }
        public override int GetHashCode() { return sticks.GetHashCode() ^ triggers.GetHashCode() ^ buttons.GetHashCode() ^ dpad.GetHashCode(); }
        public override bool Equals(object obj) { return obj is GamePadState && this == (GamePadState)obj; }
        public static bool operator ==(GamePadState left, GamePadState right)
        {
            return left.connected == right.connected && left.packet == right.packet && left.buttons == right.buttons &&
                   left.dpad == right.dpad && left.sticks == right.sticks && left.triggers == right.triggers;
        }
        public static bool operator !=(GamePadState left, GamePadState right) { return !(left == right); }
        public override string ToString()
        {
            if (!connected) return "{IsConnected:False}";
            return "{IsConnected:True PacketNumber:" + packet.ToString() + "}";
        }
    }

    public static class GamePad
    {
        private static int packet;
        // XINPUT_GAMEPAD_LEFT/RIGHT_THUMB_DEADZONE and XINPUT_GAMEPAD_TRIGGER_THRESHOLD, normalised.
        private const float LeftDeadZone = 7849f / 32767f;
        private const float RightDeadZone = 8689f / 32767f;
        private const float TriggerThreshold = 30f / 255f;

        static float Axis(float v, float dz)
        {
            if (v > dz) return (v - dz) / (1f - dz);
            if (v < -dz) return (v + dz) / (1f - dz);
            return 0f;
        }
        static float Trigger(float v)
        {
            if (v <= TriggerThreshold) return 0f;
            return (v - TriggerThreshold) / (1f - TriggerThreshold);
        }

        public static GamePadState GetState(PlayerIndex playerIndex) { return GetState(playerIndex, GamePadDeadZone.IndependentAxes); }

        public static GamePadState GetState(PlayerIndex playerIndex, GamePadDeadZone deadZoneMode)
        {
            uint b;
            float lx, ly, rx, ry, lt, rt;
            int connected = Native.PadGet((int)playerIndex, out b, out lx, out ly, out rx, out ry, out lt, out rt);
            if (connected == 0) return new GamePadState();
            if (deadZoneMode != GamePadDeadZone.None)
            {
                lx = Axis(lx, LeftDeadZone); ly = Axis(ly, LeftDeadZone);
                rx = Axis(rx, RightDeadZone); ry = Axis(ry, RightDeadZone);
            }
            lt = Trigger(lt); rt = Trigger(rt);
            Buttons buttons = (Buttons)b;
            if (lt > 0f) buttons |= Buttons.LeftTrigger;
            if (rt > 0f) buttons |= Buttons.RightTrigger;
            if (lx < 0f) buttons |= Buttons.LeftThumbstickLeft; else if (lx > 0f) buttons |= Buttons.LeftThumbstickRight;
            if (ly < 0f) buttons |= Buttons.LeftThumbstickDown; else if (ly > 0f) buttons |= Buttons.LeftThumbstickUp;
            if (rx < 0f) buttons |= Buttons.RightThumbstickLeft; else if (rx > 0f) buttons |= Buttons.RightThumbstickRight;
            if (ry < 0f) buttons |= Buttons.RightThumbstickDown; else if (ry > 0f) buttons |= Buttons.RightThumbstickUp;
            packet++;
            return new GamePadState(true, packet, buttons, new Vector2(lx, ly), new Vector2(rx, ry), lt, rt);
        }

        public static GamePadCapabilities GetCapabilities(PlayerIndex playerIndex)
        {
            uint b;
            float lx, ly, rx, ry, lt, rt;
            bool connected = Native.PadGet((int)playerIndex, out b, out lx, out ly, out rx, out ry, out lt, out rt) != 0;
            return new GamePadCapabilities(connected);
        }

        public static bool SetVibration(PlayerIndex playerIndex, float leftMotor, float rightMotor)
        {
            Native.PadVibrate((int)playerIndex, leftMotor, rightMotor);
            return true;
        }
    }
}
