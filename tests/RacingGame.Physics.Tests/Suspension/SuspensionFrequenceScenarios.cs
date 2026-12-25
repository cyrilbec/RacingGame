using System.Numerics;
using System.Runtime.CompilerServices;
using RacingGame.Physics.Configuration;
using RacingGame.Physics.Contracts;
using RacingGame.Physics.Suspension;
using RacingGame.Physics.Track;

namespace RacingGame.Physics.Tests;

/// <summary>
/// Suspension guidée : la réponse à une poussée verticale de la caisse et à un coup de vitesse de la roue converge avec la fréquence.
/// Le même amortisseur agit sur la roue (intégration implicite) et sur la caisse : si l'effort de la caisse portait un amortissement
/// réduit par <c>c·dt/m</c>, l'amortisseur serait sous-appliqué d'autant et la réponse dépendrait du pas. Mesure sur la Cup à 400,
/// 1 000 et 2 000 Hz : rebond de la caisse, intégrale de |z| de la caisse et intégrale de |q| de la roue.
/// </summary>
internal static class SuspensionFrequenceScenarios
{
    [UnsafeAccessor(UnsafeAccessorKind.Field, Name = "_velocity")] private static extern ref Vector3 Velocity(VehicleSimulator s);
    [UnsafeAccessor(UnsafeAccessorKind.Field, Name = "_position")] private static extern ref Vector3 Position(VehicleSimulator s);
    [UnsafeAccessor(UnsafeAccessorKind.Field, Name = "_angularVelocity")] private static extern ref Vector3 Spin(VehicleSimulator s);
    [UnsafeAccessor(UnsafeAccessorKind.Field, Name = "_wheelAxialSpeeds")] private static extern ref float[] Axial(VehicleSimulator s);
    [UnsafeAccessor(UnsafeAccessorKind.Field, Name = "_suspensionCompression")] private static extern ref float[] Compression(VehicleSimulator s);

    private sealed class Flat : ITrackQuery
    {
        public bool TryQuery(in Vector3 point, out TrackSurfaceSample sample)
        {
            sample = new TrackSurfaceSample { HeightMeters = 0f, Normal = Vector3.UnitZ, GripScale = 1f, Surface = SurfaceType.TarmacDry, SurfaceRoughness = 1f };
            return true;
        }
    }

    internal readonly record struct Response(double ReboundMm, double BodyIntegralUmS, double WheelIntegralUmS);

    private static VehicleSimulator Settled(VehicleSpecs specs, int hz)
    {
        float sag = float.Lerp(specs.EstimateStaticRideHeight(false).RideHeightLossMeters, specs.EstimateStaticRideHeight(true).RideHeightLossMeters,
            specs.FrontWeightDistribution);
        var car = new VehicleSimulator(new SimulationSetup(specs, new Flat()));
        car.Reset(new VehicleSpawn(new Vector3(0, 0, specs.CenterOfMassHeightMeters - sag), Quaternion.Identity, 0));
        for (int i = 0; i < 3 * hz; i++) car.Step(1f / hz, default);
        return car;
    }

    internal static Response Measure(VehicleSpecs specs, int hz)
    {
        float dt = 1f / hz;
        VehicleSimulator car = Settled(specs, hz);
        float z0 = Position(car).Z, previous = 0f, rebound = float.MinValue;
        bool rising = false;
        double bodyIntegral = 0;
        Velocity(car) += new Vector3(0, 0, -0.4f);
        for (int i = 0; i < hz; i++)
        {
            car.Step(dt, default);
            float z = Position(car).Z - z0;
            bodyIntegral += MathF.Abs(z) * dt;
            if (z > previous && z < 0) rising = true;
            if (rising && z > rebound) rebound = z;
            previous = z;
        }
        VehicleSimulator wheelCar = Settled(specs, hz);
        float c0 = Compression(wheelCar)[0];
        Axial(wheelCar)[0] += 1f;
        double wheelIntegral = 0;
        for (int i = 0; i < hz / 5; i++)
        {
            wheelCar.Step(dt, default);
            wheelIntegral += MathF.Abs(Compression(wheelCar)[0] - c0) * dt;
        }
        return new Response(rebound * 1000.0, bodyIntegral * 1e6, wheelIntegral * 1e6);
    }

    /// <summary>
    /// Voiture dont les sondes de sol et les sphères de caisse sont relevées d'un mètre : la mesure porte sur l'intégration de la
    /// suspension, pas sur un choc de la caisse. Avec le coup de -0,4 m/s la caisse descend de 12,7 mm et ses sondes de plancher (garde
    /// au sol statique de quelques millimètres sur la GT3 R) touchent le sol dès 6,5 mm de descente : l'impulsion de contact (restitution
    /// 0,04) tombe à des instants qui dépendent du pas (vitesse de caisse +61, +65, +76 mm/s en un pas, 1 000 Hz) et le rebond mesuré
    /// vaut 3,04 / 2,92 / 2,41 / 2,35 mm à 400 / 1 000 / 2 000 / 4 000 Hz, non monotone. Sans contact avec le sol : 4,19 / 3,75 / 3,61 /
    /// 3,54 mm et ∫|z| 3 095 / 3 013 / 2 989 / 2 978 µm·s, convergence du premier ordre.
    /// </summary>
    private static VehicleSpecs ClearOfGround(VehicleSpecs specs)
    {
        Vector3 lift = new(0f, 0f, 1f);
        if (specs.ChassisGroundProbes is { } probes)
            specs.ChassisGroundProbes = probes with { PointsMeters = Array.ConvertAll(probes.PointsMeters, p => p + lift) };
        if (specs.ChassisCollisionSpheres is { } spheres)
            specs.ChassisCollisionSpheres = Array.ConvertAll(spheres, sphere => sphere with { CenterMeters = sphere.CenterMeters + lift });
        return specs;
    }

    public static void Verify(string porscheConfigPath)
    {
        VehicleSpecs specs = ClearOfGround(VehicleConfigLoader.LoadPackage(porscheConfigPath).Physics.ToVehicleSpecs());
        Response low = Measure(specs, 400), mid = Measure(specs, 1000), high = Measure(specs, 2000);
        foreach ((int hz, Response r) in new[] { (400, low), (1000, mid), (2000, high) })
            Console.WriteLine($"  {hz,4} Hz : rebond de caisse {r.ReboundMm:F2} mm, ∫|z| {r.BodyIntegralUmS:F0} µm·s, roue ∫|q| {r.WheelIntegralUmS:F0} µm·s");
        static double Gap(double a, double b) => Math.Abs(a - b) / Math.Max(Math.Abs(b), 1e-9);
        double body = Gap(low.BodyIntegralUmS, high.BodyIntegralUmS), midBody = Gap(mid.BodyIntegralUmS, high.BodyIntegralUmS);
        double midRebound = Gap(mid.ReboundMm, high.ReboundMm), wheel = Gap(low.WheelIntegralUmS, high.WheelIntegralUmS);
        double wheelLow = Math.Abs(low.WheelIntegralUmS - high.WheelIntegralUmS), wheelMid = Math.Abs(mid.WheelIntegralUmS - high.WheelIntegralUmS);
        Console.WriteLine($"  écart à 2 000 Hz, caisse ∫|z| : {body:P1} (400 Hz), {midBody:P1} (1 000 Hz) ; rebond à 1 000 Hz {midRebound:P1} ; roue ∫|q| à 400 Hz {wheel:P1}");
        // The Euler step is first order: the residual error is linear in dt, (1/400 - 1/2000) / (1/1000 - 1/2000) = 4. An under-applied
        // damper (c/(1 + c dt/m) on the chassis side) adds an error of its own and breaks that law and the closeness at 1 000 Hz.
        // Below 3 % of error at 400 Hz the two gaps are a few µm·s, the level of the engine pulses: their ratio says nothing.
        SuspensionIntegrationScenarios.Require(body < .12 && midBody < .04 && midRebound < .06,
            $"suspension guidée : la caisse dépend du pas (∫|z| {body:P1} à 400 Hz, {midBody:P1} à 1 000 Hz ; rebond {midRebound:P1} à 1 000 Hz, par rapport à 2 000 Hz)");
        SuspensionIntegrationScenarios.Require(wheel < .58 && (wheel < .03 || wheelLow < 5.2 * wheelMid),
            $"suspension guidée : la roue dépend du pas (∫|q| {wheel:P1} à 400 Hz ; écart 400/1 000 Hz au-delà de l'ordre un : {wheelLow:F1} contre {wheelMid:F1} µm·s)");
    }

    /// <summary>Voiture guidée dont l'essieu arrière est lié (poutre déformable ou pont rigide) et dont la butée de torsion est de
    /// <paramref name="maxTwistMeters"/>.</summary>
    private static VehicleSpecs LinkedVariant(VehicleSpecs porsche, LinkedAxleKind kind, float maxTwistMeters)
    {
        VehicleSpecs v = SuspensionIntegrationScenarios.Variant(porsche, true, .08f, .10f);
        v.RearSuspension = v.RearSuspension!.Value with
        {
            Kinematics = v.RearSuspension.Value.Kinematics! with
            {
                Linked = new LinkedAxleSpecs
                {
                    Kind = kind, TrackMeters = v.RearTrackMeters, TorsionStiffnessNmPerRad = 20000f, MaxTwistMeters = maxTwistMeters,
                    AxleMassKg = 90f, AxleRollInertiaKgM2 = 40f
                }
            }
        };
        return v;
    }

    /// <summary>Butée de torsion : les roues arrière reçoivent une vitesse relative de 0,6 m/s vers la butée ; le pas suivant doit
    /// ramener la position au maximum et annuler la vitesse relative qui y pousse (impulsions égales et opposées sur les roues, réaction
    /// sur le châssis), sans quoi la butée ne ferait que replacer les roues et réinjecterait de l'énergie.</summary>
    public static void VerifyTwistStop(string porscheConfigPath)
    {
        VehicleSpecs porsche = VehicleConfigLoader.LoadPackage(porscheConfigPath).Physics.ToVehicleSpecs();
        const float kick = .3f, max = .0002f;
        foreach (LinkedAxleKind kind in new[] { LinkedAxleKind.SemiRigid, LinkedAxleKind.Rigid })
        {
            VehicleSpecs specs = LinkedVariant(porsche, kind, max);
            VehicleSimulator car = Settled(specs, 2000);
            float[] axial = Axial(car);
            float[] travel = Compression(car);
            float momentumBefore = axial[2] + axial[3];
            axial[2] += kick; axial[3] -= kick;
            car.Step(1f / 2000f, default);
            // Relative speed of the two wheels along their (nearly vertical) paths: absolute axial speeds minus the heave the chassis roll gives the hubs.
            float twist = travel[2] - travel[3], relative = axial[2] - axial[3] - Spin(car).X * specs.RearTrackMeters;
            Console.WriteLine($"  butée de torsion ({kind}) : torsion {twist * 1000:F3} mm pour {max * 1000:F3} mm, vitesse relative restante {relative:F3} m/s sur {2 * kick:F2} m/s, pompage {axial[2] + axial[3] - momentumBefore:F3} m/s");
            SuspensionIntegrationScenarios.Require(MathF.Abs(MathF.Abs(twist) - max) < 2e-5f,
                $"butée de torsion ({kind}) : torsion {twist * 1000:F3} mm au lieu de {max * 1000:F3} mm");
            SuspensionIntegrationScenarios.Require(MathF.Abs(relative) < .1f * 2f * kick,
                $"butée de torsion ({kind}) : la vitesse relative {relative:F3} m/s pousse encore dans la butée (0,6 m/s au départ)");
            SuspensionIntegrationScenarios.Require(MathF.Abs(axial[2] + axial[3] - momentumBefore) < .05f,
                $"butée de torsion ({kind}) : les impulsions des deux roues ne sont pas égales et opposées (pompage {axial[2] + axial[3] - momentumBefore:F3} m/s)");
        }
    }

    /// <summary>Vitesse de roulage (m/s) : la plus courte onde du profil (0,36 m) excite alors 42 Hz, résolue par un pas de 400 Hz.</summary>
    private const float Speed = 15f;

    /// <summary>Vitesse verticale de la caisse (m/s) sur 1 s à 15 m/s sans moteur, après 0,5 s de roulage.</summary>
    private static float[] RollingVerticalSpeeds(VehicleSpecs specs, int hz, out double restSpeed)
    {
        float dt = 1f / hz;
        VehicleSimulator car = Settled(specs, hz);
        restSpeed = Velocity(car).Length();
        Velocity(car) = new Vector3(Speed, 0f, 0f); // avant = +X (orientation identité)
        for (int i = 0; i < hz / 2; i++) car.Step(dt, default);
        float[] speeds = new float[hz];
        for (int i = 0; i < hz; i++)
        {
            car.Step(dt, default);
            speeds[i] = Velocity(car).Z;
        }
        return speeds;
    }

    /// <summary>Rugosité de l'asphalte : profil de hauteur ajouté à l'écrasement du pneu, sans effort injecté. À l'arrêt la caisse se
    /// pose sur le profil sans énergie résiduelle ; roulant à 15 m/s sans moteur, la part de la vitesse verticale de la caisse due à la rugosité
    /// (écart avec la même voiture sur asphalte lisse) est faible et la même à 400, 1 000 et 2 000 Hz à
    /// l'erreur d'intégration près.</summary>
    public static void VerifyRoadProfile(string porscheConfigPath)
    {
        VehicleSpecs rough = VehicleConfigLoader.LoadPackage(porscheConfigPath).Physics.ToVehicleSpecs(), smooth = rough;
        rough.TarmacDryProfile = rough.TarmacDryProfile with { SurfaceRoughness = 1f, RoughnessLoadAmplitude = .05f };
        smooth.TarmacDryProfile = smooth.TarmacDryProfile with { SurfaceRoughness = 0f, RoughnessLoadAmplitude = 0f };
        double[] excess = new double[3], rest = new double[3];
        int index = 0;
        foreach (int hz in new[] { 400, 1000, 2000 })
        {
            float[] rugged = RollingVerticalSpeeds(rough, hz, out rest[index]), flat = RollingVerticalSpeeds(smooth, hz, out _);
            double sum = 0;
            for (int i = 0; i < hz; i++) sum += (double)(rugged[i] - flat[i]) * (rugged[i] - flat[i]);
            excess[index++] = Math.Sqrt(sum / hz);
        }
        Console.WriteLine($"  profil de route à 15 m/s : part de la rugosité dans la vitesse verticale de la caisse {excess[0] * 1e3:F3} mm/s à 400 Hz, {excess[1] * 1e3:F3} mm/s à 1 000 Hz, {excess[2] * 1e3:F3} mm/s à 2 000 Hz ; vitesse à l'arrêt {rest[0] * 1e6:F1} / {rest[2] * 1e6:F1} µm/s");
        SuspensionIntegrationScenarios.Require(rest.All(v => v < 1e-3), $"rugosité : la caisse à l'arrêt a une vitesse de {rest.Max():G3} m/s");
        SuspensionIntegrationScenarios.Require(excess[2] > 1e-6 && excess[2] < 1e-1, $"rugosité : effet sur la caisse de {excess[2] * 1e3:F3} mm/s, hors de l'ordre du profil");
        // Rolling straight at 15 m/s: 0.561, 0.567 and 0.568 mm/s at 400, 1 000 and 2 000 Hz (1.2 % and 0.2 %).
        double low = Math.Abs(excess[0] - excess[2]) / excess[2], mid = Math.Abs(excess[1] - excess[2]) / excess[2];
        SuspensionIntegrationScenarios.Require(low < .05 && mid < .02,
            $"rugosité : effet sur la caisse différent de {low:P1} à 400 Hz et de {mid:P1} à 1 000 Hz par rapport à 2 000 Hz");
    }
}
