// Microsoft.Xna.Framework.Game: the application model (Game, GameTime, components, services,
// GraphicsDeviceManager) and TitleLocation. Game.Run drives XNA's fixed-timestep loop:
// Initialize (which ends with LoadContent), then Update at TargetElapsedTime steps and one
// Draw + present per frame.
using System;
using System.Collections.Generic;
using System.Collections.ObjectModel;
using Microsoft.Xna.Framework.Content;
using Microsoft.Xna.Framework.Graphics;

namespace Microsoft.Xna.Framework
{
    public interface IGameComponent { void Initialize(); }
    public interface IUpdateable
    {
        bool Enabled { get; }
        int UpdateOrder { get; }
        event EventHandler<EventArgs> EnabledChanged;
        event EventHandler<EventArgs> UpdateOrderChanged;
        void Update(GameTime gameTime);
    }
    public interface IDrawable
    {
        bool Visible { get; }
        int DrawOrder { get; }
        event EventHandler<EventArgs> VisibleChanged;
        event EventHandler<EventArgs> DrawOrderChanged;
        void Draw(GameTime gameTime);
    }

    public class GameComponent : IGameComponent, IUpdateable, IDisposable
    {
        private readonly Game game;
        private bool enabled = true;
        private int updateOrder;
        public GameComponent(Game game) { this.game = game; }
        ~GameComponent() { Dispose(false); }
        public Game Game { get { return game; } }
        public bool Enabled
        {
            get { return enabled; }
            set { if (enabled != value) { enabled = value; OnEnabledChanged(this, EventArgs.Empty); } }
        }
        public int UpdateOrder
        {
            get { return updateOrder; }
            set { if (updateOrder != value) { updateOrder = value; OnUpdateOrderChanged(this, EventArgs.Empty); } }
        }
        public event EventHandler<EventArgs> EnabledChanged;
        public event EventHandler<EventArgs> UpdateOrderChanged;
        public event EventHandler<EventArgs> Disposed;
        public virtual void Initialize() { }
        public virtual void Update(GameTime gameTime) { }
        protected virtual void OnEnabledChanged(object sender, EventArgs args) { if (EnabledChanged != null) EnabledChanged(this, args); }
        protected virtual void OnUpdateOrderChanged(object sender, EventArgs args) { if (UpdateOrderChanged != null) UpdateOrderChanged(this, args); }
        public void Dispose()
        {
            Dispose(true);
            GC.SuppressFinalize(this);
        }
        protected virtual void Dispose(bool disposing)
        {
            if (!disposing) return;
            lock (this)
            {
                if (game != null) game.Components.Remove(this);
                if (Disposed != null) Disposed(this, EventArgs.Empty);
            }
        }
    }

    public class DrawableGameComponent : GameComponent, IDrawable
    {
        private bool initialized;
        private bool visible = true;
        private int drawOrder;
        private IGraphicsDeviceService deviceService;

        public DrawableGameComponent(Game game) : base(game) { }

        public GraphicsDevice GraphicsDevice
        {
            get
            {
                if (deviceService == null)
                    throw new InvalidOperationException("The GraphicsDevice property of a DrawableGameComponent cannot be read before Initialize.");
                return deviceService.GraphicsDevice;
            }
        }
        public bool Visible
        {
            get { return visible; }
            set { if (visible != value) { visible = value; OnVisibleChanged(this, EventArgs.Empty); } }
        }
        public int DrawOrder
        {
            get { return drawOrder; }
            set { if (drawOrder != value) { drawOrder = value; OnDrawOrderChanged(this, EventArgs.Empty); } }
        }
        public event EventHandler<EventArgs> VisibleChanged;
        public event EventHandler<EventArgs> DrawOrderChanged;

        public override void Initialize()
        {
            base.Initialize();
            if (!initialized)
            {
                deviceService = Game.Services.GetService(typeof(IGraphicsDeviceService)) as IGraphicsDeviceService;
                if (deviceService == null)
                    throw new InvalidOperationException("No graphics device service: create a GraphicsDeviceManager before initializing components.");
                if (deviceService.GraphicsDevice != null) LoadContent();
            }
            initialized = true;
        }
        public virtual void Draw(GameTime gameTime) { }
        protected virtual void LoadContent() { }
        protected virtual void UnloadContent() { }
        protected override void Dispose(bool disposing)
        {
            if (disposing) UnloadContent();
            base.Dispose(disposing);
        }
        protected virtual void OnVisibleChanged(object sender, EventArgs args) { if (VisibleChanged != null) VisibleChanged(this, args); }
        protected virtual void OnDrawOrderChanged(object sender, EventArgs args) { if (DrawOrderChanged != null) DrawOrderChanged(this, args); }
    }

    public class GameComponentCollectionEventArgs : EventArgs
    {
        private readonly IGameComponent component;
        public GameComponentCollectionEventArgs(IGameComponent gameComponent) { component = gameComponent; }
        public IGameComponent GameComponent { get { return component; } }
    }

    public sealed class GameComponentCollection : Collection<IGameComponent>
    {
        public event EventHandler<GameComponentCollectionEventArgs> ComponentAdded;
        public event EventHandler<GameComponentCollectionEventArgs> ComponentRemoved;

        protected override void InsertItem(int index, IGameComponent item)
        {
            if (IndexOf(item) != -1) throw new ArgumentException("Cannot add the same game component to a game component collection multiple times.");
            base.InsertItem(index, item);
            if (item != null && ComponentAdded != null) ComponentAdded(this, new GameComponentCollectionEventArgs(item));
        }
        protected override void RemoveItem(int index)
        {
            IGameComponent item = this[index];
            base.RemoveItem(index);
            if (item != null && ComponentRemoved != null) ComponentRemoved(this, new GameComponentCollectionEventArgs(item));
        }
        protected override void ClearItems()
        {
            IGameComponent[] items = new IGameComponent[Count];
            CopyTo(items, 0);
            base.ClearItems();
            for (int i = 0; i < items.Length; i++)
                if (items[i] != null && ComponentRemoved != null) ComponentRemoved(this, new GameComponentCollectionEventArgs(items[i]));
        }
        protected override void SetItem(int index, IGameComponent item) { throw new NotSupportedException("Cannot set an item of a game component collection."); }
    }

    public class GameServiceContainer : IServiceProvider
    {
        private readonly Dictionary<Type, object> services = new Dictionary<Type, object>();
        public void AddService(Type type, object provider)
        {
            if (type == null) throw new ArgumentNullException("type");
            if (provider == null) throw new ArgumentNullException("provider");
            if (services.ContainsKey(type)) throw new ArgumentException("A service of this type is already present.", "type");

            services.Add(type, provider);
        }
        public void RemoveService(Type type)
        {
            if (type == null) throw new ArgumentNullException("type");
            services.Remove(type);
        }
        public object GetService(Type serviceType)
        {
            if (serviceType == null) throw new ArgumentNullException("serviceType");
            object o;
            return services.TryGetValue(serviceType, out o) ? o : null;
        }
    }
    public class GameTime
    {
        private TimeSpan elapsed, total;
        private bool runningSlowly;
        public GameTime() { }
        public GameTime(TimeSpan totalGameTime, TimeSpan elapsedGameTime) { total = totalGameTime; elapsed = elapsedGameTime; }
        public GameTime(TimeSpan totalGameTime, TimeSpan elapsedGameTime, bool isRunningSlowly) { total = totalGameTime; elapsed = elapsedGameTime; runningSlowly = isRunningSlowly; }
        public TimeSpan ElapsedGameTime { get { return elapsed; } }
        public TimeSpan TotalGameTime { get { return total; } }
        public bool IsRunningSlowly { get { return runningSlowly; } }
        internal void Set(TimeSpan totalGameTime, TimeSpan elapsedGameTime, bool slow) { total = totalGameTime; elapsed = elapsedGameTime; runningSlowly = slow; }
    }

    /// <summary>Read through reflection by the game (CharlieText): the folder of the title's files.</summary>
    public static class TitleLocation
    {
        public static string Path { get { return Native.TitlePath(); } }
    }

    public class Game : IDisposable
    {
        private readonly GameServiceContainer services = new GameServiceContainer();
        private readonly GameComponentCollection components = new GameComponentCollection();
        private ContentManager content;
        internal GraphicsDeviceManager graphicsDeviceManager;
        private bool exitRequested;
        private TimeSpan targetElapsedTime = new TimeSpan(166667);
        private bool fixedTimeStep = true;
        private int frame;

        public Game()
        {
            Native.PlatformInit();
            // The game reads TitleLocation.Path through reflection (Assembly.GetType + GetMethod + Invoke).
            Cil2C.Runtime.ReflectionTable.Register("Microsoft.Xna.Framework.TitleLocation", "get_Path", InvokeTitleLocationPath);
            content = new ContentManager(services);
            components.ComponentAdded += OnComponentAdded;
            components.ComponentRemoved += OnComponentRemoved;
        }

        // XNA keeps the updateable and drawable components sorted by UpdateOrder / DrawOrder
        // (stable: equal orders keep the order they were added in).
        private readonly List<IUpdateable> updateables = new List<IUpdateable>();
        private readonly List<IDrawable> drawables = new List<IDrawable>();
        private readonly List<IUpdateable> updateScratch = new List<IUpdateable>();
        private readonly List<IDrawable> drawScratch = new List<IDrawable>();
        private bool initialized, suppressDraw, resetElapsed;

        void OnComponentAdded(object sender, GameComponentCollectionEventArgs e)
        {
            if (initialized) e.GameComponent.Initialize();
            IUpdateable u = e.GameComponent as IUpdateable;
            if (u != null) { InsertSorted(u); u.UpdateOrderChanged += OnUpdateOrderChanged; }
            IDrawable d = e.GameComponent as IDrawable;
            if (d != null) { InsertSorted(d); d.DrawOrderChanged += OnDrawOrderChanged; }
        }
        void OnComponentRemoved(object sender, GameComponentCollectionEventArgs e)
        {
            IUpdateable u = e.GameComponent as IUpdateable;
            if (u != null) { updateables.Remove(u); u.UpdateOrderChanged -= OnUpdateOrderChanged; }
            IDrawable d = e.GameComponent as IDrawable;
            if (d != null) { drawables.Remove(d); d.DrawOrderChanged -= OnDrawOrderChanged; }
        }
        void OnUpdateOrderChanged(object sender, EventArgs e)
        {
            IUpdateable u = (IUpdateable)sender;
            updateables.Remove(u);
            InsertSorted(u);
        }
        void OnDrawOrderChanged(object sender, EventArgs e)
        {
            IDrawable d = (IDrawable)sender;
            drawables.Remove(d);
            InsertSorted(d);
        }
        void InsertSorted(IUpdateable u)
        {
            int i = updateables.Count;
            while (i > 0 && updateables[i - 1].UpdateOrder > u.UpdateOrder) i--;
            updateables.Insert(i, u);
        }
        void InsertSorted(IDrawable d)
        {
            int i = drawables.Count;
            while (i > 0 && drawables[i - 1].DrawOrder > d.DrawOrder) i--;
            drawables.Insert(i, d);
        }

        static object InvokeTitleLocationPath(object target, object[] args) { return TitleLocation.Path; }

        private GameWindow window;
        public GameWindow Window { get { if (window == null) window = new PortGameWindow(this); return window; } }
        public GameComponentCollection Components { get { return components; } }
        public ContentManager Content { get { return content; } set { content = value; } }
        public GameServiceContainer Services { get { return services; } }
        public GraphicsDevice GraphicsDevice { get { return graphicsDeviceManager != null ? graphicsDeviceManager.GraphicsDevice : null; } }
        public bool IsActive { get { return true; } }
        public TimeSpan InactiveSleepTime { get; set; }
        public LaunchParameters LaunchParameters { get { return launchParameters; } }
        private readonly LaunchParameters launchParameters = new LaunchParameters();
        public event EventHandler<EventArgs> Activated;
        public event EventHandler<EventArgs> Deactivated;
        public event EventHandler<EventArgs> Exiting;
        public event EventHandler<EventArgs> Disposed;
        protected virtual void OnActivated(object sender, EventArgs args) { if (Activated != null) Activated(this, args); }
        protected virtual void OnDeactivated(object sender, EventArgs args) { if (Deactivated != null) Deactivated(this, args); }
        protected virtual void OnExiting(object sender, EventArgs args) { if (Exiting != null) Exiting(this, args); }
        /// <summary>The next Update reports a zero elapsed time and the fixed-step backlog is dropped.</summary>
        public void ResetElapsedTime() { resetElapsed = true; }
        public void SuppressDraw() { suppressDraw = true; }
        public bool IsMouseVisible { get; set; }
        public bool IsFixedTimeStep { get { return fixedTimeStep; } set { fixedTimeStep = value; } }
        public TimeSpan TargetElapsedTime { get { return targetElapsedTime; } set { targetElapsedTime = value; } }

        public void Exit() { exitRequested = true; }

        protected virtual void Initialize()
        {
            // components added while others initialize are initialized when they are added
            IGameComponent[] list = new IGameComponent[components.Count];
            components.CopyTo(list, 0);
            initialized = true;
            for (int i = 0; i < list.Length; i++) list[i].Initialize();
            if (GraphicsDevice != null) LoadContent();
        }
        protected virtual void LoadContent() { }
        protected virtual void UnloadContent() { }
        protected virtual void BeginRun() { }
        protected virtual void EndRun() { }
        protected virtual bool BeginDraw() { return true; }
        protected virtual void EndDraw() { }

        protected virtual void Update(GameTime gameTime)
        {
            // a copy: components may add or remove components while they update
            updateScratch.Clear();
            updateScratch.AddRange(updateables);
            for (int i = 0; i < updateScratch.Count; i++)
                if (updateScratch[i].Enabled) updateScratch[i].Update(gameTime);
        }

        protected virtual void Draw(GameTime gameTime)
        {
            drawScratch.Clear();
            drawScratch.AddRange(drawables);
            for (int i = 0; i < drawScratch.Count; i++)
                if (drawScratch[i].Visible) drawScratch[i].Draw(gameTime);
        }

        public void Run()
        {
            if (graphicsDeviceManager != null) graphicsDeviceManager.CreateDevice();
            Native.Log("xna: Game.Run: Initialize");
            Initialize();
            Native.Log("xna: Game.Run: entering the game loop");
            BeginRun();

            GameTime gameTime = new GameTime();
            TimeSpan total = TimeSpan.Zero;
            long target = targetElapsedTime.Ticks;
            long last = Native.Ticks();
            long accumulated = target;   // the first frame updates once
            while (!exitRequested && !Native.QuitRequested())
            {
                long now = Native.Ticks();
                long delta = now - last;
                if (delta < 0) delta = 0;
                last = now;
                if (resetElapsed)
                {
                    resetElapsed = false;
                    delta = 0;
                    if (fixedTimeStep) accumulated = target;
                }
                if (fixedTimeStep)
                {
                    accumulated += delta;
                    if (accumulated < target)
                    {
                        int waitUs = (int)((target - accumulated) / 10);
                        if (waitUs > 1000) Native.SleepMicroseconds(waitUs - 500);
                        continue;
                    }
                    // XNA catches up with several Updates, then gives up and reports running slowly.
                    int updates = 0;
                    bool slow = accumulated > target * 2;
                    while (accumulated >= target && updates < 4 && !exitRequested)
                    {
                        total = total + targetElapsedTime;
                        gameTime.Set(total, targetElapsedTime, slow);
                        FrameworkDispatcher.Update();   // audio/media pump, as XNA's Game.Tick
                        Update(gameTime);
                        accumulated -= target;
                        updates++;
                    }
                    if (accumulated >= target) accumulated = 0;   // drop the backlog
                }
                else
                {
                    TimeSpan el = new TimeSpan(delta);
                    total = total + el;
                    gameTime.Set(total, el, false);
                    FrameworkDispatcher.Update();
                    Update(gameTime);
                }
                if (exitRequested) break;
                if (suppressDraw) suppressDraw = false;
                else if (BeginDraw())
                {
                    Draw(gameTime);
                    EndDraw();
                }
                if (graphicsDeviceManager != null) graphicsDeviceManager.GraphicsDevice.Present();
                Native.FrameEnd(frame);
                frame++;
            }
            OnExiting(this, EventArgs.Empty);
            EndRun();
            UnloadContent();
            Native.Log("xna: Game.Run: exit after " + frame.ToString() + " frames");
        }

        public void Dispose()
        {
            Dispose(true);
            GC.SuppressFinalize(this);
        }
        protected virtual void Dispose(bool disposing)
        {
            if (!disposing) return;
            for (int i = components.Count - 1; i >= 0; i--)
            {
                IDisposable d = components[i] as IDisposable;
                if (d != null) d.Dispose();
            }
            if (Disposed != null) Disposed(this, EventArgs.Empty);
        }
    }

    /// <summary>Command-line arguments: none on a console.</summary>
    public class LaunchParameters : Dictionary<string, string> { }

    public interface IGraphicsDeviceManager
    {
        bool BeginDraw();
        void CreateDevice();
        void EndDraw();
    }

    public class GraphicsDeviceManager : IGraphicsDeviceService, IDisposable, IGraphicsDeviceManager
    {
        private readonly Game game;
        private GraphicsDevice device;
        // XNA's defaults; the 360 (and cmgfx) scale the back buffer to the display
        private int width = DefaultBackBufferWidth, height = DefaultBackBufferHeight;
        private bool vsync = true;

        public static readonly int DefaultBackBufferWidth = 800;
        public static readonly int DefaultBackBufferHeight = 480;

        public GraphicsDeviceManager(Game game)
        {
            if (game == null) throw new ArgumentNullException("game");
            this.game = game;
            game.graphicsDeviceManager = this;
            game.Services.AddService(typeof(IGraphicsDeviceManager), this);
            game.Services.AddService(typeof(IGraphicsDeviceService), this);
        }

        public GraphicsDevice GraphicsDevice { get { return device; } }
        public GraphicsProfile GraphicsProfile { get; set; }
        public SurfaceFormat PreferredBackBufferFormat { get { return SurfaceFormat.Color; } set { } }
        public DepthFormat PreferredDepthStencilFormat { get { return depthFormat; } set { depthFormat = value; } }
        private DepthFormat depthFormat = DepthFormat.Depth24;
        public DisplayOrientation SupportedOrientations { get; set; }
        public event EventHandler<EventArgs> DeviceCreated;
        public event EventHandler<EventArgs> DeviceDisposing;
        public event EventHandler<EventArgs> DeviceReset;
        public event EventHandler<EventArgs> DeviceResetting;
        public event EventHandler<PreparingDeviceSettingsEventArgs> PreparingDeviceSettings;
        public event EventHandler<EventArgs> Disposed;
        bool IGraphicsDeviceManager.BeginDraw() { return true; }
        void IGraphicsDeviceManager.EndDraw() { }
        void IGraphicsDeviceManager.CreateDevice() { CreateDevice(); }
        public void Dispose() { if (Disposed != null) Disposed(this, EventArgs.Empty); }
        public int PreferredBackBufferWidth { get { return width; } set { width = value; } }
        public int PreferredBackBufferHeight { get { return height; } set { height = value; } }
        public bool SynchronizeWithVerticalRetrace { get { return vsync; } set { vsync = value; } }
        public bool PreferMultiSampling { get; set; }
        public bool IsFullScreen { get; set; }

        internal void CreateDevice()
        {
            if (device != null) return;
            int rc = Native.GfxInit(width, height, vsync ? 1 : 0);
            if (rc != 0) throw new InvalidOperationException("graphics device creation failed (" + rc.ToString() + ")");
            device = new GraphicsDevice(width, height);
            device.presentation.DepthStencilFormat = depthFormat;
            device.presentation.IsFullScreen = IsFullScreen;
            if (DeviceCreated != null) DeviceCreated(this, EventArgs.Empty);
        }

        /// <summary>The native back buffer is created once (at the preferred size when the device is created); later
        /// changes only update the managed view of it.</summary>
        public void ApplyChanges()
        {
            if (device == null) CreateDevice();
        }

        public void ToggleFullScreen() { }
    }
}

namespace Microsoft.Xna.Framework.GamerServices
{
    /// <summary>Pumps nothing: there is no Xbox LIVE service behind this port.</summary>
    public class GamerServicesComponent : GameComponent
    {
        public GamerServicesComponent(Game game) : base(game) { }
    }
}
