namespace EngineSound;

/// <summary>Lecture (PCM 16/24/32 bits ou flottant, mixée en mono, ramenée à 48 kHz) et écriture PCM 16 bits mono.</summary>
public static class Wav
{
    public static float[] Read(string path)
    {
        using BinaryReader r = new(File.OpenRead(path));
        if (new string(r.ReadChars(4)) != "RIFF") throw new InvalidDataException($"{path} : pas un fichier WAV.");
        r.ReadInt32();
        if (new string(r.ReadChars(4)) != "WAVE") throw new InvalidDataException($"{path} : pas un fichier WAV.");
        int format = 0, channels = 0, rate = 0, bits = 0;
        while (r.BaseStream.Position + 8 <= r.BaseStream.Length)
        {
            string id = new(r.ReadChars(4));
            int size = r.ReadInt32();
            long next = r.BaseStream.Position + size + (size & 1);
            if (id == "fmt ")
            {
                format = r.ReadUInt16();
                channels = r.ReadUInt16();
                rate = r.ReadInt32();
                r.ReadInt32();
                r.ReadUInt16();
                bits = r.ReadUInt16();
                if (format == 0xFFFE && size >= 40) { r.ReadBytes(8); format = r.ReadUInt16(); }
            }
            else if (id == "data")
            {
                if (channels == 0 || format is not (1 or 3)) throw new InvalidDataException($"{path} : format WAV non géré.");
                byte[] data = r.ReadBytes(size);
                int step = bits / 8, frames = data.Length / (step * channels);
                float[] mono = new float[frames];
                for (int f = 0; f < frames; f++)
                {
                    double sum = 0;
                    for (int c = 0; c < channels; c++)
                    {
                        int at = (f * channels + c) * step;
                        sum += (format, bits) switch
                        {
                            (1, 16) => BitConverter.ToInt16(data, at) / 32768.0,
                            (1, 24) => ((data[at] << 8 | data[at + 1] << 16 | data[at + 2] << 24) >> 8) / 8388608.0,
                            (1, 32) => BitConverter.ToInt32(data, at) / 2147483648.0,
                            (3, 32) => BitConverter.ToSingle(data, at),
                            _ => throw new InvalidDataException($"{path} : {bits} bits non géré.")
                        };
                    }
                    mono[f] = (float)(sum / channels);
                }
                return Resample(mono, rate, LoopSet.Rate);
            }
            r.BaseStream.Position = next;
        }
        throw new InvalidDataException($"{path} : pas de données audio.");
    }

    private static float[] Resample(float[] x, int from, int to)
    {
        if (from == to || x.Length < 2) return x;
        float[] y = new float[(int)((long)x.Length * to / from)];
        for (int i = 0; i < y.Length; i++)
        {
            double at = (double)i * from / to;
            int k = Math.Min((int)at, x.Length - 2);
            y[i] = (float)(x[k] + (x[k + 1] - x[k]) * (at - k));
        }
        return y;
    }

    public static void Write(string path, float[] samples, int channels = 1)
    {
        Directory.CreateDirectory(Path.GetDirectoryName(Path.GetFullPath(path))!);
        using BinaryWriter w = new(File.Create(path));
        int bytes = samples.Length * 2;
        w.Write("RIFF"u8); w.Write(36 + bytes); w.Write("WAVE"u8);
        w.Write("fmt "u8); w.Write(16); w.Write((short)1); w.Write((short)channels);
        w.Write(LoopSet.Rate); w.Write(LoopSet.Rate * 2 * channels); w.Write((short)(2 * channels)); w.Write((short)16);
        w.Write("data"u8); w.Write(bytes);
        foreach (float s in samples) w.Write((short)Math.Round(Math.Clamp(s, -1f, 1f) * 32767));
    }
}
