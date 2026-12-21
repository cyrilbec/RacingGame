using System.Numerics;
using System.Text;
using RacingGame.Physics.Contracts;

namespace RacingGame.Session.Replay;

/// <summary>The section of the wake of the player (step differences, then the five factors as columns of xor-ed bit planes, like the contacts).</summary>
internal static partial class HybridReplayCodec
{
    private static byte[] WriteWakes(HybridReplayData data)
    {
        if (data.Wakes.Length == 0) return [];
        HybridWakeEntry[] wakes = data.Wakes;
        using MemoryStream stream = new();
        using BinaryWriter w = new(stream, Encoding.UTF8, leaveOpen: true);
        w.Write7BitEncodedInt(wakes.Length);
        long last = 0;
        foreach (HybridWakeEntry e in wakes) { WriteVar(w, e.Step - last); last = e.Step; }
        uint[] column = new uint[wakes.Length];
        for (int field = 0; field < 5; field++)
        {
            uint before = 0;
            for (int i = 0; i < wakes.Length; i++)
            {
                uint bits = (uint)BitConverter.SingleToInt32Bits(WakeComponent(wakes[i].Wake, field));
                column[i] = bits ^ before;
                before = bits;
            }
            WritePlanes(w, column);
        }
        w.Flush();
        return stream.ToArray();
    }

    private static float WakeComponent(AeroWake wake, int field) => field switch
    {
        0 => wake.DragScale, 1 => wake.DownforceScale, 2 => wake.FrontDeficit, 3 => wake.CenterDeficit, _ => wake.RearDeficit,
    };

    private static HybridWakeEntry[] ReadWakes(ReadOnlySpan<byte> bytes)
    {
        if (bytes.IsEmpty) return [];
        Reader r = new(bytes);
        int count = r.Var7();
        if (count is < 0 or > MaxCountPerSection || count > bytes.Length) throw Inconsistent("section des sillages hors bornes");
        long[] steps = new long[count];
        long step = 0;
        for (int i = 0; i < count; i++) { step += r.Zig(); steps[i] = step; }
        float[][] columns = new float[5][];
        for (int field = 0; field < 5; field++)
        {
            uint[] planes = ReadPlanes(ref r, count);
            columns[field] = new float[count];
            uint before = 0;
            for (int i = 0; i < count; i++)
            {
                before ^= planes[i];
                columns[field][i] = BitConverter.Int32BitsToSingle((int)before);
            }
        }
        if (!r.AtEnd) throw Inconsistent("octets en trop dans les sillages");
        HybridWakeEntry[] wakes = new HybridWakeEntry[count];
        for (int i = 0; i < count; i++)
        {
            AeroWake wake = new(columns[0][i], columns[1][i], columns[2][i], columns[3][i], columns[4][i]);
            if (!ValidWake(in wake)) throw Inconsistent("sillage hors bornes");
            wakes[i] = new HybridWakeEntry(steps[i], wake);
        }
        return wakes;
    }

    private static bool ValidWake(in AeroWake wake) =>
        wake.DragScale is >= 0f and <= 1f && wake.DownforceScale is >= 0f and <= 1f &&
        wake.FrontDeficit is >= 0f and <= AeroWake.MaxDeficit && wake.CenterDeficit is >= 0f and <= AeroWake.MaxDeficit && wake.RearDeficit is >= 0f and <= AeroWake.MaxDeficit;

    private static byte[] WriteCorrections(HybridReplayData data)
    {
        if (data.Corrections.Length == 0) return [];
        using MemoryStream stream = new();
        using BinaryWriter w = new(stream, Encoding.UTF8, leaveOpen: true);
        w.Write7BitEncodedInt(data.Corrections.Length);
        long last = 0;
        foreach (HybridCorrectionEntry e in data.Corrections)
        {
            WriteVar(w, e.Step - last);
            last = e.Step;
            w.Write7BitEncodedInt(e.State.Length);
            w.Write(e.State);
        }
        w.Flush();
        return stream.ToArray();
    }

    private static HybridCorrectionEntry[] ReadCorrections(ReadOnlySpan<byte> bytes)
    {
        if (bytes.IsEmpty) return [];
        Reader r = new(bytes);
        int count = r.Var7();
        if (count is < 0 or > MaxCountPerSection || count > bytes.Length) throw Inconsistent("section des corrections hors bornes");
        HybridCorrectionEntry[] corrections = new HybridCorrectionEntry[count];
        long step = 0;
        for (int i = 0; i < count; i++)
        {
            step += r.Zig();
            int length = r.Var7();
            corrections[i] = new HybridCorrectionEntry(step, r.Take(length).ToArray());
        }
        if (!r.AtEnd) throw Inconsistent("octets en trop dans les corrections");
        return corrections;
    }
}
