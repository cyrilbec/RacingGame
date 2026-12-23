using RacingGame.Physics.Components.Tires;
using RacingGame.Physics.Contracts;

namespace RacingGame.Physics.Tests;

/// <summary>
/// Balayage déterministe de <see cref="DiscreteBrushModel"/> sur les essieux d'une voiture : charge, vitesse (jusqu'à l'inversion), glissements, carrossage,
/// pression, lame d'eau, deux surfaces et hauteur de sol par bande. Il renvoie l'empreinte (FNV-1a sur les bits) de tout ce que le modèle publie : résultat
/// de chaque roue à chaque pas, état de carcasse, de torsion, des brosses et masques de glissement.
/// </summary>
internal static class BrushSweep
{
    /// <summary>Nombre d'appels de <see cref="DiscreteBrushModel.Step"/> pour <paramref name="steps"/> pas : quatre roues par pas.</summary>
    internal static int Calls(int steps) => 4 * steps;

    internal static ulong Run(VehicleSpecs specs, int elements, bool? fast, int steps = 3000)
    {
        bool bands = elements >= PhysicsModelRevision.ElementCount;
        PhysicsModelSpecs physics = specs.PhysicsModel!;
        int ribs = bands ? Math.Max(physics.Front.ContactPatch?.Ribs ?? 1, physics.Rear.ContactPatch?.Ribs ?? 1) : 1;
        float[] carcass = new float[8], twist = new float[4], brush = new float[4 * ribs * 2 * DiscreteBrushModel.MaxElements];
        int[] mask = new int[4 * ribs];
        DiscreteBrushModel model = new(carcass, twist, brush, mask, elements, ribs, bands, fast);
        SurfacePhysicsProfile dry = specs.TarmacDryProfile, wet = specs.TarmacWetProfile;
        TireSurfaceContact[] one = [new() { Weight = 1f, Profile = dry, GripScale = 1f, Paved = true }];
        TireSurfaceContact[] two = [new() { Weight = .7f, Profile = dry, GripScale = .95f, Paved = true }, new() { Weight = .3f, Profile = wet, GripScale = .8f, Paved = true }];
        float[] lanes = new float[3], ground = new float[Math.Max(ribs, 1)], rows = new float[Math.Max(ribs, 1) * 2];
        ulong hash = 14695981039346656037UL;
        void Mix(float value) => hash = (hash ^ BitConverter.SingleToUInt32Bits(value)) * 1099511628211UL;
        void MixInt(int value) => hash = (hash ^ (uint)value) * 1099511628211UL;
        for (int s = 0; s < steps; s++)
        {
            float t = s * .001f;
            bool wetPatch = (s / 700) % 2 == 1;
            for (int wheel = 0; wheel < 4; wheel++)
            {
                bool front = wheel < 2;
                PhysicsModelAxleSpecs axle = front ? physics.Front : physics.Rear;
                TireModelSettings tire = specs.GetTireModel(front);
                float phase = wheel * .9f;
                float load = 3600f + 2400f * MathF.Sin(6.2832f * t / 1.3f + phase);
                float tread = 42f * MathF.Sin(6.2832f * t / 6.1f) + 8f * MathF.Sin(6.2832f * t / .7f + phase);
                if (s % 1500 > 1380) tread = .02f * MathF.Sin(t);
                float slip = 14f * MathF.Sin(6.2832f * t / .9f + phase), lateral = 9f * MathF.Sin(6.2832f * t / 1.7f + 2f * phase);
                float camber = .03f + .05f * MathF.Sin(6.2832f * t / 2.3f + phase), lift = MathF.Max(0f, .5f * MathF.Sin(6.2832f * t / 5f));
                float pressure = .08f * MathF.Sin(6.2832f * t / 3.1f), yaw = .5f * MathF.Sin(6.2832f * t / 1.1f);
                for (int l = 0; l < 3; l++) lanes[l] = 88f + 32f * MathF.Sin(6.2832f * t / 4f + l + phase);
                ReadOnlySpan<TireSurfaceContact> surfaces = wetPatch ? two : one;
                bool perRib = ribs > 1 && axle.ContactPatch?.GroundHeightPerRib == true && s % 3 != 0;
                if (perRib)
                {
                    float sum = 0f;
                    for (int b = 0; b < ribs; b++) sum += ground[b] = 1f + .5f * MathF.Sin(t * 3f + b + phase);
                    for (int b = 0; b < ribs; b++)
                    {
                        ground[b] /= sum;
                        float w = .5f + .5f * MathF.Sin(t + b);
                        rows[b * surfaces.Length] = surfaces.Length == 2 ? w : 1f;
                        if (surfaces.Length == 2) rows[b * 2 + 1] = 1f - w;
                    }
                }
                TireTangentInput input = new(surfaces, load, tread, lateral, tread, slip, camber, .96f, lift, .0004f * MathF.Sin(t * 9f), .001f,
                    specs.WheelRadius(front), 285_000f, front, pressure, tire.WidthMeters, yaw, bands && axle.LocalFriction is not null ? lanes : default, tire,
                    perRib ? ground.AsSpan(0, ribs) : default, perRib ? rows.AsSpan(0, ribs * surfaces.Length) : default);
                TangentResult r = model.Step(wheel, in input, axle);
                Mix(r.ForceX); Mix(r.ForceY); Mix(r.AligningMoment); Mix(r.TwistMoment); Mix(r.PneumaticTrail); Mix(r.Saturation); Mix(r.LimitX); Mix(r.LimitY);
                Mix(r.LongitudinalCarcass); Mix(r.LateralCarcass); Mix(r.RollingCoefficient); Mix(r.LaneShare0); Mix(r.LaneShare1); Mix(r.LaneShare2);
            }
            foreach (float v in carcass) Mix(v);
            foreach (float v in twist) Mix(v);
            foreach (float v in brush) Mix(v);
            foreach (int m in mask) MixInt(m);
        }
        return hash;
    }
}
