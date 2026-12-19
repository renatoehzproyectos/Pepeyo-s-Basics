using System;
using UnityEngine;

namespace Pepeyo.Modding
{
    /// <summary>
    /// Minimal, safe WAV support for mods (RIFF PCM 8/16/24/32-bit and 32-bit float, mono or stereo). Pure data: a mod
    /// can only ever provide samples, never code. Also writes a clip back to WAV for the Asset Library.
    /// </summary>
    public static class WavTools
    {
        public const int MaxSeconds = 90, MaxRate = 48000, MinRate = 8000, MaxChannels = 2;

        /// <summary>Returns null when the bytes are an acceptable WAV, otherwise the reason.</summary>
        public static string Check(byte[] b) => Parse(b, false, out _, out _, out _);

        public static AudioClip ToClip(byte[] bytes, string name)
        {
            var err = Parse(bytes, true, out var samples, out var channels, out var rate);
            if (err != null) { Debug.LogWarning("[Mods] " + name + ": " + err); return null; }
            var clip = AudioClip.Create(name, samples.Length / channels, channels, rate, false);
            clip.SetData(samples, 0);
            return clip;
        }

        private static string Parse(byte[] b, bool decode, out float[] samples, out int channels, out int rate)
        {
            samples = null; channels = 0; rate = 0;
            if (b == null || b.Length < 44) return "Not a WAV file (too small).";
            if (Tag(b, 0) != "RIFF" || Tag(b, 8) != "WAVE") return "Not a WAV file (only .wav is supported; convert mp3/ogg first).";
            int fmt = 1, bits = 0, align = 0, dataPos = -1, dataLen = 0;
            int pos = 12;
            while (pos + 8 <= b.Length)
            {
                var id = Tag(b, pos); long size = U32(b, pos + 4); int body = pos + 8;
                if (id == "fmt " && size >= 16 && body + 16 <= b.Length)
                {
                    fmt = U16(b, body); channels = U16(b, body + 2); rate = (int)U32(b, body + 4); align = U16(b, body + 12); bits = U16(b, body + 14);
                    if (fmt == 0xFFFE && size >= 26 && body + 26 <= b.Length) fmt = U16(b, body + 24);   // WAVE_FORMAT_EXTENSIBLE: real format in the sub-format
                }
                else if (id == "data")
                {
                    dataPos = body; dataLen = (int)Math.Min(size, (long)(b.Length - body));
                    break;
                }
                pos = (int)Math.Min((long)b.Length, body + size + (size & 1));
            }
            if (dataPos < 0 || channels == 0) return "WAV has no audio data.";
            if (channels < 1 || channels > MaxChannels) return "WAV must be mono or stereo.";
            if (rate < MinRate || rate > MaxRate) return "WAV sample rate must be " + MinRate + "-" + MaxRate + " Hz.";
            bool isFloat = fmt == 3;
            if (!(fmt == 1 || fmt == 3)) return "WAV must be uncompressed PCM (not ADPCM/mp3 inside WAV).";
            if (isFloat ? bits != 32 : !(bits == 8 || bits == 16 || bits == 24 || bits == 32)) return "Unsupported WAV bit depth: " + bits + ".";
            int bytesPer = bits / 8; if (align < bytesPer * channels) align = bytesPer * channels;
            int frames = dataLen / align;
            if (frames <= 0) return "WAV is empty.";
            if ((long)frames > (long)MaxSeconds * rate) return "WAV is longer than " + MaxSeconds + " seconds.";
            if (!decode) return null;

            samples = new float[frames * channels];
            for (int f = 0; f < frames; f++)
            {
                int o = dataPos + f * align;
                for (int c = 0; c < channels; c++)
                {
                    int p = o + c * bytesPer; float v;
                    switch (bits)
                    {
                        case 8: v = (b[p] - 128) / 128f; break;
                        case 16: v = (short)(b[p] | (b[p + 1] << 8)) / 32768f; break;
                        case 24: { int x = b[p] | (b[p + 1] << 8) | (b[p + 2] << 16); if ((x & 0x800000) != 0) x |= unchecked((int)0xFF000000); v = x / 8388608f; break; }
                        default:
                            if (isFloat) v = BitConverter.ToSingle(b, p);
                            else v = (b[p] | (b[p + 1] << 8) | (b[p + 2] << 16) | (b[p + 3] << 24)) / 2147483648f;
                            break;
                    }
                    samples[f * channels + c] = Mathf.Clamp(v, -1f, 1f);
                }
            }
            return null;
        }

        /// <summary>16-bit PCM WAV of a clip, or null when the clip's data cannot be read (streamed clips).</summary>
        public static byte[] FromClip(AudioClip clip)
        {
            if (clip == null || clip.samples <= 0) return null;
            var data = new float[clip.samples * clip.channels];
            try { if (!clip.GetData(data, 0)) return null; } catch { return null; }
            int ch = clip.channels, rate = clip.frequency, dataBytes = data.Length * 2;
            var o = new byte[44 + dataBytes];
            Put(o, 0, "RIFF"); W32(o, 4, 36 + dataBytes); Put(o, 8, "WAVE"); Put(o, 12, "fmt "); W32(o, 16, 16);
            W16(o, 20, 1); W16(o, 22, ch); W32(o, 24, rate); W32(o, 28, rate * ch * 2); W16(o, 32, ch * 2); W16(o, 34, 16);
            Put(o, 36, "data"); W32(o, 40, dataBytes);
            for (int i = 0; i < data.Length; i++)
            {
                short s = (short)Mathf.Clamp(Mathf.RoundToInt(data[i] * 32767f), -32768, 32767);
                o[44 + i * 2] = (byte)(s & 0xFF); o[45 + i * 2] = (byte)((s >> 8) & 0xFF);
            }
            return o;
        }

        private static string Tag(byte[] b, int p) => p + 4 <= b.Length ? "" + (char)b[p] + (char)b[p + 1] + (char)b[p + 2] + (char)b[p + 3] : "";
        private static int U16(byte[] b, int p) => b[p] | (b[p + 1] << 8);
        private static long U32(byte[] b, int p) => (uint)(b[p] | (b[p + 1] << 8) | (b[p + 2] << 16) | (b[p + 3] << 24));
        private static void Put(byte[] o, int p, string s) { for (int i = 0; i < 4; i++) o[p + i] = (byte)s[i]; }
        private static void W16(byte[] o, int p, int v) { o[p] = (byte)(v & 0xFF); o[p + 1] = (byte)((v >> 8) & 0xFF); }
        private static void W32(byte[] o, int p, int v) { W16(o, p, v & 0xFFFF); W16(o, p + 2, (v >> 16) & 0xFFFF); }
    }
}
