// Microsoft.Xna.Framework.Input.Touch (XNA 4.0). The Xbox 360 and the PS3 have no touch panel:
// TouchPanel reports no touch device, no touches and no gestures, as XNA does on the 360.
using System;
using System.Collections;
using System.Collections.Generic;

namespace Microsoft.Xna.Framework.Input.Touch
{
    public enum TouchLocationState { Invalid = 0, Released = 1, Pressed = 2, Moved = 3 }

    [Flags]
    public enum GestureType
    {
        None = 0, Tap = 1, DoubleTap = 2, Hold = 4, HorizontalDrag = 8, VerticalDrag = 16, FreeDrag = 32,
        Pinch = 64, Flick = 128, DragComplete = 256, PinchComplete = 512
    }

    public struct TouchLocation : IEquatable<TouchLocation>
    {
        private int id;
        private Vector2 position, previousPosition;
        private TouchLocationState state, previousState;
        private float pressure, previousPressure;

        public TouchLocation(int id, TouchLocationState state, Vector2 position)
            : this(id, state, position, TouchLocationState.Invalid, Vector2.Zero) { }
        public TouchLocation(int id, TouchLocationState state, Vector2 position, TouchLocationState previousState, Vector2 previousPosition)
        {
            this.id = id; this.state = state; this.position = position;
            this.previousState = previousState; this.previousPosition = previousPosition;
            pressure = 0f; previousPressure = 0f;
        }

        public int Id { get { return id; } }
        public Vector2 Position { get { return position; } }
        public float Pressure { get { return pressure; } }
        public TouchLocationState State { get { return state; } }

        public bool TryGetPreviousLocation(out TouchLocation previousLocation)
        {
            if (previousState == TouchLocationState.Invalid)
            {
                previousLocation = new TouchLocation();
                return false;
            }
            previousLocation = new TouchLocation(id, previousState, previousPosition);
            return true;
        }

        public bool Equals(TouchLocation other) { return id == other.id && position == other.position && previousPosition == other.previousPosition; }
        public override bool Equals(object obj) { return obj is TouchLocation && Equals((TouchLocation)obj); }
        public override int GetHashCode() { return id; }
        public override string ToString() { return "{Position:" + position.ToString() + "}"; }
        public static bool operator ==(TouchLocation a, TouchLocation b) { return a.Equals(b); }
        public static bool operator !=(TouchLocation a, TouchLocation b) { return !a.Equals(b); }
    }

    public struct TouchCollection : IList<TouchLocation>
    {
        private TouchLocation[] locations;

        public TouchCollection(TouchLocation[] touches)
        {
            if (touches == null) throw new ArgumentNullException("touches");
            locations = touches;
        }

        /// <summary>Whether a touch panel exists: never on the Xbox 360 or the PS3.</summary>
        public bool IsConnected { get { return false; } }
        public int Count { get { return locations == null ? 0 : locations.Length; } }
        public bool IsReadOnly { get { return true; } }
        public TouchLocation this[int index]
        {
            get { if (index < 0 || index >= Count) throw new ArgumentOutOfRangeException("index"); return locations[index]; }
            set { throw new NotSupportedException(); }
        }

        public bool FindById(int id, out TouchLocation touchLocation)
        {
            for (int i = 0; i < Count; i++)
                if (locations[i].Id == id) { touchLocation = locations[i]; return true; }
            touchLocation = new TouchLocation();
            return false;
        }
        public int IndexOf(TouchLocation item)
        {
            for (int i = 0; i < Count; i++) if (locations[i] == item) return i;
            return -1;
        }
        public bool Contains(TouchLocation item) { return IndexOf(item) >= 0; }
        public void CopyTo(TouchLocation[] array, int arrayIndex)
        {
            for (int i = 0; i < Count; i++) array[arrayIndex + i] = locations[i];
        }
        public void Insert(int index, TouchLocation item) { throw new NotSupportedException(); }
        public void RemoveAt(int index) { throw new NotSupportedException(); }
        public void Add(TouchLocation item) { throw new NotSupportedException(); }
        public void Clear() { throw new NotSupportedException(); }
        public bool Remove(TouchLocation item) { throw new NotSupportedException(); }

        public Enumerator GetEnumerator() { return new Enumerator(this); }
        IEnumerator<TouchLocation> IEnumerable<TouchLocation>.GetEnumerator() { return new Enumerator(this); }
        IEnumerator IEnumerable.GetEnumerator() { return new Enumerator(this); }

        public struct Enumerator : IEnumerator<TouchLocation>
        {
            private TouchCollection collection;
            private int position;
            internal Enumerator(TouchCollection collection) { this.collection = collection; position = -1; }
            public TouchLocation Current { get { return collection[position]; } }
            object IEnumerator.Current { get { return collection[position]; } }
            public bool MoveNext() { position++; return position < collection.Count; }
            public void Reset() { position = -1; }
            public void Dispose() { }
        }
    }

    public struct GestureSample
    {
        private GestureType type;
        private TimeSpan timestamp;
        private Vector2 position, position2, delta, delta2;

        public GestureSample(GestureType gestureType, TimeSpan timestamp, Vector2 position, Vector2 position2, Vector2 delta, Vector2 delta2)
        {
            type = gestureType; this.timestamp = timestamp; this.position = position; this.position2 = position2; this.delta = delta; this.delta2 = delta2;
        }
        public GestureType GestureType { get { return type; } }
        public TimeSpan Timestamp { get { return timestamp; } }
        public Vector2 Position { get { return position; } }
        public Vector2 Position2 { get { return position2; } }
        public Vector2 Delta { get { return delta; } }
        public Vector2 Delta2 { get { return delta2; } }
    }

    public struct TouchPanelCapabilities
    {
        public bool IsConnected { get { return false; } }
        public int MaximumTouchCount { get { return 0; } }
    }

    public static class TouchPanel
    {
        public static IntPtr WindowHandle { get; set; }
        public static int DisplayWidth { get; set; }
        public static int DisplayHeight { get; set; }
        public static DisplayOrientation DisplayOrientation { get; set; }
        public static GestureType EnabledGestures { get; set; }
        public static bool IsGestureAvailable { get { return false; } }
        public static TouchPanelCapabilities GetCapabilities() { return new TouchPanelCapabilities(); }
        public static TouchCollection GetState() { return new TouchCollection(); }
        public static GestureSample ReadGesture()
        {
            throw new InvalidOperationException("No gesture is available: check TouchPanel.IsGestureAvailable before calling ReadGesture.");
        }
    }
}
