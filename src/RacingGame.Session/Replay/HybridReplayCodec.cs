using System.Buffers.Binary;
using System.Numerics;
using System.Text;
using RacingGame.Physics.Contracts;
using RacingGame.Physics.Track;

namespace RacingGame.Session.Replay;

/// <summary>
/// The sections of the format 7 (participants, states, contacts of the player, effects on the track, wake of the player), then those of the formats 8 (corrections) and 9 (mobile objects, tire barriers), each written with its length.
/// Integers are LEB128, signed ones in zigzag; the states are written as differences with the previous sample of the same car.
/// </summary>
internal static partial class HybridReplayCodec
{
    private const int MaxParticipants = 32;
    private const int MaxCountPerSection = 20_000_000;
    private static readonly UTF8Encoding StrictUtf8 = new(false, true);

    public static void Write(BinaryWriter w, HybridReplayData? data, int hz)
    {
        byte[]?[] sections = data is null ? [null, null, null, null] : [WriteParticipants(data), WriteStates(data, hz), WriteContacts(data), WriteEffects(data)];
        foreach (byte[]? section in sections) Section(w, section);
        // The wake of the player is the fifth section, present when one of the four others is: a solo race keeps the four empty sections only (the
        // payload of a solo v7 is that of a v6 plus four zero bytes).
        if (data is not null && sections.Any(section => section is { Length: > 0 })) Section(w, WriteWakes(data));
        // Format 8: the rollback switches of the player, always present (a race without any writes a single zero byte).
        Section(w, data is null ? null : WriteCorrections(data));
        // Format 9: the mobile objects and the tire barriers the other cars acted on, always present too.
        Section(w, data is null ? null : WriteMobiles(data));
        Section(w, data is null ? null : WriteBarriers(data));
    }

    private static void Section(BinaryWriter w, byte[]? bytes)
    {
        w.Write7BitEncodedInt(bytes?.Length ?? 0);
        if (bytes is not null) w.Write(bytes);
    }

    private static byte[] WriteParticipants(HybridReplayData data)
    {
        using MemoryStream stream = new();
        using BinaryWriter w = new(stream, Encoding.UTF8, leaveOpen: true);
        w.Write7BitEncodedInt(data.Participants.Count);
        foreach (HybridParticipant p in data.Participants)
        {
            w.Write(p.ParticipantId);
            w.Write(p.VehicleId);
            w.Write(p.LiveryId);
            w.Write(p.VehicleConfigSha256);
            w.Write7BitEncodedInt(p.CarDescription.Length);
            w.Write(p.CarDescription);
        }
        w.Flush();
        return stream.ToArray();
    }

    // Columns: the values of a field are written one after the other for every sample (a field changes slowly, a sample does not), and the
    // position is written as the residual of a prediction from the velocities, in integers only.
    private static byte[] WriteStates(HybridReplayData data, int hz)
    {
        if (data.States.Length == 0) return [];
        HybridStateSample[] states = data.States;
        using MemoryStream stream = new();
        using BinaryWriter w = new(stream, Encoding.UTF8, leaveOpen: true);
        w.Write7BitEncodedInt(data.StateIntervalSteps);
        w.Write7BitEncodedInt(states.Length);
        int lastStep = 0;
        foreach (HybridStateSample s in states) { WriteVar(w, s.Step - lastStep); lastStep = s.Step; }
        foreach (HybridStateSample s in states) w.Write(s.Car);
        short[] previous = new short[256];
        for (int field = 0; field < HybridShortFields.Fields; field++)
        {
            Array.Clear(previous);
            foreach (HybridStateSample s in states)
            {
                WriteVar(w, s.Rest[field] - previous[s.Car]);
                previous[s.Car] = s.Rest[field];
            }
        }
        for (int axis = 0; axis < 3; axis++)
        {
            HybridStateSample[] last = new HybridStateSample[256];
            bool[] seen = new bool[256];
            foreach (HybridStateSample s in states)
            {
                int predicted = seen[s.Car] ? Position(in last[s.Car], axis) + Predict(in last[s.Car], in s, axis, hz) : 0;
                WriteVar(w, Position(in s, axis) - predicted);
                last[s.Car] = s;
                seen[s.Car] = true;
            }
        }
        w.Flush();
        return stream.ToArray();
    }

    private static int Position(in HybridStateSample s, int axis) => axis == 0 ? s.PositionX : axis == 1 ? s.PositionY : s.PositionZ;

    // Displacement (1/1 024 m) between two samples of a car: mean of the two velocities (1/20 m/s) times the steps elapsed, in integers.
    private static int Predict(in HybridStateSample before, in HybridStateSample now, int axis, int hz)
    {
        long velocities = before.Rest[HybridStateSample.LinearAt + axis] + now.Rest[HybridStateSample.LinearAt + axis];
        return (int)(velocities * (now.Step - before.Step) * 1024L / (2L * (long)HybridStateSample.LinearScale * hz));
    }

    // Four byte planes of the values: the bytes of the same weight side by side.
    private static void WritePlanes(BinaryWriter w, ReadOnlySpan<uint> values)
    {
        for (int plane = 0; plane < 4; plane++)
            for (int i = 0; i < values.Length; i++) w.Write((byte)(values[i] >> (8 * plane)));
    }

    private static byte[] WriteContacts(HybridReplayData data)
    {
        if (data.Contacts.Length == 0) return [];
        HybridContactEntry[] contacts = data.Contacts;
        using MemoryStream stream = new();
        using BinaryWriter w = new(stream, Encoding.UTF8, leaveOpen: true);
        w.Write7BitEncodedInt(contacts.Length);
        long last = 0;
        foreach (HybridContactEntry c in contacts) { WriteVar(w, c.Step - last); last = c.Step; }
        foreach (HybridContactEntry c in contacts) w.Write(c.State.HasContact);
        uint[] column = new uint[contacts.Length];
        for (int field = 0; field < 9; field++)
        {
            uint before = 0;
            for (int i = 0; i < contacts.Length; i++)
            {
                PendingContactState state = contacts[i].State;
                uint bits = (uint)BitConverter.SingleToInt32Bits(Component(in state, field));
                column[i] = bits ^ before;
                before = bits;
            }
            WritePlanes(w, column);
        }
        w.Flush();
        return stream.ToArray();
    }

    private static float Component(in PendingContactState state, int field) => field switch
    {
        0 => state.LinearVelocity.X, 1 => state.LinearVelocity.Y, 2 => state.LinearVelocity.Z,
        3 => state.AngularVelocity.X, 4 => state.AngularVelocity.Y, 5 => state.AngularVelocity.Z,
        6 => state.PositionShift.X, 7 => state.PositionShift.Y, _ => state.PositionShift.Z,
    };

    private static byte[] WriteEffects(HybridReplayData data)
    {
        if (data.Effects.Length == 0) return [];
        HybridEffectEntry[] effects = data.Effects;
        using MemoryStream stream = new();
        using BinaryWriter w = new(stream, Encoding.UTF8, leaveOpen: true);
        w.Write7BitEncodedInt(effects.Length);
        long last = 0;
        foreach (HybridEffectEntry e in effects)
        {
            WriteVar(w, e.Step - last);
            last = e.Step;
            w.Write7BitEncodedInt(e.RubberCells.Length);
            w.Write7BitEncodedInt(e.WaterCells.Length);
        }
        // Indices: the difference with the previous cell of the same application (the cells are sorted, so it is small and positive).
        foreach (HybridEffectEntry e in effects) WriteIndices(w, e.RubberCells);
        foreach (HybridEffectEntry e in effects) WriteIndices(w, e.WaterCells);
        // Values: exclusive-or of the bits with the last value written for the same cell (a cell touched again changes little), in planes.
        Dictionary<int, RubberCell> rubberSeen = [];
        List<uint> rubberBits = [], marblesBits = [], debrisBits = [];
        foreach (HybridEffectEntry e in effects)
            for (int i = 0; i < e.RubberCells.Length; i++)
            {
                rubberSeen.TryGetValue(e.RubberCells[i], out RubberCell before);
                RubberCell cell = e.Rubber[i];
                rubberBits.Add(Xor(cell.Rubber, before.Rubber));
                marblesBits.Add(Xor(cell.Marbles, before.Marbles));
                debrisBits.Add(Xor(cell.Debris, before.Debris));
                rubberSeen[e.RubberCells[i]] = cell;
            }
        WritePlanes(w, System.Runtime.InteropServices.CollectionsMarshal.AsSpan(rubberBits));
        WritePlanes(w, System.Runtime.InteropServices.CollectionsMarshal.AsSpan(marblesBits));
        WritePlanes(w, System.Runtime.InteropServices.CollectionsMarshal.AsSpan(debrisBits));
        Dictionary<int, WaterCell> waterSeen = [];
        List<uint> waterBits = [];
        foreach (HybridEffectEntry e in effects)
            for (int i = 0; i < e.WaterCells.Length; i++)
            {
                waterSeen.TryGetValue(e.WaterCells[i], out WaterCell before);
                waterBits.Add(Xor(e.Water[i].DepthMeters, before.DepthMeters));
                waterSeen[e.WaterCells[i]] = e.Water[i];
            }
        WritePlanes(w, System.Runtime.InteropServices.CollectionsMarshal.AsSpan(waterBits));
        w.Flush();
        return stream.ToArray();
    }

    private static void WriteIndices(BinaryWriter w, int[] cells)
    {
        int index = 0;
        foreach (int cell in cells) { WriteVar(w, cell - index); index = cell; }
    }

    private static uint Xor(float now, float before) => (uint)BitConverter.SingleToInt32Bits(now) ^ (uint)BitConverter.SingleToInt32Bits(before);

    // ---- Reading ----

    public static HybridReplayData? Read(ReadOnlySpan<byte> participantsBytes, ReadOnlySpan<byte> statesBytes, ReadOnlySpan<byte> contactsBytes, ReadOnlySpan<byte> effectsBytes,
        ReadOnlySpan<byte> wakesBytes, ReadOnlySpan<byte> correctionsBytes, ReadOnlySpan<byte> mobilesBytes, ReadOnlySpan<byte> barriersBytes, int hz)
    {
        if (participantsBytes.IsEmpty && statesBytes.IsEmpty && contactsBytes.IsEmpty && effectsBytes.IsEmpty && wakesBytes.IsEmpty && correctionsBytes.IsEmpty
            && mobilesBytes.IsEmpty && barriersBytes.IsEmpty) return null;
        List<HybridParticipant> participants = ReadParticipants(participantsBytes);
        int interval = 1;
        HybridStateSample[] states = ReadStates(statesBytes, ref interval, hz);
        return new HybridReplayData(interval, participants, states, ReadContacts(contactsBytes), ReadEffects(effectsBytes), ReadWakes(wakesBytes), ReadCorrections(correctionsBytes),
            ReadMobiles(mobilesBytes), ReadBarriers(barriersBytes));
    }

    private static List<HybridParticipant> ReadParticipants(ReadOnlySpan<byte> bytes)
    {
        List<HybridParticipant> list = [];
        if (bytes.IsEmpty) return list;
        Reader r = new(bytes);
        int count = r.Var7();
        if (count is < 0 or > MaxParticipants) throw Inconsistent($"{count} participants");
        for (int i = 0; i < count; i++)
        {
            byte id = r.Byte();
            string vehicle = r.String(), livery = r.String(), sha = r.String();
            int length = r.Var7();
            if (length < 0 || length > 4096) throw Inconsistent("description de voiture hors bornes");
            list.Add(new HybridParticipant(id, vehicle, livery, sha, r.Take(length).ToArray()));
        }
        if (!r.AtEnd) throw Inconsistent("octets en trop dans les participants");
        return list;
    }

    private static HybridStateSample[] ReadStates(ReadOnlySpan<byte> bytes, ref int interval, int hz)
    {
        if (bytes.IsEmpty) return [];
        Reader r = new(bytes);
        interval = r.Var7();
        int count = r.Var7();
        if (interval < 1 || count is < 0 or > MaxCountPerSection || count > bytes.Length) throw Inconsistent("section des états hors bornes");
        HybridStateSample[] states = new HybridStateSample[count];
        int lastStep = 0;
        for (int n = 0; n < count; n++)
        {
            lastStep = checked(lastStep + r.Zig());
            states[n].Step = lastStep;
        }
        for (int n = 0; n < count; n++) states[n].Car = r.Byte();
        short[] previous = new short[256];
        for (int field = 0; field < HybridShortFields.Fields; field++)
        {
            Array.Clear(previous);
            for (int n = 0; n < count; n++)
            {
                short value = checked((short)(previous[states[n].Car] + r.Zig()));
                states[n].Rest[field] = value;
                previous[states[n].Car] = value;
            }
        }
        for (int axis = 0; axis < 3; axis++)
        {
            HybridStateSample[] last = new HybridStateSample[256];
            bool[] seen = new bool[256];
            for (int n = 0; n < count; n++)
            {
                byte car = states[n].Car;
                int predicted = seen[car] ? Position(in last[car], axis) + Predict(in last[car], in states[n], axis, hz) : 0;
                int value = checked(predicted + r.Zig());
                if (axis == 0) states[n].PositionX = value; else if (axis == 1) states[n].PositionY = value; else states[n].PositionZ = value;
                last[car] = states[n];
                seen[car] = true;
            }
        }
        if (!r.AtEnd) throw Inconsistent("octets en trop dans les états");
        return states;
    }

    private static uint[] ReadPlanes(ref Reader r, int count)
    {
        uint[] values = new uint[count];
        for (int plane = 0; plane < 4; plane++)
        {
            ReadOnlySpan<byte> bytes = r.Take(count);
            for (int i = 0; i < count; i++) values[i] |= (uint)bytes[i] << (8 * plane);
        }
        return values;
    }

    private static HybridContactEntry[] ReadContacts(ReadOnlySpan<byte> bytes)
    {
        if (bytes.IsEmpty) return [];
        Reader r = new(bytes);
        int count = r.Var7();
        if (count is < 0 or > MaxCountPerSection || count > bytes.Length) throw Inconsistent("section des contacts hors bornes");
        long[] steps = new long[count];
        long step = 0;
        for (int i = 0; i < count; i++) { step += r.Zig(); steps[i] = step; }
        ReadOnlySpan<byte> flags = r.Take(count);
        float[][] columns = new float[9][];
        for (int field = 0; field < 9; field++)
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
        if (!r.AtEnd) throw Inconsistent("octets en trop dans les contacts");
        HybridContactEntry[] contacts = new HybridContactEntry[count];
        for (int i = 0; i < count; i++)
        {
            if (flags[i] > 1) throw Inconsistent("indicateur de contact invalide");
            contacts[i] = new HybridContactEntry(steps[i], new PendingContactState(
                new Vector3(columns[0][i], columns[1][i], columns[2][i]), new Vector3(columns[3][i], columns[4][i], columns[5][i]),
                new Vector3(columns[6][i], columns[7][i], columns[8][i]), flags[i] == 1));
        }
        return contacts;
    }

    private static HybridEffectEntry[] ReadEffects(ReadOnlySpan<byte> bytes)
    {
        if (bytes.IsEmpty) return [];
        Reader r = new(bytes);
        int count = r.Var7();
        if (count is < 0 or > MaxCountPerSection || count > bytes.Length) throw Inconsistent("section des effets hors bornes");
        long[] steps = new long[count];
        int[] rubberCounts = new int[count], waterCounts = new int[count];
        long step = 0, rubberTotal = 0, waterTotal = 0;
        for (int i = 0; i < count; i++)
        {
            step += r.Zig();
            steps[i] = step;
            rubberCounts[i] = r.Var7();
            waterCounts[i] = r.Var7();
            rubberTotal += rubberCounts[i];
            waterTotal += waterCounts[i];
            if (rubberTotal > bytes.Length || waterTotal > bytes.Length) throw Inconsistent("nombre de cellules hors bornes");
        }
        int[] rubberIndices = ReadIndices(ref r, rubberCounts, (int)rubberTotal);
        int[] waterIndices = ReadIndices(ref r, waterCounts, (int)waterTotal);
        uint[] rubberPlanes = ReadPlanes(ref r, (int)rubberTotal), marblesPlanes = ReadPlanes(ref r, (int)rubberTotal), debrisPlanes = ReadPlanes(ref r, (int)rubberTotal);
        uint[] waterPlanes = ReadPlanes(ref r, (int)waterTotal);
        if (!r.AtEnd) throw Inconsistent("octets en trop dans les effets");
        HybridEffectEntry[] effects = new HybridEffectEntry[count];
        Dictionary<int, RubberCell> rubberSeen = [];
        Dictionary<int, WaterCell> waterSeen = [];
        int rubberAt = 0, waterAt = 0;
        for (int i = 0; i < count; i++)
        {
            RubberCell[] rubber = new RubberCell[rubberCounts[i]];
            int[] rubberCells = rubberIndices.AsSpan(rubberAt, rubberCounts[i]).ToArray();
            for (int k = 0; k < rubber.Length; k++, rubberAt++)
            {
                rubberSeen.TryGetValue(rubberIndices[rubberAt], out RubberCell before);
                rubber[k] = new RubberCell(Float(rubberPlanes[rubberAt] ^ Bits(before.Rubber)), Float(marblesPlanes[rubberAt] ^ Bits(before.Marbles)),
                    Float(debrisPlanes[rubberAt] ^ Bits(before.Debris)));
                rubberSeen[rubberIndices[rubberAt]] = rubber[k];
            }
            WaterCell[] water = new WaterCell[waterCounts[i]];
            int[] waterCells = waterIndices.AsSpan(waterAt, waterCounts[i]).ToArray();
            for (int k = 0; k < water.Length; k++, waterAt++)
            {
                waterSeen.TryGetValue(waterIndices[waterAt], out WaterCell before);
                water[k] = new WaterCell(Float(waterPlanes[waterAt] ^ Bits(before.DepthMeters)));
                waterSeen[waterIndices[waterAt]] = water[k];
            }
            effects[i] = new HybridEffectEntry(steps[i], rubberCells, rubber, waterCells, water);
        }
        return effects;
    }

    private static int[] ReadIndices(ref Reader r, int[] counts, int total)
    {
        int[] indices = new int[total];
        int at = 0;
        foreach (int count in counts)
        {
            int index = 0;
            for (int k = 0; k < count; k++, at++)
            {
                index = checked(index + r.Zig());
                indices[at] = index;
            }
        }
        return indices;
    }

    // ---- Helpers ----

    private static uint Bits(float value) => (uint)BitConverter.SingleToInt32Bits(value);
    private static float Float(uint bits) => BitConverter.Int32BitsToSingle(unchecked((int)bits));

    private static void WriteVar(BinaryWriter w, long value)
    {
        ulong zigzag = (ulong)((value << 1) ^ (value >> 63));
        while (zigzag >= 0x80)
        {
            w.Write((byte)(zigzag | 0x80));
            zigzag >>= 7;
        }
        w.Write((byte)zigzag);
    }

    private static void WriteVector(BinaryWriter w, Vector3 v) { w.Write(v.X); w.Write(v.Y); w.Write(v.Z); }

    private static InvalidDataException Inconsistent(string what) => new($"Replay incohérent : {what}.");

    private ref struct Reader(ReadOnlySpan<byte> data)
    {
        private readonly ReadOnlySpan<byte> _data = data;
        private int _position;

        public readonly int Remaining => _data.Length - _position;
        public readonly bool AtEnd => _position == _data.Length;

        public ReadOnlySpan<byte> Take(int count)
        {
            if (count < 0 || count > Remaining) throw new InvalidDataException("Le fichier de replay est tronqué : une section hybride est incomplète.");
            ReadOnlySpan<byte> bytes = _data.Slice(_position, count);
            _position += count;
            return bytes;
        }

        public byte Byte() => Take(1)[0];

        public float Single() => BinaryPrimitives.ReadSingleLittleEndian(Take(4));

        public Vector3 Vector() => new(Single(), Single(), Single());

        public int Var7() => (int)Var64Unsigned(31) is var value && value >= 0 ? value : throw Inconsistent("entier négatif");

        public long Var64() => (long)Var64Unsigned(63);

        public int Zig() => checked((int)ZigLong());

        private long ZigLong()
        {
            ulong raw = Var64Unsigned(63);
            return (long)(raw >> 1) ^ -(long)(raw & 1);
        }

        private ulong Var64Unsigned(int bits)
        {
            ulong value = 0;
            for (int shift = 0; shift < 70; shift += 7)
            {
                byte b = Byte();
                value |= (ulong)(b & 0x7F) << shift;
                if ((b & 0x80) == 0) return value;
            }
            throw Inconsistent("entier mal formé");
        }

        public string String()
        {
            int length = Var7();
            if (length > 4096) throw Inconsistent("chaîne trop longue");
            try { return StrictUtf8.GetString(Take(length)); }
            catch (ArgumentException) { throw Inconsistent("chaîne UTF-8 invalide"); }
        }
    }
}
