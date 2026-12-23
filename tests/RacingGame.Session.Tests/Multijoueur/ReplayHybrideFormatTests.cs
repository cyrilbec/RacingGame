using System.Buffers.Binary;
using System.IO.Compression;
using System.Numerics;
using System.Security.Cryptography;
using RacingGame.Physics.Contracts;
using RacingGame.Physics.Track;
using RacingGame.Session.Replay;
using Xunit;

namespace RacingGame.Session.Tests;

/// <summary>Plan 136, prompt 07 : aller-retour du format 9 (sections hybrides, objets mobiles et barrières de pneus), quantification et lecture des en-têtes v6 et v8.</summary>
public sealed class ReplayHybrideFormatTests
{
    private static ReplayHeader Header() => new()
    {
        VehicleId = "porsche", StageId = "sebring", PhysicsHz = 1000, Origin = ReplayOrigin.Player, LiveryId = "l1",
        VehicleConfigSha256 = new string('a', 64), StageConfigSha256 = new string('b', 64),
    };

    private static OpponentState State(int k)
    {
        DamageZoneValues crush = default;
        crush[k % DamageZoneValues.Length] = .003f * k;
        return new OpponentState(new Vector3(100 + .37f * k, -20 + .11f * k, .02f), Quaternion.Normalize(new Quaternion(.01f * k, .2f, -.1f, .9f)),
            new Vector3(40 - .2f * k, 1.5f, -.03f), new Vector4(200 + k, 201, 199, 198), new Vector4(.03f, .03f, 0, 0), new Vector4(.012f, .011f, .02f, .02f))
        {
            WaterSprayKgPerS = new Vector4(k * .01f, 0, 0, 0), WaterDepthMeters = new Vector4(.002f * k, 0, 0, 0), OffRoadShare01 = k % 3 * .5f,
            WetTarmac = k % 2 == 0, BrakeLightOn = k % 5 == 0, CrushMeters = crush, BrokenWheelMask = (byte)(k % 4 == 0 ? 1 : 0),
            SplitterDetached = k % 7 == 0, WingDetached = false,
        };
    }

    private static ReplayFile Build(bool hybrid, bool obstacles = true)
    {
        DriverInputs[] commands = new DriverInputs[300];
        for (int i = 0; i < commands.Length; i++) commands[i] = new DriverInputs { Throttle = i % 50 / 50f };
        ReplayFile file = new(Header(), new VehicleSpawn(new Vector3(1, 2, 3), Quaternion.Identity), commands);
        if (!hybrid) return file;
        List<HybridStateSample> states = [];
        for (int step = 0; step <= 170; step += 17)
            for (byte car = 0; car < 3; car++)
                states.Add(HybridStateSample.Quantize(step, car, State(step / 17 * 3 + car), new Vector3(.01f * car, -.02f, .5f)));
        byte[] description = HybridParticipant.ToBytes(new CarDescription([new CarCollisionSphere(Vector3.UnitX, .8f, .5f, .2f)], default, 2f, new Vector3(.1f, 0, 0)));
        file.Hybrid = new HybridReplayData(17,
            [new HybridParticipant(0, "porsche", "l1", new string('a', 64), description), new HybridParticipant(1, "mazda", "", "", description)],
            [.. states],
            [new HybridContactEntry(51, new PendingContactState(new Vector3(.1f, -.2f, 0), new Vector3(0, 0, .3f), new Vector3(0, .01f, 0), true)),
             new HybridContactEntry(52, default)],
            [new HybridEffectEntry(250, [3, 4, 9], [new RubberCell(.1f, .02f, 0), new RubberCell(.2f, 0, 0), new RubberCell(.3f, 0, .5f)], [7], [new WaterCell(.004f)]),
             new HybridEffectEntry(500, [3], [new RubberCell(.15f, .02f, 0)], [], [])],
            mobiles: obstacles ? [new HybridMobileEntry(60, 2, new Vector3(1.5f, -.25f, 0), new Vector3(0, .5f, -3f), 12.5f), new HybridMobileEntry(61, 2, new Vector3(1.4f, -.2f, 0), default, 3f),
                                  new HybridMobileEntry(61, 7, default, new Vector3(0, 0, 1f), 0f)] : null,
            barriers: obstacles ? [new HybridBarrierEntry(80, 1, .31f, .4f, false, default, default),
                                   new HybridBarrierEntry(81, 0, .35f, 0f, true, new Vector3(10.5f, -1f, .6f), new Vector3(-2400f, 0, 15f))] : null);
        return file;
    }

    private static ReplayFile RoundTrip(ReplayFile file)
    {
        using MemoryStream stream = new();
        file.Write(stream);
        stream.Position = 0;
        return ReplayFile.Read(stream);
    }

    [Fact]
    public void Aller_retour_v9_identique()
    {
        ReplayFile file = Build(hybrid: true);
        ReplayFile read = RoundTrip(file);
        Assert.Equal(9, read.Header.FormatVersion);
        Assert.Equal(file.Commands.Count, read.Commands.Count);
        HybridReplayData a = file.Hybrid!, b = read.Hybrid!;
        Assert.Equal(a.StateIntervalSteps, b.StateIntervalSteps);
        Assert.Equal(a.Participants.Count, b.Participants.Count);
        for (int i = 0; i < a.Participants.Count; i++)
        {
            Assert.Equal(a.Participants[i].VehicleId, b.Participants[i].VehicleId);
            Assert.Equal(a.Participants[i].CarDescription, b.Participants[i].CarDescription);
        }
        Assert.Equal(a.States.Length, b.States.Length);
        for (int i = 0; i < a.States.Length; i++)
        {
            Assert.Equal(a.States[i].Step, b.States[i].Step);
            Assert.Equal(a.States[i].Car, b.States[i].Car);
            Assert.Equal(a.States[i].PositionX, b.States[i].PositionX);
            Assert.Equal(a.States[i].PositionZ, b.States[i].PositionZ);
            for (int k = 0; k < HybridShortFields.Fields; k++) Assert.Equal(a.States[i].Rest[k], b.States[i].Rest[k]);
        }
        Assert.Equal(a.Contacts, b.Contacts);
        Assert.Equal(a.Effects.Length, b.Effects.Length);
        for (int i = 0; i < a.Effects.Length; i++)
        {
            Assert.Equal(a.Effects[i].Step, b.Effects[i].Step);
            Assert.Equal(a.Effects[i].RubberCells, b.Effects[i].RubberCells);
            Assert.Equal(a.Effects[i].Rubber, b.Effects[i].Rubber);
            Assert.Equal(a.Effects[i].WaterCells, b.Effects[i].WaterCells);
            Assert.Equal(a.Effects[i].Water, b.Effects[i].Water);
        }
        Assert.Equal(3, b.Mobiles.Length);
        Assert.Equal(a.Mobiles, b.Mobiles);
        Assert.Equal(2, b.Barriers.Length);
        Assert.Equal(a.Barriers, b.Barriers);
        CarDescription description = HybridParticipant.FromBytes(b.Participants[0].CarDescription);
        Assert.Equal(1, description.SphereCount);
    }

    [Fact]
    public void Sections_d_obstacles_corrompues_refusees()
    {
        HybridReplayData data = Build(hybrid: true).Hybrid!;
        // Impulsion négative d'objet mobile et pas à rebours : refusés à la lecture.
        HybridReplayData negative = new(data.StateIntervalSteps, data.Participants, data.States, data.Contacts, data.Effects,
            mobiles: [new HybridMobileEntry(5, 0, default, default, -1f)]);
        ReplayFile file = Build(hybrid: true);
        file.Hybrid = negative;
        Assert.Throws<InvalidDataException>(() => RoundTrip(file));
        file.Hybrid = new HybridReplayData(data.StateIntervalSteps, data.Participants, data.States, data.Contacts, data.Effects,
            barriers: [new HybridBarrierEntry(9, 0, .1f, 0, false, default, default), new HybridBarrierEntry(8, 0, .1f, 0, false, default, default)]);
        Assert.Throws<InvalidDataException>(() => RoundTrip(file));
    }

    [Fact]
    public void Version_8_toujours_lue_sans_obstacles()
    {
        // Une charge utile v8 est la charge v9 sans les deux longueurs des sections d'obstacles (deux octets nuls en fin de fichier).
        ReplayFile read = ReadAs(Build(hybrid: true, obstacles: false), 8, 2);
        Assert.Equal(8, read.Header.FormatVersion);
        Assert.NotNull(read.Hybrid);
        Assert.Equal(2, read.Hybrid!.Contacts.Length);
        Assert.Equal(2, read.Hybrid.Effects.Length);
        Assert.Empty(read.Hybrid.Mobiles);
        Assert.Empty(read.Hybrid.Barriers);
        Assert.Equal(300, read.StepCount);
    }

    [Fact]
    public void Course_solo_sans_section_hybride()
    {
        ReplayFile read = RoundTrip(Build(hybrid: false));
        Assert.Null(read.Hybrid);
        Assert.Equal(9, read.Header.FormatVersion);
    }

    [Fact]
    public void Quantification_dans_les_pas_annonces()
    {
        OpponentState state = State(5);
        Vector3 angular = new(.123456f, -1.7777f, 3.14159f);
        HybridStateSample sample = HybridStateSample.Quantize(17, 4, in state, angular);
        OpponentState back = sample.Dequantize(out Vector3 backAngular);
        Assert.True((back.PositionMeters - state.PositionMeters).Length() <= .5f / HybridStateSample.PositionScale * 1.8f);
        Assert.True((back.LinearVelocityMps - state.LinearVelocityMps).Length() <= .5f / HybridStateSample.LinearScale * 1.8f);
        Assert.True((backAngular - angular).Length() <= .5f / HybridStateSample.AngularScale * 1.8f);
        Assert.True(MathF.Abs(Quaternion.Dot(back.Orientation, state.Orientation)) > .99999f);
        Assert.True(MathF.Abs(back.WheelSpeedsRadPerSec.X - state.WheelSpeedsRadPerSec.X) <= .5f / HybridStateSample.WheelSpeedScale);
        Assert.True(MathF.Abs(back.WheelSteerRad.X - state.WheelSteerRad.X) <= .5f / HybridStateSample.SteerScale);
        Assert.True(MathF.Abs(back.SuspensionMeters.Z - state.SuspensionMeters.Z) <= .5f / HybridStateSample.SuspensionScale);
        Assert.True(MathF.Abs(back.WaterSprayKgPerS.X - state.WaterSprayKgPerS.X) <= .5f / HybridStateSample.SprayScale);
        Assert.Equal(state.WetTarmac, back.WetTarmac);
        Assert.Equal(state.BrakeLightOn, back.BrakeLightOn);
        Assert.Equal(state.SplitterDetached, back.SplitterDetached);
        Assert.Equal(state.BrokenWheelMask, back.BrokenWheelMask);
        for (int z = 0; z < DamageZoneValues.Length; z++) Assert.True(MathF.Abs(back.CrushMeters[z] - state.CrushMeters[z]) <= .5f / HybridStateSample.CrushScale);
    }

    [Fact]
    public void Filtre_garde_les_ecritures_que_le_joueur_lit()
    {
        RoadGridLayout layout = new(1000f, 5f, 1f, 1f); // 1 000 rangées de 1 m, 11 cellules latérales
        int laterals = layout.LateralCells;
        int Cell(int row) => row * laterals + 3;
        // Le joueur passe de la station 100 à la station 200 pendant les pas 0 à 1 000, puis repasse en 130 au pas 5 000 (tour suivant).
        List<HybridStateSample> states = [];
        for (int step = 0; step <= 1000; step += 17) { HybridStateSample s = default; s.Step = step; s.Car = 0; s.Station = 100 + step / 10f; states.Add(s); }
        HybridStateSample back = default; back.Step = 5000; back.Car = 0; back.Station = 130f; states.Add(back);
        RubberCell cell = new(.1f, 0, 0);
        HybridEffectEntry[] effects =
        [
            new(250, [Cell(600), Cell(130), Cell(150)], [cell, cell, cell], [], []),   // 600 : loin du joueur ; 130 : il y passe aux pas 300 ; 150 : aux pas 500
            new(400, [Cell(130)], [cell], [], []),                                     // nouvelle écriture de 130 avant la fin du passage : les deux comptent
            new(2000, [Cell(130), Cell(600)], [cell, cell], [], []),                   // 130 : écrasée à 3 000 avant le passage du pas 5 000 : inutile
            new(3000, [Cell(130)], [cell], [], []),                                    // dernière écriture avant le passage du pas 5 000 : gardée
        ];
        HybridEffectEntry[] kept = HybridEffectFilter.Apply(effects, [.. states], 17, new HybridTrackFootprint(layout, null, 10f));
        Assert.Equal([Cell(130), Cell(150)], kept[0].RubberCells);
        Assert.Equal([Cell(130)], kept[1].RubberCells);
        Assert.Empty(kept[2].RubberCells);
        Assert.Equal([Cell(130)], kept[3].RubberCells);
    }

    [Fact]
    public void En_tete_v6_toujours_lu()
    {
        // Une charge utile v6 est la charge v9 sans les sept longueurs de sections (sept octets nuls : quatre hybrides, les corrections, les objets mobiles et les barrières).
        ReplayFile read = ReadAs(Build(hybrid: false), 6, 7);
        Assert.Equal(6, read.Header.FormatVersion);
        Assert.Null(read.Hybrid);
        Assert.Equal(300, read.StepCount);
        Assert.Equal("l1", read.Header.LiveryId);
    }

    // Le fichier écrit, privé des <paramref name="dropped"/> derniers octets de sa charge utile, sous l'en-tête d'une version plus ancienne.
    private static ReplayFile ReadAs(ReplayFile file, int version, int dropped)
    {
        using MemoryStream written = new();
        file.Write(written);
        byte[] container = written.ToArray();
        int payloadLength = (int)BinaryPrimitives.ReadUInt32LittleEndian(container.AsSpan(8));
        byte[] payload = new byte[payloadLength];
        using (BrotliStream brotli = new(new MemoryStream(container, 48, container.Length - 48), CompressionMode.Decompress))
            brotli.ReadExactly(payload);
        byte[] older = payload[..^dropped];
        using MemoryStream packed = new();
        using (BrotliStream brotli = new(packed, CompressionLevel.Optimal, leaveOpen: true)) brotli.Write(older);
        byte[] compressed = packed.ToArray();
        byte[] head = container[..48];
        BinaryPrimitives.WriteUInt16LittleEndian(head.AsSpan(4), (ushort)version);
        BinaryPrimitives.WriteUInt32LittleEndian(head.AsSpan(8), (uint)older.Length);
        BinaryPrimitives.WriteUInt32LittleEndian(head.AsSpan(12), (uint)compressed.Length);
        SHA256.HashData(older).CopyTo(head.AsSpan(16));
        return ReplayFile.Read(new MemoryStream([.. head, .. compressed]));
    }

    [Fact]
    public void Compatibilite_avertit_sur_empreinte_de_participant()
    {
        ReplayFile file = Build(hybrid: true);
        ReplayEnvironment environment = ReplayEnvironment.Current("porsche", "sebring", new string('a', 64), new string('b', 64), 1000)
            with { ParticipantVehicleSha256 = new Dictionary<string, string> { ["mazda"] = new string('c', 64) } };
        ReplayVerdict verdict = ReplayCompatibility.Check(file.Header, environment, file.Hybrid);
        Assert.Equal(ReplayVerdictKind.Avertissement, verdict.Kind);
        Assert.True(verdict.CanReplay);
    }
}
