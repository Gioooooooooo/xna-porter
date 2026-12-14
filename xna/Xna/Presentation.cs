// Microsoft.Xna.Framework.Graphics: the device's presentation parameters, display modes and
// adapter, and the graphics device service. There is one adapter and one output: the PC
// debug window or the PS3's 1280x720 screen.
using System;
using System.Collections;
using System.Collections.Generic;

namespace Microsoft.Xna.Framework.Graphics
{
    public enum GraphicsProfile { Reach = 0, HiDef = 1 }
    public enum PresentInterval { Default = 0, One = 1, Two = 2, Immediate = 3 }

    public interface IGraphicsDeviceService
    {
        GraphicsDevice GraphicsDevice { get; }
        event EventHandler<EventArgs> DeviceCreated;
        event EventHandler<EventArgs> DeviceDisposing;
        event EventHandler<EventArgs> DeviceReset;
        event EventHandler<EventArgs> DeviceResetting;
    }

    public class PresentationParameters
    {
        public const int DefaultPresentRate = 60;

        public PresentationParameters()
        {
            BackBufferFormat = SurfaceFormat.Color;
            DepthStencilFormat = DepthFormat.None;
            DisplayOrientation = DisplayOrientation.Default;
            PresentationInterval = PresentInterval.Default;
            RenderTargetUsage = RenderTargetUsage.DiscardContents;
        }

        public SurfaceFormat BackBufferFormat { get; set; }
        public int BackBufferWidth { get; set; }
        public int BackBufferHeight { get; set; }
        public Rectangle Bounds { get { return new Rectangle(0, 0, BackBufferWidth, BackBufferHeight); } }
        public IntPtr DeviceWindowHandle { get; set; }
        public DepthFormat DepthStencilFormat { get; set; }
        public DisplayOrientation DisplayOrientation { get; set; }
        public bool IsFullScreen { get; set; }
        public int MultiSampleCount { get; set; }
        public PresentInterval PresentationInterval { get; set; }
        public RenderTargetUsage RenderTargetUsage { get; set; }

        public PresentationParameters Clone()
        {
            PresentationParameters p = new PresentationParameters();
            p.BackBufferFormat = BackBufferFormat; p.BackBufferWidth = BackBufferWidth; p.BackBufferHeight = BackBufferHeight;
            p.DeviceWindowHandle = DeviceWindowHandle; p.DepthStencilFormat = DepthStencilFormat; p.DisplayOrientation = DisplayOrientation;
            p.IsFullScreen = IsFullScreen; p.MultiSampleCount = MultiSampleCount; p.PresentationInterval = PresentationInterval;
            p.RenderTargetUsage = RenderTargetUsage;
            return p;
        }
    }

    public class DisplayMode
    {
        private readonly int width, height;
        private readonly SurfaceFormat format;
        internal DisplayMode(int width, int height, SurfaceFormat format) { this.width = width; this.height = height; this.format = format; }
        public int Width { get { return width; } }
        public int Height { get { return height; } }
        public SurfaceFormat Format { get { return format; } }
        public float AspectRatio { get { return height != 0 ? (float)width / (float)height : 0f; } }
        public Rectangle TitleSafeArea { get { return new Rectangle(width / 20, height / 20, width - width / 10, height - height / 10); } }
        public override string ToString()
        {
            return "{Width:" + width.ToString() + " Height:" + height.ToString() + " Format:" + format.ToString() + " AspectRatio:" + AspectRatio.ToString() + "}";
        }
    }

    public class DisplayModeCollection : IEnumerable<DisplayMode>
    {
        private readonly List<DisplayMode> modes;
        internal DisplayModeCollection(List<DisplayMode> modes) { this.modes = modes; }
        public IEnumerable<DisplayMode> this[SurfaceFormat format]
        {
            get
            {
                List<DisplayMode> l = new List<DisplayMode>();
                for (int i = 0; i < modes.Count; i++) if (modes[i].Format == format) l.Add(modes[i]);
                return l;
            }
        }
        public IEnumerator<DisplayMode> GetEnumerator() { return modes.GetEnumerator(); }
        IEnumerator IEnumerable.GetEnumerator() { return modes.GetEnumerator(); }
    }

    public sealed class GraphicsAdapter : IDisposable
    {
        private static GraphicsAdapter defaultAdapter;
        private static List<GraphicsAdapter> adapters;
        private readonly DisplayMode current;
        private readonly DisplayModeCollection modes;

        private GraphicsAdapter()
        {
            current = new DisplayMode(1280, 720, SurfaceFormat.Color);
            List<DisplayMode> l = new List<DisplayMode>();
            l.Add(new DisplayMode(640, 480, SurfaceFormat.Color));
            l.Add(new DisplayMode(1280, 720, SurfaceFormat.Color));
            modes = new DisplayModeCollection(l);
        }

        public static GraphicsAdapter DefaultAdapter
        {
            get { if (defaultAdapter == null) defaultAdapter = new GraphicsAdapter(); return defaultAdapter; }
        }
        public static System.Collections.ObjectModel.ReadOnlyCollection<GraphicsAdapter> Adapters
        {
            get
            {
                if (adapters == null) { adapters = new List<GraphicsAdapter>(); adapters.Add(DefaultAdapter); }
                return new System.Collections.ObjectModel.ReadOnlyCollection<GraphicsAdapter>(adapters);
            }
        }
        public DisplayMode CurrentDisplayMode { get { return current; } }
        public DisplayModeCollection SupportedDisplayModes { get { return modes; } }
        public string Description { get { return "cil2c graphics adapter"; } }
        public string DeviceName { get { return "\\\\.\\DISPLAY1"; } }
        public bool IsDefaultAdapter { get { return this == defaultAdapter; } }
        public bool IsWideScreen { get { return true; } }
        public bool IsProfileSupported(GraphicsProfile graphicsProfile) { return true; }
        public void Dispose() { }
    }

    public class GraphicsDeviceInformation
    {
        public GraphicsDeviceInformation()
        {
            Adapter = GraphicsAdapter.DefaultAdapter;
            PresentationParameters = new PresentationParameters();
        }
        public GraphicsAdapter Adapter { get; set; }
        public GraphicsProfile GraphicsProfile { get; set; }
        public PresentationParameters PresentationParameters { get; set; }
    }

    public class PreparingDeviceSettingsEventArgs : EventArgs
    {
        private readonly GraphicsDeviceInformation info;
        public PreparingDeviceSettingsEventArgs(GraphicsDeviceInformation graphicsDeviceInformation) { info = graphicsDeviceInformation; }
        public GraphicsDeviceInformation GraphicsDeviceInformation { get { return info; } }
    }

    public partial class GraphicsDevice
    {
        internal readonly PresentationParameters presentation = new PresentationParameters();
        public PresentationParameters PresentationParameters { get { return presentation; } }
        public GraphicsAdapter Adapter { get { return GraphicsAdapter.DefaultAdapter; } }
        public DisplayMode DisplayMode { get { return GraphicsAdapter.DefaultAdapter.CurrentDisplayMode; } }
        public GraphicsProfile GraphicsProfile { get { return GraphicsProfile.HiDef; } }
        public GraphicsDeviceStatus GraphicsDeviceStatus { get { return GraphicsDeviceStatus.Normal; } }
        public event EventHandler<EventArgs> DeviceLost;
        public event EventHandler<EventArgs> DeviceReset;
        public event EventHandler<EventArgs> DeviceResetting;
        public event EventHandler<EventArgs> Disposing;
    }

    public enum GraphicsDeviceStatus { Normal = 0, Lost = 1, NotReset = 2 }
}
