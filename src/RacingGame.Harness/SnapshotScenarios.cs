using RacingGame.Physics;
using System.Numerics;
using System.Reflection;
using System.Runtime.InteropServices;
using System.Security.Cryptography;
using RacingGame.Physics.Configuration;
using RacingGame.Physics.Contracts;
using RacingGame.Physics.Threading;
using RacingGame.Physics.Track;
using RacingGame.Physics.Weather;
using RacingGame.Session;

namespace RacingGame.Harness;

/// <summary>
/// Compare deux graphes d'objets champ par champ, par réflexion : tous les champs d'instance (publics et non publics), tableaux élément par
/// élément, flottants par leurs bits. Rend les chemins des champs différents. Les références identiques sont ignorées (configuration partagée).
/// </summary>
internal static class DeepStateComparer
{
    private const BindingFlags InstanceFields = BindingFlags.Instance | BindingFlags.NonPublic | BindingFlags.Public | BindingFlags.DeclaredOnly;

    private sealed class PairComparer : IEqualityComparer<(object, object)>
    {
        public bool Equals((object, object) x, (object, object) y) => ReferenceEquals(x.Item1, y.Item1) && ReferenceEquals(x.Item2, y.Item2);
        public int GetHashCode((object, object) pair) =>
            System.Runtime.CompilerServices.RuntimeHelpers.GetHashCode(pair.Item1) * 31 + System.Runtime.CompilerServices.RuntimeHelpers.GetHashCode(pair.Item2);
    }

    /// <param name="exclusions">Noms <c>Type.champ</c> ignorés ; la liste est tenue par le scénario et recopie les exclusions justifiées du code.</param>
    public static List<string> Compare(object? left, object? right, IReadOnlyCollection<string>? exclusions = null, int maxDifferences = 200)
    {
        List<string> differences = [];
        HashSet<(object, object)> visited = new(new PairComparer());
        Walk(left, right, left?.GetType().Name ?? "(null)", exclusions ?? [], visited, differences, maxDifferences);
        return differences;
    }

    private static void Walk(object? left, object? right, string path, IReadOnlyCollection<string> exclusions,
        HashSet<(object, object)> visited, List<string> differences, int max)
    {
        if (differences.Count >= max || ReferenceEquals(left, right)) return;
        if (left is null || right is null) { differences.Add($"{path} : {(left is null ? "null" : "valeur")} contre {(right is null ? "null" : "valeur")}"); return; }
        Type type = left.GetType();
        if (type != right.GetType()) { differences.Add($"{path} : types {type.Name} et {right.GetType().Name}"); return; }

        if (type.IsPrimitive || type.IsEnum || type == typeof(string) || type == typeof(decimal) || type == typeof(Type) || type.Name == "RuntimeType")
        {
            if (!SameBits(left, right)) differences.Add($"{path} : {left} contre {right}");
            return;
        }
        if (left is Delegate leftDelegate) { if (leftDelegate.Method != ((Delegate)right).Method) differences.Add($"{path} : délégués différents"); return; }
        if (type.Namespace is { } ns && (ns.StartsWith("System.Threading", StringComparison.Ordinal) || ns.StartsWith("System.Reflection", StringComparison.Ordinal))) return;

        if (type.IsArray)
        {
            WalkArray((Array)left, (Array)right, path, exclusions, visited, differences, max);
            return;
        }
        if (!type.IsValueType && !visited.Add((left, right))) return;

        for (Type? t = type; t is not null && t != typeof(object); t = t.BaseType)
            foreach (FieldInfo field in t.GetFields(InstanceFields))
            {
                if (field.FieldType.IsPointer || field.FieldType.IsByRef || field.FieldType.IsByRefLike) continue;
                if (exclusions.Contains($"{t.Name}.{field.Name}")) continue;
                Walk(field.GetValue(left), field.GetValue(right), $"{path}.{field.Name}", exclusions, visited, differences, max);
            }
    }

    private static void WalkArray(Array left, Array right, string path, IReadOnlyCollection<string> exclusions,
        HashSet<(object, object)> visited, List<string> differences, int max)
    {
        if (left.Length != right.Length || left.Rank != right.Rank) { differences.Add($"{path} : longueurs {left.Length} et {right.Length}"); return; }
        if (!visited.Add((left, right))) return;
        switch (left)
        {
            case float[] a: ReportRange(MemoryMarshal.Cast<float, int>(a), MemoryMarshal.Cast<float, int>((float[])right), path, differences, max); return;
            case int[] a: ReportRange(a, (int[])right, path, differences, max); return;
            case byte[] a: ReportRange<byte>(a, (byte[])right, path, differences, max); return;
            case double[] a: ReportRange(MemoryMarshal.Cast<double, long>(a), MemoryMarshal.Cast<double, long>((double[])right), path, differences, max); return;
        }
        int index = 0;
        System.Collections.IEnumerator l = left.GetEnumerator(), r = right.GetEnumerator();
        while (l.MoveNext() && r.MoveNext() && differences.Count < max)
            Walk(l.Current, r.Current, $"{path}[{index++}]", exclusions, visited, differences, max);
    }

    private static void ReportRange<T>(ReadOnlySpan<T> left, ReadOnlySpan<T> right, string path, List<string> differences, int max) where T : IEquatable<T>
    {
        int reported = 0;
        for (int i = 0; i < left.Length && differences.Count < max && reported < 3; i++)
            if (!left[i].Equals(right[i])) { differences.Add($"{path}[{i}]"); reported++; }
    }

    private static bool SameBits(object left, object right) => left switch
    {
        float a => BitConverter.SingleToInt32Bits(a) == BitConverter.SingleToInt32Bits((float)right),
        double a => BitConverter.DoubleToInt64Bits(a) == BitConverter.DoubleToInt64Bits((double)right),
        _ => left.Equals(right)
    };
}

/// <summary>Instantané d'état restaurable au bit près.</summary>
public static class SnapshotScenarios
{
    private const int Hz = 1000;
    private const float Dt = 1f / Hz;
    private const int SaveStep = 2000, TailSteps = 1000;

    // Exclusions nommées (Type.champ), recopiées du code avec leur justification. Empreinte de la dernière étape :
    // réécrite à chaque pas, effacée par ResetVehicle, et non sauvée (VehicleSimulator.Contract.cs : « not part of the snapshot »). Une instance
    // chargée qui n'a pas encore avancé la porte donc vide alors que l'instance sauvée l'a remplie. Les autres champs de l'état sont comparés.
    private static readonly string[] Exclusions =
    [
        "VehicleSimulator._footprintPoint",
        "VehicleSimulator._footprintRoad",
        "VehicleSimulator._footprintLoaded",
        // Surfaces évaluées pour DiscreteBrushModel : tampon réécrit à chaque pas de roue en contact, non sauvé.
        "VehicleSimulator._tangentSurfaces",
        // Contacts de caisse en attente du son (VehicleSimulator.ContactSamples.cs) : jamais lus par le solveur, oubliés au chargement.
        "VehicleSimulator._bodyContacts",
        "VehicleSimulator._bodyContactCount",
        // Tampons de travail de DiscreteBrushModel : _weight, _load, _tau, _d0X/_d0Y, _g0, _oldX/_oldY, _sliding sont intégralement réécrits
        // (indices 0..n-1) avant toute lecture à chaque Step ; les états réels (brosse, carcasse, masque) sont dans PhysicsModelState, sauvé.
        // Raideur radiale par roue : recalculée depuis la pression (état sauvé) par UpdateRadialRates au début de chaque Advance et au LoadState.
        "VehicleSimulator._radialRate",
        // Ceinture du pneu : matrices de transition exactes du dernier pas (cache recalculé quand le pas change, donc propre à l'instance qui a avancé)
        // et tampons du pas de chaque roue (effort de contact, dérivée de brosse), réécrits à chaque pas avant lecture ; les états réels sont dans TireBeltState, sauvé.
        "TireBeltModel._dt",
        "TireBeltModel._modes",
        "TireBeltModel._contactLongitudinal",
        "TireBeltModel._rotationTangent",
        // Vitesse de compression de chaque roue au début du pas : tampon réécrit à chaque Advance (après SampleWheel, avant toute lecture
        // par l'effort du troisième ressort) ; aucune lecture ne précède l'écriture, donc rien à sauver.
        "VehicleSimulator._wheelCompressionSpeeds",
        // Moment de roulis des efforts de chaque essieu (torsion du châssis) : remis à zéro au début de chaque pas, écrit par les roues, lu une fois en
        // fin de pas ; aucune lecture ne précède l'écriture. L'état de la torsion (angle, vitesse) est dans PhysicsModelState.SoftnessState, sauvé.
        "VehicleSimulator._axleRollMoment",
        "DiscreteBrushModel._weight",
        "DiscreteBrushModel._load",
        "DiscreteBrushModel._tau",
        "DiscreteBrushModel._d0X",
        "DiscreteBrushModel._d0Y",
        "DiscreteBrushModel._g0",
        "DiscreteBrushModel._oldX",
        "DiscreteBrushModel._oldY",
        "DiscreteBrushModel._sliding",
        // Empreinte en largeur (DiscreteBrushModel.Bands.cs) : tampons par bande et par élément actif, intégralement réécrits (rangs 0 à count - 1)
        // avant toute lecture à chaque StepBands ; l'état réel (déflexions, masques par bande) est dans PhysicsModelState, sauvé. Idem la température
        // de contact des trois bandes thermiques, relue de l'état thermique (sauvé) avant chaque pas.
        "VehicleSimulator._laneContactTemperatures",
        "DiscreteBrushModel._bandY",
        "DiscreteBrushModel._bandHalf",
        "DiscreteBrushModel._bandShare",
        "DiscreteBrushModel._bandSens",
        "DiscreteBrushModel._bandPower",
        "DiscreteBrushModel._aKx",
        "DiscreteBrushModel._aKy",
        "DiscreteBrushModel._aKxm",
        "DiscreteBrushModel._aKym",
        "DiscreteBrushModel._aTau",
        "DiscreteBrushModel._aCx",
        "DiscreteBrushModel._aCy",
        "DiscreteBrushModel._aLimit",
        "DiscreteBrushModel._aLimitSq",
        "DiscreteBrushModel._aRatio",
        "DiscreteBrushModel._aInvRatio",
        "DiscreteBrushModel._aLoad",
        "DiscreteBrushModel._aMx",
        "DiscreteBrushModel._aMy",
        "DiscreteBrushModel._aPvx",
        "DiscreteBrushModel._aPvy",
        "DiscreteBrushModel._aBand",
        "DiscreteBrushModel._aIndex",
        "DiscreteBrushModel._aSliding",
        // Hauteur de sol par bande (VehicleSimulator.RibGround.cs) : tampons de roue réécrits à chaque SampleWheel (Count remis à zéro puis rempli) avant toute lecture
        // du même pas, sans état d'un pas à l'autre ; idem l'adhérence par surface et par bande de la brosse, réécrite à chaque StepBands avant lecture.
        "VehicleSimulator._ribGround",
        "DiscreteBrushModel._surfaceMuX",
        "DiscreteBrushModel._surfaceMuY",
        "DiscreteBrushModel._surfaceKineticY",
        "DiscreteBrushModel._surfaceKineticX",
        "DiscreteBrushModel._surfaceVelocity",
        "DiscreteBrushModel._bandMuX",
        "DiscreteBrushModel._bandMuY",
        "DiscreteBrushModel._bandKineticY",
        "DiscreteBrushModel._bandKineticX",
        "DiscreteBrushModel._bandVelocity",
    ];

    private static void Require(bool condition, string message)
    {
        if (!condition) throw new InvalidOperationException(message);
    }

    private static void RequireNoDifference(List<string> differences, string subject) =>
        Require(differences.Count == 0, $"{subject} : {differences.Count} champ(s) différent(s) : {string.Join(", ", differences.Take(8))}");

    private static SolverFingerprintScenarios.Maneuver Find(string name) =>
        SolverFingerprintScenarios.Maneuvers.First(m => m.Name == name);

    private static void Advance(VehicleSimulator solver, VehicleSpecs specs, SolverFingerprintScenarios.Maneuver maneuver, int from, int to)
    {
        for (int i = from; i < to; i++)
        {
            DriverInputs inputs = maneuver.Inputs((float)i / Hz, specs.SteeringRatio);
            solver.Step(Dt, in inputs);
        }
    }

    private static string Tail(VehicleSimulator solver, VehicleSpecs specs, SolverFingerprintScenarios.Maneuver maneuver, int from, int count)
    {
        using SolverFingerprintScenarios.BitHasher hasher = new();
        for (int i = from; i < from + count; i++)
        {
            DriverInputs inputs = maneuver.Inputs((float)i / Hz, specs.SteeringRatio);
            VehicleFrame frame = solver.Step(Dt, in inputs);
            hasher.Frame(in frame);
            hasher.Telemetry(solver);
        }
        return hasher.Finish();
    }

    // ---- StateWriter / StateReader ---------------------------------------------------------------------------------

    public static void WriterAndReader()
    {
        float[] floats = [1f, -2.5f, float.NaN, 1e-30f];
        Vector3 vector = new(1f, -2f, 3.5f);
        Quaternion quaternion = Quaternion.Normalize(new Quaternion(.1f, .2f, .3f, .9f));
        (int, float) pair = (7, 8.5f);

        StateWriter measure = StateWriter.Measuring();
        WriteAll(ref measure, floats, vector, quaternion, pair);
        int size = measure.Position;
        Require(size == 4 + 8 + 4 + 8 + 1 + 12 + 16 + 16 + 8, $"mode mesure : {size} octets comptés");

        byte[] buffer = new byte[size + 3];
        buffer.AsSpan().Fill(0xAB);
        StateWriter writer = new(buffer);
        WriteAll(ref writer, floats, vector, quaternion, pair);
        Require(writer.Position == size, $"écriture : {writer.Position} octets au lieu de {size} mesurés");
        Require(buffer[size] == 0xAB && buffer[size + 2] == 0xAB, "écriture : débordement au-delà des octets mesurés");

        StateReader reader = new(buffer);
        float[] readFloats = new float[floats.Length];
        Require(reader.ReadInt32() == -123456 && reader.ReadInt64() == long.MinValue + 5, "lecture : entiers");
        Require(BitConverter.SingleToInt32Bits(reader.ReadSingle()) == BitConverter.SingleToInt32Bits(-0f), "lecture : float (zéro négatif)");
        Require(reader.ReadDouble() == Math.PI && reader.ReadBoolean() && reader.ReadVector3() == vector && reader.ReadQuaternion() == quaternion, "lecture : double, bool, Vector3, Quaternion");
        reader.Read(readFloats);
        Require(floats.Select(BitConverter.SingleToInt32Bits).SequenceEqual(readFloats.Select(BitConverter.SingleToInt32Bits)), "lecture : tableau de float au bit près");
        Require(reader.ReadStruct<(int, float)>() == pair, "lecture : structure unmanaged");
        Require(reader.Position == size, $"lecture : {reader.Position} octets lus au lieu de {size}");

        // Comparaison profonde : identique, puis un bit de différence dans un tableau imbriqué.
        Probe a = new(), b = new();
        Require(DeepStateComparer.Compare(a, b).Count == 0, "comparaison profonde : objets identiques");
        b.Inner.Values[2] = BitConverter.Int32BitsToSingle(BitConverter.SingleToInt32Bits(a.Inner.Values[2]) + 1);
        List<string> differences = DeepStateComparer.Compare(a, b);
        Require(differences.Count == 1 && differences[0] == "Probe.Inner.Values[2]", $"comparaison profonde : {string.Join(", ", differences)}");
        Require(DeepStateComparer.Compare(a, b, ["Inner.Values"]).Count == 1 && DeepStateComparer.Compare(a, b, ["Probe.Inner"]).Count == 0,
            "comparaison profonde : exclusion Type.champ");
    }

    private static void WriteAll(ref StateWriter w, float[] floats, Vector3 vector, Quaternion quaternion, (int, float) pair)
    {
        w.Write(-123456); w.Write(long.MinValue + 5); w.Write(-0f); w.Write(Math.PI); w.Write(true);
        w.Write(vector); w.Write(quaternion); w.Write(floats); w.WriteStruct(pair);
    }

    private sealed class Probe
    {
        public int Count = 3;
        public Nested Inner = new();
    }

    private sealed class Nested
    {
        public float[] Values = [1f, 2f, 3f];
    }

    // ---- solveur ---------------------------------------------------------------------------------------------------

    public static void RoundTrip(VehicleSpecs specs)
    {
        var choc = Find("choc-frontal-degats");
        var other = Find("depart-arrete-passages-montants");
        (VehicleSimulator a, _) = SolverFingerprintScenarios.Create(specs, choc);
        Advance(a, specs, choc, 0, SaveStep);
        byte[] state = new byte[a.StateSizeBytes];
        a.SaveState(state);
        string h1 = Tail(a, specs, choc, SaveStep, TailSteps);

        (VehicleSimulator b, _) = SolverFingerprintScenarios.Create(specs, choc);
        Advance(b, specs, other, 0, 700);
        b.LoadState(state);
        string h2 = Tail(b, specs, choc, SaveStep, TailSteps);
        Require(h1 == h2, $"après LoadState, les {TailSteps} pas suivants divergent (empreinte {h1[..12]}… contre {h2[..12]}…)");
    }

    public static void AllFields(VehicleSpecs specs)
    {
        var choc = Find("choc-frontal-degats");
        (VehicleSimulator a, _) = SolverFingerprintScenarios.Create(specs, choc);
        Advance(a, specs, choc, 0, SaveStep);
        byte[] state = new byte[a.StateSizeBytes];
        a.SaveState(state);

        (VehicleSimulator c, _) = SolverFingerprintScenarios.Create(specs, choc);
        c.LoadState(state);
        RequireNoDifference(DeepStateComparer.Compare(a, c, Exclusions), "A sauvegardé et C chargé");

        byte[] second = new byte[a.StateSizeBytes];
        a.SaveState(second);
        Require(state.AsSpan().SequenceEqual(second), "deux SaveState successifs d'un même état diffèrent");
        (VehicleSimulator d, _) = SolverFingerprintScenarios.Create(specs, choc);
        d.LoadState(second);
        RequireNoDifference(DeepStateComparer.Compare(c, d, Exclusions), "C et D");
    }

    public static void NoAllocation(VehicleSpecs specs)
    {
        var choc = Find("choc-frontal-degats");
        (VehicleSimulator a, _) = SolverFingerprintScenarios.Create(specs, choc);
        Advance(a, specs, choc, 0, SaveStep);
        byte[] state = new byte[a.StateSizeBytes];
        a.SaveState(state);
        a.LoadState(state);
        long before = GC.GetAllocatedBytesForCurrentThread();
        for (int i = 0; i < 1000; i++)
        {
            a.SaveState(state);
            a.LoadState(state);
        }
        long allocated = GC.GetAllocatedBytesForCurrentThread() - before;
        Require(allocated == 0, $"{allocated} octets alloués sur 1 000 couples SaveState/LoadState (attendu 0)");
    }

    // ---- piste et chrono -------------------------------------------------------------------------------------------

    private const float WaterDt = 1f / 400f, HalfWidth = 6f, CrossSlope = .02f;

    private static RoadAlignment StraightRoad(float length) => new(
        [new RoadFrame(0, Vector3.Zero, Vector2.UnitX, 0, 0), new RoadFrame(length, new(length, 0, 0), Vector2.UnitX, 0, 0)], []);

    public static void TrackAndTiming()
    {
        Water();
        Rubber();
        Timing();
    }

    private static string Hash(ReadOnlySpan<float> first, ReadOnlySpan<float> second = default, ReadOnlySpan<float> third = default)
    {
        using IncrementalHash hash = IncrementalHash.CreateHash(HashAlgorithmName.SHA256);
        hash.AppendData(MemoryMarshal.AsBytes(first));
        hash.AppendData(MemoryMarshal.AsBytes(second));
        hash.AppendData(MemoryMarshal.AsBytes(third));
        return Convert.ToHexString(hash.GetHashAndReset());
    }

    private static void Water()
    {
        TrackWaterState Create()
        {
            TrackWaterState state = new(StraightRoad(1000f), TrackDrainageMap.Uniform(TrackDrainageMap.CreateLayout(1000f, HalfWidth), CrossSlope),
                new TrackWaterSettings(), new WeatherTimeline([new(0, 50, .8f, 15f), new(1200, 50, .8f, 15f), new(1201, 0, .5f, 18f)]));
            state.Reset(InitialTrackWater.Wet);
            return state;
        }

        static void Advance(TrackWaterState state, int from, int to)
        {
            for (int k = from; k < to; k++)
            {
                state.ApplyWheelPass(100f + k * .1f, 0f, .3f, 40f, WaterDt);
                state.Step(k * (double)WaterDt, WaterDt);
            }
        }

        TrackWaterState a = Create();
        Advance(a, 0, 1500);
        byte[] state = new byte[a.StateSizeBytes];
        a.SaveState(state);
        Advance(a, 1500, 2000);

        TrackWaterState b = Create();
        Advance(b, 0, 300);
        b.LoadState(state);
        Advance(b, 1500, 2000);
        Require(Hash(a.Depths) == Hash(b.Depths) && a.Budget.Equals(b.Budget), "eau : profondeurs ou bilan différents après LoadState");
        RequireNoDifference(DeepStateComparer.Compare(a, b, Exclusions), "eau : A et B");
    }

    private static void Rubber()
    {
        // Intervalle court : la suite de 1,25 s après LoadState doit réécrire toutes les cases de l'anneau de publication.
        TrackRubberState Create() => new(StraightRoad(100f), new RubberGrid(100f, 6f), new RubberSettings { PublishIntervalSeconds = .25f });

        static void Advance(TrackRubberState state, int from, int to)
        {
            for (int k = from; k < to; k++)
            {
                state.DepositFromWheel(k * .05f % 100f, (k % 7 - 3) * .4f, k % 2 == 0 ? 1f : -1f, 30000f, 5000f, .05f, WaterDt, wet: k % 5 == 0);
                state.PublishIfDue(k * (double)WaterDt);
            }
        }

        TrackRubberState a = Create();
        Advance(a, 0, 1500);
        byte[] state = new byte[a.StateSizeBytes];
        a.SaveState(state);
        Advance(a, 1500, 2000);

        TrackRubberState b = Create();
        Advance(b, 0, 300);
        b.LoadState(state);
        Advance(b, 1500, 2000);
        Require(Hash(a.Grid.Rubber, a.Grid.Marbles, a.Grid.Debris) == Hash(b.Grid.Rubber, b.Grid.Marbles, b.Grid.Debris), "gomme : grille différente après LoadState");
        RequireNoDifference(DeepStateComparer.Compare(a, b, Exclusions), "gomme : A et B");
    }

    private static void Timing()
    {
        StageCourse course = new(StraightRoad(100f), 0f, 10f, 90f, [30f, 60f], 6f, 3f);
        StageSample Sample(int tick) => new(new Vector3(tick * .05f, 0f, 0f), tick / 400d);

        void Advance(StageTiming timing, int from, int to, List<StageStatus>? statuses)
        {
            for (int tick = from; tick < to; tick++)
            {
                StageStatus status = timing.Advance(Sample(tick));
                statuses?.Add(status);
            }
        }

        StageTiming a = new(course);
        a.Reset(Sample(0));
        Advance(a, 1, 2000, null); // course complète : meilleur temps et référence enregistrés
        a.Reset(Sample(0));
        Advance(a, 1, 1000, null);
        byte[] state = new byte[a.StateSizeBytes];
        a.SaveState(state);
        List<StageStatus> expected = [];
        Advance(a, 1000, 2000, expected);

        StageTiming b = new(course);
        b.Reset(Sample(0));
        Advance(b, 1, 300, null);
        b.LoadState(state);
        List<StageStatus> actual = [];
        Advance(b, 1000, 2000, actual);
        Require(expected.SequenceEqual(actual), "chrono : états différents après LoadState");
        Require(expected[^1].IsFinished && expected.Any(s => s.DeltaSeconds is not null), "chrono : le scénario ne couvre ni l'arrivée ni l'écart à la référence");
        RequireNoDifference(DeepStateComparer.Compare(a, b, Exclusions), "chrono : A et B");
    }
}
