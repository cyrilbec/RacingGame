using RacingGame.Physics;
using RacingGame.Physics.Configuration;
using RacingGame.Physics.Contracts;
using RacingGame.Session;
using RacingGame.Session.Driving;

public static class DrivingScenarios
{
    private static readonly GearboxConfiguration Gearbox = new() { ForwardRatios = [3f, 2f], ReverseRatio = 2.5f };
    private const float SteeringRatio = 12f;
    /// <summary>Half of the default 900° lock-to-lock range, in radians: the axis maps 1:1 to the wheel angle.</summary>
    private const float HalfRange900 = MathF.PI * 900f / 360f;

    public static void KeyboardRampsAndReverse()
    {
        KeyboardDriver keyboard = NewKeyboard();
        keyboard.Capture(1, new KeyboardControls(true, false, true, false, true));
        DriverInputs rising = keyboard.GetCommand(Step(1), default);
        Require(rising.SteeringWheelAngleRad > 0 && MathF.Abs(rising.Throttle - 0.0055f) < 1e-6f &&
            rising.Handbrake == 1f, "les touches doivent produire les rampes et le frein à main au pas fixe");
        keyboard.Capture(1, default);
        DriverInputs released = keyboard.GetCommand(Step(2), default);
        Require(released.SteeringWheelAngleRad == 0f && released.Throttle == 0f && released.Handbrake == 0f,
            "le relâchement doit recentrer la direction et couper les pédales");

        keyboard.Reset();
        keyboard.Capture(2, new KeyboardControls(false, true, false, false, false));
        for (int tick = 1; tick < 88; tick++)
            Require(keyboard.GetCommand(Step(tick, 2), default).RequestedGear == 1,
                "la marche arrière clavier doit attendre 88 pas d'appui");

        DriverInputs reverse = keyboard.GetCommand(Step(88, 2), default);
        Require(reverse.RequestedGear == -1 && reverse.Clutch == 1f,
            "la marche arrière au 88e pas doit ouvrir l'embrayage");
        for (int tick = 89; tick < 128; tick++)
            Require(keyboard.GetCommand(Step(tick, 2), default).Clutch == 1f,
                "l'embrayage doit rester ouvert 40 commandes en comptant celle du changement");
        Require(keyboard.GetCommand(Step(128, 2), default).Clutch == 0f,
            "l'embrayage doit être rendu à la 41e commande");

        keyboard.Capture(2, new KeyboardControls(true, false, false, false, false));
        for (int tick = 129; tick < 224; tick++)
            Require(keyboard.GetCommand(Step(tick, 2), default).RequestedGear == -1,
                "le changement suivant doit respecter le délai de 136 pas");
        Require(keyboard.GetCommand(Step(224, 2), default).RequestedGear == 1,
            "le changement doit redevenir possible après 136 pas");

        keyboard.Reset();
        DriverInputs restarted = keyboard.GetCommand(Step(1, 3), default);
        Require(restarted.RequestedGear == 1 && restarted.Throttle == 0f && restarted.Brake == 0f && restarted.Clutch == 0f,
            "les niveaux et les rampes de l'ancien essai ne doivent pas traverser le reset");
    }

    public static void KeyboardSurfaceAndWheelEdges()
    {
        float looseAngle = SettledSteeringAngle(null);
        float tarmacAngle = SettledSteeringAngle(1f);
        float mixedAngle = SettledSteeringAngle(0.5f);
        Require(looseAngle > mixedAngle && mixedAngle > tarmacAngle &&
            MathF.Abs(mixedAngle - (looseAngle + tarmacAngle) * 0.5f) < 1e-6f,
            "le braquage clavier doit tenir compte de la part d'asphalte");

        WheelDriver wheel = new(SteeringRatio, Gearbox, false);
        WheelControls available = new(true, -0.5f, 0f, 0.2f, true);
        wheel.Capture(1, in available, true);
        wheel.Capture(1, in available, false);
        DriverInputs first = wheel.GetCommand(Step(1), default);
        Require(first.RequestedGear == -1 && first.Brake == 0.2f && first.Handbrake == 1f &&
            MathF.Abs(first.SteeringWheelAngleRad - (-0.5f * HalfRange900)) < 1e-5f,
            "un front volant doit survivre à une capture suivante et appliquer les niveaux calibrés");
        Require(wheel.GetCommand(Step(137), default).RequestedGear == -1,
            "un front volant déjà consommé ne doit pas être rejoué");

        wheel.Capture(1, in available, true);
        wheel.Capture(1, default, false);
        Require(wheel.GetCommand(Step(138), default).RequestedGear == 0,
            "le volant indisponible doit produire le point mort");
        wheel.Capture(1, in available, false);
        Require(wheel.GetCommand(Step(139), default).RequestedGear == -1,
            "la perte du périphérique doit purger les fronts sans perdre le rapport de conduite demandé");

        wheel.Capture(1, in available, true);
        Require(wheel.GetCommand(Step(140), new DriverObservation(1f, 0f, 1f)).RequestedGear == -1 &&
            wheel.GetCommand(Step(141), default).RequestedGear == -1,
            "un front à trop haute vitesse doit être consommé sans déclencher une marche arrière différée");

        wheel.Capture(1, in available, true);
        wheel.Reset();
        Require(wheel.GetCommand(Step(1, 2), default).RequestedGear == 1,
            "le front d'un ancien essai ne doit pas traverser le reset");
        wheel.Capture(2, in available, false);
        Require(wheel.GetCommand(Step(2, 2), default).RequestedGear == 1,
            "la première capture du nouvel essai doit purger les anciens fronts");
    }

    public static void WheelRotationRangeAdaptsPerVehicle()
    {
        // Base and game both set to 1440° lock to lock: the in-game wheel follows the physical wheel 1:1 up to the
        // vehicle lock (ratio × maximum road-wheel angle), then stops there and reports the excess for the soft lock.
        const float halfRange1440 = MathF.PI * 1440f / 360f;
        DriverControlSettings wide = new(TransmissionMode.Automatic, WheelRotationRangeDegrees: 1440f);
        // 0.68 rad deliberately exceeds the legacy solver clamp of 0.62 rad and the old 0.52-rad driver constant.
        foreach (var (ratio, roadLock) in new[] { (12f, 0.68f), (16f, 0.44f) })
        {
            float vehicleLock = ratio * roadLock;
            ConfiguredDriver driver = new(new VehicleConfiguration
            {
                SteeringRatio = ratio, MaximumRoadWheelAngleRadians = roadLock,
                WheelbaseMeters = 2.5f, Gearbox = Gearbox
            });
            NormalizedDrivingControls axis = new() { Enabled = true, Steering = 0f };
            driver.Capture(1, 1, in wide, in axis);
            Require(MathF.Abs(driver.GetCommand(Step(1), default).SteeringWheelAngleRad) < 1e-6f &&
                driver.SteeringLockExcessRadians == 0f, "le centre calibré doit rester le centre du volant");

            foreach (float end in new[] { -1f, 1f })
            {
                axis = axis with { Steering = end };
                driver.Capture(1, 1, in wide, in axis);
                float command = driver.GetCommand(Step(end < 0 ? 2 : 3), default).SteeringWheelAngleRad;
                Require(MathF.Abs(command - end * vehicleLock) < 1e-5f,
                    "la butée physique doit être limitée à la butée mécanique propre au véhicule");
                Require(MathF.Abs(driver.SteeringLockExcessRadians - end * (halfRange1440 - vehicleLock)) < 1e-4f,
                    "la rotation au-delà de la butée du véhicule doit être transmise à la butée logicielle");
            }

            float oneToOne = 0.9f * vehicleLock / halfRange1440;
            axis = axis with { Steering = oneToOne };
            driver.Capture(1, 1, in wide, in axis);
            float inside = driver.GetCommand(Step(4), default).SteeringWheelAngleRad;
            Require(MathF.Abs(inside - oneToOne * halfRange1440) < 1e-4f && driver.SteeringLockExcessRadians == 0f,
                $"avant la butée, le volant virtuel doit suivre la base 1:1 ({inside * 180f / MathF.PI:0}° " +
                $"au lieu de {oneToOne * 720f:0}°)");
        }

        // A range narrower than the vehicle lock never reaches full lock: the wheel still maps 1:1.
        DriverControlSettings narrow = new(TransmissionMode.Automatic, WheelRotationRangeDegrees: 360f);
        ConfiguredDriver tight = new(new VehicleConfiguration
        {
            SteeringRatio = 12f, MaximumRoadWheelAngleRadians = 0.68f, WheelbaseMeters = 2.5f, Gearbox = Gearbox
        });
        NormalizedDrivingControls full = new() { Enabled = true, Steering = 1f };
        tight.Capture(1, 1, in narrow, in full);
        Require(MathF.Abs(tight.GetCommand(Step(1), default).SteeringWheelAngleRad - MathF.PI) < 1e-5f &&
            tight.SteeringLockExcessRadians == 0f, "une plage de 360° doit donner 180° au volant en butée de base");
    }

    public static void TorqueConverterShift()
    {
        GearboxConfiguration converter = new()
        {
            ForwardRatios = [3f, 2f],
            TorqueConverterStallRpm = 1500f,
            ShiftSchedule = [new AutomaticGearShift(25f, 40f, 15f, 20f)]
        };
        WheelDriver wheel = new(SteeringRatio, converter, false);
        wheel.Capture(1, new WheelControls(true, 0f, 1f, 0f, false), false);
        DriverInputs upshift = wheel.GetCommand(Step(1), new DriverObservation(12f, 3000f, 12f));
        Require(upshift.RequestedGear == 2 && upshift.Clutch == 0f,
            "un changement avant-avant avec convertisseur doit suivre le schedule sans ouvrir l'embrayage");
    }

    public static void ConfiguredSequential()
    {
        ConfiguredDriver driver = NewConfigured();
        DriverControlSettings sequential = new(TransmissionMode.Sequential, ManualClutch: true);
        NormalizedDrivingControls controls = new()
        {
            Enabled = true, Steering = 0.5f, Throttle = 0.4f, Brake = 0.2f, Clutch = 0.35f, Handbrake = 0.63f
        };
        GearRequest up = new(GearRequestKind.ShiftUp);
        driver.Capture(1, 1, in sequential, in controls, [up]);
        driver.Capture(1, 1, in sequential, in controls);
        DriverInputs first = driver.GetCommand(Step(1), default);
        Require(first.RequestedGear == 1 && first.Throttle == controls.Throttle && first.Brake == controls.Brake &&
            first.Handbrake == controls.Handbrake && first.Clutch == controls.Clutch &&
            MathF.Abs(first.SteeringWheelAngleRad - 0.5f * HalfRange900) < 1e-5f,
            "le premier front passe en première et le solveur reçoit les valeurs analogiques et l’embrayage manuel");
        Require(driver.GetCommand(Step(137), default).RequestedGear == 1,
            "un front séquentiel consommé ne doit pas produire un second passage après le délai");

        Require(!first.PitLimiter && driver.GetCommand(Step(139), default).PitLimiter == false,
            "le limiteur de stand est coupé tant que l’hôte des commandes ne le demande pas");
        driver.Capture(1, 1, in sequential, controls with { PitLimiter = true });
        Require(driver.GetCommand(Step(140), default).PitLimiter, "la demande de limiteur de stand doit atteindre le solveur");
        driver.Capture(1, 1, in sequential, in controls);

        NormalizedDrivingControls digital = controls with { Throttle = 1f, DigitalThrottle = true, Clutch = 1f, Handbrake = 1f };
        driver.Capture(1, 1, in sequential, in digital, [up]);
        DriverInputs overrideCommand = driver.GetCommand(Step(138), default);
        Require(overrideCommand.RequestedGear == 2 && overrideCommand.Throttle > controls.Throttle &&
            overrideCommand.Throttle < 1f && overrideCommand.Clutch == 1f && overrideCommand.Handbrake == 1f,
            "le nouvel appui monte le rapport, la rampe numérique part de la valeur précédente et les boutons pleins valent 100 %");

        driver.Capture(1, 1, in sequential, in controls, [up]);
        Require(driver.GetCommand(Step(139), default).Throttle == controls.Throttle &&
            driver.Transmission == new TransmissionState(3, 2, ShiftRefusal.UnavailableGear),
            "l’axe reprend immédiatement et la troisième est refusée pour une boîte à deux rapports");

        NormalizedDrivingControls released = new() { Enabled = true };
        GearRequest reverse = new(GearRequestKind.Reverse);
        driver.Capture(1, 1, in sequential, in released, [reverse]);
        Require(driver.GetCommand(Step(274), new DriverObservation(2f, 1000f, 2f)).RequestedGear == 2 &&
            driver.Transmission.Refusal == ShiftRefusal.ReverseSpeed && driver.GetCommand(Step(275), default).RequestedGear == 2,
            "une marche arrière refusée à cause de la vitesse ne doit pas être rejouée");
        driver.Capture(1, 1, in sequential, in controls, [reverse]);
        Require(driver.GetCommand(Step(276), default).RequestedGear == 2 && driver.Transmission.Refusal == ShiftRefusal.ReverseThrottle,
            "la marche arrière doit respecter la protection liée à l’accélérateur");
        driver.Capture(1, 1, in sequential, in released, [reverse]);
        Require(driver.GetCommand(Step(277), default).RequestedGear == -1, "la marche arrière peut être demandée explicitement à l’arrêt");
        driver.Capture(1, 1, in sequential, in released, [new(GearRequestKind.Neutral)]);
        Require(driver.GetCommand(Step(278), default).RequestedGear == 0, "le point mort s’applique même pendant le délai de passage");

        driver.Capture(1, 1, in sequential, in released, [reverse]);
        driver.Capture(1, 2, in sequential, in released);
        driver.Capture(1, 1, in sequential, in released, [reverse]);
        Require(driver.GetCommand(Step(413), default).RequestedGear == 0,
            "une reconnexion doit purger les fronts enregistrés et rejeter un front tardif issu de l’ancienne génération");

        driver.Capture(1, 2, in sequential, in released, new GearRequest[33]);
        Require(driver.GetCommand(Step(414), default).RequestedGear == 0 && driver.Transmission.Refusal == ShiftRefusal.InputOverflow,
            "un débordement doit signaler l’erreur et neutraliser les demandes manuelles accumulées");

        DriverControlSettings automatic = new(TransmissionMode.Automatic);
        driver.Capture(1, 3, in automatic, in released);
        Require(driver.GetCommand(Step(415), default).RequestedGear == 1, "la bascule en automatique reprend en première");
    }

    public static void SequentialDownshiftToReverse()
    {
        ConfiguredDriver driver = NewConfigured();
        DriverControlSettings sequential = new(TransmissionMode.Sequential);
        NormalizedDrivingControls idle = new() { Enabled = true };
        GearRequest up = new(GearRequestKind.ShiftUp);
        GearRequest down = new(GearRequestKind.ShiftDown);

        driver.Capture(1, 1, in sequential, in idle, [up]);
        Require(driver.GetCommand(Step(1), default).RequestedGear == 1,
            "la montée depuis le point mort doit engager la première");
        driver.Capture(1, 1, in sequential, in idle, [down]);
        Require(driver.GetCommand(Step(2), default).RequestedGear == 0,
            "un rétrogradage depuis la première doit engager le point mort");
        driver.Capture(1, 1, in sequential, in idle, [down]);
        Require(driver.GetCommand(Step(3), default).RequestedGear == -1,
            "un rétrogradage depuis le point mort doit demander la marche arrière à l’arrêt");

        ConfiguredDriver moving = NewConfigured();
        DriverObservation forwardMotion = new(2f, 1000f, 2f);
        moving.Capture(1, 1, in sequential, in idle, [up]);
        moving.GetCommand(Step(1), in forwardMotion);
        moving.Capture(1, 1, in sequential, in idle, [down]);
        moving.GetCommand(Step(2), in forwardMotion);
        moving.Capture(1, 1, in sequential, in idle, [down]);
        Require(moving.GetCommand(Step(3), in forwardMotion).RequestedGear == 0 &&
            moving.Transmission.Refusal == ShiftRefusal.ReverseSpeed,
            "la marche arrière demandée par rétrogradage doit rester refusée en mouvement");
    }

    public static void ConfiguredHPattern()
    {
        ConfiguredDriver driver = NewConfigured();
        DriverControlSettings pattern = new(TransmissionMode.HPattern);
        NormalizedDrivingControls idle = new() { Enabled = true };
        NormalizedDrivingControls first = idle with { HeldGear = 1 };
        NormalizedDrivingControls second = idle with { HeldGear = 2 };
        NormalizedDrivingControls reverse = idle with { HeldGear = -1 };
        driver.Capture(1, 1, in pattern, in first);
        DriverInputs assisted = driver.GetCommand(Step(1), default);
        Require(assisted.RequestedGear == 1 && assisted.Clutch == 1f, "un cran maintenu demande le rapport et bénéficie de l’assistance");
        driver.Capture(1, 1, in pattern, in idle);
        Require(driver.GetCommand(Step(2), default).RequestedGear == 0, "la sortie d’un cran impose immédiatement le point mort");
        driver.Capture(1, 1, in pattern, in second);
        Require(driver.GetCommand(Step(3), default).RequestedGear == 0 && driver.Transmission.Refusal == ShiftRefusal.ShiftCooldown &&
            driver.GetCommand(Step(137), default).RequestedGear == 2,
            "un cran tenu attend la fin du délai avant d’engager le rapport");
        driver.Capture(1, 1, in pattern, in second, [new(GearRequestKind.Neutral)]);
        Require(driver.GetCommand(Step(138), default).RequestedGear == 0 && driver.GetCommand(Step(273), default).RequestedGear == 0,
            "la commande de neutre est prioritaire et le levier tenu ne doit pas réengager le rapport");
        driver.Capture(1, 1, in pattern, second with { HStatus = HPatternStatus.Conflict });
        Require(driver.GetCommand(Step(274), default).RequestedGear == 0 && driver.Transmission.Refusal == ShiftRefusal.ConflictingGates,
            "deux crans doivent neutraliser la boîte et exposer le conflit");
        driver.Capture(1, 1, in pattern, in reverse);
        Require(driver.GetCommand(Step(275), new DriverObservation(1f, 1000f, 1f)).RequestedGear == 0 &&
            driver.GetCommand(Step(276), default).RequestedGear == 0 && driver.Transmission.Refusal == ShiftRefusal.ReverseSpeed,
            "un cran de marche arrière refusé ne doit pas engager la marche arrière plus tard");
        driver.Capture(1, 1, in pattern, in idle);
        driver.GetCommand(Step(277), default);
        driver.Capture(1, 1, in pattern, in reverse);
        Require(driver.GetCommand(Step(278), default).RequestedGear == -1, "un nouvel engagement volontaire du cran applique la marche arrière");
        driver.Capture(1, 2, in pattern, idle with { HStatus = HPatternStatus.AwaitingConfirmation });
        Require(driver.GetCommand(Step(279), default).RequestedGear == 0 && driver.Transmission.Refusal == ShiftRefusal.AwaitingConfirmation,
            "la boîte en H déconnectée repasse au neutre et attend la confirmation de sa position");
        driver.Capture(1, 2, in pattern, second with { HStatus = HPatternStatus.AwaitingConfirmation });
        Require(driver.GetCommand(Step(414), default).RequestedGear == 0, "un cran tenu à la reconnexion n’est pas encore confirmé");
        driver.Capture(1, 2, in pattern, in idle, [new(GearRequestKind.SelectGear, 2)]);
        Require(driver.GetCommand(Step(415), default).RequestedGear == 2 && driver.GetCommand(Step(551), default).RequestedGear == 2,
            "une touche momentanée choisit un rapport et le maintient après le relâchement");

        driver.Capture(1, 2, in pattern, in first);
        Require(driver.GetCommand(Step(552), default).RequestedGear == 1, "le cran maintenu est prioritaire sur le rapport momentané");
        driver.Capture(1, 2, in pattern, in second);
        Require(driver.GetCommand(Step(553), default).RequestedGear == 0 && driver.Transmission.Refusal == ShiftRefusal.ShiftCooldown &&
            driver.GetCommand(Step(688), default).RequestedGear == 2,
            "un changement de cran entre deux lectures quitte l’ancien rapport même si le nouveau attend le délai");

        driver.Capture(1, 2, in pattern, in idle, [new(GearRequestKind.SelectGear, 1)]);
        driver.Reset();
        driver.Capture(2, 2, in pattern, in idle);
        Require(driver.GetCommand(Step(1, 2), default).RequestedGear == 0, "le reset doit écarter une commande d’un ancien essai");
    }

    public static void KeyboardSteeringIsProgressive()
    {
        DriverObservation fast = new(40f, 6000f, 40f, 1f);
        float fastLimit = SettledSteeringAngle(1f, fast);
        float fastRise = SecondsToReach(fast, 0.9f * fastLimit);
        Require(fastRise >= 0.22f && fastRise <= 0.4f,
            $"à 40 m/s, le clavier doit amener la direction au braquage permis en 0,22 à 0,4 s ({fastRise:0.000} s)");

        float tapAngle = SteeringAfter(fast, 0.05f, left: true);
        Require(tapAngle > 0f && tapAngle < 0.25f * fastLimit,
            $"une tape de 50 ms à 40 m/s doit rester une petite correction ({tapAngle / fastLimit:P0} du braquage permis)");

        DriverObservation parked = new(0f, 900f, 0f, 1f);
        float parkedRise = SecondsToReach(parked, 0.99f * SettledSteeringAngle(1f, parked));
        Require(parkedRise <= 0.4f, $"à l'arrêt, le braquage complet doit rester accessible en 0,4 s au plus ({parkedRise:0.000} s)");

        KeyboardDriver keyboard = NewKeyboard();
        keyboard.Capture(1, new KeyboardControls(false, false, true, false, false));
        long tick = 1;
        for (; tick <= 400; tick++) keyboard.GetCommand(Step(tick), in fast);
        keyboard.Capture(1, new KeyboardControls(false, false, false, true, false));
        int toCenter = 0;
        while (keyboard.GetCommand(Step(tick++), in fast).SteeringWheelAngleRad > 0f) toCenter++;
        float centerSeconds = toCenter * PhysicsSession.ReferenceStepDeltaSeconds;
        Require(centerSeconds < 0.7f * fastRise,
            $"le contre-braquage doit ramener la direction au centre plus vite qu'elle ne s'en écarte ({centerSeconds:0.000} s)");
    }

    private static float SecondsToReach(in DriverObservation observation, float angle)
    {
        KeyboardDriver keyboard = NewKeyboard();
        keyboard.Capture(1, new KeyboardControls(false, false, true, false, false));
        for (int tick = 1; tick <= 400; tick++)
            if (keyboard.GetCommand(Step(tick), in observation).SteeringWheelAngleRad >= angle)
                return tick * PhysicsSession.ReferenceStepDeltaSeconds;
        return float.PositiveInfinity;
    }

    private static float SteeringAfter(in DriverObservation observation, float seconds, bool left)
    {
        KeyboardDriver keyboard = NewKeyboard();
        keyboard.Capture(1, new KeyboardControls(false, false, left, !left, false));
        DriverInputs command = default;
        int steps = (int)MathF.Round(seconds / PhysicsSession.ReferenceStepDeltaSeconds);
        for (int tick = 1; tick <= steps; tick++) command = keyboard.GetCommand(Step(tick), in observation);
        return command.SteeringWheelAngleRad;
    }

    private static KeyboardDriver NewKeyboard() => new(SteeringRatio, 2.5f, 2.5f, Gearbox, false);
    private static ConfiguredDriver NewConfigured() => new(new VehicleConfiguration
    {
        SteeringRatio = SteeringRatio, WheelbaseMeters = 2.5f, Gearbox = Gearbox
    });

    private static float SettledSteeringAngle(float? tarmacWeight, DriverObservation? at = null)
    {
        KeyboardDriver keyboard = NewKeyboard();
        keyboard.Capture(1, new KeyboardControls(false, false, true, false, false));
        DriverObservation observation = at ?? new(30f, 2000f, 30f, tarmacWeight);
        DriverInputs command = default;
        for (int tick = 1; tick <= 400; tick++)
            command = keyboard.GetCommand(Step(tick), in observation);
        return command.SteeringWheelAngleRad;
    }

    private static DriverStep Step(long number, long attempt = 1) => new(number, PhysicsSession.ReferenceStepDeltaSeconds, attempt);

    private static void Require(bool condition, string message)
    {
        if (!condition) throw new InvalidOperationException(message);
    }
}
