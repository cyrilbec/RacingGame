using System.Globalization;
using System.Numerics;
using RacingGame.Physics;
using RacingGame.Physics.Contracts;
using RacingGame.Physics.Track;

namespace RacingGame.Harness;

/// <summary>
/// Mesures de la deuxième vague du rapport de ressenti, côté direction : rappel arrière, progressivité à la limite, rattrapage d'une dérive par un
/// pilote modèle. Chaque couple de colonne est publié en couple physique et en couple reçu par le joueur (× poids de direction). Aucune assertion.
/// </summary>
public sealed partial class FfbPhysicsScenarios
{
    private static readonly CultureInfo Inv = CultureInfo.InvariantCulture;

    /// <summary>Inscrit les mesures de la deuxième vague ; <paramref name="run"/> applique le filtre <c>--only</c> et isole chaque groupe d'une éventuelle erreur.</summary>
    private void MeasureFeelWave2(Dictionary<string, FeelMeasure> map, Action<string[], Action> run)
    {
        float gain = FeelReport.PlayerGain(vehicle);
        void Put(string id, float value, string note = "") => map[id] = new FeelMeasure(value, note);
        void PutPair(string id, float value, string note = "") { Put(id, value, note); Put(id + "_P", value * gain, note); }
        float saturationSpeed = float.NaN;
        void EnsureSaturation()
        {
            if (!float.IsNaN(saturationSpeed)) return;
            (_, _, saturationSpeed) = RampFeel();
        }

        run(["REAR_PULL_50", "REAR_PULL_50_P", "REAR_PULL_300", "REAR_PULL_300_P"], () =>
        {
            (float p50, float p300, string note) = RearPullFeel();
            PutPair("REAR_PULL_50", p50, note);
            PutPair("REAR_PULL_300", p300, note);
        });
        run(["LIMIT_PROG_F", "LIMIT_PROG_R", "LIMIT_RECOV"], () =>
        {
            (float front, float recovery, string noteFront) = LimitFrontFeel();
            Put("LIMIT_PROG_F", front, noteFront);
            Put("LIMIT_RECOV", recovery, noteFront);
            try
            {
                (float rear, string noteRear) = LimitRearFeel();
                Put("LIMIT_PROG_R", rear, noteRear);
            }
            catch (InvalidOperationException ex) { Put("LIMIT_PROG_R", float.NaN, "non mesuré : " + ex.Message); }
        });
        foreach (bool lift in new[] { false, true })
        {
            string kind = lift ? "LIFT" : "PWR";
            run([$"CATCH_{kind}", $"CATCH_{kind}_MAX", $"CATCH_{kind}_T", $"CATCH_{kind}_OVR"], () =>
            {
                if (lift) EnsureSaturation();
                CatchResult result = CatchFeel(lift, saturationSpeed);
                Put($"CATCH_{kind}", result.Caught ? 1f : 0f, result.Note);
                Put($"CATCH_{kind}_MAX", result.MaxDegrees, result.Note);
                map[$"CATCH_{kind}_T"] = new FeelMeasure(result.ReturnSeconds, result.ReturnReached ? result.Note : "jamais sous 2° pendant 0,3 s en 4 s (borne) ; " + result.Note, !result.ReturnReached);
                Put($"CATCH_{kind}_OVR", result.OvershootDegrees, result.Note);
            });
        }
        MeasureFeelSurface(map, run, gain);
    }

    private static float Degrees(float radians) => radians * 180f / MathF.PI;

    /// <summary>Glissement latéral moyen de l'essieu (°, positif quand l'arrière glisse vers l'extérieur du virage de sens <paramref name="direction"/>).</summary>
    private static float RearSlip(Trial trial, float direction) =>
        -direction * (trial.Telemetry.RearLeft.SlipAngleRadians + trial.Telemetry.RearRight.SlipAngleRadians) * .5f * 180f / MathF.PI;

    // ---- Rappel arrière ------------------------------------------------------------------------------------------------------

    /// <summary>
    /// Rappel vers le contre-braquage 50 et 300 ms après +1° de dérive arrière : cercle de 20 m à 9 m/s (rapport 1, antipatinage retiré), pleins gaz, couple de
    /// colonne moins sa valeur établie, tiré dans le sens du contre-braquage ; plus grande valeur dans chaque fenêtre, moyenne des virages à gauche et à droite.
    /// Mêmes conditions que <c>RearBreakawayCue</c> et <c>SpontaneousCounterSteer</c>.
    /// </summary>
    private (float Pull50, float Pull300, string Note) RearPullFeel()
    {
        (float left50, float left300) = RearPullOnce(1f);
        (float right50, float right300) = RearPullOnce(-1f);
        return ((left50 + right50) * .5f, (left300 + right300) * .5f,
            string.Create(Inv, $"gauche {left50:F2}/{left300:F2}, droite {right50:F2}/{right300:F2} N·m"));
    }

    private (float Pull50, float Pull300) RearPullOnce(float direction)
    {
        VehicleSpecs specs = WithoutSyntheticRoughness(vehicle);
        specs.TractionControl = null;
        Trial trial = new(specs, new FlatTrack(SurfaceType.TarmacDry), StaticSpawn(in specs), "feel_rappel_arriere", null, Dt, Hz);
        trial.Launch(9f, 6f, 1);
        Vector2 center = XY(trial.Frame.State.PositionMeters) + new Vector2(0f, 20f * direction);
        float heldSteering = 0f, heldThrottle = 0f;
        int settle = 5 * Hz, averaged = Hz;
        for (int tick = 0; tick < settle; tick++)
        {
            CircleStep(trial, center, 20f, 9f, direction, 1);
            if (tick < settle - averaged) continue;
            heldSteering += trial.Command.SteeringWheelAngleRad / averaged;
            heldThrottle += trial.Command.Throttle / averaged;
        }
        DriverInputs Hold(float throttle) => new() { RequestedGear = 1, SteeringWheelAngleRad = heldSteering, Throttle = throttle };
        float baseTorque = 0f, baseRear = 0f;
        int baseline = Hz / 4;
        for (int tick = 0; tick < baseline; tick++)
        {
            trial.Step(Hold(heldThrottle));
            baseTorque += trial.Torque / baseline;
            baseRear += RearSlip(trial, direction) / baseline;
        }
        int w50 = (int)MathF.Ceiling(.050f * Hz), w300 = (int)MathF.Ceiling(.300f * Hz), crossed = -1;
        float pull50 = 0f, pull300 = 0f;
        for (int tick = 0; tick < 4 * Hz; tick++)
        {
            trial.Step(Hold(1f));
            if (crossed < 0 && RearSlip(trial, direction) - baseRear >= 1f) crossed = tick;
            if (crossed < 0) continue;
            float pull = -direction * (trial.Torque - baseTorque);
            if (tick - crossed <= w50) pull50 = MathF.Max(pull50, pull);
            pull300 = MathF.Max(pull300, pull);
            if (tick - crossed >= w300) break;
        }
        if (crossed < 0) throw new InvalidOperationException("l'arrière ne gagne pas 1° de dérive");
        return (pull50, pull300);
    }

    // ---- Progressivité à la limite -------------------------------------------------------------------------------------------

    /// <summary>
    /// Essieu avant à la limite : 20 m/s en ligne droite, volant tourné à 0,8 rad/s jusqu'au-delà du pic d'effort latéral. Perte d'effort latéral de l'essieu après le pic,
    /// en % du pic par degré de dérive moyenne (jusqu'à +4° de dérive après le pic, ou le plus loin atteint s'il dépasse 1,5°). Puis le volant revient en 0,15 s à 60 % de son
    /// angle au pic : temps pour que l'effort latéral rentre à 5 % du pic de sa valeur finale (2,5 s plus tard) et y reste.
    /// </summary>
    private (float DropPerDegree, float RecoverySeconds, string Note) LimitFrontFeel()
    {
        const float speed = 20f, rate = .8f;
        int gear = GearFor(speed);
        Trial trial = FeelTrial("feel_limite_avant");
        trial.Launch(speed, 40f, gear);
        DriverInputs Command(float angle) => new() { RequestedGear = gear, SteeringWheelAngleRad = angle, Throttle = Math.Clamp(.3f + .3f * (speed - trial.Speed), 0f, 1f) };
        for (int tick = 0; tick < Hz; tick++) trial.Step(Command(0f));
        List<(float Slip, float Force, float Angle)> samples = [];
        float peakForce = 0f, peakSlip = 0f, peakAngle = 0f;
        int peakIndex = 0;
        for (int tick = 0; tick < 8 * Hz; tick++)
        {
            float angle = rate * tick * Dt;
            trial.Step(Command(angle));
            WheelTelemetry left = trial.Telemetry.FrontLeft, right = trial.Telemetry.FrontRight;
            float slip = Degrees(MathF.Abs(left.SlipAngleRadians + right.SlipAngleRadians) * .5f), force = MathF.Abs(left.LateralForceNewtons + right.LateralForceNewtons);
            samples.Add((slip, force, angle));
            if (force > peakForce) { peakForce = force; peakSlip = slip; peakAngle = angle; peakIndex = samples.Count - 1; }
            // Arrêt de la rampe : l'effort a perdu plus de 20 % de son pic et la dérive a gagné 4° ; l'angle est gardé pour le retour.
            if (samples.Count > peakIndex + 1 && slip >= peakSlip + 4f && force < .8f * peakForce) break;
        }
        float reachedSlip = samples[^1].Slip;
        if (!(peakForce > 100f) || reachedSlip < peakSlip + 1.5f)
            throw new InvalidOperationException("l'essieu avant ne dépasse pas son pic d'effort latéral (volant en butée avant le pic ou pic sans post-pic)");
        float span = MathF.Min(4f, reachedSlip - peakSlip);
        float after = samples.Skip(peakIndex).First(s => s.Slip >= peakSlip + span).Force;
        float drop = (1f - after / peakForce) * 100f / span;
        // Retour : le volant revient à 60 % de l'angle du pic.
        float from = samples[^1].Angle, to = .6f * peakAngle;
        int ramp = (int)(.15f * Hz), hold = (int)(2.5f * Hz);
        float[] force2 = new float[ramp + hold];
        for (int tick = 0; tick < force2.Length; tick++)
        {
            trial.Step(Command(float.Lerp(from, to, Math.Min(1f, (tick + 1f) / ramp))));
            force2[tick] = MathF.Abs(trial.Telemetry.FrontLeft.LateralForceNewtons + trial.Telemetry.FrontRight.LateralForceNewtons);
        }
        float final = 0f;
        for (int tick = force2.Length - Hz / 2; tick < force2.Length; tick++) final += force2[tick] / (Hz / 2);
        int last = 0;
        for (int tick = 0; tick < force2.Length; tick++) if (MathF.Abs(force2[tick] - final) > .05f * peakForce) last = tick + 1;
        string note = string.Create(Inv, $"pic {peakForce:F0} N à {peakSlip:F1}° de dérive, mesuré sur +{span:F1}°");
        return (drop, last * Dt, note);
    }

    /// <summary>
    /// Essieu arrière à la limite : cercle de 20 m à 9 m/s (rapport 1, antipatinage retiré), volant figé, pleins gaz pendant 2,5 s. Perte d'effort latéral arrière après son
    /// pic, en % du pic par degré de dérive arrière (jusqu'à +4°, ou le plus loin atteint s'il dépasse 1,5°). L'effort comprend l'effet de la poussée (adhérence combinée).
    /// </summary>
    private (float DropPerDegree, string Note) LimitRearFeel()
    {
        VehicleSpecs specs = WithoutSyntheticRoughness(vehicle);
        specs.TractionControl = null;
        Trial trial = new(specs, new FlatTrack(SurfaceType.TarmacDry), StaticSpawn(in specs), "feel_limite_arriere", null, Dt, Hz);
        trial.Launch(9f, 6f, 1);
        Vector2 center = XY(trial.Frame.State.PositionMeters) + new Vector2(0f, 20f);
        float heldSteering = 0f;
        int settle = 5 * Hz, averaged = Hz;
        for (int tick = 0; tick < settle; tick++)
        {
            CircleStep(trial, center, 20f, 9f, 1f, 1);
            if (tick >= settle - averaged) heldSteering += trial.Command.SteeringWheelAngleRad / averaged;
        }
        List<(float Slip, float Force)> samples = [];
        float peakForce = 0f, peakSlip = 0f;
        int peakIndex = 0;
        for (int tick = 0; tick < (int)(2.5f * Hz); tick++)
        {
            trial.Step(new DriverInputs { RequestedGear = 1, SteeringWheelAngleRad = heldSteering, Throttle = 1f });
            float slip = MathF.Abs(RearSlip(trial, 1f));
            float force = MathF.Abs(trial.Telemetry.RearLeft.LateralForceNewtons + trial.Telemetry.RearRight.LateralForceNewtons);
            samples.Add((slip, force));
            if (force > peakForce) { peakForce = force; peakSlip = slip; peakIndex = samples.Count - 1; }
        }
        float reached = samples.Skip(peakIndex).Max(s => s.Slip);
        if (!(peakForce > 100f) || reached < peakSlip + 1.5f)
            throw new InvalidOperationException("l'essieu arrière ne dépasse pas son pic d'effort latéral en 2,5 s de pleins gaz");
        float span = MathF.Min(4f, reached - peakSlip);
        float after = samples.Skip(peakIndex).First(s => s.Slip >= peakSlip + span).Force;
        return ((1f - after / peakForce) * 100f / span, string.Create(Inv, $"pic {peakForce:F0} N à {peakSlip:F1}° de dérive, mesuré sur +{span:F1}°"));
    }

    // ---- Rattrapage par un pilote modèle -------------------------------------------------------------------------------------

    private readonly record struct CatchResult(bool Caught, float MaxDegrees, float ReturnSeconds, float OvershootDegrees, string Note, bool ReturnReached = true);

    /// <summary>
    /// Rattrapage d'une dérive arrière de 6° et plus par un pilote modèle : accélération en virage (cercle de 20 m à 9 m/s, pleins gaz) ou lever de pied (cercle de 24 m à
    /// 95 % de la vitesse de saturation de la rampe, gaz coupés). Le pilote voit l'état avec 0,15 s de retard (temps de réaction humain) : il agit 0,15 s après que la dérive arrière
    /// a atteint 6°, remet les gaz à leur niveau établi et braque avec le régulateur de cercle appliqué à l'état retardé, volant limité à 10 rad/s. Rattrapée : sur les 4 s
    /// suivantes, dérive arrière sous 3° sur la dernière demi-seconde et cap jamais à plus de 90° de la tangente. Temps de retour : de l'instant des 6° à la dernière entrée
    /// sous 2°. Dépassement inverse : plus grande dérive arrière du sens opposé après le retour (coup de raquette).
    /// </summary>
    private CatchResult CatchFeel(bool lift, float saturationSpeed)
    {
        const float trigger = 6f, reaction = .15f, steeringRate = 10f;
        float radius = lift ? 24f : 20f;
        float speed = lift ? .95f * saturationSpeed : 9f;
        if (!float.IsFinite(speed)) throw new InvalidOperationException("vitesse de saturation absente (rampe non mesurée)");
        VehicleSpecs specs = WithoutSyntheticRoughness(vehicle);
        specs.TractionControl = null;
        Trial trial = new(specs, new FlatTrack(SurfaceType.TarmacDry), StaticSpawn(in specs), lift ? "feel_rattrapage_lever" : "feel_rattrapage_gaz", null, Dt, Hz);
        trial.Launch(speed, 40f, 1);
        Vector2 center = XY(trial.Frame.State.PositionMeters) + new Vector2(0f, radius);
        float heldSteering = 0f, heldThrottle = 0f;
        int settle = 6 * Hz, averaged = Hz;
        for (int tick = 0; tick < settle; tick++)
        {
            CircleStep(trial, center, radius, speed, 1f, 1);
            if (tick < settle - averaged) continue;
            heldSteering += trial.Command.SteeringWheelAngleRad / averaged;
            heldThrottle += trial.Command.Throttle / averaged;
        }
        int delay = (int)(reaction * Hz);
        Queue<(VehicleState State, float Speed)> past = new();
        DriverInputs Provoke() => new() { RequestedGear = 1, SteeringWheelAngleRad = heldSteering, Throttle = lift ? 0f : 1f };
        int triggerTick = -1;
        float maxRear = 0f;
        for (int tick = 0; tick < 2 * Hz && triggerTick < 0; tick++)
        {
            trial.Step(Provoke());
            float rear = RearSlip(trial, 1f);
            maxRear = MathF.Max(maxRear, rear);
            if (rear >= trigger) triggerTick = tick;
        }
        if (triggerTick < 0)
            return new CatchResult(true, maxRear, 0f, 0f, string.Create(Inv, $"dérive provoquée {maxRear:F1}° < {trigger:F0}° en 2 s : pas de rattrapage à juger"));
        // Temps de réaction : mêmes commandes pendant 0,15 s.
        for (int tick = 0; tick < delay; tick++)
        {
            trial.Step(Provoke());
            maxRear = MathF.Max(maxRear, RearSlip(trial, 1f));
        }
        float wheel = heldSteering;
        int length = 4 * Hz, returnedAt = -1, below = 0;
        float finalWindow = 0f, maxHeadingError = 0f, overshoot = 0f;
        for (int tick = 0; tick < length; tick++)
        {
            past.Enqueue((trial.Frame.State, trial.Speed));
            (VehicleState seen, float seenSpeed) = past.Count > delay ? past.Dequeue() : past.Peek();
            DriverInputs command = CircleCommand(seen, seenSpeed, center, radius, speed, 1f, 1);
            float limit = steeringRate * Dt;
            wheel += Math.Clamp(command.SteeringWheelAngleRad - wheel, -limit, limit);
            trial.Step(new DriverInputs { RequestedGear = 1, SteeringWheelAngleRad = wheel, Throttle = Math.Clamp(heldThrottle, 0f, 1f), Brake = command.Brake });
            float rear = RearSlip(trial, 1f);
            maxRear = MathF.Max(maxRear, rear);
            Vector2 radial = XY(trial.Frame.State.PositionMeters) - center;
            Vector3 heading = Vector3.Transform(Vector3.UnitX, trial.Frame.State.Orientation);
            float tangent = MathF.Atan2(radial.Y, radial.X) + MathF.PI * .5f;
            maxHeadingError = MathF.Max(maxHeadingError, MathF.Abs(MathF.IEEERemainder(MathF.Atan2(heading.Y, heading.X) - tangent, MathF.Tau)));
            below = MathF.Abs(rear) < 2f ? below + 1 : 0;
            if (returnedAt < 0 && below >= (int)(.3f * Hz)) returnedAt = tick - below + 1;
            if (returnedAt >= 0) overshoot = MathF.Max(overshoot, -rear);
            if (tick >= length - Hz / 2) finalWindow = MathF.Max(finalWindow, MathF.Abs(rear));
        }
        bool caught = returnedAt >= 0 && finalWindow < 3f && Degrees(maxHeadingError) < 90f;
        float returnSeconds = (delay + (returnedAt < 0 ? length : returnedAt)) * Dt;
        return new CatchResult(caught, maxRear, returnSeconds, MathF.Max(0f, overshoot), string.Create(Inv,
            $"dérive finale {finalWindow:F1}°, cap max {Degrees(maxHeadingError):F0}° de la tangente, vitesse {speed:F1} m/s"), returnedAt >= 0);
    }
}
