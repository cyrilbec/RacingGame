using RacingGame.Physics;
using System.Numerics;
using RacingGame.Physics.Contracts;
using RacingGame.Physics.Track;
using RacingGame.Session;

namespace RacingGame.Harness;

/// <summary>Contrat « hystérésis des barrières de pneus » (plan 114, prompt 02) : cas numériques, passivité, chemin sans η au bit.</summary>
public static class TireBarrierHysteresisScenarios
{
    // Empreinte de 2 000 pas relevée sur le code d'avant le prompt 02 (impact à 28 m/s, barrière sans η).
    private const string LegacyFingerprint = "121b4321664b1756b43d2947dbe1fac6b40f1274afc5e16ac3ec4147ba7c178b";

    private static void Check(bool value, string why)
    { if (!value) throw new InvalidOperationException(why); }

    private static void Near(float actual, float expected, string name)
        => Check(MathF.Abs(actual - expected) <= 1e-3f * MathF.Max(MathF.Abs(expected), 1e-3f) + (expected == 0 ? 1e-3f : 0),
            $"{name} : {actual:R} au lieu de {expected:R}");

    private static TireBarrierDefinition Reference(float eta, Vector3? face = null) =>
        new("ref", face ?? Vector3.Zero, -Vector3.UnitX, Vector3.UnitZ, 5, 2, 1, [0, 1], [0, 100000], 45000, 10000, 2,
            unloadEnergyFraction: eta);

    public static void Cases()
    {
        TireBarrierDefinition b = Reference(.1f);
        Near(b.ResidualMeters(.5f), .45f, "r(0,5)");
        Near(b.HysteresisForceNewtons(.475f, .5f), 25000, "FU(0,475) p=0,5");
        Near(b.HysteresisAverageForceNewtons(.5f, .45f, .5f), 25000, "moyenne [0,5 -> 0,45]");
        Near(b.HysteresisAverageForceNewtons(.45f, .6f, .5f), 45000, "moyenne [0,45 -> 0,6]");
        Near(b.HysteresisAverageForceNewtons(.40f, .45f, .5f), 0, "moyenne [0,40 -> 0,45]");
        float released = b.HysteresisAverageForceNewtons(.5f, .45f, .5f) * (.5f - .45f);
        Near(released, 1250, "énergie restituée");
        Near(b.UnloadEnergyFraction * b.EnergyJoules(.5f), 1250, "η·EL(p)");
        foreach (float invalid in new[] { .6f, -.1f, float.NaN })
        {
            bool rejected = false;
            try { Reference(invalid); } catch (InvalidDataException) { rejected = true; }
            Check(rejected, $"η = {invalid} doit lever InvalidDataException");
        }
        Check(Reference(.5f).UnloadEnergyFraction == .5f && Reference(0).UnloadEnergyFraction == 0, "bornes acceptées");

        // Un pas sans contact, 2 000 Hz : p ← p·exp(-dt/T), c ← r(p).
        Particle far = new();
        using PhysicsSession session = new(far, new AdversairesScenarios.ConstantDriver(default), rate: new(2000));
        int baseSize;
        using (PhysicsSession plain = new(new Particle(), new AdversairesScenarios.ConstantDriver(default), rate: new(2000)))
            baseSize = plain.StateSizeBytes;
        session.ConfigureTireBarriers([Reference(.1f, new(0, 0, 0))]);
        session.Reset(new(new(-50, 0, 0), Quaternion.Identity));
        Check(session.StateSizeBytes == baseSize + 2 * sizeof(float), "taille d'état avec η : 2·n flottants");
        byte[] snapshot = new byte[session.StateSizeBytes];
        session.SaveState(snapshot);
        BitConverter.GetBytes(.5f).CopyTo(snapshot, snapshot.Length - 8);
        BitConverter.GetBytes(.5f).CopyTo(snapshot, snapshot.Length - 4);
        session.LoadState(snapshot);
        session.Advance();
        Near(session.TireBarrierPeaks[0], .499875f, "p après un pas sans contact");
        Near(session.TireBarrierCompressions[0], .4498875f, "c après un pas sans contact");
        BitConverter.GetBytes(.6f).CopyTo(snapshot, snapshot.Length - 8);
        bool refused = false;
        try { session.LoadState(snapshot); } catch (InvalidDataException) { refused = true; }
        Check(refused, "c > p refusé au chargement");
    }

    /// <summary>Compression sinusoïdale imposée 0 → 0,8 m, 20 cycles : l'énergie restituée ne dépasse jamais η fois celle de charge.</summary>
    public static void Passive()
    {
        const int hz = 2000, cycles = 20;
        const float eta = .1f;
        TireBarrierDefinition barrier = new("passive", Vector3.Zero, -Vector3.UnitX, Vector3.UnitZ, 5, 2, 1.069826f,
            [0, .5f, .85f, 1], [0, 25000, 85000, 180000], 45000, 10000, .25f, unloadEnergyFraction: eta);
        Particle body = new() { Prescribed = true };
        using PhysicsSession session = new(body, new AdversairesScenarios.ConstantDriver(default), rate: new(hz));
        session.ConfigureTireBarriers([barrier]);
        session.Reset(new(new(-.1f, 0, 0), Quaternion.Identity));
        float previous = 0, peak = 0, restored = 0, loaded = 0;
        for (int cycle = 0; cycle < cycles; cycle++)
        {
            peak = restored = loaded = 0;
            for (int step = 0; step < hz; step++)
            {
                body.Impulse = 0;
                session.Advance();
                float c = session.TireBarrierCompressions[0], p = session.TireBarrierPeaks[0];
                Check(c <= p && c >= 0 && p <= barrier.StrokeMeters, $"c ≤ p au cycle {cycle}, pas {step} (c {c:R}, p {p:R})");
                float delta = c - previous, force = body.Impulse * hz;
                if (delta > 0) loaded += force * delta; else restored += force * -delta;
                previous = c; peak = MathF.Max(peak, c);
            }
            float reference = barrier.EnergyJoules(peak);
            Check(peak > .7f && loaded > 0, $"cycle {cycle} : compression atteinte ({peak:F3} m)");
            Check(restored <= eta * reference * 1.001f + .5f,
                $"cycle {cycle} : restitué {restored:F1} J > η·EL(pic) {eta * reference:F1} J");
            if (cycle == 0) Check(loaded >= .99f * reference, $"cycle 0 : charge {loaded:F1} J < EL(pic) {reference:F1} J (pic {peak:F3}, restitué {restored:F1})");
        }
        Console.WriteLine(FormattableString.Invariant($"  dernier cycle : pic {peak:F3} m, charge {loaded:F0} J, restitué {restored:F0} J"));
    }

    /// <summary>Barrière sans η : impact à 28 m/s, empreinte de 2 000 pas égale à celle du code d'avant le prompt, état inchangé.</summary>
    public static void Legacy()
    {
        const int hz = 2000;
        Particle body = new();
        using PhysicsSession session = new(body, new AdversairesScenarios.ConstantDriver(default), rate: new(hz));
        int baseSize;
        using (PhysicsSession plain = new(new Particle(), new AdversairesScenarios.ConstantDriver(default), rate: new(hz)))
            baseSize = plain.StateSizeBytes;
        session.ConfigureTireBarriers([TireBarrierScenarios.Definition(Vector3.Zero, "legacy")]);
        Check(session.StateSizeBytes == baseSize + sizeof(float), "format d'état sans η inchangé : n flottants");
        session.Reset(new(new(-.22f, 0, 0), Quaternion.Identity));
        body.Velocity = new(28, 0, 0);
        using SolverFingerprintScenarios.BitHasher hasher = new();
        for (int step = 0; step < 2000; step++)
        {
            session.Advance();
            hasher.Frame(new(new(body.Position, Quaternion.Identity, body.Velocity, default, session.TireBarrierCompressions[0], 1)));
        }
        string fingerprint = hasher.Finish();
        Console.WriteLine($"  empreinte {fingerprint}");
        Check(fingerprint == LegacyFingerprint, $"empreinte {fingerprint} différente de la référence {LegacyFingerprint}");
    }

    private sealed class Particle : IVehicleSimulation, IChassisCollisionBody
    {
        public Vector3 Position, Velocity;
        /// <summary>Mouvement imposé (compression 0,4·(1 - cos 2πt) m, période 1 s) : les impulsions sont seulement mesurées.</summary>
        public bool Prescribed;
        public float Impulse;
        private Vector3 _impulse;
        private double _time;
        public int CollisionSphereCount => 1;
        private VehicleFrame Frame => new(new(Position, Quaternion.Identity, Velocity, default, 1000, 1));
        public VehicleFrame Reset(in VehicleSpawn spawn) { Position = spawn.PositionMeters; Velocity = default; _impulse = default; _time = 0; return Frame; }
        public VehicleFrame Step(float dt, in DriverInputs command)
        {
            if (Prescribed)
            {
                _time += dt;
                double phase = 2 * Math.PI * _time;
                Position = new((float)(.4 * (1 - Math.Cos(phase)) - .1), 0, 0);
                Velocity = new((float)(.4 * 2 * Math.PI * Math.Sin(phase)), 0, 0);
            }
            else
            {
                Vector3 next = Velocity + _impulse / 1000;
                Position += .5f * dt * (Velocity + next); Velocity = next;
            }
            _impulse = default;
            return Frame;
        }
        public void GetBoundingSphere(out Vector3 center, out float radius) { center = Position; radius = .1f; }
        public void GetCollisionSphere(int index, out Vector3 center, out float radius, out float friction, out float restitution)
        { center = Position; radius = .1f; friction = restitution = 0; }
        public Vector3 ContactVelocityAt(Vector3 point) => Velocity + _impulse / 1000;
        public float InverseContactMass(Vector3 point, Vector3 direction) => .001f;
        public void ApplyContactImpulse(Vector3 point, Vector3 impulse) { Impulse += MathF.Max(0, -impulse.X); _impulse += impulse; }
    }
}
