using RacingGame.Physics;
using System.Numerics;
using RacingGame.Physics.Contracts;
using RacingGame.Physics.Track;

namespace RacingGame.Harness;

public sealed partial class FfbPhysicsScenarios
{
    public void Relief()
    {
        Check("bosse", [(-.3f, 0f), (0f, 0f), (.32f, .08f), (.64f, 0f), (.95f, 0f)]);
        Check("arete", [(-.25f, 0f), (0f, 0f), (.045f, .07f), (.4f, .07f), (.85f, 0f)]);
        Check("orniere", [(-.2f, 0f), (0f, 0f), (.27f, -.065f), (.65f, -.065f), (.98f, 0f)]);
        CheckSeam();
        if (Hz == 400) SmallRelief();

        void Check(string name, (float X, float Height)[] profile)
        {
            Transient coarse = PassOver(name, profile, Dt);
            Transient fine = PassOver(name + "_800hz", profile, Dt * .5f);
            Console.WriteLine($"  {name} : pic de couple net {coarse.PeakNm:F2}/{fine.PeakNm:F2} N·m, durée équivalente {1000 * coarse.DurationSeconds:F0}/{1000 * fine.DurationSeconds:F0} ms, décalage charge AVG {1000 * coarse.LoadToTorqueSeconds:F0}/{1000 * fine.LoadToTorqueSeconds:F0} ms ({Hz}/{2 * Hz} Hz)");
            Require(coarse.PeakNm > .1f && fine.PeakNm > .1f && coarse.ExcitedWheelIsTarget && fine.ExcitedWheelIsTarget,
                $"{name} : le relief doit produire un pic sous la roue exposée");
            Require(MathF.Abs(coarse.LoadToTorqueSeconds) < .12f && MathF.Abs(fine.LoadToTorqueSeconds) < .12f,
                $"{name} : le pic de couple doit coïncider avec le transitoire de charge");
            Require(Comparable(coarse.PeakNm, fine.PeakNm, .60f) &&
                Comparable(coarse.DurationSeconds, fine.DurationSeconds, .60f) &&
                MathF.Abs(coarse.PeakSeconds - fine.PeakSeconds) < .08f,
                $"{name} : sensibilité excessive du transitoire au pas");
        }

        void CheckSeam()
        {
            Transient seam = PassOver("joint_triangles", [(-.32f, 0f), (0f, 0f), (.32f, 0f), (.64f, 0f)], Dt);
            Console.WriteLine($"  joint coplanaire : écart maximal {seam.PeakNm:F4} N·m par rapport au plan");
            Require(seam.PeakNm < .02f, "une jonction coplanaire ne doit introduire aucun à-coup mesurable");
        }
    }

    public void Landing()
    {
        Transient coarse = Drop("reception", Dt);
        Transient fine = Drop("reception_800hz", Dt * .5f);
        Console.WriteLine($"  réception : pic {coarse.PeakNm:F2}/{fine.PeakNm:F2} N·m, durée équivalente {1000 * coarse.DurationSeconds:F0}/{1000 * fine.DurationSeconds:F0} ms, du premier contact au pic {1000 * coarse.LoadToTorqueSeconds:F0}/{1000 * fine.LoadToTorqueSeconds:F0} ms ({Hz}/{2 * Hz} Hz)");
        Require(coarse.PeakNm > .2f && fine.PeakNm > .2f &&
            coarse.LoadToTorqueSeconds is >= 0f and <= .15f && fine.LoadToTorqueSeconds is >= 0f and <= .15f,
            "le pic de couple doit suivre le premier contact avant");
        Require(Comparable(coarse.PeakNm, fine.PeakNm, .65f) &&
            Comparable(coarse.DurationSeconds, fine.DurationSeconds, .65f) &&
            MathF.Abs(coarse.PeakSeconds - fine.PeakSeconds) < .05f,
            "sensibilité excessive de la réception au pas");
    }

    private Transient PassOver(string name, (float X, float Height)[] profile, float dt)
        => PassOver(name, profile, dt, 9f, true, 0f, false);

    private Transient PassOver(string name, (float X, float Height)[] profile, float dt, float testSpeed,
        bool leftSide, float phaseFraction, bool symmetric, bool cornering = false, bool recordFlatTrace = false)
    {
        VehicleSpecs specs = WithoutSyntheticRoughness(vehicle);
        ITrackQuery flat = new FlatTrack(SurfaceType.TarmacDry);
        VehicleSpawn spawn = StaticSpawn(in specs);
        Trial baseline = new(specs, flat, spawn, recordFlatTrace ? $"{name}_plat" : "", recordFlatTrace ? trace : null);
        Trial actual = new(specs, flat, spawn, name, recordFlatTrace ? null : trace);
        baseline.Accelerate(testSpeed, testSpeed > 12f ? 12f : 6f);
        const float cornerRadius = 24f;
        Vector2 cornerCenter = XY(baseline.Frame.State.PositionMeters) + new Vector2(0f, cornerRadius);
        float featureX = baseline.Frame.State.PositionMeters.X + specs.FrontAxleOffsetMeters + 2f + testSpeed * dt * phaseFraction;
        DriverInputs command = new() { RequestedGear = 1, Clutch = 1f };
        int sampleCount = (int)MathF.Round(.58f / dt);
        float[] baselineTorque = new float[sampleCount], actualTorque = new float[sampleCount];
        float[] baselineLeftLoad = new float[sampleCount], baselineRightLoad = new float[sampleCount];
        float[] actualLeftLoad = new float[sampleCount], actualRightLoad = new float[sampleCount];
        for (int i = 0; i < sampleCount; i++)
        {
            if (cornering) CircleStep(baseline, cornerCenter, cornerRadius, testSpeed, 1f);
            else baseline.Step(in command, dt);
            baselineTorque[i] = baseline.Torque;
            baselineLeftLoad[i] = baseline.Telemetry.FrontLeft.NormalLoadNewtons;
            baselineRightLoad[i] = baseline.Telemetry.FrontRight.NormalLoadNewtons;
        }
        if (recordFlatTrace && trace is { } ffbTrace) actual.AttachTrace(ffbTrace, name);
        actual.Accelerate(testSpeed, testSpeed > 12f ? 12f : 6f);
        actual.SetTrack(TriangulatedStrip(featureX, profile, leftSide, symmetric));
        for (int i = 0; i < sampleCount; i++)
        {
            if (cornering) CircleStep(actual, cornerCenter, cornerRadius, testSpeed, 1f);
            else actual.Step(in command, dt);
            actualTorque[i] = actual.Torque;
            actualLeftLoad[i] = actual.Telemetry.FrontLeft.NormalLoadNewtons;
            actualRightLoad[i] = actual.Telemetry.FrontRight.NormalLoadNewtons;
        }
        float peak = 0f, peakTime = 0f, area = 0f, loadPeakTime = 0f, leftLoadPeak = 0f, rightLoadPeak = 0f, backgroundTorque = 0f;
        for (int i = 0; i < sampleCount; i++)
        {
            float t = (i + 1) * dt;
            backgroundTorque += MathF.Abs(baselineTorque[i]);
            float torque = MathF.Abs(actualTorque[i] - baselineTorque[i]);
            area += torque * dt;
            if (torque > peak)
            {
                peak = torque;
                peakTime = t;
            }
            float leftLoad = MathF.Abs(actualLeftLoad[i] - baselineLeftLoad[i]);
            float rightLoad = MathF.Abs(actualRightLoad[i] - baselineRightLoad[i]);
            float targetLoad = symmetric ? MathF.Max(leftLoad, rightLoad) : leftSide ? leftLoad : rightLoad;
            if (targetLoad > leftLoadPeak)
            {
                leftLoadPeak = targetLoad;
                loadPeakTime = t;
            }
            rightLoadPeak = MathF.Max(rightLoadPeak, symmetric ? MathF.Min(leftLoad, rightLoad) : leftSide ? rightLoad : leftLoad);
        }
        return new Transient(peak, peakTime, area / MathF.Max(peak, 1e-6f), peakTime - loadPeakTime,
            symmetric ? leftLoadPeak > 100f && Comparable(leftLoadPeak, rightLoadPeak, .65f)
                : leftLoadPeak > 100f && leftLoadPeak > rightLoadPeak * 1.25f, leftLoadPeak,
            backgroundTorque / sampleCount);
    }

    private Transient Drop(string name, float dt)
    {
        VehicleSpecs specs = WithoutSyntheticRoughness(vehicle);
        Quaternion roll = Quaternion.CreateFromAxisAngle(Vector3.UnitX, -.10f);
        Trial trial = new(specs, new FlatTrack(SurfaceType.TarmacDry), StaticSpawn(in specs, .40f, roll), name, trace);
        DriverInputs command = new() { RequestedGear = 1, SteeringWheelAngleRad = 1.9f, Clutch = 1f };
        float firstContact = -1f, peak = 0f, peakTime = 0f, area = 0f;
        for (int tick = 1; tick <= (int)MathF.Round(.70f / dt); tick++)
        {
            trial.Step(in command, dt);
            float t = tick * dt;
            bool frontContact = trial.Telemetry.FrontLeft.HasContact || trial.Telemetry.FrontRight.HasContact;
            if (frontContact && firstContact < 0f) firstContact = t;
            if (!frontContact)
                Require(trial.Telemetry.FrontLeft.SteeringPivotMomentNm == 0f &&
                    trial.Telemetry.FrontRight.SteeringPivotMomentNm == 0f, "les pivots ne doivent recevoir aucun moment de contact en l’air");
            if (firstContact < 0f || t - firstContact > .22f) continue;
            float magnitude = MathF.Abs(trial.Torque);
            area += magnitude * dt;
            if (magnitude <= peak) continue;
            peak = magnitude;
            peakTime = t;
        }
        Require(firstContact > .10f, "absence de phase aérienne ou de retour en appui avant");
        return new Transient(peak, peakTime, area / MathF.Max(peak, 1e-6f), peakTime - firstContact, false);
    }

    private static FlatBvhTrackQuery TriangulatedStrip(float startX, (float X, float Height)[] profile,
        bool leftSide = true, bool symmetric = false, float extentMeters = 50f)
    {
        List<TrackTriangle> triangles = [];
        (float X, float Height)[] points = [(-extentMeters, 0f), .. profile, (extentMeters, 0f)];
        for (int i = 1; i < points.Length; i++)
        {
            (float x0, float z0) = points[i - 1];
            (float x1, float z1) = points[i];
            float a = startX + x0, b = startX + x1;
            bool negativeSideRaised = symmetric || !leftSide;
            bool positiveSideRaised = symmetric || leftSide;
            AddQuad(new(a, -10f, negativeSideRaised ? z0 : 0f), new(b, -10f, negativeSideRaised ? z1 : 0f),
                new(a, -.25f, negativeSideRaised ? z0 : 0f), new(b, -.25f, negativeSideRaised ? z1 : 0f));
            AddQuad(new(a, -.25f, z0), new(b, -.25f, z1), new(a, .25f, z0), new(b, .25f, z1));
            AddQuad(new(a, .25f, positiveSideRaised ? z0 : 0f), new(b, .25f, positiveSideRaised ? z1 : 0f),
                new(a, 10f, positiveSideRaised ? z0 : 0f), new(b, 10f, positiveSideRaised ? z1 : 0f));
        }
        return new FlatBvhTrackQuery(triangles.ToArray());

        void AddQuad(Vector3 a, Vector3 b, Vector3 c, Vector3 d)
        {
            triangles.Add(new TrackTriangle(a, b, c, SurfaceMaterialId.Asphalt, 1f));
            triangles.Add(new TrackTriangle(c, b, d, SurfaceMaterialId.Asphalt, 1f));
        }
    }

    private static bool Comparable(float first, float second, float ratio) =>
        MathF.Min(first, second) >= ratio * MathF.Max(first, second);

    private void SmallRelief()
    {
        (float X, float Height)[] Rounded(float height, float length)
        {
            (float X, float Height)[] points = new (float, float)[9];
            for (int i = 0; i < points.Length; i++)
            {
                float x = -length * .5f + length * i / (points.Length - 1);
                points[i] = (x, height * .5f * (1f + MathF.Cos(MathF.PI * x / (length * .5f))));
            }
            return points;
        }

        foreach (float heightMm in new[] { 5f, 10f, 20f })
        foreach (float lengthCm in new[] { 10f, 25f, 40f })
        {
            Transient result = PassOver($"petite_bosse_{heightMm:0}_{lengthCm:0}_9mps_AVG", Rounded(heightMm / 1000f, lengthCm / 100f), 1f / 400f,
                9f, true, 0f, false, recordFlatTrace: true);
            Console.WriteLine($"  petite bosse {heightMm:0} mm/{lengthCm:0} cm à 9 m/s AVG : Δcharge {result.LoadPeakNewtons:F0} N, pic brut {result.PeakNm:F3} N·m, aire/pic {result.DurationSeconds * 1000f:F1} ms, délai charge→couple {result.LoadToTorqueSeconds * 1000f:F1} ms");
            Require(result.PeakNm > .01f && result.ExcitedWheelIsTarget,
                $"la petite bosse arrondie {heightMm:0} mm/{lengthCm:0} cm doit atteindre la roue AVG et le couple brut");
        }

        foreach (bool leftSide in new[] { true, false })
        foreach (float phase in new[] { 0f, .5f })
        {
            Transient result = PassOver($"petite_bosse_10_25_{(leftSide ? "AVG" : "AVD")}_phase{phase:0.0}", Rounded(.010f, .25f), 1f / 400f,
                20f, leftSide, phase, false, recordFlatTrace: true);
            Console.WriteLine($"  10 mm/25 cm à 20 m/s {(leftSide ? "AVG" : "AVD")}, phase {phase:0.0} pas : Δcharge {result.LoadPeakNewtons:F0} N, pic brut {result.PeakNm:F3} N·m");
            Require(result.PeakNm > .01f && result.ExcitedWheelIsTarget,
                "à 20 m/s, le relief doit rester localisé sur la roue avant exposée malgré la phase d’échantillonnage");
        }

        Transient flatSymmetry = PassOver("petite_bosse_symetrique_10_25", Rounded(.010f, .25f), 1f / 400f,
            9f, true, 0f, true, recordFlatTrace: true);
        Console.WriteLine($"  relief symétrique 10 mm/25 cm à 9 m/s : Δcharge équilibrée {flatSymmetry.LoadPeakNewtons:F0} N, écart de couple brut {flatSymmetry.PeakNm:F3} N·m");
        Require(flatSymmetry.ExcitedWheelIsTarget && flatSymmetry.PeakNm < .5f,
            "un relief symétrique doit charger les deux roues avant sans créer un couple de direction important");

        Transient corner = PassOver("petite_bosse_10_25_en_virage", Rounded(.010f, .25f), 1f / 400f,
            9f, true, .5f, false, true, true);
        Console.WriteLine($"  10 mm/25 cm en virage à 9 m/s : effort de fond {corner.BackgroundTorqueNm:F2} N·m, détail brut {corner.PeakNm:F3} N·m, Δcharge {corner.LoadPeakNewtons:F0} N");
        Require(corner.PeakNm > .01f && corner.ExcitedWheelIsTarget,
            "la petite bosse sous une roue doit rester lisible pendant l’appui en virage");

        foreach (int rate in new[] { 400, 800, 1000, 2000 })
        foreach (bool leftSide in new[] { true, false })
        {
            Transient result = PassOver($"petite_bosse_10_25_{rate}hz_{(leftSide ? "AVG" : "AVD")}", Rounded(.010f, .25f), 1f / rate,
                9f, leftSide, .5f, false, recordFlatTrace: true);
            Console.WriteLine($"  10 mm/25 cm à 9 m/s {(leftSide ? "AVG" : "AVD")}, phase 0.5 pas, {rate} Hz : Δcharge {result.LoadPeakNewtons:F0} N, pic brut {result.PeakNm:F3} N·m");
            Require(result.PeakNm > .01f && result.ExcitedWheelIsTarget,
                $"à {rate} Hz, le relief doit rester localisé sur la roue avant exposée");
        }
    }

    private readonly record struct Transient(float PeakNm, float PeakSeconds, float DurationSeconds,
        float LoadToTorqueSeconds, bool ExcitedWheelIsTarget, float LoadPeakNewtons = 0f, float BackgroundTorqueNm = 0f);
}
