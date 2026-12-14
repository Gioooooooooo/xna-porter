// Microsoft.Xna.Framework.Audio, SoundEffect part: SoundEffect, SoundEffectInstance, AudioListener,
// AudioEmitter; and Microsoft.Xna.Framework.FrameworkDispatcher (docs/AUDIO.md).
//
// A SoundEffect is a one-wave bank of the native mixer (xna/native/audio): loaded by the
// ContentManager from the converted asset (<asset>.cmsnd, tools/audio/build_audio.py), made
// from 16-bit PCM bytes (new SoundEffect(byte[], ...)), or read from a PCM WAV stream
// (FromStream). Each playing instance is one voice. 3D: Apply3D sets pan and a distance
// attenuation (DistanceScale / distance beyond DistanceScale) and the Doppler pitch shift from
// the velocities; there is no HRTF or speaker matrix beyond stereo.
using System;
using System.Collections.Generic;
using System.IO;

namespace Microsoft.Xna.Framework.Audio
{
    public enum SoundState { Playing = 0, Paused = 1, Stopped = 2 }
    public enum AudioChannels { Mono = 1, Stereo = 2 }

    // Never thrown here (without a device the mixer runs silent), but games catch them.
    public sealed class NoAudioHardwareException : Exception
    {
        public NoAudioHardwareException() : base("Audio hardware is not available.") { }
        public NoAudioHardwareException(string message) : base(message) { }
        public NoAudioHardwareException(string message, Exception inner) : base(message, inner) { }
    }

    public sealed class InstancePlayLimitException : Exception
    {
        public InstancePlayLimitException() : base("The maximum number of sound instances is playing.") { }
        public InstancePlayLimitException(string message) : base(message) { }
        public InstancePlayLimitException(string message, Exception inner) : base(message, inner) { }
    }

    public class AudioListener
    {
        public AudioListener() { Forward = new Vector3(0f, 0f, -1f); Up = new Vector3(0f, 1f, 0f); }
        public Vector3 Forward { get; set; }
        public Vector3 Position { get; set; }
        public Vector3 Up { get; set; }
        public Vector3 Velocity { get; set; }
    }

    public class AudioEmitter
    {
        public AudioEmitter() { Forward = new Vector3(0f, 0f, -1f); Up = new Vector3(0f, 1f, 0f); DopplerScale = 1f; }
        public float DopplerScale { get; set; }
        public Vector3 Forward { get; set; }
        public Vector3 Position { get; set; }
        public Vector3 Up { get; set; }
        public Vector3 Velocity { get; set; }
    }

    public sealed class SoundEffect : IDisposable
    {
        internal IntPtr bank;                  // native one-wave bank; zero when audio is off
        internal int rate, channels, frames;
        private string name = "";
        private bool disposed;
        private static float masterVolume = 1f, distanceScale = 1f, dopplerScale = 1f, speedOfSound = 343.5f;
        internal static readonly List<SoundEffectInstance> playing = new List<SoundEffectInstance>();

        public SoundEffect(byte[] buffer, int sampleRate, AudioChannels channels)
            : this(buffer, 0, buffer == null ? 0 : buffer.Length, sampleRate, channels, 0, 0) { }

        public SoundEffect(byte[] buffer, int offset, int count, int sampleRate, AudioChannels channels, int loopStart, int loopLength)
        {
            if (buffer == null) throw new ArgumentNullException("buffer");
            int ch = (int)channels;
            if (ch != 1 && ch != 2) throw new ArgumentOutOfRangeException("channels");
            if (sampleRate < 8000 || sampleRate > 48000) throw new ArgumentOutOfRangeException("sampleRate");
            if (offset < 0 || count <= 0 || offset + count > buffer.Length || count % (2 * ch) != 0)
                throw new ArgumentException("The buffer range must hold whole 16-bit sample frames.");
            rate = sampleRate;
            this.channels = ch;
            frames = count / (2 * ch);
            if (loopStart < 0 || loopLength < 0 || loopStart + loopLength > frames) throw new ArgumentException("Bad loop region.");
            if (AudioNative.Available()) bank = AudioNative.BufferCreate(buffer, offset, count, sampleRate, ch, 16, loopStart, loopLength);
        }

        private SoundEffect(IntPtr bank, string name)
        {
            this.bank = bank;
            this.name = name ?? "";
            int ls, ll;
            if (bank == IntPtr.Zero || AudioNative.WaveInfo(bank, 0, out rate, out channels, out frames, out ls, out ll) == 0)
            {
                rate = 44100; channels = 1; frames = 0;
            }
        }

        // ContentManager.Load<SoundEffect>: the converted asset "<path>.cmsnd"
        internal static SoundEffect FromConverted(string path, string assetName)
        {
            IntPtr b = IntPtr.Zero;
            if (AudioNative.Available())
            {
                b = AudioNative.BankOpen(path + ".cmsnd");
                if (b == IntPtr.Zero) AudioNative.Log("audio: SoundEffect \"" + assetName + "\" has no converted file " + path + ".cmsnd (silent)");
            }
            return new SoundEffect(b, assetName);
        }

        // RIFF WAVE with 8- or 16-bit PCM
        public static SoundEffect FromStream(Stream stream)
        {
            if (stream == null) throw new ArgumentNullException("stream");
            MemoryStream ms = new MemoryStream();
            byte[] tmp = new byte[16384];
            int n;
            while ((n = stream.Read(tmp, 0, tmp.Length)) > 0) ms.Write(tmp, 0, n);
            byte[] b = ms.ToArray();
            if (b.Length < 12 || b[0] != 'R' || b[1] != 'I' || b[2] != 'F' || b[3] != 'F' || b[8] != 'W' || b[9] != 'A' || b[10] != 'V' || b[11] != 'E')
                throw new ArgumentException("Not a RIFF WAVE stream.");
            int o = 12, fmtTag = 0, ch = 0, sr = 0, bits = 0, dataOff = -1, dataLen = 0;
            while (o + 8 <= b.Length)
            {
                int size = b[o + 4] | (b[o + 5] << 8) | (b[o + 6] << 16) | (b[o + 7] << 24);
                if (b[o] == 'f' && b[o + 1] == 'm' && b[o + 2] == 't' && b[o + 3] == ' ' && size >= 16)
                {
                    fmtTag = b[o + 8] | (b[o + 9] << 8);
                    ch = b[o + 10] | (b[o + 11] << 8);
                    sr = b[o + 12] | (b[o + 13] << 8) | (b[o + 14] << 16) | (b[o + 15] << 24);
                    bits = b[o + 22] | (b[o + 23] << 8);
                    if (fmtTag == 0xFFFE && size >= 26) fmtTag = b[o + 32] | (b[o + 33] << 8);
                }
                else if (b[o] == 'd' && b[o + 1] == 'a' && b[o + 2] == 't' && b[o + 3] == 'a')
                {
                    dataOff = o + 8;
                    dataLen = Math.Min(size, b.Length - dataOff);
                    break;
                }
                o += 8 + size + (size & 1);
            }
            if (fmtTag != 1 || (bits != 8 && bits != 16) || (ch != 1 && ch != 2) || dataOff < 0)
                throw new ArgumentException("Only 8- and 16-bit PCM WAVE files are supported.");
            dataLen -= dataLen % (ch * bits / 8);
            SoundEffect e = new SoundEffect(IntPtr.Zero, "");
            e.rate = sr;
            e.channels = ch;
            e.frames = dataLen / (ch * bits / 8);
            if (AudioNative.Available() && e.frames > 0) e.bank = AudioNative.BufferCreate(b, dataOff, dataLen, sr, ch, bits, 0, 0);
            return e;
        }

        public TimeSpan Duration { get { return TimeSpan.FromMilliseconds(rate > 0 ? frames * 1000.0 / rate : 0.0); } }
        public string Name { get { return name; } set { name = value ?? ""; } }
        public bool IsDisposed { get { return disposed; } }

        public static float MasterVolume
        {
            get { return masterVolume; }
            set
            {
                if (value < 0f || value > 1f) throw new ArgumentOutOfRangeException("value");
                masterVolume = value;
                for (int i = 0; i < playing.Count; i++) playing[i].Apply();
            }
        }
        public static float DistanceScale
        {
            get { return distanceScale; }
            set { if (value <= 0f) throw new ArgumentOutOfRangeException("value"); distanceScale = value; }
        }
        public static float DopplerScale
        {
            get { return dopplerScale; }
            set { if (value < 0f) throw new ArgumentOutOfRangeException("value"); dopplerScale = value; }
        }
        public static float SpeedOfSound
        {
            get { return speedOfSound; }
            set { if (value <= 0f) throw new ArgumentOutOfRangeException("value"); speedOfSound = value; }
        }

        public SoundEffectInstance CreateInstance()
        {
            if (disposed) throw new ObjectDisposedException("SoundEffect");
            return new SoundEffectInstance(this, false);
        }

        public bool Play() { return Play(1f, 0f, 0f); }

        public bool Play(float volume, float pitch, float pan)
        {
            if (disposed) throw new ObjectDisposedException("SoundEffect");
            SoundEffectInstance i = new SoundEffectInstance(this, true);
            i.Volume = volume;
            i.Pitch = pitch;
            i.Pan = pan;
            i.Play();
            return bank == IntPtr.Zero || i.voice != 0;
        }

        public static TimeSpan GetSampleDuration(int sizeInBytes, int sampleRate, AudioChannels channels)
        {
            if (sizeInBytes < 0) throw new ArgumentException("sizeInBytes");
            if (sampleRate < 8000 || sampleRate > 48000) throw new ArgumentOutOfRangeException("sampleRate");
            return TimeSpan.FromMilliseconds((sizeInBytes / (2 * (int)channels)) * 1000.0 / sampleRate);
        }

        public static int GetSampleSizeInBytes(TimeSpan duration, int sampleRate, AudioChannels channels)
        {
            if (sampleRate < 8000 || sampleRate > 48000) throw new ArgumentOutOfRangeException("sampleRate");
            return (int)(duration.TotalMilliseconds * sampleRate / 1000.0) * 2 * (int)channels;
        }

        public void Dispose()
        {
            if (disposed) return;
            for (int i = playing.Count - 1; i >= 0; i--)
                if (i < playing.Count && playing[i].effect == this) playing[i].Stop(true);
            if (bank != IntPtr.Zero) AudioNative.BankRelease(bank);
            bank = IntPtr.Zero;
            disposed = true;
        }

        // FrameworkDispatcher.Update: forget fire-and-forget instances that have ended
        internal static void Prune()
        {
            for (int i = playing.Count - 1; i >= 0; i--)
                if (i < playing.Count && playing[i].State == SoundState.Stopped) playing.RemoveAt(i);
        }
    }

    public class SoundEffectInstance : IDisposable
    {
        internal readonly SoundEffect effect;
        internal int voice;
        private readonly bool fireAndForget;
        private bool looped, disposed;
        private float volume = 1f, pitch, pan;
        private float volume3d = 1f, pan3d, pitch3d;
        private bool has3d;

        internal SoundEffectInstance(SoundEffect effect, bool fireAndForget)
        {
            this.effect = effect;
            this.fireAndForget = fireAndForget;
        }

        public bool IsLooped
        {
            get { return looped; }
            set
            {
                looped = value;
                if (!value && voice != 0) AudioNative.VoiceEndLoop(voice);
            }
        }

        public float Volume
        {
            get { return volume; }
            set { if (value < 0f || value > 1f) throw new ArgumentOutOfRangeException("value"); volume = value; Apply(); }
        }

        public float Pitch
        {
            get { return pitch; }
            set { if (value < -1f || value > 1f) throw new ArgumentOutOfRangeException("value"); pitch = value; Apply(); }
        }

        public float Pan
        {
            get { return pan; }
            set { if (value < -1f || value > 1f) throw new ArgumentOutOfRangeException("value"); pan = value; Apply(); }
        }

        public bool IsDisposed { get { return disposed; } }

        public SoundState State
        {
            get
            {
                if (voice == 0) return SoundState.Stopped;
                int s = AudioNative.VoiceState(voice);
                if (s == AudioNative.Stopped) { voice = 0; return SoundState.Stopped; }
                return s == AudioNative.Paused ? SoundState.Paused : SoundState.Playing;
            }
        }

        float Gain() { return volume * SoundEffect.MasterVolume * (has3d ? volume3d : 1f); }
        float Ratio() { return (float)Math.Pow(2.0, pitch + (has3d ? pitch3d : 0f)); }
        float PanValue() { return Math.Clamp(pan + (has3d ? pan3d : 0f), -1f, 1f); }

        internal void Apply()
        {
            if (voice != 0) AudioNative.VoiceSet(voice, Gain(), Ratio(), PanValue());
        }

        public virtual void Play()
        {
            if (disposed) throw new ObjectDisposedException("SoundEffectInstance");
            SoundState s = State;
            if (s == SoundState.Playing) return;
            if (s == SoundState.Paused) { Resume(); return; }
            if (effect.bank == IntPtr.Zero) return;
            int ls, ll, r, c, f;
            bool region = AudioNative.WaveInfo(effect.bank, 0, out r, out c, out f, out ls, out ll) != 0 && ll > 0;
            voice = AudioNative.VoicePlay(effect.bank, 0, looped ? 255 : 0, Gain(), Ratio(), PanValue(),
                                          looped && region ? AudioNative.FlagRegion : 0);
            if (voice != 0 && !SoundEffect.playing.Contains(this)) SoundEffect.playing.Add(this);
        }

        public void Pause()
        {
            if (disposed) throw new ObjectDisposedException("SoundEffectInstance");
            if (voice != 0) AudioNative.VoicePause(voice, 1);
        }

        public void Resume()
        {
            if (disposed) throw new ObjectDisposedException("SoundEffectInstance");
            if (voice == 0) { Play(); return; }
            AudioNative.VoicePause(voice, 0);
        }

        public void Stop() { Stop(true); }

        public void Stop(bool immediate)
        {
            if (disposed) throw new ObjectDisposedException("SoundEffectInstance");
            if (voice == 0) return;
            if (immediate) { AudioNative.VoiceStop(voice); voice = 0; }
            else AudioNative.VoiceEndLoop(voice);
        }

        public void Apply3D(AudioListener listener, AudioEmitter emitter)
        {
            if (listener == null) throw new ArgumentNullException("listener");
            if (emitter == null) throw new ArgumentNullException("emitter");
            Vector3 lp = listener.Position, ep = emitter.Position, f = listener.Forward, u = listener.Up;
            float dx = ep.X - lp.X, dy = ep.Y - lp.Y, dz = ep.Z - lp.Z;
            float dist = (float)Math.Sqrt(dx * dx + dy * dy + dz * dz);
            // right = forward x up
            float rx = f.Y * u.Z - f.Z * u.Y, ry = f.Z * u.X - f.X * u.Z, rz = f.X * u.Y - f.Y * u.X;
            float rl = (float)Math.Sqrt(rx * rx + ry * ry + rz * rz);
            pan3d = dist > 1e-6f && rl > 1e-6f ? (dx * rx + dy * ry + dz * rz) / (dist * rl) : 0f;
            float ds = SoundEffect.DistanceScale;
            volume3d = dist <= ds ? 1f : ds / dist;
            // Doppler: velocities along the listener-emitter line
            pitch3d = 0f;
            if (dist > 1e-6f && SoundEffect.DopplerScale > 0f)
            {
                Vector3 lv = listener.Velocity, ev = emitter.Velocity;
                float c = SoundEffect.SpeedOfSound;
                float vl = (lv.X * dx + lv.Y * dy + lv.Z * dz) / dist;
                float ve = (ev.X * dx + ev.Y * dy + ev.Z * dz) / dist;
                float k = SoundEffect.DopplerScale * emitter.DopplerScale;
                float num = c + k * vl, den = c + k * ve;
                if (num > 0f && den > 0f) pitch3d = (float)(Math.Log(num / den) / Math.Log(2.0));
            }
            has3d = true;
            Apply();
        }

        public void Apply3D(AudioListener[] listeners, AudioEmitter emitter)
        {
            if (listeners == null) throw new ArgumentNullException("listeners");
            if (listeners.Length > 0) Apply3D(listeners[0], emitter);
        }

        public void Dispose()
        {
            if (disposed) return;
            if (voice != 0) AudioNative.VoiceStop(voice);
            voice = 0;
            SoundEffect.playing.Remove(this);
            disposed = true;
        }
    }
}

namespace Microsoft.Xna.Framework
{
    // XNA's per-frame pump for the audio and media systems (Game.Tick calls it; games without
    // Game call it themselves)
    public static class FrameworkDispatcher
    {
        public static void Update()
        {
            Microsoft.Xna.Framework.Audio.SoundEffect.Prune();
            Microsoft.Xna.Framework.Media.MediaPlayer.Tick();
            // the mixer's per-frame update, unless an AudioEngine.Update already ran since the last call
            // (XACT games call both); never starts the mixer for a game that plays nothing
            if (Microsoft.Xna.Framework.Audio.AudioNative.Running && !Microsoft.Xna.Framework.Audio.AudioNative.EngineUpdated)
                Microsoft.Xna.Framework.Audio.AudioNative.Update();
            Microsoft.Xna.Framework.Audio.AudioNative.EngineUpdated = false;
        }
    }
}
