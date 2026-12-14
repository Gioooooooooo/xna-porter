// Behaviour test of the XNA layer's non-math types that need no device: input state structs
// (KeyboardState, MouseState, GamePadState and its parts), Keys values, touch collections,
// the component model (GameComponentCollection events, GameComponent / DrawableGameComponent
// properties and events), GameServiceContainer. (FNA's PresentationParameters needs SDL, so it is not tested here.) Runs on .NET 9
// against FNA (the oracle) and through cil2c against xna/Xna; tests/xna/run_tests.py compares.
// Nothing here calls into the native layer (Keyboard.GetState, Game, GraphicsDevice...).
using System;
using System.Collections.Generic;
using Microsoft.Xna.Framework;
using Microsoft.Xna.Framework.Graphics;
using Microsoft.Xna.Framework.Input;
using Microsoft.Xna.Framework.Input.Touch;

static class FrameworkTests
{
    static void O(string name, string text) { Console.WriteLine(name + "|" + text); }
    static void O(string name, bool b) { O(name, b ? "true" : "false"); }
    static void O(string name, int i) { O(name, i.ToString()); }

    static void KeyboardTests()
    {
        Keys[] all = { Keys.Back, Keys.Tab, Keys.Enter, Keys.Pause, Keys.CapsLock, Keys.Kana, Keys.Kanji, Keys.Escape,
            Keys.ImeConvert, Keys.ImeNoConvert, Keys.PageUp, Keys.End, Keys.Home, Keys.Up, Keys.Down, Keys.Select, Keys.Print,
            Keys.Execute, Keys.PrintScreen, Keys.Insert, Keys.Delete, Keys.Help, Keys.D0, Keys.D9, Keys.Z, Keys.LeftWindows,
            Keys.RightWindows, Keys.Apps, Keys.Sleep, Keys.NumPad0, Keys.NumPad9, Keys.Multiply, Keys.Add, Keys.Separator,
            Keys.Subtract, Keys.Decimal, Keys.Divide, Keys.F1, Keys.F12, Keys.NumLock, Keys.Scroll, Keys.RightShift,
            Keys.LeftControl, Keys.RightControl, Keys.LeftAlt, Keys.RightAlt, Keys.BrowserBack, Keys.BrowserHome,
            Keys.VolumeMute, Keys.MediaPlayPause, Keys.LaunchMail, Keys.SelectMedia, Keys.LaunchApplication2,
            Keys.OemSemicolon, Keys.OemPlus, Keys.OemComma, Keys.OemMinus, Keys.OemPeriod, Keys.OemQuestion,
            Keys.ChatPadOrange, Keys.OemOpenBrackets, Keys.OemPipe, Keys.OemCloseBrackets, Keys.OemQuotes, Keys.Oem8,
            Keys.OemBackslash, Keys.ProcessKey, Keys.OemCopy, Keys.OemAuto, Keys.OemEnlW, Keys.Attn, Keys.Crsel,
            Keys.Exsel, Keys.EraseEof, Keys.Play, Keys.Zoom, Keys.Pa1 };
        string vals = "";
        for (int i = 0; i < all.Length; i++) vals += ((int)all[i]).ToString() + " ";
        O("Keys.all", vals.Trim());
        O("Keys.values", (int)Keys.A + " " + (int)Keys.Space + " " + (int)Keys.LeftShift + " " + (int)Keys.OemTilde + " " + (int)Keys.F24 + " " + (int)Keys.ChatPadGreen);

        KeyboardState none = new KeyboardState();
        KeyboardState ks = new KeyboardState(Keys.A, Keys.Left, Keys.LeftShift, Keys.OemClear, Keys.Back);
        O("Kbd.down", ks.IsKeyDown(Keys.A) + " " + ks.IsKeyDown(Keys.B) + " " + ks.IsKeyDown(Keys.LeftShift) + " " + ks.IsKeyDown(Keys.OemClear) + " " + ks.IsKeyDown(Keys.None));
        O("Kbd.up", ks.IsKeyUp(Keys.A) + " " + ks.IsKeyUp(Keys.B));
        O("Kbd.index", ks[Keys.Left].ToString() + " " + ks[Keys.Right].ToString());
        Keys[] pressed = ks.GetPressedKeys();
        Array.Sort(pressed);
        string p = "";
        for (int i = 0; i < pressed.Length; i++) p += (int)pressed[i] + " ";
        O("Kbd.pressed", p.Trim());
        O("Kbd.pressed.none", none.GetPressedKeys().Length);
        KeyboardState ks2 = new KeyboardState(Keys.Back, Keys.OemClear, Keys.LeftShift, Keys.Left, Keys.A);
        O("Kbd.eq", (ks == ks2) + " " + (ks != none) + " " + ks.Equals(ks2) + " " + ks.Equals((object)none) + " " + (ks.GetHashCode() == ks2.GetHashCode()));
    }

    static void MouseTests()
    {
        MouseState m = new MouseState(10, -20, 240, ButtonState.Pressed, ButtonState.Released, ButtonState.Pressed, ButtonState.Released, ButtonState.Pressed);
        O("Mouse.fields", m.X + " " + m.Y + " " + m.ScrollWheelValue + " " + m.LeftButton + " " + m.MiddleButton + " " + m.RightButton + " " + m.XButton1 + " " + m.XButton2);
        MouseState m2 = new MouseState(10, -20, 240, ButtonState.Pressed, ButtonState.Released, ButtonState.Pressed, ButtonState.Released, ButtonState.Pressed);
        O("Mouse.eq", (m == m2) + " " + (m != new MouseState()) + " " + m.Equals(m2));
        O("Mouse.default", new MouseState().LeftButton.ToString());
    }

    static void GamePadTests()
    {
        GamePadState s = new GamePadState(new Vector2(0.5f, -0.25f), new Vector2(-1f, 1f), 0.75f, 0.1f, Buttons.A, Buttons.DPadUp, Buttons.LeftShoulder);
        O("Pad.connected", s.IsConnected);
        O("Pad.buttons", s.Buttons.A + " " + s.Buttons.B + " " + s.Buttons.LeftShoulder + " " + s.DPad.Up + " " + s.DPad.Down);
        O("Pad.down", s.IsButtonDown(Buttons.A) + " " + s.IsButtonDown(Buttons.A | Buttons.B) + " " + s.IsButtonUp(Buttons.Start) + " " + s.IsButtonDown(Buttons.DPadUp));
        O("Pad.sticks", s.ThumbSticks.Left.X + " " + s.ThumbSticks.Left.Y + " " + s.ThumbSticks.Right.X + " " + s.ThumbSticks.Right.Y);
        O("Pad.triggers", s.Triggers.Left + " " + s.Triggers.Right);
        GamePadState s2 = new GamePadState(new Vector2(0.5f, -0.25f), new Vector2(-1f, 1f), 0.75f, 0.1f, Buttons.LeftShoulder, Buttons.A, Buttons.DPadUp);
        O("Pad.eq", (s == s2) + " " + (s.Buttons == s2.Buttons) + " " + (s.DPad == s2.DPad) + " " + (s.ThumbSticks == s2.ThumbSticks) + " " + (s.Triggers == s2.Triggers) + " " + (s != new GamePadState()));
        O("Pad.default", new GamePadState().IsConnected + " " + new GamePadState().Buttons.A);
        O("Pad.parts", new GamePadTriggers(0.2f, 0.3f).Right + " " + new GamePadThumbSticks(Vector2.One, Vector2.Zero).Left.Y);
    }

    static void TouchTests()
    {
        TouchCollection empty = new TouchCollection();
        O("Touch.empty", empty.Count + " " + empty.IsReadOnly);
        TouchLocation a = new TouchLocation(1, TouchLocationState.Pressed, new Vector2(3f, 4f));
        TouchLocation b = new TouchLocation(2, TouchLocationState.Moved, new Vector2(5f, 6f), TouchLocationState.Pressed, new Vector2(1f, 2f));
        TouchCollection tc = new TouchCollection(new TouchLocation[] { a, b });
        O("Touch.count", tc.Count + " " + tc.IsConnected);
        O("Touch.items", tc[0].Id + " " + tc[1].State + " " + tc[1].Position.X + " " + tc.IndexOf(b) + " " + tc.Contains(a));
        TouchLocation found;
        O("Touch.find", tc.FindById(2, out found) + " " + found.Id + " " + tc.FindById(9, out found));
        TouchLocation prev;
        O("Touch.prev", b.TryGetPreviousLocation(out prev) + " " + prev.Position.Y + " " + prev.State + " " + a.TryGetPreviousLocation(out prev));
        int n = 0;
        foreach (TouchLocation t in tc) n += t.Id;
        O("Touch.foreach", n);
        O("Touch.gesture", (int)(GestureType.Tap | GestureType.Flick | GestureType.PinchComplete));
        bool threw = false;
        try { tc.Add(a); } catch (NotSupportedException) { threw = true; }
        O("Touch.readonly", threw);
    }

    class Counter : DrawableGameComponent
    {
        public int Inits;
        public Counter() : base(null) { }
        public override void Initialize() { Inits++; }
    }

    static void ComponentTests()
    {
        GameComponentCollection c = new GameComponentCollection();
        List<string> log = new List<string>();
        c.ComponentAdded += delegate(object s, GameComponentCollectionEventArgs e) { log.Add("+" + ((GameComponent)e.GameComponent).UpdateOrder); };
        c.ComponentRemoved += delegate(object s, GameComponentCollectionEventArgs e) { log.Add("-" + ((GameComponent)e.GameComponent).UpdateOrder); };
        GameComponent g1 = new GameComponent(null);
        g1.UpdateOrder = 5;
        Counter g2 = new Counter();
        g2.UpdateOrder = 7;
        c.Add(g1);
        c.Add(g2);
        bool dup = false;
        try { c.Add(g1); } catch (ArgumentException) { dup = true; }
        c.Remove(g1);
        c.Insert(0, g1);
        c.Clear();
        O("Comp.events", string.Join(" ", log.ToArray()) + " dup=" + dup + " count=" + c.Count);

        int enabledEvents = 0, orderEvents = 0, visibleEvents = 0, drawOrderEvents = 0;
        g2.EnabledChanged += delegate { enabledEvents++; };
        g2.UpdateOrderChanged += delegate { orderEvents++; };
        g2.VisibleChanged += delegate { visibleEvents++; };
        g2.DrawOrderChanged += delegate { drawOrderEvents++; };
        g2.Enabled = true;        // unchanged: no event
        g2.Enabled = false;
        g2.UpdateOrder = 7;       // unchanged
        g2.UpdateOrder = 1;
        g2.Visible = false;
        g2.Visible = false;
        g2.DrawOrder = 3;
        O("Comp.props", g2.Enabled + " " + g2.UpdateOrder + " " + g2.Visible + " " + g2.DrawOrder + " " + (g2.Game == null));
        O("Comp.changed", enabledEvents + " " + orderEvents + " " + visibleEvents + " " + drawOrderEvents);
        O("Comp.defaults", new GameComponent(null).Enabled + " " + new GameComponent(null).UpdateOrder + " " + new Counter().Visible + " " + new Counter().DrawOrder);
        bool disposed = false;
        GameComponent g3 = new GameComponent(null);
        g3.Disposed += delegate { disposed = true; };
        g3.Dispose();
        O("Comp.disposed", disposed);
    }

    interface IFoo { int X { get; } }
    class Foo : IFoo { public int X { get { return 42; } } }

    static void ServiceTests()
    {
        GameServiceContainer s = new GameServiceContainer();
        O("Svc.empty", s.GetService(typeof(IFoo)) == null);
        s.AddService(typeof(IFoo), new Foo());
        O("Svc.get", ((IFoo)s.GetService(typeof(IFoo))).X);
        bool dup = false;
        try { s.AddService(typeof(IFoo), new Foo()); } catch (ArgumentException) { dup = true; }
        O("Svc.dup", dup);
        s.RemoveService(typeof(IFoo));
        O("Svc.removed", s.GetService(typeof(IFoo)) == null);
        bool nul = false;
        try { s.GetService(null); } catch (ArgumentNullException) { nul = true; }
        O("Svc.null", nul);
    }

    static void PresentationTests()
    {
        O("Orientation", (int)DisplayOrientation.Default + " " + (int)DisplayOrientation.LandscapeLeft + " " + (int)DisplayOrientation.LandscapeRight + " " + (int)DisplayOrientation.Portrait);
        O("GDM.defaults", GraphicsDeviceManager.DefaultBackBufferWidth + " " + GraphicsDeviceManager.DefaultBackBufferHeight);
    }

    static void Main()
    {
        KeyboardTests();
        MouseTests();
        GamePadTests();
        TouchTests();
        ComponentTests();
        ServiceTests();
        PresentationTests();
    }
}
