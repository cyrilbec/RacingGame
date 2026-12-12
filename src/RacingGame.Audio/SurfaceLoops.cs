namespace RacingGame.Audio;

/// <summary>Mono loop played by <see cref="SurfaceAudioSynth"/>, samples in [-1, 1].</summary>
public sealed record SurfaceLoop(float[] Samples, int SampleRateHz);

/// <summary>Recorded loops of the loose surfaces (<c>content/audio/surfaces</c>); a null loop leaves that surface to the synthesized noise.</summary>
public sealed record SurfaceLoops(SurfaceLoop? Grass, SurfaceLoop? Sand, SurfaceLoop? Gravel)
{
    /// <summary>Loads <c>grass.wav</c>, <c>sand.wav</c> and <c>gravel.wav</c>; never throws.</summary>
    public static SurfaceLoops Load(string? directory, Action<string>? log = null) =>
        new(LoadLoop(directory, "grass.wav", log), LoadLoop(directory, "sand.wav", log), LoadLoop(directory, "gravel.wav", log));

    private static SurfaceLoop? LoadLoop(string? directory, string name, Action<string>? log)
    {
        if (string.IsNullOrEmpty(directory)) return null;
        try
        {
            return Parse(File.ReadAllBytes(Path.Combine(directory, name)));
        }
        catch (Exception e) when (e is IOException or UnauthorizedAccessException or InvalidDataException)
        {
            log?.Invoke($"Surface samples: '{name}' unreadable ({e.Message}), synthesized noise kept.");
            return null;
        }
    }

    /// <summary>Reads a PCM 16-bit mono WAV file.</summary>
    private static SurfaceLoop Parse(ReadOnlySpan<byte> wav)
    {
        if (wav.Length < 12 || !wav[..4].SequenceEqual("RIFF"u8) || !wav.Slice(8, 4).SequenceEqual("WAVE"u8))
            throw new InvalidDataException("not a WAV file");
        int rate = 0;
        for (int at = 12; at + 8 <= wav.Length;)
        {
            int size = BitConverter.ToInt32(wav.Slice(at + 4, 4));
            if (size < 0 || size > wav.Length - at - 8) break;
            ReadOnlySpan<byte> id = wav.Slice(at, 4), body = wav.Slice(at + 8, size);
            if (id.SequenceEqual("fmt "u8) && size >= 16)
            {
                if (BitConverter.ToInt16(body[..2]) != 1 || BitConverter.ToInt16(body.Slice(2, 2)) != 1 || BitConverter.ToInt16(body.Slice(14, 2)) != 16)
                    throw new InvalidDataException("expected PCM 16-bit mono");
                rate = BitConverter.ToInt32(body.Slice(4, 4));
            }
            else if (id.SequenceEqual("data"u8) && rate > 0 && size >= 4)
            {
                float[] samples = new float[size / 2];
                for (int i = 0; i < samples.Length; i++) samples[i] = BitConverter.ToInt16(body.Slice(2 * i, 2)) / 32768f;
                return new SurfaceLoop(samples, rate);
            }
            at += 8 + size + (size & 1);
        }
        throw new InvalidDataException("no audio data");
    }
}
