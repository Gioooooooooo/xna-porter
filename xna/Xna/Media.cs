// Microsoft.Xna.Framework.Media: Song, MediaPlayer, MediaQueue (docs/AUDIO.md).
//
// A Song is the converted asset "<asset>.cmsong" (tools/audio/build_audio.py decodes the
// song's stream file, WMA on Windows, with FFmpeg into a streamed one-wave bank). MediaPlayer
// plays one song at a time as a streamed voice of the native mixer; the queue holds the songs
// passed to Play. The user's own music library (MediaLibrary, playlists) is not available:
// GameHasControl is always true.
using System;
using System.Collections.Generic;
using Microsoft.Xna.Framework.Audio;

namespace Microsoft.Xna.Framework.Media
{
    public enum MediaState { Stopped = 0, Playing = 1, Paused = 2 }

    public sealed class Song : IEquatable<Song>, IDisposable
    {
        internal IntPtr bank;                  // streamed one-wave bank; zero when silent
        private readonly string name;
        private readonly TimeSpan duration;
        private bool disposed;

        private Song(string name, IntPtr bank, TimeSpan duration)
        {
            this.name = name ?? "";
            this.bank = bank;
            this.duration = duration;
        }

        // ContentManager.Load<Song>: the converted asset "<path>.cmsong"
        internal static Song FromConverted(string path, string assetName)
        {
            IntPtr b = IntPtr.Zero;
            TimeSpan d = TimeSpan.Zero;
            if (AudioNative.Available())
            {
                b = AudioNative.BankOpen(path + ".cmsong");
                int rate, ch, frames, ls, ll;
                if (b == IntPtr.Zero) AudioNative.Log("audio: Song \"" + assetName + "\" has no converted file " + path + ".cmsong (silent)");
                else if (AudioNative.WaveInfo(b, 0, out rate, out ch, out frames, out ls, out ll) != 0 && rate > 0)
                    d = TimeSpan.FromMilliseconds(frames * 1000.0 / rate);
            }
            return new Song(assetName, b, d);
        }

        public string Name { get { return name; } }
        public TimeSpan Duration { get { return duration; } }
        public bool IsProtected { get { return false; } }
        public bool IsRated { get { return false; } }
        public int PlayCount { get; internal set; }
        public int Rating { get { return 0; } }
        public int TrackNumber { get { return 0; } }
        public bool IsDisposed { get { return disposed; } }

        public void Dispose()
        {
            if (disposed) return;
            if (MediaPlayer.Queue.ActiveSong == this) MediaPlayer.Stop();
            if (bank != IntPtr.Zero) AudioNative.BankRelease(bank);
            bank = IntPtr.Zero;
            disposed = true;
        }

        public bool Equals(Song other) { return (object)other != null && (object)this == (object)other; }
        public override bool Equals(object obj) { return Equals(obj as Song); }
        public override int GetHashCode() { return name.GetHashCode(); }
        public override string ToString() { return name; }
        public static bool operator ==(Song a, Song b) { return (object)a == null ? (object)b == null : a.Equals(b); }
        public static bool operator !=(Song a, Song b) { return !(a == b); }
    }

    public sealed class MediaQueue
    {
        internal readonly List<Song> songs = new List<Song>();
        internal int active = -1;

        internal MediaQueue() { }

        public Song ActiveSong { get { return active >= 0 && active < songs.Count ? songs[active] : null; } }
        public int ActiveSongIndex
        {
            get { return active; }
            set
            {
                if (value < 0 || value >= songs.Count) throw new ArgumentOutOfRangeException("value");
                active = value;
            }
        }
        public int Count { get { return songs.Count; } }
        public Song this[int index] { get { return songs[index]; } }
    }

    public static class MediaPlayer
    {
        private static readonly MediaQueue queue = new MediaQueue();
        private static int voice;
        private static float volume = 1f;
        private static bool muted, repeating, shuffled, visualization;
        private static MediaState state = MediaState.Stopped;
        private static long started, pausedAt, pausedFrames;

        public static event EventHandler<EventArgs> ActiveSongChanged;
        public static event EventHandler<EventArgs> MediaStateChanged;

        public static bool GameHasControl { get { return true; } }
        public static bool IsMuted { get { return muted; } set { muted = value; Apply(); } }
        public static bool IsRepeating
        {
            get { return repeating; }
            set
            {
                repeating = value;
                if (!value && voice != 0) AudioNative.VoiceEndLoop(voice);
            }
        }
        public static bool IsShuffled { get { return shuffled; } set { shuffled = value; } }
        public static bool IsVisualizationEnabled { get { return visualization; } set { visualization = value; } }
        public static MediaQueue Queue { get { return queue; } }
        public static float Volume
        {
            get { return volume; }
            set { if (value < 0f || value > 1f) throw new ArgumentOutOfRangeException("value"); volume = value; Apply(); }
        }

        public static MediaState State { get { Tick(); return state; } }

        public static TimeSpan PlayPosition
        {
            get
            {
                if (state == MediaState.Stopped || !AudioNative.Available()) return TimeSpan.Zero;
                long now = state == MediaState.Paused ? pausedAt : AudioNative.Time();
                long frames = now - started - pausedFrames;
                Song s = queue.ActiveSong;
                double ms = frames / 48.0;
                if (s != null && s.Duration.TotalMilliseconds > 0) ms = ms % s.Duration.TotalMilliseconds;
                return TimeSpan.FromMilliseconds(ms);
            }
        }

        public static void Play(Song song)
        {
            if (song == null) throw new ArgumentNullException("song");
            StopVoice();
            queue.songs.Clear();
            queue.songs.Add(song);
            queue.active = 0;
            Start();
            Changed(true);
        }

        public static void Pause()
        {
            if (state != MediaState.Playing) return;
            if (voice != 0) AudioNative.VoicePause(voice, 1);
            pausedAt = AudioNative.Available() ? AudioNative.Time() : 0;
            SetState(MediaState.Paused);
        }

        public static void Resume()
        {
            if (state != MediaState.Paused) return;
            if (voice != 0) AudioNative.VoicePause(voice, 0);
            if (AudioNative.Available()) pausedFrames += AudioNative.Time() - pausedAt;
            SetState(MediaState.Playing);
        }

        public static void Stop()
        {
            StopVoice();
            SetState(MediaState.Stopped);
        }

        public static void MoveNext() { Move(1); }
        public static void MovePrevious() { Move(-1); }

        static void Move(int d)
        {
            if (queue.songs.Count == 0) return;
            StopVoice();
            queue.active = ((queue.active + d) % queue.songs.Count + queue.songs.Count) % queue.songs.Count;
            Start();
            Changed(true);
        }

        static void Start()
        {
            Song s = queue.ActiveSong;
            voice = 0;
            if (s != null && s.bank != IntPtr.Zero)
            {
                bool loop = repeating && queue.songs.Count == 1;
                voice = AudioNative.VoicePlay(s.bank, 0, loop ? 255 : 0, Gain(), 1f, 0f, 0);
                s.PlayCount++;
            }
            started = AudioNative.Available() ? AudioNative.Time() : 0;
            pausedFrames = 0;
            SetState(MediaState.Playing);
        }

        static void StopVoice()
        {
            if (voice != 0) AudioNative.VoiceStop(voice);
            voice = 0;
        }

        static float Gain() { return muted ? 0f : volume; }

        static void Apply()
        {
            if (voice != 0) AudioNative.VoiceSet(voice, Gain(), 1f, 0f);
        }

        static void SetState(MediaState s)
        {
            if (state == s) return;
            state = s;
            EventHandler<EventArgs> h = MediaStateChanged;
            if (h != null) h(null, EventArgs.Empty);
        }

        static void Changed(bool active)
        {
            EventHandler<EventArgs> h = ActiveSongChanged;
            if (active && h != null) h(null, EventArgs.Empty);
        }

        // FrameworkDispatcher.Update and State: the end of a song moves on through the queue
        internal static void Tick()
        {
            if (state != MediaState.Playing || voice == 0) return;
            if (AudioNative.VoiceState(voice) != AudioNative.Stopped) return;
            voice = 0;
            if (queue.active + 1 < queue.songs.Count) { queue.active++; Start(); Changed(true); }
            else if (repeating && queue.songs.Count > 0) { queue.active = 0; Start(); Changed(queue.songs.Count > 1); }
            else SetState(MediaState.Stopped);
        }
    }
}
