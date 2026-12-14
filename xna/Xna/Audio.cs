// Microsoft.Xna.Framework.Audio, XACT part: AudioEngine, WaveBank, SoundBank, Cue, AudioCategory
// (docs/AUDIO.md).
//
// The XACT logic runs here, in managed code, on the game thread: cue selection (variation
// tables), tracks and their events, effect and track variations, categories (volume, pause,
// instance limits), global and cue variables, RPC curves (volume, pitch, filter frequency and
// Q), cue fades and instance limits. Waves are played as voices of the native mixer
// (xna/native/audio/cmaudio.h), which owns the decoded wave data and mixes on its own thread.
//
// The XACT files are converted at build time (tools/audio/build_audio.py): the engine opens
// <name>.cmgs for the .xgs path the game passes, wave banks <bank>.cmwb, sound banks
// <bank>.cmsb. Without converted files (or with audio=0) everything still works but is silent:
// a played cue is stopped at once.
using System;
using System.Collections.Generic;
using System.IO;
using Cil2C.Runtime;

namespace Microsoft.Xna.Framework.Audio
{
    public enum AudioStopOptions { AsAuthored = 0, Immediate = 1 }

    internal static class AudioNative
    {
        internal const int Stopped = 0, Playing = 1, Paused = 2, Starting = 3;
        internal const int FlagPaused = 1, FlagGroup = 2, FlagRegion = 4;

        [RuntimeImport("cmaudio_init")] internal static extern int Init();
        [RuntimeImport("cmaudio_update")] internal static extern void Update();
        [RuntimeImport("cmaudio_time")] internal static extern long Time();
        [RuntimeImport("cmaudio_bits_to_float")] internal static extern float BitsToFloat(int bits);
        [RuntimeImport("cmaudio_bank_open")] internal static extern IntPtr BankOpen(string path);
        [RuntimeImport("cmaudio_bank_count")] internal static extern int BankCount(IntPtr bank);
        [RuntimeImport("cmaudio_bank_streamed")] internal static extern int BankStreamed(IntPtr bank);
        [RuntimeImport("cmaudio_bank_name")] internal static extern string BankName(IntPtr bank);
        [RuntimeImport("cmaudio_wave_info")] internal static extern int WaveInfo(IntPtr bank, int wave, out int rate, out int channels,
            out int frames, out int loopStart, out int loopLength);
        [RuntimeImport("cmaudio_buffer_create")] internal static extern IntPtr BufferCreate(byte[] data, int offset, int count, int rate,
            int channels, int bits, int loopStart, int loopLength);
        [RuntimeImport("cmaudio_bank_release")] internal static extern void BankRelease(IntPtr bank);
        [RuntimeImport("cmaudio_voice_play")] internal static extern int VoicePlay(IntPtr bank, int wave, int loops, float volume, float pitch,
            float pan, int flags);
        [RuntimeImport("cmaudio_voice_set")] internal static extern void VoiceSet(int id, float volume, float pitch, float pan);
        [RuntimeImport("cmaudio_voice_filter")] internal static extern void VoiceFilter(int id, int type, float frequency, float oneOverQ);
        [RuntimeImport("cmaudio_voice_pause")] internal static extern void VoicePause(int id, int paused);
        [RuntimeImport("cmaudio_voice_stop")] internal static extern void VoiceStop(int id);
        [RuntimeImport("cmaudio_voice_end_loop")] internal static extern void VoiceEndLoop(int id);
        [RuntimeImport("cmaudio_voice_state")] internal static extern int VoiceState(int id);

        static int initState;   // 0 not tried, 1 running, 2 off
        internal static bool Running { get { return initState == 1; } }
        internal static bool EngineUpdated;   // AudioEngine.Update ran since the last FrameworkDispatcher.Update
        internal static bool Available()
        {
            if (initState == 0) initState = Init() != 0 ? 1 : 2;
            return initState == 1;
        }

        static uint rng = 0x2545F491u;
        internal static uint Rand()
        {
            uint x = rng;
            x ^= x << 13; x ^= x >> 17; x ^= x << 5;
            rng = x;
            return x;
        }
        internal static float RandFloat() { return (Rand() >> 8) * (1.0f / 16777216.0f); }

        // hundredths of a dB -> amplitude; cents -> playback rate
        internal static float Gain(float centiBels) { return centiBels <= -9600f ? 0f : (float)Math.Pow(10.0, centiBels / 2000.0); }
        internal static float Ratio(float cents) { return (float)Math.Pow(2.0, cents / 1200.0); }

        // "Content/sfx/fx.xwb" -> "Content/sfx/fx.cmwb"
        internal static string ChangeExtension(string path, string ext)
        {
            int dot = path.LastIndexOf('.');
            int sep = Math.Max(path.LastIndexOf('/'), path.LastIndexOf('\\'));
            return (dot > sep ? path.Substring(0, dot) : path) + ext;
        }

        // big-endian fields of the converted files
        internal static int U16(byte[] b, int o) { return (b[o] << 8) | b[o + 1]; }
        internal static int I16(byte[] b, int o) { return (short)((b[o] << 8) | b[o + 1]); }
        internal static int I32(byte[] b, int o) { return (b[o] << 24) | (b[o + 1] << 16) | (b[o + 2] << 8) | b[o + 3]; }
        internal static float F32(byte[] b, int o) { return BitsToFloat(I32(b, o)); }
        internal static string Str(byte[] b, int strings, int off)
        {
            int s = strings + off, e = s;
            while (e < b.Length && b[e] != 0) e++;
            char[] c = new char[e - s];
            for (int i = 0; i < c.Length; i++) c[i] = (char)b[s + i];
            return new string(c);
        }

        internal static void Log(string message) { Microsoft.Xna.Framework.Native.Log(message); }
    }

    // ------------------------------------------------------------------------------- category

    public struct AudioCategory : IEquatable<AudioCategory>
    {
        private readonly string name;
        private readonly AudioEngine engine;
        private readonly int index;     // -1: not in the project

        internal AudioCategory(AudioEngine engine, string name, int index)
        {
            this.engine = engine;
            this.name = name;
            this.index = index;
        }

        public string Name { get { return name; } }

        public void SetVolume(float volume)
        {
            if (volume < 0f) throw new ArgumentException("The volume must be non-negative.");
            if (engine != null && index >= 0) engine.catUser[index] = volume;
        }
        public void Pause() { if (engine != null && index >= 0) engine.CategoryPause(index, true); }
        public void Resume() { if (engine != null && index >= 0) engine.CategoryPause(index, false); }
        public void Stop(AudioStopOptions options) { if (engine != null && index >= 0) engine.CategoryStop(index, options); }

        public bool Equals(AudioCategory other) { return engine == other.engine && string.Equals(name, other.name); }
        public override bool Equals(object obj) { return obj is AudioCategory && Equals((AudioCategory)obj); }
        public override int GetHashCode() { return name == null ? 0 : name.GetHashCode(); }
        public override string ToString() { return name; }
        public static bool operator ==(AudioCategory a, AudioCategory b) { return a.Equals(b); }
        public static bool operator !=(AudioCategory a, AudioCategory b) { return !a.Equals(b); }
    }

    // ------------------------------------------------------------------------------- engine

    public class AudioEngine : IDisposable
    {
        public const int ContentVersion = 46;
        internal const float FramesPerMs = 48f;   // cmaudio's clock runs at 48 kHz

        internal bool active;           // converted settings loaded and the mixer running
        internal long now;              // audio clock (frames) at the last Update / play

        // categories (.cmgs)
        internal int ncat;
        internal string[] catName;
        internal int[] catParent, catMax, catBehavior;
        internal float[] catBase, catUser, catGain;
        internal bool[] catPaused, catPausedEff;
        // variables
        internal int nvar;
        internal string[] varName;
        internal int[] varFlags;
        internal float[] varInit, varMin, varMax, varValue;
        // RPC curves
        internal int ncurve;
        internal int[] curveVar, curveParam;
        internal float[][] curveX, curveY;
        internal int[][] curveType;

        internal readonly List<WaveBank> waveBanks = new List<WaveBank>();
        internal readonly List<Cue> playing = new List<Cue>();
        internal int serial;
        private bool disposed;

        public AudioEngine(string settingsFile) : this(settingsFile, TimeSpan.Zero, "") { }

        public AudioEngine(string settingsFile, TimeSpan lookAheadTime, string rendererId)
        {
            if (settingsFile == null) throw new ArgumentNullException("settingsFile");
            if (!AudioNative.Available()) return;
            string path = AudioNative.ChangeExtension(settingsFile, ".cmgs");
            if (!File.Exists(path))
            {
                AudioNative.Log("audio: no converted XACT project " + path + " (tools/audio/build_audio.py): sound is off");
                return;
            }
            Load(File.ReadAllBytes(path), path);
        }

        void Load(byte[] d, string path)
        {
            if (d.Length < 32 || d[0] != 'C' || d[1] != 'M' || d[2] != 'G' || d[3] != 'S' || AudioNative.I32(d, 4) != 1)
            {
                AudioNative.Log("audio: " + path + " is not a CMGS v1 file: sound is off");
                return;
            }
            int nc = AudioNative.I32(d, 8), nv = AudioNative.I32(d, 12), ncv = AudioNative.I32(d, 16);
            int npts = AudioNative.I32(d, 20), strsize = AudioNative.I32(d, 24);
            if (32 + 16 * nc + 20 * nv + 12 * ncv + 12 * npts + strsize != d.Length)
            {
                AudioNative.Log("audio: " + path + ": table sizes do not match the file: sound is off");
                return;
            }
            ncat = nc; nvar = nv; ncurve = ncv;
            int p = 32;
            int strings = d.Length - strsize;
            catName = new string[ncat]; catParent = new int[ncat]; catMax = new int[ncat]; catBehavior = new int[ncat];
            catBase = new float[ncat]; catUser = new float[ncat]; catGain = new float[ncat];
            catPaused = new bool[ncat]; catPausedEff = new bool[ncat];
            for (int i = 0; i < ncat; i++, p += 16)
            {
                catName[i] = AudioNative.Str(d, strings, AudioNative.I32(d, p));
                int parent = AudioNative.U16(d, p + 4);
                catParent[i] = parent == 0xFFFF || parent >= ncat ? -1 : parent;
                catMax[i] = d[p + 6];
                catBehavior[i] = d[p + 7];
                catBase[i] = AudioNative.Gain(AudioNative.I16(d, p + 12));
                catUser[i] = 1f;
                catGain[i] = 1f;
            }
            varName = new string[nvar]; varFlags = new int[nvar];
            varInit = new float[nvar]; varMin = new float[nvar]; varMax = new float[nvar]; varValue = new float[nvar];
            for (int i = 0; i < nvar; i++, p += 20)
            {
                varName[i] = AudioNative.Str(d, strings, AudioNative.I32(d, p));
                varFlags[i] = d[p + 4];
                varInit[i] = AudioNative.F32(d, p + 8);
                varMin[i] = AudioNative.F32(d, p + 12);
                varMax[i] = AudioNative.F32(d, p + 16);
                varValue[i] = varInit[i];
            }
            int pts = p + ncurve * 12;
            curveVar = new int[ncurve]; curveParam = new int[ncurve];
            curveX = new float[ncurve][]; curveY = new float[ncurve][]; curveType = new int[ncurve][];
            for (int i = 0; i < ncurve; i++, p += 12)
            {
                curveVar[i] = AudioNative.U16(d, p);
                if (curveVar[i] >= nvar) curveVar[i] = 0;
                curveParam[i] = AudioNative.U16(d, p + 2);
                int first = AudioNative.I32(d, p + 4), n = AudioNative.U16(d, p + 8);
                if (first < 0 || first + n > npts) n = 0;
                curveX[i] = new float[n]; curveY[i] = new float[n]; curveType[i] = new int[n];
                for (int j = 0; j < n; j++)
                {
                    int q = pts + (first + j) * 12;
                    curveX[i][j] = AudioNative.F32(d, q);
                    curveY[i][j] = AudioNative.F32(d, q + 4);
                    curveType[i][j] = AudioNative.I32(d, q + 8);
                }
            }
            active = true;
            now = AudioNative.Time();
            ComputeCategories();
            AudioNative.Log("audio: XACT settings " + path + ": " + ncat.ToString() + " categories, " + nvar.ToString() +
                            " variables, " + ncurve.ToString() + " RPC curves");
        }

        public bool IsDisposed { get { return disposed; } }

        public void Dispose()
        {
            if (disposed) return;
            for (int i = playing.Count - 1; i >= 0; i--) playing[i].StopNow();
            playing.Clear();
            disposed = true;
        }

        public AudioCategory GetCategory(string name)
        {
            if (name == null) throw new ArgumentNullException("name");
            int index = -1;
            for (int i = 0; i < ncat && index < 0; i++) if (catName[i] == name) index = i;
            for (int i = 0; i < ncat && index < 0; i++) if (string.Equals(catName[i].ToLower(), name.ToLower())) index = i;
            return new AudioCategory(this, name, index);
        }

        internal int FindVariable(string name)
        {
            for (int i = 0; i < nvar; i++) if (varName[i] == name) return i;
            return -1;
        }

        public float GetGlobalVariable(string name)
        {
            if (name == null) throw new ArgumentNullException("name");
            int i = FindVariable(name);
            return i < 0 ? 0f : varValue[i];
        }

        public void SetGlobalVariable(string name, float value)
        {
            if (name == null) throw new ArgumentNullException("name");
            int i = FindVariable(name);
            if (i < 0 || (varFlags[i] & 4) != 0) return;
            varValue[i] = Math.Clamp(value, varMin[i], varMax[i]);
        }

        public void Update()
        {
            if (disposed) return;
            if (active)
            {
                now = AudioNative.Time();
                ComputeCategories();
                for (int i = playing.Count - 1; i >= 0; i--)
                {
                    if (i >= playing.Count) continue;
                    Cue c = playing[i];
                    c.Tick();
                    if (c.Finished) playing.Remove(c);
                }
            }
            if (AudioNative.Available()) { AudioNative.Update(); AudioNative.EngineUpdated = true; }
        }

        internal void ComputeCategories()
        {
            for (int i = 0; i < ncat; i++)
            {
                float g = 1f;
                bool paused = false;
                int c = i;
                for (int depth = 0; c >= 0 && depth < 16; depth++)
                {
                    g *= catBase[c] * catUser[c];
                    paused |= catPaused[c];
                    c = catParent[c];
                }
                catGain[i] = g;
                catPausedEff[i] = paused;
            }
        }

        internal bool CategoryIn(int cat, int ancestor)
        {
            for (int depth = 0; cat >= 0 && depth < 16; depth++)
            {
                if (cat == ancestor) return true;
                cat = catParent[cat];
            }
            return false;
        }

        internal void CategoryPause(int index, bool paused)
        {
            catPaused[index] = paused;
            ComputeCategories();
            for (int i = 0; i < playing.Count; i++) playing[i].ApplyPause();
        }

        internal void CategoryStop(int index, AudioStopOptions options)
        {
            for (int i = playing.Count - 1; i >= 0; i--)
            {
                if (i >= playing.Count) continue;
                Cue c = playing[i];
                if (CategoryIn(c.Category, index)) c.Stop(options);
            }
        }

        internal WaveBank FindWaveBank(string name)
        {
            for (int i = 0; i < waveBanks.Count; i++)
                if (!waveBanks[i].IsDisposed && waveBanks[i].name == name) return waveBanks[i];
            return null;
        }

        internal float EvalCurve(int c, float x)
        {
            float[] xs = curveX[c], ys = curveY[c];
            int[] ts = curveType[c];
            int n = xs.Length;
            if (n == 0) return 0f;
            if (x <= xs[0]) return ys[0];
            if (x >= xs[n - 1]) return ys[n - 1];
            for (int i = 0; i < n - 1; i++)
            {
                if (x <= xs[i + 1])
                {
                    float dx = xs[i + 1] - xs[i];
                    float t = dx > 0f ? (x - xs[i]) / dx : 1f;
                    float dy = ys[i + 1] - ys[i];
                    switch (ts[i])
                    {
                        case 1: return ys[i] + dy * (1f - (1f - t) * (1f - t));          // fast
                        case 2: return ys[i] + dy * t * t;                              // slow
                        case 3: return ys[i] + dy * 0.5f * (1f - (float)Math.Cos(Math.PI * t));   // sin/cos
                        default: return ys[i] + dy * t;                                 // linear
                    }
                }
            }
            return ys[n - 1];
        }
    }

    // ------------------------------------------------------------------------------- wave bank

    public class WaveBank : IDisposable
    {
        internal IntPtr handle;
        internal string name = "";
        internal bool streamed;
        private readonly AudioEngine engine;
        private bool disposed;

        public WaveBank(AudioEngine audioEngine, string nonStreamingWaveBankFilename)
        {
            if (audioEngine == null) throw new ArgumentNullException("audioEngine");
            if (nonStreamingWaveBankFilename == null) throw new ArgumentNullException("nonStreamingWaveBankFilename");
            engine = audioEngine;
            Open(nonStreamingWaveBankFilename);
        }

        public WaveBank(AudioEngine audioEngine, string streamingWaveBankFilename, int offset, short packetsize)
        {
            if (audioEngine == null) throw new ArgumentNullException("audioEngine");
            if (streamingWaveBankFilename == null) throw new ArgumentNullException("streamingWaveBankFilename");
            engine = audioEngine;
            Open(streamingWaveBankFilename);
        }

        void Open(string file)
        {
            if (!engine.active) return;
            handle = AudioNative.BankOpen(AudioNative.ChangeExtension(file, ".cmwb"));
            if (handle == IntPtr.Zero) return;
            name = AudioNative.BankName(handle);
            streamed = AudioNative.BankStreamed(handle) != 0;
            engine.waveBanks.Add(this);
        }

        public bool IsPrepared { get { return true; } }
        public bool IsInUse
        {
            get
            {
                for (int i = 0; i < engine.playing.Count; i++) if (engine.playing[i].Uses(this)) return true;
                return false;
            }
        }
        public bool IsDisposed { get { return disposed; } }

        public void Dispose()
        {
            if (disposed) return;
            disposed = true;
            engine.waveBanks.Remove(this);
            if (handle != IntPtr.Zero) AudioNative.BankRelease(handle);
            handle = IntPtr.Zero;
        }
    }

    // ------------------------------------------------------------------------------- sound bank

    public class SoundBank : IDisposable
    {
        internal readonly AudioEngine engine;
        internal bool loaded;
        private bool disposed;
        internal string bankName = "";
        internal string[] wbNames;
        // cues
        internal int ncue;
        internal string[] cueName;
        internal int[] cueSound, cueFirst, cueCount, cueVType, cueVarType, cueVariable, cueLimit, cueBehavior, cueFadeIn, cueFadeOut;
        internal int[] cueLast;
        internal bool[][] cueShuffled;
        // variation entries
        internal int[] ventSound;
        internal float[] ventMin, ventMax;
        // sounds
        internal int[] sndCategory, sndVolume, sndPitch, sndPriority, sndNTracks, sndFirstTrack, sndFirstRpc, sndNRpc;
        // tracks
        internal int[] trkVolume, trkFilterType, trkFilterQ, trkFilterFreq, trkNEvents, trkFirstEvent, trkFirstRpc, trkNRpc;
        // events
        internal int[] evType, evLoop, evVarType, evFlags, evTime, evRandom, evNWaves, evFirstWave, evVarFlags;
        internal int[] evMinPitch, evMaxPitch, evMinVol, evMaxVol, evLast;
        internal float[] evF0, evF1, evF2, evF3;
        // waves, RPC references
        internal int[] wvBank, wvWeight, wvIndex;
        internal int[] rpc;
        private readonly Dictionary<string, int> cueIndex = new Dictionary<string, int>();

        public SoundBank(AudioEngine audioEngine, string filename)
        {
            if (audioEngine == null) throw new ArgumentNullException("audioEngine");
            if (filename == null) throw new ArgumentNullException("filename");
            engine = audioEngine;
            if (!engine.active) return;
            string path = AudioNative.ChangeExtension(filename, ".cmsb");
            if (!File.Exists(path)) { AudioNative.Log("audio: no converted sound bank " + path); return; }
            Load(File.ReadAllBytes(path), path);
        }

        void Load(byte[] d, string path)
        {
            if (d.Length < 52 || d[0] != 'C' || d[1] != 'M' || d[2] != 'S' || d[3] != 'B' || AudioNative.I32(d, 4) != 1)
            {
                AudioNative.Log("audio: " + path + " is not a CMSB v1 file");
                return;
            }
            int nwb = AudioNative.I32(d, 8), nc = AudioNative.I32(d, 12);
            int nsnd = AudioNative.I32(d, 16), ntrk = AudioNative.I32(d, 20), nev = AudioNative.I32(d, 24);
            int nwave = AudioNative.I32(d, 28), nvent = AudioNative.I32(d, 32), nrpc = AudioNative.I32(d, 36);
            int strsize = AudioNative.I32(d, 40), nameOff = AudioNative.I32(d, 44);
            int need = 52 + 4 * nwb + 24 * nc + 12 * nvent + 20 * nsnd + 20 * ntrk + 44 * nev + 4 * nwave + 2 * nrpc + strsize;
            if (need != d.Length) { AudioNative.Log("audio: " + path + ": table sizes do not match the file"); return; }
            ncue = nc;
            int strings = d.Length - strsize;
            bankName = AudioNative.Str(d, strings, nameOff);
            int p = 52;
            wbNames = new string[nwb];
            for (int i = 0; i < nwb; i++, p += 4) wbNames[i] = AudioNative.Str(d, strings, AudioNative.I32(d, p));
            cueName = new string[ncue]; cueSound = new int[ncue]; cueFirst = new int[ncue]; cueCount = new int[ncue];
            cueVType = new int[ncue]; cueVarType = new int[ncue]; cueVariable = new int[ncue]; cueLimit = new int[ncue];
            cueBehavior = new int[ncue]; cueFadeIn = new int[ncue]; cueFadeOut = new int[ncue]; cueLast = new int[ncue];
            cueShuffled = new bool[ncue][];
            for (int i = 0; i < ncue; i++, p += 24)
            {
                cueName[i] = AudioNative.Str(d, strings, AudioNative.I32(d, p));
                cueSound[i] = AudioNative.I32(d, p + 4);
                cueFirst[i] = AudioNative.I32(d, p + 8);
                cueCount[i] = AudioNative.U16(d, p + 12);
                cueVType[i] = d[p + 14];
                cueVarType[i] = d[p + 15];
                cueVariable[i] = AudioNative.I16(d, p + 16);
                cueLimit[i] = d[p + 18];
                cueBehavior[i] = d[p + 19];
                cueFadeIn[i] = AudioNative.U16(d, p + 20);
                cueFadeOut[i] = AudioNative.U16(d, p + 22);
                cueLast[i] = -1;
                if (cueSound[i] >= nsnd) cueSound[i] = -1;
                if (cueFirst[i] < 0 || cueFirst[i] + cueCount[i] > nvent) cueCount[i] = 0;
                if (!cueIndex.ContainsKey(cueName[i])) cueIndex.Add(cueName[i], i);
            }
            ventSound = new int[nvent]; ventMin = new float[nvent]; ventMax = new float[nvent];
            for (int i = 0; i < nvent; i++, p += 12)
            {
                ventSound[i] = AudioNative.I32(d, p);
                if (ventSound[i] < 0 || ventSound[i] >= nsnd) ventSound[i] = -1;
                ventMin[i] = AudioNative.F32(d, p + 4);
                ventMax[i] = AudioNative.F32(d, p + 8);
            }
            sndCategory = new int[nsnd]; sndVolume = new int[nsnd]; sndPitch = new int[nsnd]; sndPriority = new int[nsnd];
            sndNTracks = new int[nsnd]; sndFirstTrack = new int[nsnd]; sndFirstRpc = new int[nsnd]; sndNRpc = new int[nsnd];
            for (int i = 0; i < nsnd; i++, p += 20)
            {
                sndCategory[i] = AudioNative.U16(d, p);
                if (sndCategory[i] >= engine.ncat) sndCategory[i] = engine.ncat > 1 ? 1 : -1;
                sndVolume[i] = AudioNative.I16(d, p + 2);
                sndPitch[i] = AudioNative.I16(d, p + 4);
                sndPriority[i] = d[p + 6];
                sndNTracks[i] = d[p + 7];
                sndFirstTrack[i] = AudioNative.I32(d, p + 8);
                sndFirstRpc[i] = AudioNative.I32(d, p + 12);
                sndNRpc[i] = AudioNative.U16(d, p + 16);
                if (sndFirstTrack[i] < 0 || sndFirstTrack[i] + sndNTracks[i] > ntrk) sndNTracks[i] = 0;
                if (sndFirstRpc[i] < 0 || sndFirstRpc[i] + sndNRpc[i] > nrpc) sndNRpc[i] = 0;
            }
            trkVolume = new int[ntrk]; trkFilterType = new int[ntrk]; trkFilterQ = new int[ntrk]; trkFilterFreq = new int[ntrk];
            trkNEvents = new int[ntrk]; trkFirstEvent = new int[ntrk]; trkFirstRpc = new int[ntrk]; trkNRpc = new int[ntrk];
            for (int i = 0; i < ntrk; i++, p += 20)
            {
                trkVolume[i] = AudioNative.I16(d, p);
                trkFilterType[i] = d[p + 2];
                trkFilterQ[i] = d[p + 3];
                trkFilterFreq[i] = AudioNative.U16(d, p + 4);
                trkNEvents[i] = AudioNative.U16(d, p + 6);
                trkFirstEvent[i] = AudioNative.I32(d, p + 8);
                trkFirstRpc[i] = AudioNative.I32(d, p + 12);
                trkNRpc[i] = AudioNative.U16(d, p + 16);
                if (trkFirstEvent[i] < 0 || trkFirstEvent[i] + trkNEvents[i] > nev) trkNEvents[i] = 0;
                if (trkFirstRpc[i] < 0 || trkFirstRpc[i] + trkNRpc[i] > nrpc) trkNRpc[i] = 0;
            }
            evType = new int[nev]; evLoop = new int[nev]; evVarType = new int[nev]; evFlags = new int[nev]; evTime = new int[nev];
            evRandom = new int[nev]; evNWaves = new int[nev]; evFirstWave = new int[nev]; evVarFlags = new int[nev];
            evMinPitch = new int[nev]; evMaxPitch = new int[nev]; evMinVol = new int[nev]; evMaxVol = new int[nev];
            evLast = new int[nev];
            evF0 = new float[nev]; evF1 = new float[nev]; evF2 = new float[nev]; evF3 = new float[nev];
            for (int i = 0; i < nev; i++, p += 44)
            {
                evType[i] = d[p]; evLoop[i] = d[p + 1]; evVarType[i] = d[p + 2]; evFlags[i] = d[p + 3];
                evTime[i] = AudioNative.I32(d, p + 4);
                evRandom[i] = AudioNative.U16(d, p + 8);
                evNWaves[i] = AudioNative.U16(d, p + 10);
                evFirstWave[i] = AudioNative.I32(d, p + 12);
                evVarFlags[i] = AudioNative.U16(d, p + 16);
                evMinPitch[i] = AudioNative.I16(d, p + 18); evMaxPitch[i] = AudioNative.I16(d, p + 20);
                evMinVol[i] = AudioNative.I16(d, p + 22); evMaxVol[i] = AudioNative.I16(d, p + 24);
                evF0[i] = AudioNative.F32(d, p + 28); evF1[i] = AudioNative.F32(d, p + 32);
                evF2[i] = AudioNative.F32(d, p + 36); evF3[i] = AudioNative.F32(d, p + 40);
                evLast[i] = -1;
                if (evFirstWave[i] < 0 || evFirstWave[i] + evNWaves[i] > nwave) evNWaves[i] = 0;
            }
            wvBank = new int[nwave]; wvWeight = new int[nwave]; wvIndex = new int[nwave];
            for (int i = 0; i < nwave; i++, p += 4)
            {
                wvBank[i] = d[p]; wvWeight[i] = d[p + 1]; wvIndex[i] = AudioNative.U16(d, p + 2);
            }
            rpc = new int[nrpc];
            for (int i = 0; i < nrpc; i++, p += 2)
            {
                rpc[i] = AudioNative.U16(d, p);
                if (rpc[i] >= engine.ncurve) rpc[i] = -1;
            }
            loaded = true;
            AudioNative.Log("audio: sound bank \"" + bankName + "\" (" + path + "): " + ncue.ToString() + " cues, " +
                            nsnd.ToString() + " sounds, " + nev.ToString() + " events");
        }

        internal WaveBank ResolveWaveBank(int index)
        {
            if (index < 0 || index >= wbNames.Length) return null;
            return engine.FindWaveBank(wbNames[index]);
        }

        internal int FindCue(string name)
        {
            int i;
            if (cueIndex.TryGetValue(name, out i)) return i;
            string low = name.ToLower();
            for (i = 0; i < ncue; i++) if (string.Equals(cueName[i].ToLower(), low)) return i;
            return -1;
        }

        public Cue GetCue(string name)
        {
            if (name == null) throw new ArgumentNullException("name");
            if (disposed) throw new ObjectDisposedException("SoundBank");
            if (!loaded) return new Cue(this, name, -1);
            int i = FindCue(name);
            if (i < 0) throw new ArgumentException("The cue \"" + name + "\" is not in the sound bank \"" + bankName + "\".");
            return new Cue(this, cueName[i], i);
        }

        public void PlayCue(string name)
        {
            Cue c = GetCue(name);
            c.Play();
        }

        public void PlayCue(string name, AudioListener listener, AudioEmitter emitter)
        {
            Cue c = GetCue(name);
            c.Apply3D(listener, emitter);
            c.Play();
        }

        public bool IsInUse
        {
            get
            {
                for (int i = 0; i < engine.playing.Count; i++) if (engine.playing[i].bank == this) return true;
                return false;
            }
        }
        public bool IsDisposed { get { return disposed; } }

        public void Dispose()
        {
            if (disposed) return;
            for (int i = engine.playing.Count - 1; i >= 0; i--)
            {
                if (i >= engine.playing.Count) continue;
                Cue c = engine.playing[i];
                if (c.bank == this) { c.StopNow(); engine.playing.Remove(c); }
            }
            disposed = true;
        }
    }

    // ------------------------------------------------------------------------------- cue

    public sealed class Cue : IDisposable
    {
        const int Prepared = 0, Playing = 1, Stopping = 2, StoppedState = 3;
        const int MaxVoices = 16;

        internal readonly SoundBank bank;
        private readonly string name;
        private readonly int index;            // -1: silent cue (no converted bank)
        private int state;
        private bool paused, disposed;
        private int sound = -1;
        private long start, pausedAt, pausedFrames;
        private int serial;
        // fades (audio frames)
        private long fadeStart, fadeLength;
        private bool fadingIn, fadingOut;
        // tracks
        private int[] nextEvent;
        private int[] due;                     // ms from the start
        private float[] evtVolume, evtPitch;   // volume / pitch events (1/100 dB, cents)
        // voices
        private readonly int[] voiceId = new int[MaxVoices];
        private readonly int[] voiceTrack = new int[MaxVoices];
        private readonly float[] voiceVol = new float[MaxVoices], voicePitch = new float[MaxVoices];
        private readonly float[] voiceFreq = new float[MaxVoices], voiceQ = new float[MaxVoices];
        private readonly float[] lastVolume = new float[MaxVoices], lastPitch = new float[MaxVoices], lastFreq = new float[MaxVoices];
        private int nvoices;
        private float[] vars;                  // cue instance variables
        internal float LastGain;

        internal Cue(SoundBank bank, string name, int index)
        {
            this.bank = bank;
            this.name = name;
            this.index = index;
        }

        public string Name { get { return name; } }
        internal int Category { get { return sound >= 0 ? bank.sndCategory[sound] : -1; } }
        internal bool Finished { get { return state == StoppedState; } }
        internal bool Uses(WaveBank wb)
        {
            if (sound < 0 || state == StoppedState) return false;
            for (int t = 0; t < bank.sndNTracks[sound]; t++)
            {
                int tr = bank.sndFirstTrack[sound] + t;
                for (int e = 0; e < bank.trkNEvents[tr]; e++)
                {
                    int ev = bank.trkFirstEvent[tr] + e;
                    for (int w = 0; w < bank.evNWaves[ev]; w++)
                        if (bank.ResolveWaveBank(bank.wvBank[bank.evFirstWave[ev] + w]) == wb) return true;
                }
            }
            return false;
        }

        AudioEngine Engine { get { return bank.engine; } }

        // ---------------------------------------------------------------- play

        public void Play()
        {
            if (disposed) throw new ObjectDisposedException("Cue");
            if (state != Prepared) throw new InvalidOperationException("Play was already called on the cue \"" + name + "\".");
            state = StoppedState;
            if (index < 0 || !bank.loaded) return;
            AudioEngine engine = Engine;
            engine.now = AudioNative.Time();
            sound = bank.cueSound[index] >= 0 ? bank.cueSound[index] : PickVariation();
            if (sound < 0) return;
            if (!MakeRoom(engine)) { sound = -1; return; }
            serial = ++engine.serial;
            start = engine.now;
            state = Playing;
            int ntracks = bank.sndNTracks[sound];
            nextEvent = new int[ntracks];
            due = new int[ntracks];
            evtVolume = new float[ntracks];
            evtPitch = new float[ntracks];
            for (int t = 0; t < ntracks; t++) due[t] = EventDue(bank.sndFirstTrack[sound] + t, 0);
            if (bank.cueFadeIn[index] > 0)
            {
                fadingIn = true;
                fadeStart = start;
                fadeLength = (long)(bank.cueFadeIn[index] * AudioEngine.FramesPerMs);
            }
            engine.playing.Add(this);
            Tick();
        }

        int EventDue(int track, int k)
        {
            if (k >= bank.trkNEvents[track]) return int.MaxValue;
            int ev = bank.trkFirstEvent[track] + k;
            int r = bank.evRandom[ev];
            return bank.evTime[ev] + (r > 0 ? (int)(AudioNative.Rand() % (uint)(r + 1)) : 0);
        }

        // XACT cue variation: 0 ordered, 1 ordered from random, 2 random, 3 random without
        // immediate repeats, 4 shuffle; interactive tables (3) pick by a variable's value
        int PickVariation()
        {
            int n = bank.cueCount[index], first = bank.cueFirst[index];
            if (n <= 0) return -1;
            int choice;
            if (bank.cueVType[index] == 3)
            {
                int v = bank.cueVariable[index];
                float x = v >= 0 && v < Engine.nvar ? VariableValue(v) : 0f;
                for (int i = 0; i < n; i++)
                    if (x >= bank.ventMin[first + i] && x <= bank.ventMax[first + i]) return bank.ventSound[first + i];
                return -1;
            }
            int last = bank.cueLast[index];
            switch (bank.cueVarType[index])
            {
                case 0: choice = (last + 1) % n; break;
                case 1: choice = last < 0 ? (int)(AudioNative.Rand() % (uint)n) : (last + 1) % n; break;
                case 4: choice = Shuffle(n); break;
                default: choice = Weighted(first, n, bank.cueVarType[index] == 3 ? last : -1); break;
            }
            bank.cueLast[index] = choice;
            return bank.ventSound[first + choice];
        }

        int Weighted(int first, int n, int exclude)
        {
            float total = 0f;
            for (int i = 0; i < n; i++)
                if (i != exclude || n == 1) total += Math.Max(0f, bank.ventMax[first + i] - bank.ventMin[first + i]);
            if (total <= 0f)
            {
                int c = (int)(AudioNative.Rand() % (uint)n);
                if (n > 1 && c == exclude) c = (c + 1) % n;
                return c;
            }
            float r = AudioNative.RandFloat() * total;
            int pick = 0;
            for (int i = 0; i < n; i++)
            {
                if (i == exclude && n > 1) continue;
                float w = Math.Max(0f, bank.ventMax[first + i] - bank.ventMin[first + i]);
                pick = i;
                if (r < w) break;
                r -= w;
            }
            return pick;
        }

        int Shuffle(int n)
        {
            bool[] used = bank.cueShuffled[index];
            if (used == null || used.Length != n) { used = new bool[n]; bank.cueShuffled[index] = used; }
            int left = 0;
            for (int i = 0; i < n; i++) if (!used[i]) left++;
            if (left == 0) { for (int i = 0; i < n; i++) used[i] = false; left = n; }
            int k = (int)(AudioNative.Rand() % (uint)left);
            for (int i = 0; i < n; i++)
            {
                if (used[i]) continue;
                if (k == 0) { used[i] = true; return i; }
                k--;
            }
            return 0;
        }

        // cue instance limit, then the category's: fail, queue (treated as fail), or replace
        // the oldest (2) / quietest (3) / lowest-priority (4) instance
        bool MakeRoom(AudioEngine engine)
        {
            int limit = bank.cueLimit[index];
            if (limit != 0xFF && !Replace(engine, limit, bank.cueBehavior[index], -1)) return false;
            int cat = bank.sndCategory[sound];
            if (cat >= 0 && cat < engine.ncat && engine.catMax[cat] != 0xFF &&
                !Replace(engine, engine.catMax[cat], engine.catBehavior[cat], cat)) return false;
            return true;
        }

        bool Replace(AudioEngine engine, int limit, int behavior, int category)
        {
            int count = 0;
            Cue victim = null;
            for (int i = 0; i < engine.playing.Count; i++)
            {
                Cue o = engine.playing[i];
                if (o.state != Playing) continue;
                if (category < 0 ? (o.bank != bank || o.index != index) : o.Category != category) continue;
                count++;
                if (victim == null) { victim = o; continue; }
                if (behavior == 3)
                {
                    if (o.LastGain < victim.LastGain) victim = o;
                }
                else if (behavior == 4)
                {
                    int po = o.bank.sndPriority[o.sound], pv = victim.bank.sndPriority[victim.sound];
                    if (po > pv || (po == pv && o.serial < victim.serial)) victim = o;
                }
                else if (o.serial < victim.serial) victim = o;
            }
            if (count < limit) return true;
            if (behavior <= 1 || victim == null) return false;
            victim.StopNow();
            engine.playing.Remove(victim);
            return true;
        }

        // ---------------------------------------------------------------- per update

        internal void Tick()
        {
            if (state != Playing && state != Stopping) return;
            AudioEngine engine = Engine;
            long now = engine.now;
            if (!paused)
            {
                long elapsedMs = (now - start - pausedFrames) / 48;
                int ntracks = nextEvent.Length;
                for (int t = 0; t < ntracks; t++)
                {
                    int tr = bank.sndFirstTrack[sound] + t;
                    while (state == Playing && nextEvent[t] < bank.trkNEvents[tr] && due[t] <= elapsedMs)
                    {
                        int ev = bank.trkFirstEvent[tr] + nextEvent[t];
                        nextEvent[t]++;
                        due[t] = EventDue(tr, nextEvent[t]);
                        Fire(t, ev);
                    }
                }
            }
            if (state != Playing && state != Stopping) return;
            float fade = 1f;
            if (fadingIn)
            {
                fade = fadeLength > 0 ? (float)(now - fadeStart) / fadeLength : 1f;
                if (fade >= 1f) { fade = 1f; fadingIn = false; }
            }
            if (fadingOut)
            {
                fade = fadeLength > 0 ? 1f - (float)(now - fadeStart) / fadeLength : 0f;
                if (fade <= 0f) { StopNow(); return; }
            }
            UpdateVoices(fade);
            if (!paused && Done()) Finish();
        }

        bool Done()
        {
            for (int i = 0; i < nvoices; i++)
                if (AudioNative.VoiceState(voiceId[i]) != AudioNative.Stopped) return false;
            if (nextEvent == null) return true;
            for (int t = 0; t < nextEvent.Length; t++)
                if (nextEvent[t] < bank.trkNEvents[bank.sndFirstTrack[sound] + t]) return false;
            return true;
        }

        void Finish()
        {
            state = StoppedState;
            nvoices = 0;
        }

        float VariableValue(int v)
        {
            AudioEngine engine = Engine;
            if ((engine.varFlags[v] & 4) == 0) return engine.varValue[v];
            if (vars == null) return engine.varInit[v];
            return vars[v];
        }

        void Fire(int t, int ev)
        {
            int type = bank.evType[ev];
            if (type == 1 || type == 3 || type == 4 || type == 6) { PlayWave(t, ev); return; }
            if (type == 0)                          // stop: bit 1 the whole cue (else the track), bit 0 immediately
            {
                bool immediate = (bank.evFlags[ev] & 1) != 0;
                if ((bank.evFlags[ev] & 2) != 0) { Stop(immediate ? AudioStopOptions.Immediate : AudioStopOptions.AsAuthored); return; }
                for (int i = 0; i < nvoices; i++) if (voiceTrack[i] == t) AudioNative.VoiceStop(voiceId[i]);
                return;
            }
            if (type == 7 || type == 8 || type == 16 || type == 17)   // pitch / volume: equation, or a ramp's start value
            {
                int f = bank.evVarFlags[ev];
                float value;
                bool add = false;
                if ((f & 0x8000) != 0) value = bank.evF0[ev];
                else
                {
                    value = (f & 0x08) != 0 ? bank.evF0[ev] + AudioNative.RandFloat() * (bank.evF1[ev] - bank.evF0[ev]) : bank.evF0[ev];
                    add = (f & 0x01) != 0;
                }
                if (type == 7 || type == 16) evtPitch[t] = add ? evtPitch[t] + value : value;
                else evtVolume[t] = add ? evtVolume[t] + value : value;
            }
        }

        void PlayWave(int t, int ev)
        {
            int n = bank.evNWaves[ev];
            if (n <= 0 || nvoices >= MaxVoices) return;
            int pick = 0;
            if (n > 1)
            {
                int first = bank.evFirstWave[ev], last = bank.evLast[ev], vt = bank.evVarType[ev] & 0x0F;
                if (vt == 0) pick = (last + 1) % n;
                else if (vt == 1) pick = last < 0 ? (int)(AudioNative.Rand() % (uint)n) : (last + 1) % n;
                else
                {
                    bool noRepeat = vt >= 3 && n > 1;
                    int total = 0;
                    for (int i = 0; i < n; i++) if (!(noRepeat && i == last)) total += bank.wvWeight[first + i];
                    int r = total > 0 ? (int)(AudioNative.Rand() % (uint)total) : 0;
                    for (int i = 0; i < n; i++)
                    {
                        if (noRepeat && i == last) continue;
                        pick = i;
                        if (r < bank.wvWeight[first + i]) break;
                        r -= bank.wvWeight[first + i];
                    }
                }
                bank.evLast[ev] = pick;
            }
            int w = bank.evFirstWave[ev] + pick;
            WaveBank wb = bank.ResolveWaveBank(bank.wvBank[w]);
            if (wb == null || wb.handle == IntPtr.Zero) return;
            float vp = 0f, vv = 0f, vf = -1f, vq = -1f;
            int flagsV = bank.evVarFlags[ev];
            if (bank.evType[ev] == 4 || bank.evType[ev] == 6)
            {
                if ((flagsV & 0x1000) != 0) vp = bank.evMinPitch[ev] + AudioNative.RandFloat() * (bank.evMaxPitch[ev] - bank.evMinPitch[ev]);
                if ((flagsV & 0x2000) != 0) vv = bank.evMinVol[ev] + AudioNative.RandFloat() * (bank.evMaxVol[ev] - bank.evMinVol[ev]);
                if ((flagsV & 0x4000) != 0) vf = bank.evF0[ev] + AudioNative.RandFloat() * (bank.evF1[ev] - bank.evF0[ev]);
                if ((flagsV & 0x8000) != 0) vq = bank.evF2[ev] + AudioNative.RandFloat() * (bank.evF3[ev] - bank.evF2[ev]);
            }
            int slot = nvoices;
            voiceTrack[slot] = t;
            voicePitch[slot] = vp;
            voiceVol[slot] = vv;
            voiceFreq[slot] = vf;
            voiceQ[slot] = vq;
            float volume, ratio;
            Params(slot, Fade(), out volume, out ratio);
            bool catPaused = Category >= 0 && Engine.catPausedEff[Category];
            int flags = (wb.streamed ? AudioNative.FlagGroup : 0) | (paused || catPaused ? AudioNative.FlagPaused : 0);
            int id = AudioNative.VoicePlay(wb.handle, bank.wvIndex[w], bank.evLoop[ev], volume, ratio, 0f, flags);
            if (id == 0) return;
            voiceId[slot] = id;
            lastVolume[slot] = volume;
            lastPitch[slot] = ratio;
            lastFreq[slot] = -2f;
            nvoices++;
            Filter(slot);
        }

        float Fade()
        {
            long now = Engine.now;
            if (fadingIn && fadeLength > 0) return Math.Clamp((float)(now - fadeStart) / fadeLength, 0f, 1f);
            if (fadingOut && fadeLength > 0) return Math.Clamp(1f - (float)(now - fadeStart) / fadeLength, 0f, 1f);
            return 1f;
        }

        // sound + track + variation + event + RPC volume (1/100 dB) and pitch (cents)
        void Params(int slot, float fade, out float volume, out float ratio)
        {
            AudioEngine engine = Engine;
            int t = voiceTrack[slot];
            int tr = bank.sndFirstTrack[sound] + t;
            float cb = bank.sndVolume[sound] + bank.trkVolume[tr] + voiceVol[slot] + evtVolume[t];
            float cents = bank.sndPitch[sound] + voicePitch[slot] + evtPitch[t];
            int ns = bank.sndNRpc[sound], nr = ns + bank.trkNRpc[tr];
            for (int j = 0; j < nr; j++)
            {
                int c = j < ns ? bank.rpc[bank.sndFirstRpc[sound] + j] : bank.rpc[bank.trkFirstRpc[tr] + j - ns];
                if (c < 0) continue;
                int p = engine.curveParam[c];
                if (p != 0 && p != 1) continue;
                float y = engine.EvalCurve(c, VariableValue(engine.curveVar[c]));
                if (p == 0) cb += y; else cents += y;
            }
            int cat = bank.sndCategory[sound];
            float cg = cat >= 0 && cat < engine.ncat ? engine.catGain[cat] : 1f;
            volume = AudioNative.Gain(cb) * cg * fade;
            ratio = AudioNative.Ratio(cents);
            LastGain = volume;
        }

        // the track's XAudio2 filter; frequency and Q from the RPC curves when they have them
        void Filter(int slot)
        {
            AudioEngine engine = Engine;
            int t = voiceTrack[slot];
            int tr = bank.sndFirstTrack[sound] + t;
            int type = bank.trkFilterType[tr];
            if (type == 0xFF) return;
            float freq = voiceFreq[slot] >= 0f ? voiceFreq[slot] : bank.trkFilterFreq[tr];
            float q = voiceQ[slot] > 0f ? voiceQ[slot] : bank.trkFilterQ[tr] > 0 ? bank.trkFilterQ[tr] / 3f : 1f;
            int ns = bank.sndNRpc[sound], nr = ns + bank.trkNRpc[tr];
            for (int j = 0; j < nr; j++)
            {
                int c = j < ns ? bank.rpc[bank.sndFirstRpc[sound] + j] : bank.rpc[bank.trkFirstRpc[tr] + j - ns];
                if (c < 0) continue;
                int p = engine.curveParam[c];
                if (p == 3) freq = engine.EvalCurve(c, VariableValue(engine.curveVar[c]));
                else if (p == 4) q = engine.EvalCurve(c, VariableValue(engine.curveVar[c]));
            }
            if (freq == lastFreq[slot]) return;
            lastFreq[slot] = freq;
            AudioNative.VoiceFilter(voiceId[slot], type, freq, q > 0.01f ? 1f / q : 100f);
        }

        void UpdateVoices(float fade)
        {
            for (int i = 0; i < nvoices; i++)
            {
                float volume, ratio;
                Params(i, fade, out volume, out ratio);
                if (volume != lastVolume[i] || ratio != lastPitch[i])
                {
                    lastVolume[i] = volume;
                    lastPitch[i] = ratio;
                    AudioNative.VoiceSet(voiceId[i], volume, ratio, 0f);
                }
                Filter(i);
            }
        }

        internal void ApplyPause()
        {
            if (state != Playing && state != Stopping) return;
            bool p = paused || (Category >= 0 && Engine.catPausedEff[Category]);
            for (int i = 0; i < nvoices; i++) AudioNative.VoicePause(voiceId[i], p ? 1 : 0);
        }

        internal void StopNow()
        {
            for (int i = 0; i < nvoices; i++) AudioNative.VoiceStop(voiceId[i]);
            nvoices = 0;
            if (state != Prepared) state = StoppedState;
        }

        // ---------------------------------------------------------------- XNA API

        public void Pause()
        {
            if (disposed) throw new ObjectDisposedException("Cue");
            if ((state != Playing && state != Stopping) || paused) return;
            paused = true;
            pausedAt = AudioNative.Time();
            ApplyPause();
        }

        public void Resume()
        {
            if (disposed) throw new ObjectDisposedException("Cue");
            if (!paused) return;
            paused = false;
            pausedFrames += AudioNative.Time() - pausedAt;
            ApplyPause();
        }

        public void Stop(AudioStopOptions options)
        {
            if (disposed) throw new ObjectDisposedException("Cue");
            if (state == Prepared) { state = StoppedState; return; }
            if (state != Playing) return;
            int fadeOut = index >= 0 ? bank.cueFadeOut[index] : 0;
            if (options == AudioStopOptions.Immediate || fadeOut <= 0 || paused)
            {
                StopNow();
                Engine.playing.Remove(this);
                return;
            }
            state = Stopping;
            fadingIn = false;
            fadingOut = true;
            fadeStart = AudioNative.Time();
            fadeLength = (long)(fadeOut * AudioEngine.FramesPerMs);
            for (int i = 0; i < nvoices; i++) AudioNative.VoiceEndLoop(voiceId[i]);
        }

        public float GetVariable(string name)
        {
            if (name == null) throw new ArgumentNullException("name");
            if (index < 0) return 0f;
            int v = Engine.FindVariable(name);
            return v < 0 ? 0f : VariableValue(v);
        }

        public void SetVariable(string name, float value)
        {
            if (name == null) throw new ArgumentNullException("name");
            if (index < 0) return;
            AudioEngine engine = Engine;
            int v = engine.FindVariable(name);
            if (v < 0) return;
            if ((engine.varFlags[v] & 4) == 0) { engine.SetGlobalVariable(name, value); return; }
            if (vars == null)
            {
                vars = new float[engine.nvar];
                for (int i = 0; i < vars.Length; i++) vars[i] = engine.varInit[i];
            }
            vars[v] = Math.Clamp(value, engine.varMin[v], engine.varMax[v]);
        }

        // 3D positioning is not modelled (the XACT 3D variables keep their defaults)
        public void Apply3D(AudioListener listener, AudioEmitter emitter)
        {
            if (listener == null) throw new ArgumentNullException("listener");
            if (emitter == null) throw new ArgumentNullException("emitter");
        }

        void Refresh()
        {
            if ((state == Playing || state == Stopping) && !paused && Done())
            {
                Finish();
                Engine.playing.Remove(this);
            }
        }

        public bool IsCreated { get { return true; } }
        public bool IsPrepared { get { return state == Prepared; } }
        public bool IsPreparing { get { return false; } }
        public bool IsPlaying { get { Refresh(); return state == Playing || state == Stopping; } }
        public bool IsPaused { get { Refresh(); return paused && (state == Playing || state == Stopping); } }
        public bool IsStopping { get { Refresh(); return state == Stopping; } }
        public bool IsStopped { get { Refresh(); return state == StoppedState; } }
        public bool IsDisposed { get { return disposed; } }

        public void Dispose()
        {
            if (disposed) return;
            if (state == Playing || state == Stopping)
            {
                StopNow();
                Engine.playing.Remove(this);
            }
            disposed = true;
        }
    }
}
