// Microsoft.Xna.Framework: GameWindow and DisplayOrientation. There is one window (the PC debug
// window, or the PS3's screen); its client area is the back buffer.
using System;

namespace Microsoft.Xna.Framework
{
    [Flags]
    public enum DisplayOrientation { Default = 0, LandscapeLeft = 1, LandscapeRight = 2, Portrait = 4 }

    public abstract class GameWindow
    {
        public abstract bool AllowUserResizing { get; set; }
        public abstract Rectangle ClientBounds { get; }
        public abstract DisplayOrientation CurrentOrientation { get; }
        public abstract IntPtr Handle { get; }
        public abstract string ScreenDeviceName { get; }
        public string Title
        {
            get { return title; }
            set { if (value == null) throw new ArgumentNullException("value"); if (title != value) { title = value; SetTitle(value); } }
        }
        private string title = "";

        public event EventHandler<EventArgs> ClientSizeChanged;
        public event EventHandler<EventArgs> OrientationChanged;
        public event EventHandler<EventArgs> ScreenDeviceNameChanged;

        public abstract void BeginScreenDeviceChange(bool willBeFullScreen);
        public void EndScreenDeviceChange(string screenDeviceName) { EndScreenDeviceChange(screenDeviceName, ClientBounds.Width, ClientBounds.Height); }
        public abstract void EndScreenDeviceChange(string screenDeviceName, int clientWidth, int clientHeight);
        protected abstract void SetTitle(string title);
        protected internal abstract void SetSupportedOrientations(DisplayOrientation orientations);

        protected void OnClientSizeChanged() { if (ClientSizeChanged != null) ClientSizeChanged(this, EventArgs.Empty); }
        protected void OnOrientationChanged() { if (OrientationChanged != null) OrientationChanged(this, EventArgs.Empty); }
        protected void OnScreenDeviceNameChanged() { if (ScreenDeviceNameChanged != null) ScreenDeviceNameChanged(this, EventArgs.Empty); }
    }

    /// <summary>The port's only window: its size is the back buffer's.</summary>
    internal sealed class PortGameWindow : GameWindow
    {
        private readonly Game game;
        private bool resizing;
        internal PortGameWindow(Game game) { this.game = game; }

        public override bool AllowUserResizing { get { return resizing; } set { resizing = value; } }
        public override Rectangle ClientBounds
        {
            get
            {
                GraphicsDeviceManager m = game.graphicsDeviceManager;
                if (m == null) return new Rectangle(0, 0, GraphicsDeviceManager.DefaultBackBufferWidth, GraphicsDeviceManager.DefaultBackBufferHeight);
                if (m.GraphicsDevice != null) return new Rectangle(0, 0, m.GraphicsDevice.Viewport.Width, m.GraphicsDevice.Viewport.Height);
                return new Rectangle(0, 0, m.PreferredBackBufferWidth, m.PreferredBackBufferHeight);
            }
        }
        public override DisplayOrientation CurrentOrientation { get { return DisplayOrientation.LandscapeLeft; } }
        public override IntPtr Handle { get { return IntPtr.Zero; } }
        public override string ScreenDeviceName { get { return "\\\\.\\DISPLAY1"; } }
        public override void BeginScreenDeviceChange(bool willBeFullScreen) { }
        public override void EndScreenDeviceChange(string screenDeviceName, int clientWidth, int clientHeight) { }
        protected override void SetTitle(string title) { }
        protected internal override void SetSupportedOrientations(DisplayOrientation orientations) { }
    }
}
