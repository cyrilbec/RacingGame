using System.Numerics;
using System.Text;

namespace RacingGame.Session.Replay;

/// <summary>
/// The sections of the format 9: the mobile objects the other cars touched and the tire barriers they took part in. Step differences, then the indices, then the values as columns of
/// xor-ed bit planes, like the contacts.
/// </summary>
internal static partial class HybridReplayCodec
{
    private const int MaxObstacleIndex = 1 << 20;

    private static byte[] WriteMobiles(HybridReplayData data)
    {
        if (data.Mobiles.Length == 0) return [];
        HybridMobileEntry[] entries = data.Mobiles;
        using MemoryStream stream = new();
        using BinaryWriter w = new(stream, Encoding.UTF8, leaveOpen: true);
        w.Write7BitEncodedInt(entries.Length);
        long last = 0;
        foreach (HybridMobileEntry e in entries) { WriteVar(w, e.Step - last); last = e.Step; }
        foreach (HybridMobileEntry e in entries) w.Write7BitEncodedInt(e.Index);
        uint[] column = new uint[entries.Length];
        for (int field = 0; field < 7; field++)
        {
            uint before = 0;
            for (int i = 0; i < entries.Length; i++)
            {
                uint bits = Bits(MobileComponent(in entries[i], field));
                column[i] = bits ^ before;
                before = bits;
            }
            WritePlanes(w, column);
        }
        w.Flush();
        return stream.ToArray();
    }

    private static float MobileComponent(in HybridMobileEntry e, int field) => field switch
    {
        0 => e.Velocity.X, 1 => e.Velocity.Y, 2 => e.Velocity.Z, 3 => e.AngularVelocity.X, 4 => e.AngularVelocity.Y, 5 => e.AngularVelocity.Z, _ => e.NormalImpulse,
    };

    private static HybridMobileEntry[] ReadMobiles(ReadOnlySpan<byte> bytes)
    {
        if (bytes.IsEmpty) return [];
        Reader r = new(bytes);
        int count = r.Var7();
        if (count is < 0 or > MaxCountPerSection || count > bytes.Length) throw Inconsistent("section des objets mobiles hors bornes");
        long[] steps = ReadSteps(ref r, count);
        int[] indices = new int[count];
        for (int i = 0; i < count; i++)
        {
            indices[i] = r.Var7();
            if (indices[i] >= MaxObstacleIndex) throw Inconsistent("indice d'objet mobile hors bornes");
        }
        float[][] columns = ReadColumns(ref r, count, 7);
        if (!r.AtEnd) throw Inconsistent("octets en trop dans les objets mobiles");
        HybridMobileEntry[] entries = new HybridMobileEntry[count];
        for (int i = 0; i < count; i++)
        {
            for (int field = 0; field < 7; field++)
                if (!float.IsFinite(columns[field][i])) throw Inconsistent("valeur d'objet mobile non finie");
            if (columns[6][i] < 0f) throw Inconsistent("impulsion d'objet mobile négative");
            entries[i] = new HybridMobileEntry(steps[i], indices[i], new Vector3(columns[0][i], columns[1][i], columns[2][i]),
                new Vector3(columns[3][i], columns[4][i], columns[5][i]), columns[6][i]);
        }
        return entries;
    }

    private static byte[] WriteBarriers(HybridReplayData data)
    {
        if (data.Barriers.Length == 0) return [];
        HybridBarrierEntry[] entries = data.Barriers;
        using MemoryStream stream = new();
        using BinaryWriter w = new(stream, Encoding.UTF8, leaveOpen: true);
        w.Write7BitEncodedInt(entries.Length);
        long last = 0;
        foreach (HybridBarrierEntry e in entries) { WriteVar(w, e.Step - last); last = e.Step; }
        foreach (HybridBarrierEntry e in entries) w.Write7BitEncodedInt(e.Index);
        foreach (HybridBarrierEntry e in entries) w.Write(e.HasPlayerImpulse);
        uint[] column = new uint[entries.Length];
        for (int field = 0; field < 8; field++)
        {
            uint before = 0;
            for (int i = 0; i < entries.Length; i++)
            {
                uint bits = Bits(BarrierComponent(in entries[i], field));
                column[i] = bits ^ before;
                before = bits;
            }
            WritePlanes(w, column);
        }
        w.Flush();
        return stream.ToArray();
    }

    private static float BarrierComponent(in HybridBarrierEntry e, int field) => field switch
    {
        0 => e.Compression, 1 => e.Peak, 2 => e.Point.X, 3 => e.Point.Y, 4 => e.Point.Z, 5 => e.Impulse.X, 6 => e.Impulse.Y, _ => e.Impulse.Z,
    };

    private static HybridBarrierEntry[] ReadBarriers(ReadOnlySpan<byte> bytes)
    {
        if (bytes.IsEmpty) return [];
        Reader r = new(bytes);
        int count = r.Var7();
        if (count is < 0 or > MaxCountPerSection || count > bytes.Length) throw Inconsistent("section des barrières hors bornes");
        long[] steps = ReadSteps(ref r, count);
        int[] indices = new int[count];
        for (int i = 0; i < count; i++)
        {
            indices[i] = r.Var7();
            if (indices[i] >= MaxObstacleIndex) throw Inconsistent("indice de barrière hors bornes");
        }
        ReadOnlySpan<byte> flags = r.Take(count);
        float[][] columns = ReadColumns(ref r, count, 8);
        if (!r.AtEnd) throw Inconsistent("octets en trop dans les barrières");
        HybridBarrierEntry[] entries = new HybridBarrierEntry[count];
        for (int i = 0; i < count; i++)
        {
            if (flags[i] > 1) throw Inconsistent("indicateur d'impulsion de barrière invalide");
            for (int field = 0; field < 8; field++)
                if (!float.IsFinite(columns[field][i])) throw Inconsistent("valeur de barrière non finie");
            if (columns[0][i] < 0f || columns[1][i] < 0f) throw Inconsistent("compression de barrière négative");
            entries[i] = new HybridBarrierEntry(steps[i], indices[i], columns[0][i], columns[1][i], flags[i] == 1,
                new Vector3(columns[2][i], columns[3][i], columns[4][i]), new Vector3(columns[5][i], columns[6][i], columns[7][i]));
        }
        return entries;
    }

    // Steps are written as differences; a replay applies them in order, so they must not go back.
    private static long[] ReadSteps(ref Reader r, int count)
    {
        long[] steps = new long[count];
        long step = 0;
        for (int i = 0; i < count; i++)
        {
            long next = step + r.Zig();
            if (next < step) throw Inconsistent("pas d'obstacle à rebours");
            steps[i] = step = next;
        }
        return steps;
    }

    private static float[][] ReadColumns(ref Reader r, int count, int fields)
    {
        float[][] columns = new float[fields][];
        for (int field = 0; field < fields; field++)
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
        return columns;
    }
}
