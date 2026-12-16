using System.Reflection;
using System.Runtime.CompilerServices;
using System.Runtime.InteropServices;
using RacingGame.Host;

namespace RacingGame.Harness;

/// <summary>Empreinte de chaque champ de premier niveau de <see cref="FrameView"/>, image par image (plan 118) : partagée par la référence de l'hôte et le contrôle des fonctionnalités désactivées.</summary>
public static class HoteReferenceScenarios
{
    public const int Frames = 600, ResetFrame = 300;

    public sealed record Field(string Name, int Offset, int Size);

    public sealed record Sequence(ulong[][] Hashes, string[] Names, double TickMeanMicros, double TickP99Micros, double TickBytesPerCall, double SamplesBytesPerCall);

    private static int SizeOf<T>() => Unsafe.SizeOf<T>();

    public static List<Field> FieldsOf()
    {
        MethodInfo size = typeof(HoteReferenceScenarios).GetMethod(nameof(SizeOf), BindingFlags.NonPublic | BindingFlags.Static)!;
        List<Field> fields = [];
        foreach (FieldInfo field in typeof(FrameView).GetFields(BindingFlags.Public | BindingFlags.Instance))
            fields.Add(new(field.Name, (int)Marshal.OffsetOf<FrameView>(field.Name), (int)size.MakeGenericMethod(field.FieldType).Invoke(null, null)!));
        return fields;
    }

    /// <summary>FNV-1a 64 bits des octets de chaque champ de premier niveau, dans l'ordre de déclaration.</summary>
    public static ulong[] Fingerprint(List<Field> fields, in FrameView view)
    {
        ReadOnlySpan<byte> bytes = MemoryMarshal.AsBytes(MemoryMarshal.CreateReadOnlySpan(in view, 1));
        ulong[] hashes = new ulong[fields.Count];
        for (int i = 0; i < fields.Count; i++)
        {
            ulong hash = 14695981039346656037UL;
            foreach (byte b in bytes.Slice(fields[i].Offset, fields[i].Size)) hash = (hash ^ b) * 1099511628211UL;
            hashes[i] = hash;
        }
        return hashes;
    }

    public static Sequence Summarize(List<Field> fields, List<ulong[]> hashes, List<double> tickMicros, long tickBytes, long sampleBytes, int measured) =>
        new([.. hashes], [.. fields.Select(f => f.Name)], tickMicros.Average(), Percentile99(tickMicros), tickBytes / (double)measured, sampleBytes / (double)measured);

    private static double Percentile99(List<double> values)
    {
        double[] sorted = [.. values.Order()];
        return sorted[(int)Math.Ceiling(sorted.Length * .99) - 1];
    }
}
