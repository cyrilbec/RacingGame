using System.Buffers.Binary;
using System.Numerics;
using System.Runtime.CompilerServices;
using System.Security.Cryptography;
using System.Text.Json;
using System.Text.Json.Nodes;
using RacingGame.Physics.Configuration;
using RacingGame.Physics.Contracts;
using RacingGame.Physics.Dashboard;
using RacingGame.Physics.Track;

namespace RacingGame.Physics.Headless;

/// <summary>
/// Solver fingerprint: SHA-256 of the bits of every <see cref="VehicleFrame"/> and <see cref="PhysicsTelemetry"/> over scripted
/// open-loop manoeuvres, for every vehicle package at 400 and 1 000 Hz. A pure refactoring of the solver must leave every
/// fingerprint unchanged; the reference is <c>fingerprints/solver.json</c>. It also bounds the bytes allocated per step.
/// </summary>
internal static class SolverFingerprintScenarios
{
    internal static readonly int[] Rates = [400, 1000];
    private const float PitLimitKph = 80f;
    private const float WallX = 45f;
    private const int WarmUpSteps = 400;

    internal delegate DriverInputs Script(float t, float steeringRatio);

    internal sealed record Maneuver(string Name, float Seconds, Script Inputs, bool Barrier = false, bool PitLimit = false,
        DamageMode Damage = DamageMode.Off, float LaunchKph = 0f, float WallDistance = WallX);

    internal sealed record Result(string Maneuver, int Hz, int Steps, string Sha256);

    internal static readonly Maneuver[] Maneuvers =
    [
        new("depart-arrete-passages-montants", 16f, (t, _) => new DriverInputs { RequestedGear = UpshiftGear(t, 2.5f), Throttle = 1f }),
        new("retrogradage-freinage-abs", 15f, (t, _) => t < 10f
            ? new DriverInputs { RequestedGear = UpshiftGear(t, 2.5f), Throttle = 1f }
            : new DriverInputs { RequestedGear = t < 12f ? 3 : t < 14f ? 2 : 1, Brake = 1f }),
        new("acceleration-en-virage-antipatinage", 12f, (t, ratio) => new DriverInputs
        {
            RequestedGear = t < 3f ? 1 : 2, Throttle = 1f, SteeringWheelAngleRad = t < 3.5f ? 0f : .08f * ratio
        }),
        new("virage-a-la-limite", 22f, (t, ratio) => t < 10f
            ? new DriverInputs { RequestedGear = UpshiftGear(t, 2.5f), Throttle = 1f }
            : new DriverInputs
            {
                RequestedGear = 4, Throttle = .5f, Brake = t is >= 18f and < 20f ? .3f : 0f,
                SteeringWheelAngleRad = .10f * ratio * MathF.Sin(MathF.Tau * .4f * (t - 10f))
            }),
        new("haute-vitesse-aero", 28f, (t, ratio) => new DriverInputs
        {
            RequestedGear = UpshiftGear(t, 4f), Throttle = 1f, ActiveAeroRequested = t > 14f,
            SteeringWheelAngleRad = t is >= 20f and < 22f ? .01f * ratio : t is >= 22f and < 24f ? -.01f * ratio : 0f
        }),
        new("limiteur-de-stand", 12f, (t, _) => new DriverInputs
        {
            RequestedGear = t < 2f ? 1 : t < 4f ? 2 : 3, Throttle = 1f, PitLimiter = t >= 1f
        }, PitLimit: true),
        new("consommation-de-carburant", 40f, (t, _) => new DriverInputs
        {
            RequestedGear = UpshiftGear(t, 6f), Throttle = (int)(t / 5f) % 2 == 0 ? 1f : .2f
        }),
        new("contact-de-barriere", 8f, (t, ratio) => new DriverInputs
        {
            RequestedGear = UpshiftGear(t, 2f), Throttle = 1f, SteeringWheelAngleRad = .005f * ratio
        }, Barrier: true),
        new("arret-et-redemarrage-du-moteur", 9f, (t, _) => t switch
        {
            < 1f => new DriverInputs { RequestedGear = 0, Brake = 1f, ManualClutch = true, ManualGate = true },
            < 4f => new DriverInputs { RequestedGear = 1, Brake = 1f, ManualClutch = true, ManualGate = true },
            < 5f => new DriverInputs { RequestedGear = 0, Brake = 1f, Clutch = 1f, ManualClutch = true, ManualGate = true, RestartEngine = true },
            _ => new DriverInputs
            {
                RequestedGear = 1, Throttle = .4f, Clutch = MathF.Max(0f, 1f - (t - 5f) * .5f), ManualClutch = true, ManualGate = true
            }
        }),
        // Lancé à 60 km/h sur une barrière à 4 m, modèle de dégâts complet.
        new("choc-frontal-degats", 4f, (_, _) => new DriverInputs(), Barrier: true,
            Damage: DamageMode.Full, LaunchKph: 60f, WallDistance: 4f)
    ];

    private static int UpshiftGear(float t, float interval) => Math.Min(6, 1 + (int)(t / interval));

    /// <summary>
    /// Manifeste de la référence historique (<c>solver.json</c>) d'un package : le sien, ou, une fois la voiture basculée (bloc
    /// <c>physicsModel</c>), la copie du manifeste d'origine <c>variants/&lt;id&gt;.historique.json</c> (retour arrière du plan 109).
    /// </summary>
    internal static string HistoricalManifest(string packageFolder)
    {
        string own = Path.Combine(packageFolder, "vehicle.json");
        if (!SwitchedToNewModel(packageFolder)) return own;
        string frozen = Path.Combine(Path.GetDirectoryName(ReferencePath())!, "..", "variants", Path.GetFileName(packageFolder) + ".historique.json");
        return File.Exists(frozen) ? frozen
            : throw new InvalidOperationException($"{Path.GetFileName(packageFolder)} porte un bloc physicsModel sans manifeste historique ({frozen}).");
    }

    /// <summary>Vrai si le manifeste du package porte le bloc <c>physicsModel</c> (voiture basculée au mode nouveau).</summary>
    internal static bool SwitchedToNewModel(string packageFolder) =>
        JsonNode.Parse(File.ReadAllText(Path.Combine(packageFolder, "vehicle.json")))!["physicsModel"] is not null;

    /// <summary>Checks (or, with <paramref name="update"/>, rewrites) the fingerprints of one vehicle package.</summary>
    public static void Verify(string packageFolder, bool update) => Verify(packageFolder, update, newModel: false);

    /// <summary>
    /// Même contrôle pour le mode nouveau d'une voiture basculée : manifeste livré, référence <c>solver-m1.json</c> (révision
    /// <see cref="PhysicsModelRevision.Current"/>), distincte de <c>solver.json</c> qui garde l'historique.
    /// </summary>
    public static void VerifyNewModel(string packageFolder, bool update) => Verify(packageFolder, update, newModel: true);

    private static void Verify(string packageFolder, bool update, bool newModel)
    {
        string id = Path.GetFileName(packageFolder);
        string manifest = newModel ? Path.Combine(packageFolder, "vehicle.json") : HistoricalManifest(packageFolder);
        VehicleSpecs specs = VehicleConfigLoader.LoadPackage(manifest).Physics.ToVehicleSpecs();
        if (newModel && specs.PhysicsModel is null) throw new InvalidOperationException($"{id} : le manifeste ne porte pas de bloc physicsModel (mode nouveau).");
        string revisionKey = newModel ? "physicsModelRevision" : "solverRevision";
        int currentRevision = newModel ? PhysicsModelRevision.Current : SolverRevision.Current;
        List<Result> results = [];
        List<(int Hz, long Bytes, long Steps, double Microseconds)> allocations = [];
        foreach (int hz in Rates)
        {
            long bytes = 0, steps = 0;
            double microseconds = 0;
            foreach (Maneuver maneuver in Maneuvers)
            {
                results.Add(Fingerprint(specs, maneuver, hz));
                (long measuredBytes, long measuredSteps, double elapsed) = Measure(specs, maneuver, hz);
                bytes += measuredBytes;
                steps += measuredSteps;
                microseconds += elapsed;
            }
            allocations.Add((hz, bytes, steps, microseconds));
            Console.WriteLine($"  empreinte {id} {hz} Hz : {results.Count(r => r.Hz == hz)} manœuvres, {results.Where(r => r.Hz == hz).Sum(r => r.Steps)} pas, " +
                $"{(double)bytes / steps:F4} octet(s) alloué(s)/pas ({bytes} octets sur {steps} pas mesurés)");
            Console.WriteLine($"  ~ empreinte {id} {hz} Hz : {microseconds / steps:F2} µs/pas");
        }

        string path = newModel ? Path.Combine(Path.GetDirectoryName(ReferencePath())!, "solver-m1.json") : ReferencePath();
        if (update)
        {
            Write(path, id, results, allocations, revisionKey, currentRevision);
            return;
        }

        JsonNode reference = JsonNode.Parse(File.ReadAllText(path))!;
        List<string> failures = [];
        int referenceRevision = (int?)reference[revisionKey] ?? 0;
        if (referenceRevision != currentRevision)
            failures.Add($"révision {(newModel ? "du modèle" : "du solveur")} : référence {referenceRevision}, code {currentRevision} ; régénérer avec --update-fingerprints");
        bool changed = false;
        foreach (Result result in results)
        {
            JsonNode? entry = reference["fingerprints"]?.AsArray().FirstOrDefault(e =>
                (string?)e?["vehicle"] == id && (int?)e?["hz"] == result.Hz && (string?)e?["maneuver"] == result.Maneuver);
            if (entry is null) failures.Add($"{result.Hz} Hz {result.Maneuver} : absente de la référence");
            else if ((string?)entry["sha256"] != result.Sha256 || (int?)entry["steps"] != result.Steps)
            {
                changed = true;
                failures.Add($"{result.Hz} Hz {result.Maneuver} : empreinte {result.Sha256[..12]}… sur {result.Steps} pas, référence {((string?)entry["sha256"])?[..12]}… sur {(int?)entry["steps"]} pas");
            }
        }
        if (changed && referenceRevision == currentRevision)
            failures.Add(newModel ? "incrémenter PhysicsModelRevision.Current si le changement est voulu" : "incrémenter SolverRevision.Current si le changement est voulu");
        foreach ((int hz, long bytes, long steps, _) in allocations)
        {
            JsonNode? entry = reference["allocations"]?.AsArray().FirstOrDefault(e => (string?)e?["vehicle"] == id && (int?)e?["hz"] == hz);
            if (entry is null) failures.Add($"{hz} Hz allocations : absentes de la référence");
            else if (bytes > (long)entry["bytes"]!) failures.Add($"{hz} Hz allocations : {bytes} octets sur {steps} pas, référence {(long)entry["bytes"]!} octets");
        }
        if (failures.Count > 0)
            throw new InvalidOperationException($"{id} : {string.Join(" ; ", failures)}");
    }

    internal static (VehicleSimulator Solver, VehicleFrame Frame) Create(VehicleSpecs specs, Maneuver maneuver)
    {
        VehicleSimulator solver = new(new SimulationSetup(specs, new FlatAsphalt(),
            maneuver.Barrier ? new Wall(maneuver.WallDistance) : null, PitLimitKph: maneuver.PitLimit ? PitLimitKph : null,
            Damage: maneuver.Damage));
        float sag = float.Lerp(specs.EstimateStaticRideHeight(false).RideHeightLossMeters,
            specs.EstimateStaticRideHeight(true).RideHeightLossMeters, specs.FrontWeightDistribution);
        VehicleFrame frame = solver.Reset(new VehicleSpawn(new Vector3(0f, 0f, specs.CenterOfMassHeightMeters - sag), Quaternion.Identity));
        if (maneuver.LaunchKph > 0f) Launch(solver, specs, new Vector3(maneuver.LaunchKph / 3.6f, 0f, 0f), Vector3.UnitX);
        return (solver, frame);
    }

    /// <summary>Gives the vehicle a body velocity and free-rolling wheels along <paramref name="forward"/> (reflection, as in ChassisContactScenarios).</summary>
    internal static void Launch(VehicleSimulator solver, VehicleSpecs specs, Vector3 velocity, Vector3 forward)
    {
        ChassisContactScenarios.LinearVelocity.SetValue(solver, velocity);
        float[] wheels = (float[])typeof(VehicleSimulator).GetField("_wheelAngularSpeed",
            System.Reflection.BindingFlags.Instance | System.Reflection.BindingFlags.NonPublic)!.GetValue(solver)!;
        Array.Fill(wheels, Vector3.Dot(velocity, forward) / specs.WheelRadiusMeters);
    }

    internal static Result Fingerprint(VehicleSpecs specs, Maneuver maneuver, int hz)
    {
        (VehicleSimulator solver, VehicleFrame frame) = Create(specs, maneuver);
        using BitHasher hasher = new();
        hasher.Frame(in frame);
        int steps = (int)(maneuver.Seconds * hz);
        float dt = 1f / hz;
        for (int i = 0; i < steps; i++)
        {
            DriverInputs inputs = maneuver.Inputs((float)i / hz, specs.SteeringRatio);
            frame = solver.Step(dt, in inputs);
            hasher.Frame(in frame);
            hasher.Telemetry(solver);
        }
        return new Result(maneuver.Name, hz, steps, hasher.Finish());
    }

    /// <summary>Runs the manoeuvre without hashing: bytes allocated and time over the steps that follow a warm-up.</summary>
    private static (long Bytes, long Steps, double Microseconds) Measure(VehicleSpecs specs, Maneuver maneuver, int hz)
    {
        (VehicleSimulator solver, _) = Create(specs, maneuver);
        int steps = (int)(maneuver.Seconds * hz);
        float dt = 1f / hz;
        int warmUp = Math.Min(WarmUpSteps, steps / 2);
        Script script = maneuver.Inputs;
        float ratio = specs.SteeringRatio;
        for (int i = 0; i < warmUp; i++)
        {
            DriverInputs warm = script((float)i / hz, ratio);
            solver.Step(dt, in warm);
        }
        long before = GC.GetAllocatedBytesForCurrentThread();
        InfoTimingBench timer = InfoTimingBench.Start();
        for (int i = warmUp; i < steps; i++)
        {
            DriverInputs inputs = script((float)i / hz, ratio);
            solver.Step(dt, in inputs);
        }
        double elapsed = timer.Microseconds;
        return (GC.GetAllocatedBytesForCurrentThread() - before, steps - warmUp, elapsed);
    }

    // ---- reference file -------------------------------------------------------------------------------------------

    internal static string ReferenceFile() => ReferencePath();

    private static string ReferencePath([CallerFilePath] string source = "")
    {
        string relative = Path.Combine("fingerprints", "solver.json");
        string beside = Path.Combine(Path.GetDirectoryName(source) ?? "", relative);
        if (File.Exists(beside) || Directory.Exists(Path.GetDirectoryName(beside))) return beside;
        for (DirectoryInfo? dir = new(AppContext.BaseDirectory); dir is not null; dir = dir.Parent)
        {
            string candidate = Path.Combine(dir.FullName, "src", "RacingGame.Physics.Headless", relative);
            if (Directory.Exists(Path.GetDirectoryName(candidate))) return candidate;
        }
        return beside;
    }

    private static void Write(string path, string vehicle, List<Result> results, List<(int Hz, long Bytes, long Steps, double Microseconds)> allocations,
        string revisionKey = "solverRevision", int revision = -1)
    {
        if (revision < 0) revision = SolverRevision.Current;
        JsonArray fingerprints = [], allocationEntries = [];
        if (File.Exists(path) && JsonNode.Parse(File.ReadAllText(path)) is { } existing)
        {
            if ((int?)existing[revisionKey] == revision && FingerprintsChanged(existing, vehicle, results))
                throw new InvalidOperationException($"{vehicle} : les empreintes changent : incrémenter {(revisionKey == "solverRevision" ? "SolverRevision" : "PhysicsModelRevision")}.Current");
            foreach (JsonNode? entry in existing["fingerprints"]?.AsArray() ?? [])
                if ((string?)entry?["vehicle"] != vehicle) fingerprints.Add(entry!.DeepClone());
            foreach (JsonNode? entry in existing["allocations"]?.AsArray() ?? [])
                if ((string?)entry?["vehicle"] != vehicle) allocationEntries.Add(entry!.DeepClone());
        }
        foreach (Result r in results)
            fingerprints.Add(new JsonObject { ["vehicle"] = vehicle, ["hz"] = r.Hz, ["maneuver"] = r.Maneuver, ["steps"] = r.Steps, ["sha256"] = r.Sha256 });
        foreach ((int hz, long bytes, long steps, _) in allocations)
            allocationEntries.Add(new JsonObject { ["vehicle"] = vehicle, ["hz"] = hz, ["bytes"] = bytes, ["steps"] = steps });
        Directory.CreateDirectory(Path.GetDirectoryName(path)!);
        JsonObject root = new()
        {
            ["schema"] = 2, [revisionKey] = revision,
            ["fingerprints"] = Sorted(fingerprints, "maneuver"), ["allocations"] = Sorted(allocationEntries, null)
        };
        File.WriteAllText(path, root.ToJsonString(new JsonSerializerOptions { WriteIndented = true }) + "\n");
    }

    /// <summary>True when a maneuver of <paramref name="vehicle"/> already in the reference has another hash or step count.</summary>
    private static bool FingerprintsChanged(JsonNode reference, string vehicle, List<Result> results) => results.Any(r =>
    {
        JsonNode? entry = reference["fingerprints"]?.AsArray().FirstOrDefault(e =>
            (string?)e?["vehicle"] == vehicle && (int?)e?["hz"] == r.Hz && (string?)e?["maneuver"] == r.Maneuver);
        return entry is not null && ((string?)entry["sha256"] != r.Sha256 || (int?)entry["steps"] != r.Steps);
    });

    /// <summary>
    /// Révision du solveur : sur une copie de la référence, une écriture sans changement réussit et une empreinte modifiée à
    /// révision égale fait échouer <c>Write</c> sans rien écrire.
    /// </summary>
    public static void VerifyRevisionWrites()
    {
        string root = Path.Combine(Path.GetTempPath(), HeadlessEnvironment.UniqueName("rg-revision-"));
        try
        {
            Directory.CreateDirectory(root);
            string copy = Path.Combine(root, "solver.json");
            File.Copy(ReferencePath(), copy);
            JsonNode json = JsonNode.Parse(File.ReadAllText(copy))!;
            string vehicle = (string)json["fingerprints"]!.AsArray()[0]!["vehicle"]!;
            List<Result> results = json["fingerprints"]!.AsArray().Where(e => (string?)e?["vehicle"] == vehicle)
                .Select(e => new Result((string)e!["maneuver"]!, (int)e["hz"]!, (int)e["steps"]!, (string)e["sha256"]!)).ToList();
            List<(int Hz, long Bytes, long Steps, double Microseconds)> allocations = json["allocations"]!.AsArray()
                .Where(e => (string?)e?["vehicle"] == vehicle)
                .Select(e => ((int)e!["hz"]!, (long)e["bytes"]!, (long)e["steps"]!, 0d)).ToList();

            Write(copy, vehicle, results, allocations);
            int revision = (int?)JsonNode.Parse(File.ReadAllText(copy))!["solverRevision"] ?? 0;
            if (revision != SolverRevision.Current) throw new InvalidOperationException($"écriture sans changement : révision {revision}, attendue {SolverRevision.Current}");

            File.Copy(ReferencePath(), copy, overwrite: true);
            List<Result> altered = results.Select((r, i) => i == 0 ? r with { Sha256 = new string('0', 64) } : r).ToList();
            try
            {
                Write(copy, vehicle, altered, allocations);
            }
            catch (InvalidOperationException e) when (e.Message.Contains("incrémenter SolverRevision.Current", StringComparison.Ordinal))
            {
                if (File.ReadAllText(copy) != File.ReadAllText(ReferencePath()))
                    throw new InvalidOperationException("écriture refusée mais le fichier a été modifié");
                Console.WriteLine($"  révision {SolverRevision.Current} : écriture sans changement réussie, empreinte modifiée refusée ({e.Message})");
                return;
            }
            throw new InvalidOperationException("empreinte modifiée à révision égale : écriture acceptée sans incrément");
        }
        finally
        {
            Directory.Delete(root, recursive: true);
        }
    }

    private static JsonArray Sorted(JsonArray entries, string? maneuverKey)
    {
        JsonNode[] ordered = entries.Select(e => e!).OrderBy(e => (string)e["vehicle"]!, StringComparer.Ordinal)
            .ThenBy(e => (int)e["hz"]!).ThenBy(e => maneuverKey is null ? "" : (string)e[maneuverKey]!, StringComparer.Ordinal).ToArray();
        JsonArray result = [];
        foreach (JsonNode node in ordered) result.Add(node.DeepClone());
        return result;
    }

    // ---- environment ----------------------------------------------------------------------------------------------

    private sealed class FlatAsphalt : ITrackQuery
    {
        public bool TryQuery(in Vector3 point, out TrackSurfaceSample sample)
        {
            sample = new TrackSurfaceSample { Normal = Vector3.UnitZ, GripScale = 1f, Surface = SurfaceType.TarmacDry, MaterialId = SurfaceMaterialId.Asphalt };
            return true;
        }
    }

    private sealed class Wall(float x = WallX) : ITrackCollisionQuery
    {
        public bool TryQueryCollision(in Vector3 point, float radius, out TrackCollisionSample sample)
        {
            sample = new TrackCollisionSample { Normal = -Vector3.UnitX, PenetrationMeters = point.X + radius - x, Friction = .5f, Restitution = .07f };
            return sample.PenetrationMeters > 0;
        }
    }

    // ---- hashing, field order written by hand ---------------------------------------------------------------------

    internal sealed class BitHasher : IDisposable
    {
        private readonly IncrementalHash _hash = IncrementalHash.CreateHash(HashAlgorithmName.SHA256);
        private readonly byte[] _buffer = new byte[16384];
        private int _length;

        public void Dispose() => _hash.Dispose();

        public string Finish()
        {
            Flush();
            return Convert.ToHexString(_hash.GetHashAndReset()).ToLowerInvariant();
        }

        private void Flush()
        {
            _hash.AppendData(_buffer, 0, _length);
            _length = 0;
        }

        private void I(int v) { BinaryPrimitives.WriteInt32LittleEndian(_buffer.AsSpan(_length), v); _length += 4; }
        private void L(long v) { BinaryPrimitives.WriteInt64LittleEndian(_buffer.AsSpan(_length), v); _length += 8; }
        private void F(float v) => I(BitConverter.SingleToInt32Bits(v));
        private void B(bool v) => I(v ? 1 : 0);
        private void V2(Vector2 v) { F(v.X); F(v.Y); }
        private void V3(Vector3 v) { F(v.X); F(v.Y); F(v.Z); }
        private void V4(Vector4 v) { F(v.X); F(v.Y); F(v.Z); F(v.W); }
        private void Q(Quaternion q) { F(q.X); F(q.Y); F(q.Z); F(q.W); }
        private void NF(float? v) { B(v.HasValue); F(v.GetValueOrDefault()); }
        private void NB(bool? v) { B(v.HasValue); B(v.GetValueOrDefault()); }
        private void NV4(Vector4? v) { B(v.HasValue); V4(v.GetValueOrDefault()); }

        public void Frame(in VehicleFrame frame)
        {
            VehicleState s = frame.State;
            V3(s.PositionMeters); Q(s.Orientation); V3(s.LinearVelocityMps); V3(s.AngularVelocityRadPerSec); F(s.EngineRpm); I(s.Gear);

            VehiclePresentation p = frame.Presentation;
            NF(p.RoadWheelAngleRad); NB(p.BrakeLightOn); NB(p.BackfireActive);
            NV4(p.WheelSpeedsRadPerSec); NV4(p.CompressionMeters); NV4(p.SlipRatio); NV4(p.BrakeDiscTemperatureC);
            NV4(p.TireTemperatureC); NV4(p.TireWear01); NV4(p.TirePressureBar);
            B(p.HasTireSpatialCells);
            TireSpatialCells cells = p.TireCells;
            for (int i = 0; i < 96; i++) V2(cells[i]);
            NV4(p.TireOptimalTemperatureC); NV4(p.TireDeflectionMeters);
            NV4(p.WheelSteeringAnglesRad); NV4(p.WheelCamberAnglesRad);
            ActiveAero(p.ActiveAero);
            DashboardSignals dashboard = p.Dashboard;
            for (int i = 0; i < DashboardSignal.Count; i++)
            {
                bool available = dashboard.TryGet(i, out float value);
                // Signals added after the first references (index 27 and above) are written only when available, so the historical hashes hold.
                if (i >= 27 && !available) continue;
                B(available); F(value);
            }
            V3(p.CenterOfMassFromAxleMidpointMeters);
            B(p.TireDeformations.HasValue);
            if (p.TireDeformations is { } set)
            {
                Deformation(set.FrontLeft); Deformation(set.FrontRight); Deformation(set.RearLeft); Deformation(set.RearRight);
            }
            NV4(p.TireFlatSpotDepthMm);
            // Written only when published, so maneuvers without damage keep their historical hashes.
            if (p.Damage is { } damage) Damage(in damage);

            B(frame.ForceFeedback.HasValue);
            if (frame.ForceFeedback is { } ffb) ForceFeedback(in ffb);
            B(frame.GearChange.HasValue);
            if (frame.GearChange is { } gear) GearChange(in gear);
            Flush();
        }

        public void Step(in VehicleStepResult r)
        {
            VehicleState s = r.State;
            V3(s.PositionMeters); Q(s.Orientation); V3(s.LinearVelocityMps); V3(s.AngularVelocityRadPerSec); F(s.EngineRpm); I(s.Gear);
            NV4(r.WheelSpeedsRadPerSec); NV4(r.WheelSteeringAnglesRad); NV4(r.CompressionMeters); NB(r.BackfireActive);
            B(r.ForceFeedback.HasValue);
            if (r.ForceFeedback is { } ffb) ForceFeedback(in ffb);
            B(r.GearChange.HasValue);
            if (r.GearChange is { } gear) GearChange(in gear);
            Flush();
        }

        public void Telemetry(VehicleSimulator solver)
        {
            bool read = ((IPhysicsTelemetrySource)solver).TryReadTelemetry(out PhysicsTelemetry t);
            B(read);
            if (!read) { Flush(); return; }
            L(t.SimulationTick); F(t.SpeedMps); F(t.EngineRpm);
            EngineTelemetry e = t.Engine;
            B(e.Running); I((int)e.LimiterState); I((int)e.CutCause); F(e.RequestedCombustionTorqueNm); F(e.AppliedCombustionTorqueNm);
            F(e.NetTorqueNm); F(e.BoostAbsoluteBar); B(e.MechanicalOverrev);
            DrivetrainTelemetry d = t.Drivetrain;
            I((int)d.ClutchState); F(d.TransmissionInputRpm); F(d.ClutchSlipRpm); F(d.ClutchTorqueNm); F(d.ClutchTemperatureC);
            F(d.ClutchEnergyJ); F(d.ClutchCapacityNm); F(d.ConverterSpeedRatio); F(d.ConverterTorqueRatio); F(d.ConverterLockup);
            F(d.ConverterEnergyLossJ); F(d.GearboxEnergyLossJ);
            GearChange(t.GearChange);
            F(t.VehicleMassKg); V3(t.TotalForceNewtons); V3(t.TotalMomentNm); I((int)t.FaultFlags); I(t.ChassisContactCount); V3(t.ChassisImpulseNewtonSeconds);
            Wheel(in t.FrontLeft); Wheel(in t.FrontRight); Wheel(in t.RearLeft); Wheel(in t.RearRight);
            B(t.ForceFeedback.HasValue);
            if (t.ForceFeedback is { } ffb) ForceFeedback(in ffb);
            B(t.Aero.HasValue);
            if (t.Aero is { } aero) Aero(in aero);
            V4(t.AbsBrakePressure);
            V4(t.AbsModulator.Phase); V4(t.AbsModulator.CycleCount); V4(t.AbsModulator.LastDumpStartSeconds);
            V4(t.AbsModulator.CycleDepth); V4(t.AbsModulator.RemovedBrakeTorqueNm);
            F(t.TractionTorqueFraction); F(t.FuelLevelKg); F(t.WaterTempC); F(t.OilTempC); F(t.PitLimiterThrottleCap);
            Flush();
        }

        private void Damage(in DamageState d)
        {
            B(true);
            for (int i = 0; i < DamageZoneValues.Length; i++) { F(d.CrushMeters[i]); F(d.LastEventEnergyJ[i]); }
            F(d.TotalAbsorbedEnergyJ); I(d.EventCount); V4(d.ToeOffsetRad); V4(d.CamberOffsetRad); I(d.BrokenWheelMask); F(d.RackOffsetRad);
            V4(d.TireLeakBarPerSecond); B(d.SplitterDetached); B(d.WingDetached); F(d.FrontDownforceScale); F(d.RearDownforceScale);
            F(d.DragScale); F(d.CoolingEfficiency01); F(d.CoolantFraction01); F(d.EngineDamage01); B(d.EngineSeized);
        }

        private void ActiveAero(ActiveAeroState a) { I(a.Count); V4(a.Openings); }

        private void Deformation(in TireDeformation d)
        {
            B(d.InContact); F(d.RadialDeflectionMeters); F(d.LateralDeflectionMeters); F(d.LongitudinalDeflectionMeters); F(d.GroundInclinationRad);
        }

        private void ForceFeedback(in ForceFeedbackOutput f)
        {
            F(f.SteeringWheelTorqueNm); F(f.FrontLeftPivotMomentNm); F(f.FrontRightPivotMomentNm); B(f.IsValid);
            F(f.LateralNm); F(f.VerticalNm); F(f.LongitudinalNm); F(f.SpeedMps);
        }

        private void GearChange(in GearChangeTelemetry g)
        {
            I(g.RequestedGear); I(g.EngagedGear); I((int)g.Phase); I((int)g.Refusal); F(g.DrivenWheelSpeedRadPerSec); F(g.TargetInputRpm);
        }

        private void Aero(in AeroTelemetry a)
        {
            F(a.AirDensityKgPerM3); F(a.DynamicPressurePa); V3(a.LocalAirVelocityMps); F(a.BetaRadians); V4(a.CornerRideHeightsMeters);
            I(a.GroundSampleMask); F(a.FrontRideHeightMeters); F(a.RearRideHeightMeters); F(a.DragNewtons); F(a.FrontDownforceNewtons);
            F(a.RearDownforceNewtons); F(a.SideForceNewtons); NF(a.FrontBalance01); V3(a.ForceNewtons); V3(a.MomentNm); F(a.Stall01);
            F(a.FlexFactor); ActiveAero(a.ActiveAero);
        }

        private void Wheel(in WheelTelemetry w)
        {
            B(w.HasContact); I((int)w.Surface); F(w.NormalLoadNewtons); F(w.LongitudinalForceNewtons); F(w.LateralForceNewtons);
            F(w.LongitudinalSlipRatio); F(w.SlipAngleRadians); F(w.SuspensionCompressionMeters); F(w.GripUtilization); F(w.DriveTorqueNm);
            F(w.EffectiveSlipAngleRadians); F(w.DominantSurfaceWeight); F(w.StaticGripWeight); F(w.TireDeflectionMeters);
            F(w.FlatSpotDepthMeters); F(w.FlatSpotDeficitMeters); F(w.SuspensionSpeedMps); F(w.SuspensionForceNewtons);
            F(w.PneumaticTrailMeters); F(w.AligningMomentNm); F(w.StaticTwistMomentNm); F(w.SteeringPivotMomentNm);
            F(w.NormalForcePivotMomentNm); F(w.LongitudinalForcePivotMomentNm); F(w.LateralForcePivotMomentNm);
            F(w.RollingAligningPivotMomentNm); F(w.StaticTwistPivotMomentNm); F(w.WheelToColumnRatio); F(w.SteeringAngleRadians);
            F(w.CamberAngleRadians); V3(w.ContactPositionMeters); V4(w.SurfaceWeights0To3); V3(w.SurfaceWeights4To6);
        }
    }
}
