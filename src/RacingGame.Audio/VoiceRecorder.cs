using System.Buffers.Binary;

namespace RacingGame.Audio;

public enum VoiceRecorderState
{
    Idle,
    Starting,
    Recording,
    /// <summary>Pas de micro, ou enregistrement refusé par le système audio.</summary>
    Unavailable,
}

/// <summary>Enregistrement d'une voix au micro. <see cref="Start"/> et <see cref="Stop"/> ne bloquent jamais l'appelant.</summary>
public interface IVoiceRecorder : IDisposable
{
    VoiceRecorderState State { get; }

    void Start();

    /// <summary>Arrête l'enregistrement en cours et rend ses échantillons (mono, <see cref="VoiceAudio.SampleRate"/> Hz) ; null sans micro.</summary>
    Task<short[]?> Stop();
}

/// <summary>Format de la voix d'un signalement : PCM 16 bits mono à 16 kHz, en WAV.</summary>
public static class VoiceAudio
{
    public const int SampleRate = 16_000;
    public const int MaxSeconds = 60;

    private const int FilterHalfWidth = 16;

    /// <summary>Mélange les canaux puis rééchantillonne à <see cref="SampleRate"/> (sinus cardinal fenêtré, coupure sous Nyquist).</summary>
    public static short[] ToMono16k(ReadOnlySpan<short> interleaved, int channels, int sampleRate)
    {
        ArgumentOutOfRangeException.ThrowIfLessThan(channels, 1);
        ArgumentOutOfRangeException.ThrowIfLessThan(sampleRate, 1);
        float[] mono = new float[interleaved.Length / channels];
        for (int i = 0; i < mono.Length; i++)
        {
            int sum = 0;
            for (int c = 0; c < channels; c++) sum += interleaved[i * channels + c];
            mono[i] = sum / (float)channels;
        }
        if (sampleRate == SampleRate)
        {
            short[] same = new short[mono.Length];
            for (int i = 0; i < same.Length; i++) same[i] = Clamp(mono[i]);
            return same;
        }
        double ratio = sampleRate / (double)SampleRate;
        // Fréquence de coupure en cycles par échantillon d'entrée, et demi-largeur du filtre dans la même unité.
        double cutoff = .5 * Math.Min(1d, 1d / ratio) * .95;
        double half = FilterHalfWidth * Math.Max(1d, ratio);
        short[] result = new short[(int)(mono.Length / ratio)];
        for (int i = 0; i < result.Length; i++)
        {
            double center = i * ratio;
            int first = Math.Max(0, (int)Math.Ceiling(center - half)), last = Math.Min(mono.Length - 1, (int)Math.Floor(center + half));
            double sum = 0d, weights = 0d;
            for (int k = first; k <= last; k++)
            {
                double x = k - center, phase = 2d * Math.PI * cutoff * x;
                double sinc = Math.Abs(phase) < 1e-9 ? 1d : Math.Sin(phase) / phase;
                double weight = sinc * (.5 + .5 * Math.Cos(Math.PI * x / half));
                sum += mono[k] * weight;
                weights += weight;
            }
            result[i] = Clamp(weights != 0d ? (float)(sum / weights) : 0f);
        }
        return result;

        static short Clamp(float value) => (short)Math.Clamp(MathF.Round(value), short.MinValue, short.MaxValue);
    }

    /// <summary>Fichier WAV PCM 16 bits mono.</summary>
    public static byte[] Wav(ReadOnlySpan<short> samples, int sampleRate = SampleRate)
    {
        const int Header = 44;
        byte[] file = new byte[Header + samples.Length * 2];
        Span<byte> bytes = file;
        "RIFF"u8.CopyTo(bytes);
        BinaryPrimitives.WriteInt32LittleEndian(bytes[4..], file.Length - 8);
        "WAVEfmt "u8.CopyTo(bytes[8..]);
        BinaryPrimitives.WriteInt32LittleEndian(bytes[16..], 16);
        BinaryPrimitives.WriteInt16LittleEndian(bytes[20..], 1); // PCM
        BinaryPrimitives.WriteInt16LittleEndian(bytes[22..], 1); // mono
        BinaryPrimitives.WriteInt32LittleEndian(bytes[24..], sampleRate);
        BinaryPrimitives.WriteInt32LittleEndian(bytes[28..], sampleRate * 2);
        BinaryPrimitives.WriteInt16LittleEndian(bytes[32..], 2);
        BinaryPrimitives.WriteInt16LittleEndian(bytes[34..], 16);
        "data"u8.CopyTo(bytes[36..]);
        BinaryPrimitives.WriteInt32LittleEndian(bytes[40..], samples.Length * 2);
        for (int i = 0; i < samples.Length; i++) BinaryPrimitives.WriteInt16LittleEndian(bytes[(Header + i * 2)..], samples[i]);
        return file;
    }
}
