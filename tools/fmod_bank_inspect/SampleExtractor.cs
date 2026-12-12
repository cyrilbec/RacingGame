// Décode les échantillons FSB5 d'une banque en WAV PCM 16 bits.
using System.Runtime.InteropServices;
using System.Text;
using FMOD;

static class SampleExtractor
{
    public static int Run(string bankPath, string directory)
    {
        byte[] bank = File.ReadAllBytes(bankPath);
        int offset = bank.AsSpan().IndexOf("FSB5"u8);
        if (offset < 0) { Console.Error.WriteLine("ECHEC : aucun bloc FSB5"); return 1; }
        byte[] data = bank[offset..];
        Check(Factory.System_Create(out var system));
        Check(system.setOutput(OUTPUTTYPE.NOSOUND));
        Check(system.init(8, INITFLAGS.NORMAL, IntPtr.Zero));
        var info = new CREATESOUNDEXINFO { cbsize = Marshal.SizeOf<CREATESOUNDEXINFO>(), length = (uint)data.Length };
        Check(system.createSound(data, MODE.OPENMEMORY | MODE.CREATESTREAM | MODE.OPENONLY, ref info, out var container));
        Check(container.getNumSubSounds(out int count));
        Directory.CreateDirectory(directory);
        for (int i = 0; i < count; i++)
        {
            Check(container.getSubSound(i, out var sound));
            Check(sound.getName(out string name, 256));
            Check(sound.getFormat(out _, out SOUND_FORMAT format, out int channels, out _));
            Check(sound.getDefaults(out float rate, out _));
            Check(sound.getLength(out uint bytes, TIMEUNIT.PCMBYTES));
            if (format != SOUND_FORMAT.PCM16) { Console.Error.WriteLine($"ECHEC {name} : format {format}"); return 1; }
            var pcm = new byte[bytes];
            Check(sound.seekData(0));
            RESULT r = sound.readData(pcm, out uint read);
            if (r != RESULT.OK && r != RESULT.ERR_FILE_EOF) Check(r);
            using var w = new BinaryWriter(File.Create(Path.Combine(directory, name + ".wav")));
            w.Write(Encoding.ASCII.GetBytes("RIFF")); w.Write(36 + (int)read); w.Write(Encoding.ASCII.GetBytes("WAVEfmt "));
            w.Write(16); w.Write((short)1); w.Write((short)channels); w.Write((int)rate);
            w.Write((int)rate * channels * 2); w.Write((short)(channels * 2)); w.Write((short)16);
            w.Write(Encoding.ASCII.GetBytes("data")); w.Write((int)read); w.Write(pcm, 0, (int)read);
            Console.WriteLine($"{name} {read / (2.0 * channels * rate):F2}s {channels}ch {rate}Hz");
        }
        container.release(); system.release();
        return 0;
    }

    private static void Check(RESULT r)
    {
        if (r != RESULT.OK) throw new InvalidOperationException($"FMOD : {r} ({Error.String(r)})");
    }
}
