using System.Numerics;
using RacingGame.Host.Presentation;
using RacingGame.Physics.Presentation;

namespace RacingGame.Harness;

/// <summary>Simulated drops on the windscreen : spray, centrifuge and blade.</summary>
public static partial class WindscreenDropScenarios
{
    /// <summary>Spray received without rain: the water on the glass grows during the spray and is 0 without spray.</summary>
    public static void SprayReceived()
    {
        static double Water(WindscreenWater water) => water.Drops!.VolumeOnGlass() + water.Drops.EdgeLostVolume;
        static WindscreenWater Fresh() => new(new WindscreenWaterSpecs(), 1, Glass, Dynamic);
        float[] angles = [0f];
        int steps = (int)MathF.Round(2f / H);

        WindscreenWater dry = Fresh();
        Require(Water(dry) == 0, "gerbe : eau sur la vitre au départ non nulle");
        for (int i = 0; i < steps; i++) dry.Step(H, 0f, Vector3.Zero, Rest, angles, 0f, 0f, 0f);
        Require(Water(dry) == 0, $"gerbe : eau sans gerbe ni pluie {Water(dry):G4} (0 attendu)");

        WindscreenWater water = Fresh();
        for (int i = 0; i < steps / 2; i++) water.Step(H, 0f, Vector3.Zero, Rest, angles, 0f, 0f, .04f);
        double oneSecond = Water(water);
        for (int i = steps / 2; i < steps; i++) water.Step(H, 0f, Vector3.Zero, Rest, angles, 0f, 0f, .04f);
        double twoSeconds = Water(water);
        Require(oneSecond > 0, $"gerbe : eau sur la vitre {oneSecond:G4} après 1 s de gerbe (positive attendue)");
        Require(twoSeconds > oneSecond, $"gerbe : eau sur la vitre {twoSeconds:G4} après 2 s, {oneSecond:G4} après 1 s (croissance attendue)");
        for (int i = 0; i < steps; i++) water.Step(H, 0f, Vector3.Zero, Rest, angles, 0f, 0f, 0f);
        double afterSpray = Water(water);
        Require(double.IsFinite(afterSpray) && afterSpray >= 0, $"gerbe : eau après la gerbe {afterSpray:G4}");
    }

    /// <summary>Blade bead, hand-over at a reversal or stop, film residue, streaks, centrifugal transport.</summary>
    public static void Blade()
    {
        WindscreenDrops d = new(BladeGlass, Dynamic);
        Require(d.Add(new Vector2(.692676f, .322656f), V16) == 0, "Add de la goutte du balai");
        double total = d.VolumeOnGlass();
        Sweep(d, 72, Triangle);
        Require(d.Count == 0, $"t = 0,30 s : Count {d.Count} (0 attendu)");
        Near("t = 0,30 s : bourrelet", d.BladeBeadVolume(0), V16, 1e-6);

        WindscreenDrops e = new(BladeGlass, Dynamic);
        e.Add(new Vector2(.692676f, .322656f), V16);
        float[] a = new float[1];
        for (int k = 0; k < 240; k++)
        {
            a[0] = Triangle((k + 1) * (double)H);
            e.Step(H, 0f, Vector3.Zero, Rest, a, 0f);
            Near($"conservation à l'appel {k + 1}", e.VolumeOnGlass(), total, 1e-6);
            if (k + 1 != 122) continue;
            Require(e.BladeBeadVolume(0) == 0f, $"t = 0,51 s : bourrelet {e.BladeBeadVolume(0):G4} (0 attendu)");
            bool found = false;
            for (int i = 0; i < e.Count; i++)
            {
                float phi = Polar(e.X[i], e.Y[i]).Y;
                found |= phi > 1.5f && phi < 1.6f;
            }
            Require(found, "t = 0,51 s : aucune goutte déposée à φ ∈ ]1,5 ; 1,6[");
        }

        WindscreenDrops outside = new(BladeGlass, Dynamic);
        outside.Add(new Vector2(.473169f, .118164f), V16);
        outside.Add(new Vector2(.875598f, .493065f), V16);
        Sweep(outside, 240, Triangle);
        Require(outside.Count == 2
            && BitConverter.SingleToInt32Bits(outside.X[0]) == BitConverter.SingleToInt32Bits(.473169f)
            && BitConverter.SingleToInt32Bits(outside.Y[0]) == BitConverter.SingleToInt32Bits(.118164f)
            && BitConverter.SingleToInt32Bits(outside.X[1]) == BitConverter.SingleToInt32Bits(.875598f)
            && BitConverter.SingleToInt32Bits(outside.Y[1]) == BitConverter.SingleToInt32Bits(.493065f),
            "gouttes hors couronne : position modifiée");

        WindscreenDrops film = new(BladeGlass, Dynamic);
        film.Film.Fill(2e-5f);
        Sweep(film, 120, Triangle);
        int nx = film.Film.CellsX, ny = film.Film.CellsY;
        float dx = 1.4f / nx, dy = .8f / ny;
        float worst = 0f, far = 0f, farDistance = float.MaxValue;
        for (int j = 0; j < ny; j++)
        for (int i = 0; i < nx; i++)
        {
            float cx = (i + .5f) * dx, cy = (j + .5f) * dy;
            Vector2 p = Polar(cx, cy);
            if (p.X >= .17f && p.X <= .58f && p.Y >= .1f && p.Y <= 1.4f) worst = MathF.Max(worst, film.Film.Thickness[j * nx + i]);
            float dist = (new Vector2(cx, cy) - new Vector2(1.3f, .7f)).LengthSquared();
            if (dist < farDistance) { farDistance = dist; far = film.Film.Thickness[j * nx + i]; }
        }
        Require(worst <= 4e-6f, $"film essuyé : épaisseur max {worst:G4} m (≤ 4e-6 attendu)");
        Require(far >= 1.9e-5f, $"film hors couronne : {far:G4} m (≥ 1,9e-5 attendu)");
        float lo = float.MaxValue, hi = 0f;
        for (float r = .2f; r <= .55f; r += .005f)
        {
            float h = film.Film.ThicknessAt(Pivot.X + r * MathF.Cos(.75f), Pivot.Y + r * MathF.Sin(.75f));
            lo = MathF.Min(lo, h); hi = MathF.Max(hi, h);
        }
        Require(lo > 0f && hi / lo > 2f, $"stries : max/min des résidus {hi:G4}/{lo:G4} (> 2 attendu)");

        WindscreenDrops stop = new(BladeGlass, Dynamic);
        stop.Film.Fill(2e-5f);
        Sweep(stop, 61, t => MathF.Min(3f * (float)t, .75f));
        Require(stop.BladeBeadVolume(0) == 0f && stop.Count > 0,
            $"arrêt : bourrelet {stop.BladeBeadVolume(0):G4}, Count {stop.Count} (0 et > 0 attendus)");

        double Spin(float mobility)
        {
            WindscreenDrops r = new(BladeGlass, Dynamic with { BeadMobilitySeconds = mobility });
            r.Film.Fill(2e-5f);
            Sweep(r, 72, t => MathF.Min(3f * (float)t, .9f));
            return Barycenter(r.BeadBins(0));
        }
        double withMobility = Spin(.01f), without = Spin(0f);
        Require(withMobility - without >= .1, $"centrifuge : barycentre {withMobility:G4} contre {without:G4} (écart ≥ 0,1 attendu)");
    }
}
