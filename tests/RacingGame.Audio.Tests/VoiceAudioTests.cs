using System.Buffers.Binary;
using Xunit;

namespace RacingGame.Audio.Tests;

public sealed class VoiceAudioTests
{
    [Fact(DisplayName = "voix d'un signalement : 48 kHz stéréo rendu en 16 kHz mono, aigus coupés, en-tête WAV PCM 16 bits")]
    public void Reechantillonnage_et_wav()
    {
        const int Rate = 48_000;
        short[] tone = Stereo(1_000d), high = Stereo(12_000d);
        short[] mono = VoiceAudio.ToMono16k(tone, 2, Rate);
        Assert.Equal(VoiceAudio.SampleRate, mono.Length);
        Assert.InRange(Peak(mono), 9_500, 10_500);
        Assert.InRange(Peak(VoiceAudio.ToMono16k(high, 2, Rate)), 0, 800);

        byte[] wav = VoiceAudio.Wav(mono);
        Assert.Equal(44 + mono.Length * 2, wav.Length);
        Assert.Equal("RIFF"u8.ToArray(), wav[..4]);
        Assert.Equal(1, BinaryPrimitives.ReadInt16LittleEndian(wav.AsSpan(22)));
        Assert.Equal(16_000, BinaryPrimitives.ReadInt32LittleEndian(wav.AsSpan(24)));
        Assert.Equal(16, BinaryPrimitives.ReadInt16LittleEndian(wav.AsSpan(34)));

        static short[] Stereo(double hz)
        {
            short[] samples = new short[Rate * 2];
            for (int i = 0; i < Rate; i++) samples[i * 2] = samples[i * 2 + 1] = (short)(10_000d * Math.Sin(2d * Math.PI * hz * i / Rate));
            return samples;
        }

        static int Peak(short[] samples) => samples.Skip(100).SkipLast(100).Max(s => Math.Abs((int)s));
    }
}
