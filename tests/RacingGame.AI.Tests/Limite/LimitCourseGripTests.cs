using System.Numerics;
using RacingGame.AI.Limit;
using RacingGame.Physics.Contracts;
using RacingGame.Session;
using RacingGame.Tests.Support;
using Xunit;

namespace RacingGame.AI.Tests.Limite;

/// <summary>Profils partagés par rangées d'adhérence, lecture, parts du pilote et de la piste, sur un anneau de synthèse.</summary>
public sealed class LimitCourseGripTests
{
    private const string Car = "porsche_992_gt3_cup";
    /// <summary>Empreinte (FNV-1a) des positions et pédales d'un tour d'ovale avec l'ancien constructeur, relevée avant l'ajout de LimitCourse.</summary>
    private const uint OvalLapHash = 2400731239;
    private static readonly StageSetup Oval = SyntheticStage.Oval();
    private static readonly DrivableCorridor Corridor = new(Oval, new CorridorOptions { EdgeMarginMeters = 1f });
    private static readonly LimitUse Use = new(.7f, .6f, .8f);
    private static readonly LimitPath Path = new(RacingLine.Constant(Corridor, 0f));

    private static LimitCourse Rows(Func<int, int, float> value)
    {
        float[][] speeds = new float[LimitCourse.GripRows.Length * LimitCourse.BrakeRows.Length][];
        for (int g = 0; g < LimitCourse.GripRows.Length; g++)
            for (int b = 0; b < LimitCourse.BrakeRows.Length; b++) speeds[g * LimitCourse.BrakeRows.Length + b] = [.. Enumerable.Repeat(value(g, b), Path.Count)];
        return new LimitCourse(Path, LimitFixtures.Envelope(), Use, speeds);
    }

    [Fact(DisplayName = "Course : lecture entre deux rangées d'adhérence, sous la dernière rangée en racine, une seule rangée à 1 et au-delà")]
    public void Reads_between_grip_rows()
    {
        LimitCourse course = Rows((g, _) => g < 6 ? 50f - 2f * g : 30f);
        Assert.Equal(49f, course.ReadSpeed(3.5f, .95f, 1f), 3);
        Assert.Equal(50f, course.ReadSpeed(3.5f, 1f, 1f), 3);
        Assert.Equal(50f, course.ReadSpeed(3.5f, 1.3f, 1f), 3);
        Assert.Equal(30f, course.ReadSpeed(3.5f, .3f, 1f), 3);
        Assert.Equal(21.213f, course.ReadSpeed(3.5f, .15f, 1f), 3);
        Assert.Equal(44f, course.ReadSpeed(0f, .7f, 1f), 3);
    }

    [Fact(DisplayName = "Course : lecture entre deux rangées de freins, puis entre deux positions, la piste étant fermée")]
    public void Reads_between_brake_rows_and_stations()
    {
        LimitCourse course = Rows((_, b) => 50f - b);
        Assert.Equal(48.5f, course.ReadSpeed(0f, 1f, .775f), 3);
        Assert.Equal(50f, course.ReadSpeed(0f, 1f, 1f), 3);
        Assert.Equal(46f, course.ReadSpeed(0f, 1f, .4f), 3);
        Assert.Equal(46.5f, course.ReadSpeed(0f, .9f, .475f), 3);
        float[][] ramp = [.. Enumerable.Range(0, LimitCourse.GripRows.Length * LimitCourse.BrakeRows.Length).Select(_ => Enumerable.Range(0, Path.Count).Select(i => (float)i).ToArray())];
        LimitCourse sloped = new(Path, LimitFixtures.Envelope(), Use, ramp);
        Assert.Equal(10.25f, sloped.ReadSpeed(10.25f, 1f, 1f), 3);
        Assert.Equal((Path.Count - 1f) / 2f, sloped.ReadSpeed(Path.Count - .5f, 1f, 1f), 3);
    }

    [Fact(DisplayName = "Course : le tour dure plus quand l'adhérence baisse, rangée après rangée ; l'écart d'une rangée redonne sa part")]
    public void Lap_grows_as_grip_falls()
    {
        VehicleSpecs specs = TestVehicles.Specs(Car);
        LimitCourse course = new(Path, LimitFixtures.Envelope(), Use, default, default);
        Assert.Equal(LimitCourse.GripRows.Length, course.GripCount);
        for (int g = 1; g < LimitCourse.GripRows.Length; g++) Assert.True(course.LapSeconds(g) > course.LapSeconds(g - 1), $"rangée {g}");
        Assert.Equal(LimitProfile.LapSeconds(LimitProfile.Compute(Path, LimitFixtures.Envelope(), Use), Path.StepMeters), course.LapSeconds(0), 3);
        Assert.Equal(1f, course.ShareForGap(0f), 3);
        for (int g = 1; g < LimitCourse.GripRows.Length; g++)
            Assert.Equal(LimitCourse.GripRows[g], course.ShareForGap(course.LapSeconds(g) / course.LapSeconds(0) - 1f), 3);
        Assert.Equal(.3f, course.ShareForGap(5f), 3);
        Assert.Equal(1, new LimitCourse(Path, LimitFixtures.Envelope(), Use, default, default, allGrips: false).GripCount);
        Assert.NotNull(specs.ForwardGearRatios);
    }

    [Fact(DisplayName = "Profil : la poussée ne se compose pas avec l'adhérence à haute vitesse, la poussée de l'hybride s'ajoute à celle de l'adhérence")]
    public void Throttle_is_held_by_power_at_speed_and_boost_adds()
    {
        LimitEnvelopeData data = LimitFixtures.Data() with { DriveMps2 = [8f, 4f, 1f] };
        LimitEnvelope envelope = new(data);
        const int count = 400;
        float[] zeros = new float[count], steps = Enumerable.Repeat(2f, count).ToArray();
        float[] Run(float grip, float boostValue, float start)
        {
            float[] speed = Enumerable.Repeat(80f, count).ToArray();
            speed[0] = start;
            float[] boost = Enumerable.Repeat(boostValue, count).ToArray();
            LimitProfile.Course straight = new(zeros, steps, zeros, zeros, zeros);
            LimitProfile.Propagate(speed, in straight, envelope, new LimitUse(1f, 1f, 1f), default, boost, grip);
            return speed;
        }
        // Le freinage, lui, suit l'adhérence : seule la poussée avant le premier point de freinage se compare.
        float[] full = Run(1f, 0f, 45f), reduced = Run(.7f, 0f, 45f);
        Assert.Equal(full[..150], reduced[..150]);
        float[] slowFull = Run(1f, 0f, 20f), slowReduced = Run(.7f, 0f, 20f);
        Assert.True(slowReduced[10] < slowFull[10] - .3f, $"{slowReduced[10]} contre {slowFull[10]}");
        float[] boosted = Run(.7f, 1.5f, 20f);
        Assert.True(boosted[10] > slowReduced[10] + .3f, $"{boosted[10]} contre {slowReduced[10]}");
        Assert.Equal(Run(1f, 1.5f, 20f), Run(1f, 1.5f, 20f));
    }

    [Fact(DisplayName = "Profil : à adhérence 1, chaque station garde son bit ; moins d'adhérence ralentit les virages")]
    public void Profile_at_full_grip_is_unchanged()
    {
        LimitEnvelope envelope = LimitFixtures.Envelope();
        float[] plain = LimitProfile.Compute(Path, envelope, Use), full = LimitProfile.Compute(Path, envelope, Use, default, default, default, 1f), wet = LimitProfile.Compute(Path, envelope, Use, default, default, default, .6f);
        Assert.Equal(plain, full);
        Assert.True(wet.Min() < plain.Min() * .85f, $"{wet.Min()} contre {plain.Min()}");
        Assert.True(wet.Zip(plain).All(p => p.First <= p.Second + 1e-3f));
    }

    [Fact(DisplayName = "Commande : l'angle d'état établi sous μ vaut μ fois celui du sec à charges divisées")]
    public void Steady_state_scales_with_the_track()
    {
        LimitEnvelope envelope = LimitFixtures.Envelope();
        LimitControl.Steady(envelope, .3f, 40f, 0f, 7.5f, out float steer, out float slip);
        Assert.Equal(.018f, steer, 3);
        Assert.Equal(-.04f * .3f, slip, 3);
        LimitControl.Steady(envelope, .2f, 40f, 0f, 3f, out steer, out _);
        Assert.Equal(.012f, steer, 3);
        LimitControl.Steady(envelope, .2f, 40f, 0f, -3f, out steer, out _);
        Assert.Equal(-.012f, steer, 3);
        LimitControl.Steady(envelope, 1f, 40f, 0f, 7.5f, out steer, out _);
        envelope.SteadyState(40f, 0f, 7.5f, out float dry, out _);
        Assert.Equal(dry, steer);
    }

    [Fact(DisplayName = "Commande : limite latérale et plage longitudinale suivent la similitude, la poussée reste bornée par μ×D")]
    public void Limits_scale_with_the_track()
    {
        LimitEnvelope envelope = LimitFixtures.Envelope();
        Assert.Equal(.3f * LimitFixtures.Lateral, LimitControl.LateralLimit(envelope, .3f, 40f, 0f), 3);
        Assert.Equal(.5f * envelope.LateralLimit(40f, -6f), LimitControl.LateralLimit(envelope, .5f, 40f, -3f), 3);
        LimitControl.Range(envelope, LimitFixtures.Drive, .5f, 40f, 3f, out float braking, out float drive);
        envelope.LongitudinalRange(40f, 6f, out float dryBraking, out float dryDrive);
        Assert.Equal(.5f * dryBraking, braking, 3);
        Assert.Equal(MathF.Min(dryDrive, .5f * LimitFixtures.Drive), drive, 3);
        Assert.Equal(.5f * LimitFixtures.Drive, drive, 3);
        LimitControl.Range(envelope, LimitFixtures.Drive, 1f, 40f, 3f, out braking, out drive);
        envelope.LongitudinalRange(40f, 3f, out float b, out float d);
        Assert.Equal((b, d), (braking, drive));
    }

    private static uint Hash(LimitControl control, in VehicleSpecs specs)
    {
        AiDriver driver = LimitControlTests.NewDriver(in specs, control);
        uint hash = 2166136261;
        void Mix(float value) => hash = (hash ^ (uint)BitConverter.SingleToInt32Bits(value)) * 16777619;
        StintRun run = LapSimulation.RunStint(Oval, in specs, driver, 1, 1, new LapRunOptions
        {
            OpponentModel = true, TireStart = TireStartConditions.Optimal(in specs, 20f),
            StepObserver = step => { Mix(step.Vehicle.State.PositionMeters.X); Mix(step.Vehicle.State.PositionMeters.Y); Mix(control.ThrottleCommand); Mix(control.BrakeCommand); },
        });
        Assert.False(run.Lost);
        return hash;
    }

    [Fact(DisplayName = "Pilote : à ρ = μ = 1, tour d'ovale au bit près de l'ancien constructeur, avec ou sans course partagée")]
    public void Full_shares_keep_the_old_lap()
    {
        VehicleSpecs specs = TestVehicles.Specs(Car);
        LimitEnvelope envelope = LimitFixtures.Envelope();
        LimitControl old = LimitTuning.Of(RacingLine.Constant(Corridor, 0f).Offsets).CreateControl(in specs, Corridor, envelope, Use);
        Assert.Equal(OvalLapHash, Hash(old, in specs));
        LimitControl shared = new(in specs, new LimitCourse(old.Path, envelope, Use, default, default));
        Assert.Equal((1f, 1f), (shared.DriverShare, shared.TrackGrip));
        Assert.Equal(OvalLapHash, Hash(shared, in specs));
    }

    [Fact(DisplayName = "Pilote : sous une part du pilote ou de la piste plus basse, la vitesse visée baisse et le tour s'allonge")]
    public void Lower_shares_slow_the_target()
    {
        VehicleSpecs specs = TestVehicles.Specs(Car);
        LimitEnvelope envelope = LimitFixtures.Envelope();
        LimitCourse course = new(new LimitPath(RacingLine.Constant(Corridor, 0f)), envelope, Use, default, default);
        LimitControl control = new(in specs, course);
        int corner = Enumerable.Range(0, course.Path.Count).MinBy(i => course.Speeds(0, 0)[i]);
        Vector2 point = course.Path.Points[corner], tangent = course.Path.Tangents[corner];
        float speed = course.Speeds(0, 0)[corner];
        DriverKinematics body = new(new Vector3(point, .5f), Quaternion.CreateFromAxisAngle(Vector3.UnitZ, MathF.Atan2(tangent.Y, tangent.X)), new Vector3(tangent * speed, 0f), speed * course.Path.Curvature[corner]);
        DriverObservation observation = new() { ForwardSpeedMps = speed, EngineRpm = 5000f, WheelSpeedsRadPerSec = new Vector4(speed / specs.WheelRadiusMeters) };
        float Target() { control.Reset(); control.GetCommand(.002f, in body, in observation, 16f); return control.TargetSpeedMps; }
        float full = Target();
        control.DriverShare = .8f;
        float driver = Target();
        control.DriverShare = 1f;
        control.TrackGrip = .8f;
        float track = Target();
        control.DriverShare = .8f;
        float both = Target();
        Assert.True(driver < full - .1f && track < full - .1f && both < driver && both < track, $"{full} {driver} {track} {both}");
        Assert.Equal(course.ReadSpeed(corner, .64f, 1f), course.ReadSpeed(corner, .8f * .8f, 1f), 3);
    }
}

/// <summary>Mesure d'allocations : hors parallèle.</summary>
[Collection("Allocations")]
public sealed class LimitCourseGripAllocationTests
{
    [Fact(DisplayName = "Pilote : aucune allocation dans le pas quand l'adhérence varie")]
    public void No_allocation_with_varying_grip()
    {
        VehicleSpecs specs = TestVehicles.Specs("porsche_992_gt3_cup");
        DrivableCorridor corridor = new(SyntheticStage.Oval(), new CorridorOptions { EdgeMarginMeters = 1f });
        LimitCourse course = new(new LimitPath(RacingLine.Constant(corridor, 0f)), LimitFixtures.Envelope(), LimitUse.Full, default, default);
        LimitControl control = new(in specs, course);
        Vector2 point = course.Path.Points[10], tangent = course.Path.Tangents[10];
        DriverKinematics body = new(new Vector3(point, .5f), Quaternion.CreateFromAxisAngle(Vector3.UnitZ, MathF.Atan2(tangent.Y, tangent.X)), new Vector3(tangent * 40f, 0f), 0f);
        DriverObservation observation = new() { ForwardSpeedMps = 40f, EngineRpm = 6000f, WheelSpeedsRadPerSec = new Vector4(120f) };
        control.GetCommand(.002f, in body, in observation, 16f);
        long before = GC.GetAllocatedBytesForCurrentThread();
        for (int i = 0; i < 1000; i++)
        {
            control.DriverShare = 1f - .6f * (i % 7) / 7f;
            control.TrackGrip = .35f + .65f * (i % 5) / 5f;
            control.GetCommand(.002f, in body, in observation, 16f);
        }
        Assert.Equal(0, GC.GetAllocatedBytesForCurrentThread() - before);
    }
}
