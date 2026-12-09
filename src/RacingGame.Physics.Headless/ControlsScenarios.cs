using RacingGame.Physics.Headless;
using RacingGame.Controls;
using System.Numerics;
using RacingGame.ForceFeedback;

internal static class ControlsScenarios
{
    private static readonly InputElement Axis = new(InputKind.Axis, 0, "Axe", 0, 1000);
    private static readonly InputElement Button = new(InputKind.Button, 1, "Bouton 1", 0, 1);
    private static readonly DeviceIdentity Wheel = new(SimulatedControlBackend.BackendId, "wheel-1", "wheel", "Volant");
    private static readonly DeviceIdentity Handbrake = new(SimulatedControlBackend.BackendId, "brake-1", "brake", "Frein à main");
    private static readonly FfbActuator Actuator = new(0, "Direction");

    public static void Verify()
    {
        VerifyCalibration();
        VerifyCaptureAndBindings();
        VerifyIdentity();
        VerifyPersistence();
        VerifyCameraSettings();
        VerifyCommandGates();
        VerifyFreeCamera();
    }

    /// <summary>10 000 publications à périphériques constants n'allouent rien, la lecture suit la dernière.</summary>
    public static void VerifySampleBank()
    {
        DeviceSampleBank bank = new();
        ControlDevice device = new(Wheel, [Axis, Button], [Actuator]);
        void Publish(float value)
        {
            int set = bank.BeginWrite(1);
            Dictionary<InputElementId, float> values = bank.Device(set, 0, device, readable: true);
            values[Axis.Id] = value;
            values[Button.Id] = value > 500 ? 1f : 0f;
            bank.Commit(set, 1);
        }
        Require(bank.Read(out _).Count == 0, "banque vide avant la première publication");
        for (int i = 0; i < 10; i++) { Publish(i); bank.Read(out _); }
        long before = GC.GetAllocatedBytesForCurrentThread();
        for (int i = 0; i < 10_000; i++)
        {
            Publish(i % 1000);
            IReadOnlyList<DeviceSample> read = bank.Read(out _);
            if (!read[0].TryRead(InputKind.Axis, 0, out float value) || value != i % 1000) throw new InvalidOperationException($"valeur lue {value} au lieu de {i % 1000}");
        }
        long allocated = GC.GetAllocatedBytesForCurrentThread() - before;
        Require(allocated == 0, $"la banque alloue {allocated} octets sur 10 000 publications");
        IReadOnlyList<DeviceSample> held = bank.Read(out _);
        float heldValue = held[0].Values[Axis.Id];
        for (int i = 0; i < 5; i++) Publish(7);
        Require(held[0].Values[Axis.Id] == heldValue, "le jeu tenu par le lecteur n'est pas réécrit");
        bank.Clear();
        Require(bank.Read(out _).Count == 0, "banque vidée");
    }

    private static void VerifyCameraSettings()
    {
        Require(ControlCatalog.ForVehicle(0).Any(d => d.Action.Kind == ControlActionKind.FovIncrease) &&
            ControlCatalog.ForVehicle(0).Any(d => d.Action.Kind == ControlActionKind.FovDecrease),
            "les actions FOV doivent figurer au catalogue");
        Require(ControlCatalog.ForVehicle(0).Any(d => d.Action.Kind == ControlActionKind.PitLimiter && d.AcceptsDigital && !d.AcceptsAxis),
            "l’action PitLimiter doit figurer au catalogue comme commande numérique");
        Require(!ControlDefaults.Keyboard("K", new KeyboardBindings(1, 2, 3, 4, 5, 6, 7, 8, 9)).Bindings
                .Any(binding => binding.Action.Kind == ControlActionKind.PitLimiter),
            "le limiteur de stand n’a pas d’affectation par défaut (aucun conflit avec les profils existants)");
        ControlProfile keys = ControlDefaults.Keyboard("Clavier", new KeyboardBindings(1, 2, 3, 4, 5, 6, 7, 8, 9, FovIncrease: 10, FovDecrease: 11));
        Require(ProfileValidation.Validate(keys).Count == 0, "les touches FOV par défaut ne doivent pas être en conflit");

        ControlActionKind[] seatActions =
        [
            ControlActionKind.SeatForward, ControlActionKind.SeatBackward, ControlActionKind.SeatUp, ControlActionKind.SeatDown,
            ControlActionKind.SeatPitchUp, ControlActionKind.SeatPitchDown, ControlActionKind.SeatReset
        ];
        Require(seatActions.All(kind => ControlCatalog.ForVehicle(0).Any(d => d.Action.Kind == kind)) &&
            seatActions.All(kind => !ControlDefaults.Keyboard("K", new KeyboardBindings(1, 2, 3, 4, 5, 6, 7, 8, 9)).GetBindings(kind).Equals(null) &&
                ControlDefaults.Keyboard("K", new KeyboardBindings(1, 2, 3, 4, 5, 6, 7, 8, 9)).GetBindings(kind).IsEmpty),
            "les sept actions de siège doivent figurer au catalogue sans affectation par défaut");

        ControlActionKind[] lookActions = [ControlActionKind.LookLeft, ControlActionKind.LookRight, ControlActionKind.LookBack];
        Require(lookActions.All(kind => ControlCatalog.ForVehicle(0).Any(d => d.Action.Kind == kind && d.AcceptsDigital && !d.AcceptsAxis)),
            "les trois commandes de regard (gauche, droite, derrière) doivent figurer au catalogue comme commandes numériques");
    }

    private static void VerifyFreeCamera()
    {
        Require(ControlCatalog.ForVehicle(0).Any(d => d.Action.Kind == ControlActionKind.FreeCamera && d.AcceptsDigital && !d.AcceptsAxis),
            "l’action Caméra libre doit figurer au catalogue comme commande numérique");
        Require(!ControlDefaults.Keyboard("K", new KeyboardBindings(1, 2, 3, 4, 5, 6, 7, 8, 9)).Bindings
                .Any(binding => binding.Action.Kind == ControlActionKind.FreeCamera),
            "la caméra libre n’a pas d’affectation par défaut dans le catalogue");
        ControlProfile keys = ControlDefaults.Keyboard("Clavier", new KeyboardBindings(1, 2, 3, 4, 5, 6, 7, 8, 9, FovIncrease: 10, FovDecrease: 11, FreeCamera: 12));
        Require(keys.Bindings.Any(binding => binding.Action.Kind == ControlActionKind.FreeCamera) && ProfileValidation.Validate(keys).Count == 0,
            "la touche proposée pour la caméra libre ne doit pas être en conflit");

        // Touches de la caméra libre : présélectionnées, partageables avec la conduite, ajoutées une seule fois aux anciens profils.
        ControlProfile azerty = ControlDefaults.Keyboard("K", new KeyboardBindings('A', 'D', 'W', 'S', 5, 6, 7, 8, 9));
        Require(azerty.GetBindings(ControlActionKind.FreeCameraForward).Primary?.Code == 'W' && ProfileValidation.Validate(azerty).Count == 0,
            "une touche de vol peut servir aussi à conduire");
        string directory = Directory.CreateTempSubdirectory("rg-freecam-").FullName;
        try
        {
            ControlProfile old = new() { Name = "Ancien" };
            ProfileStore store = new(directory);
            store.Save(new ProfileLibrary { ActiveProfileId = old.Id, Profiles = [old] });
            ControlProfile migrated = store.Load().Library!.ActiveProfile;
            Require(migrated.GetBindings(ControlActionKind.FreeCameraForward).Primary?.Code == 'W', "ancien profil : touches ajoutées");
            migrated.SetBindings(new(ControlActionKind.FreeCameraForward));
            store.Save(new ProfileLibrary { ActiveProfileId = migrated.Id, Profiles = [migrated] });
            Require(store.Load().Library!.ActiveProfile.GetBindings(ControlActionKind.FreeCameraForward).IsEmpty,
                "une touche effacée ne revient pas");
        }
        finally { Directory.Delete(directory, true); }

        // Pose de départ : la caméra libre doit reproduire exactement la caméra courante.
        Quaternion carRotation = Quaternion.CreateFromYawPitchRoll(0.6f, 0.05f, -0.03f);
        Vector3 carPosition = new(10f, 1f, -20f);
        Quaternion camRotation = Quaternion.CreateFromAxisAngle(Vector3.UnitY, 0.4f) * Quaternion.CreateFromAxisAngle(Vector3.UnitX, -0.2f);
        Vector3 camPosition = carPosition + new Vector3(2f, 3f, 7f);
        FreeCameraRig rig = new();
        rig.Enter(carPosition, carRotation, camPosition, camRotation, 72f);
        rig.Evaluate(carPosition, carRotation, out Vector3 startPosition, out Quaternion startRotation);
        Require(Vector3.Distance(startPosition, camPosition) < 1e-3f && Vector3.Distance(Vector3.Transform(-Vector3.UnitZ, startRotation), Vector3.Transform(-Vector3.UnitZ, camRotation)) < 1e-4f,
            "l’entrée en caméra libre ne doit produire aucun saut de position ni de direction de visée");

        // Bornes : tangage ±89°, distance 0,5 à 30 m, FOV 20° à 100°.
        rig.AddAngles(0f, 10f);
        rig.Snap();
        Require(Near(rig.PitchRadians, FreeCameraRig.MaxPitchRadians) && MathF.Abs(rig.ElevationDegrees + 89f) < 1e-3f,
            "le tangage doit être borné à +89° (vue de dessous)");
        rig.AddAngles(0f, -20f);
        rig.Snap();
        Require(MathF.Abs(rig.ElevationDegrees - 89f) < 1e-3f, "le tangage doit être borné à −89°");
        rig.Zoom(1000f);
        rig.Snap();
        Require(Near(rig.DistanceMeters, 0.5f), "la distance minimale est de 0,5 m");
        rig.Zoom(-1000f);
        rig.Snap();
        Require(Near(rig.DistanceMeters, 30f), "la distance maximale est de 30 m");
        rig.Zoom(5f);
        rig.Snap();
        Require(Near(rig.DistanceMeters, 30f * MathF.Pow(1.12f, -5f)), "le zoom doit progresser de façon exponentielle");
        rig.AdjustFov(-1000f);
        Require(Near(rig.FovDegrees, 20f), "le FOV minimal est de 20°");
        rig.AdjustFov(1000f);
        Require(Near(rig.FovDegrees, 100f), "le FOV maximal est de 100°");

        // Repère voiture : la pose relative ne bouge pas quand la voiture roule et tourne (aucun lissage du suivi).
        foreach (FreeCameraMode mode in new[] { FreeCameraMode.Orbit, FreeCameraMode.Fly })
        {
            FreeCameraRig follow = new();
            follow.Enter(carPosition, carRotation, camPosition, camRotation, 72f);
            follow.SetMode(mode, carPosition, carRotation);
            follow.Evaluate(carPosition, carRotation, out Vector3 p0, out Quaternion r0);
            Vector3 relative0 = Vector3.Transform(p0 - carPosition, Quaternion.Inverse(carRotation));
            Quaternion movedRotation = Quaternion.CreateFromYawPitchRoll(2.1f, -0.1f, 0.2f);
            Vector3 movedPosition = carPosition + new Vector3(-70f, 0.5f, 40f);
            follow.Update(1f / 60f);
            follow.Evaluate(movedPosition, movedRotation, out Vector3 p1, out Quaternion r1);
            Vector3 relative1 = Vector3.Transform(p1 - movedPosition, Quaternion.Inverse(movedRotation));
            Require(Vector3.Distance(relative0, relative1) < 1e-3f &&
                Math.Abs(Quaternion.Dot(Quaternion.Inverse(carRotation) * r0, Quaternion.Inverse(movedRotation) * r1)) > 0.99999f,
                $"en repère voiture ({mode}), la pose relative doit rester invariante quand la voiture se déplace");
        }

        // Repère monde : la caméra de vol reste fixe quand la voiture bouge ; le changement de repère conserve la position.
        FreeCameraRig world = new();
        world.Enter(carPosition, carRotation, camPosition, camRotation, 72f);
        world.SetMode(FreeCameraMode.Fly, carPosition, carRotation);
        world.SetCarFrame(false, carPosition, carRotation);
        world.Evaluate(carPosition, carRotation, out Vector3 w0, out _);
        world.Evaluate(carPosition + new Vector3(30f, 0f, 0f), Quaternion.Identity, out Vector3 w1, out _);
        Require(Vector3.Distance(w0, camPosition) < 1e-3f && Vector3.Distance(w0, w1) < 1e-4f,
            "le changement de repère doit conserver la position et la caméra de vol fixe dans le monde doit rester immobile");
        world.Fly(new Vector3(0f, 0f, 1f), fast: true, slow: false, dt: 0.5f);
        world.Evaluate(carPosition, carRotation, out Vector3 w2, out _);
        Require(Math.Abs(Vector3.Distance(w2, w0) - 6f * 4f * 0.5f) < 1e-3f, "Maj doit multiplier la vitesse de vol par quatre");

        VerifyFreeCameraGround();

        // Sortie : la logique pure ne retient rien de la pose précédente ; l’état redevient inactif.
        rig.Exit();
        Require(!rig.Active, "la sortie doit désactiver la caméra libre");
    }

    private static void VerifyFreeCameraGround()
    {
        const float Margin = 0.15f;
        Vector3 car = new(0f, 0.5f, 0f);
        Quaternion level = Quaternion.Identity;
        Quaternion cam = Quaternion.CreateFromAxisAngle(Vector3.UnitX, -0.3f);
        Vector3 camPos = car + new Vector3(0f, 2.5f, 7f);
        FreeCameraRig Make(Func<Vector3, float?>? ground)
        {
            FreeCameraRig made = new() { GroundHeight = ground };
            made.Enter(car, level, camPos, cam, 72f);
            return made;
        }

        // Orbite à -89° sur sol plat : caméra au moins à sol + marge, visée conservée sur le pivot.
        FreeCameraRig orbit = Make(_ => 0f);
        orbit.AddAngles(0f, 10f);
        orbit.Snap();
        orbit.Evaluate(car, level, out Vector3 low, out Quaternion lowRotation);
        Vector3 toPivot = Vector3.Normalize(orbit.Pivot(car, level) - low);
        Require(low.Y >= Margin - 1e-4f && Vector3.Dot(Vector3.Transform(-Vector3.UnitZ, lowRotation), toPivot) > 0.9999f,
            "l’orbite à -89° doit rester au-dessus de la piste en visant le pivot");
        // Remontée de l'élévation : retour exact à la pose non contrainte (aucune accumulation sous le sol).
        FreeCameraRig free = Make(null);
        foreach (FreeCameraRig rig in new[] { orbit, free })
        {
            rig.AddAngles(0f, -20f);

            rig.Snap();
        }
        orbit.Evaluate(car, level, out Vector3 up, out _);
        free.Evaluate(car, level, out Vector3 reference, out _);
        Require(up.Y > 1f && Vector3.Distance(up, reference) < 1e-3f, "en remontant l’élévation, la caméra doit retrouver la pose non contrainte");

        // Vol vers le bas : hauteur bornée, déplacement horizontal conservé ; repère voiture et monde.
        foreach (bool carFrame in new[] { true, false })
        {
            FreeCameraRig fly = Make(_ => 0f);
            fly.SetMode(FreeCameraMode.Fly, car, level);
            fly.SetCarFrame(carFrame, car, level);
            fly.Evaluate(car, level, out Vector3 start, out _);
            for (int i = 0; i < 100; i++) fly.Fly(new Vector3(0f, -1f, 0.5f), false, false, 0.1f);
            fly.Evaluate(car, level, out Vector3 end, out _);
            Require(MathF.Abs(end.Y - Margin) < 1e-3f && new Vector2(end.X - start.X, end.Z - start.Z).Length() > 1f,
                $"le vol vers le bas doit glisser le long de la piste (repère voiture : {carFrame})");
            fly.Evaluate(car + new Vector3(0f, 3f, 0f), level, out Vector3 raised, out _);
            Require(carFrame ? MathF.Abs(raised.Y - (end.Y + 3f)) < 1e-3f : MathF.Abs(raised.Y - end.Y) < 1e-3f,
                $"la position interne doit être ramenée à la position contrainte (repère voiture : {carFrame})");
        }

        // Pente, sans échantillon (dernière hauteur valide, puis repli sur la voiture), sans piste.
        FreeCameraRig slope = Make(p => 0.2f * p.X);
        slope.AddAngles(0f, 10f);
        slope.AddAngles(0.9f, 0f);
        slope.Snap();
        slope.Evaluate(car, level, out Vector3 onSlope, out _);
        Require(onSlope.Y >= 0.2f * onSlope.X + Margin - 1e-3f, "la caméra doit rester au-dessus d’une piste inclinée");
        bool sampled = true;
        FreeCameraRig blind = Make(_ => sampled ? 0f : null);
        blind.AddAngles(0f, 10f);
        blind.Snap();
        blind.Evaluate(car, level, out Vector3 withSample, out _);
        sampled = false;
        blind.Evaluate(car, level, out Vector3 lastKnown, out _);
        Require(MathF.Abs(withSample.Y - Margin) < 1e-3f && MathF.Abs(lastKnown.Y - Margin) < 1e-3f,
            "sans échantillon, la dernière hauteur valide doit servir de plancher");
        FreeCameraRig fallback = Make(_ => null);
        fallback.AddAngles(0f, 10f);
        fallback.Snap();
        fallback.Evaluate(car, level, out Vector3 fallbackPosition, out _);
        Require(MathF.Abs(fallbackPosition.Y - (car.Y - 0.3f + Margin)) < 1e-3f, "sans aucun échantillon, le plancher se replie sur la voiture");
        FreeCameraRig none = Make(null);
        none.AddAngles(0f, 10f);
        none.Snap();
        none.Evaluate(car, level, out Vector3 unconstrained, out _);
        Require(unconstrained.Y < 0f, "sans référence de piste, la caméra ne doit pas être bloquée");

        // Le sol qui saute vers le bas ne fait pas retomber la caméra d'un coup : descente progressive du plancher.
        float height = 1f;
        FreeCameraRig step = Make(_ => height);
        step.AddAngles(0f, 10f);
        step.Snap();
        step.Evaluate(car, level, out Vector3 high, out _);
        height = 0f;
        step.Update(1f / 240f);
        step.Evaluate(car, level, out Vector3 dropped, out _);
        Require(dropped.Y > 0.9f * high.Y && dropped.Y <= high.Y, "le plancher doit descendre progressivement quand la piste s’abaisse");
    }

    private static void VerifyCalibration()
    {
        AxisCalibration steering = AxisCalibration.Steering(1000, 650, 100, 0f);
        Require(steering.Validate(Axis) is null && Near(steering.Normalize(825), 0.5f) &&
            Near(steering.Normalize(375), -0.5f) && Near(steering.Normalize(650), 0f),
            "la direction inversée doit accepter deux demi-courses asymétriques");
        Require(Near((steering with { Inverted = true }).Normalize(1000), -1f),
            "l’inversion logicielle doit inverser le sens du braquage");
        Require((steering with { Center = 99 }).Validate(Axis) is not null &&
            (steering with { Center = 999 }).Validate(Axis) is not null,
            "un centre hors plage ou trop proche d’une butée doit être refusé");

        AxisCalibration direct = AxisCalibration.Steering(0, 500, 1000);
        Require(direct.StartDeadzone == 0f && direct.Normalize(499) > 0f && direct.Normalize(501) < 0f,
            "une direction fraîchement calibrée ne doit pas avoir de zone morte au centre (base direct drive)");

        AxisCalibration pedal = AxisCalibration.Pedal(900, 400, 0.1f, 0.1f);
        Require(pedal.Validate(Axis) is null && Near(pedal.Normalize(875), 0) &&
            Near(pedal.Normalize(650), 0.5f) && Near(pedal.Normalize(425), 1),
            "les zones mortes et l’effort maximal choisi doivent borner la sortie");
    }

    private static void VerifyCaptureAndBindings()
    {
        using var backend = new SimulatedControlBackend();
        backend.Connect(new ControlDevice(Wheel, [Axis, Button], [Actuator]));
        backend.Connect(new ControlDevice(Handbrake, [Axis], []));
        backend.SetInput(Wheel.InstanceId, InputKind.Button, Button.Code, 1);
        var axes = new InputCapture(InputKind.Axis);
        var digital = new InputCapture(InputKind.Button);
        Require(!axes.BeginCapture(), "la capture doit attendre la mesure du repos");
        for (int sample = 0; sample < 8; sample++)
        {
            backend.SetInput(Wheel.InstanceId, InputKind.Axis, Axis.Code, 500 + sample % 2 * 10);
            backend.SetInput(Handbrake.InstanceId, InputKind.Axis, Axis.Code, 100 + sample % 2 * 3);
            axes.ObserveBaseline(backend.ReadDevices());
            digital.ObserveBaseline(backend.ReadDevices());
        }
        Require(axes.BeginCapture() && digital.BeginCapture(), "huit mesures suffisent à armer la capture");
        backend.SetInput(Wheel.InstanceId, InputKind.Axis, Axis.Code, 535);
        Require(axes.Observe(backend.ReadDevices()).Count == 0 && digital.Observe(backend.ReadDevices()).Count == 0,
            "le bruit et le bouton maintenu au démarrage ne doivent pas être capturés");
        backend.SetInput(Wheel.InstanceId, InputKind.Axis, Axis.Code, 700);
        backend.SetInput(Handbrake.InstanceId, InputKind.Axis, Axis.Code, 300);
        Require(axes.Observe(backend.ReadDevices()).Count == 2,
            "deux axes en mouvement doivent rester proposés pour confirmation");
        backend.SetInput(Wheel.InstanceId, InputKind.Button, Button.Code, 0);
        digital.Observe(backend.ReadDevices());
        backend.SetInput(Wheel.InstanceId, InputKind.Button, Button.Code, 1);
        Require(digital.Observe(backend.ReadDevices()).Count == 1, "un nouvel appui peut être capturé");

        ControlProfile profile = ControlDefaults.Hardware("Volant simulé");
        DigitalBinding fallback = new(Wheel, Button.Code);
        profile.SetBindings(new(ControlActionKind.Handbrake,
            new AxisBinding(Handbrake, Axis.Code, AxisCalibration.Pedal(100, 500, 0f)), fallback));
        Require(Near(BindingResolver.Resolve(profile, backend.ReadDevices()).Pedal(ControlActionKind.Handbrake), 1),
            "le secours numérique doit appliquer entièrement le frein à main");
        backend.SetInput(Wheel.InstanceId, InputKind.Button, Button.Code, 0);
        Require(Near(BindingResolver.Resolve(profile, backend.ReadDevices()).Pedal(ControlActionKind.Handbrake), 0.5f),
            "la valeur intermédiaire doit reprendre au relâchement");
        profile.SetBindings(new(ControlActionKind.Handbrake, profile.GetBindings(ControlActionKind.Handbrake).Axis));
        profile.SetBindings(new(ControlActionKind.ShiftUp, Primary: fallback));
        profile.SetBindings(new(ControlAction.ForGear(7), Primary: fallback with { Behavior = DigitalBehavior.Held }));
        Require(ProfileValidation.Validate(profile).Count == 0 &&
            !ControlCatalog.ForVehicle(5).Any(action => action.Action == ControlAction.ForGear(7)),
            "la même entrée est permise entre modes exclusifs et un autre véhicule conserve le rapport affecté");
        profile.SetBindings(new(ControlActionKind.Reset, Primary: fallback));
        Require(ProfileValidation.Validate(profile).Count > 0, "les actions simultanées doivent signaler le conflit");

        IForceFeedbackOutput output = backend.CreateOutput(Wheel, Actuator.Code);
        Require(output.TrySend(0.03f), "la sortie simulée doit pouvoir recevoir une consigne");
        backend.Disconnect(Wheel.InstanceId);
        Require(output is SimulatedForceFeedbackOutput { Command: 0f, Status: ForceFeedbackStatus.AcquisitionLost } &&
            BindingResolver.Resolve(profile, backend.ReadDevices()).Get(ControlActionKind.ShiftUp)
                .Primary is { IsAvailable: false, IsDown: false },
            "une déconnexion doit annuler les boutons et arrêter l’effet");
    }

    private static void VerifyCommandGates()
    {
        using var backend = new SimulatedControlBackend();
        InputElement second = new(InputKind.Button, 2, "Bouton 2", 0, 1);
        backend.Connect(new ControlDevice(Wheel, [Axis, Button, second], []));
        backend.Connect(new ControlDevice(Handbrake, [Axis], []));

        // A pedal reporting a stale mid-travel value stays at rest until its raw value first changes.
        ControlProfile pedals = ControlDefaults.Hardware("Pédales");
        pedals.SetBindings(new(ControlActionKind.Throttle, new AxisBinding(Handbrake, Axis.Code, AxisCalibration.Pedal(100, 500, 0f))));
        CommandGates gates = new();
        backend.SetInput(Handbrake.InstanceId, InputKind.Axis, Axis.Code, 300);
        float Throttle() => BindingResolver.Resolve(pedals, gates.GatePedals(pedals, backend.ReadDevices())).Pedal(ControlActionKind.Throttle);
        Require(Near(Throttle(), 0f) && Near(Throttle(), 0f), "une pédale à valeur figée à l’acquisition doit rester au repos");
        backend.SetInput(Handbrake.InstanceId, InputKind.Axis, Axis.Code, 310);
        Require(Throttle() > 0.01f, "la pédale doit répondre dès que sa valeur brute change");
        backend.SetInput(Handbrake.InstanceId, InputKind.Axis, Axis.Code, 300);
        Require(Throttle() > 0.01f, "une pédale armée ne revient pas au verrou de repos");

        // Maintained gear gates: both held means a conflict; a held gate must be released unless the screen close arms it.
        ControlProfile box = ControlDefaults.Hardware("Boîte en H");
        box.Transmission = TransmissionMode.HPattern;
        box.SetBindings(new(ControlAction.ForGear(1), Primary: new DigitalBinding(Wheel, Button.Code, DigitalBehavior.Held)));
        box.SetBindings(new(ControlAction.ForGear(2), Primary: new DigitalBinding(Wheel, second.Code, DigitalBehavior.Held)));
        box.SetBindings(new(ControlAction.ForGear(3), Primary: new DigitalBinding(Wheel, 9)));
        ControlAction[] held = CommandGates.HeldGateActions(box).ToArray();
        Require(held.Length == 2 && held.All(action => action.Kind == ControlActionKind.Gear),
            "seuls les rapports affectés en maintenu sont des crans");
        backend.SetInput(Wheel.InstanceId, InputKind.Button, Button.Code, 1);
        IReadOnlyList<DeviceSample> samples = backend.ReadDevices();
        ResolvedControls resolved = BindingResolver.Resolve(box, samples);
        Require(gates.HeldGears(resolved, held).SequenceEqual([1]) &&
            CommandGates.ConnectedGearDevices(resolved, held).Single() == Wheel,
            "un cran maintenu donne son rapport et son périphérique");
        backend.SetInput(Wheel.InstanceId, InputKind.Button, second.Code, 1);
        resolved = BindingResolver.Resolve(box, backend.ReadDevices());
        Require(gates.HeldGears(resolved, held).Length == 2, "deux crans maintenus ensemble doivent être détectés");

        gates.BlockHeld(backend.ReadDevices(), box);
        resolved = BindingResolver.Resolve(box, backend.ReadDevices());
        Require(gates.IsBlocked(Wheel, Button.Id) && !gates.IsDown(resolved.Get(ControlAction.ForGear(1))) &&
            gates.HeldGears(resolved, held).Length == 0 && gates.HeldGears(resolved, held, requireReleased: false).Length == 2,
            "un cran déjà maintenu à la prise de focus doit être relâché avant de compter");
        gates.ReleaseGateInputs(box, backend.ReadDevices());
        Require(!gates.IsBlocked(Wheel, Button.Id) && gates.HeldGears(resolved, held).Length == 2,
            "la confirmation de la boîte arme les crans maintenus");
        gates.BlockHeld(backend.ReadDevices(), box, [Handbrake]);
        Require(!gates.IsBlocked(Wheel, Button.Id), "le filtre de périphérique limite le blocage");
        gates.AllowHeldGearOnClose = true;
        gates.BlockHeld(backend.ReadDevices(), box);
        Require(!gates.IsBlocked(Wheel, Button.Id), "à la fermeture d’un écran, un cran maintenu reste armé");
        gates.AllowHeldGearOnClose = false;
        backend.SetInput(Wheel.InstanceId, InputKind.Button, Button.Code, 0);
        backend.SetInput(Wheel.InstanceId, InputKind.Button, second.Code, 0);
        gates.BlockHeld(backend.ReadDevices(), box);
        gates.ReleaseUnheld(backend.ReadDevices().ToDictionary(sample => sample.Device.Identity));
        Require(!gates.IsBlocked(Wheel, Button.Id), "un bouton relâché cesse d’être bloqué");
    }

    private static void VerifyIdentity()
    {
        ControlDevice known = new(Wheel, [Axis], []);
        var moved = known with { Identity = Wheel with { InstanceId = "new-port" } };
        var twin = known with { Identity = Wheel with { InstanceId = "second-wheel" } };
        Require(DeviceMatcher.Resolve(Wheel, [known, twin]).Device == known,
            "l’instance connue doit être choisie malgré un nom en double");
        Require(DeviceMatcher.Resolve(Wheel, [moved, twin]) is { Status: DeviceMatchStatus.NeedsConfirmation, Device: null } &&
            DeviceMatcher.Resolve(Wheel, [moved]).Status == DeviceMatchStatus.NeedsConfirmation,
            "un changement de port sans identifiant permanent doit demander une confirmation");
        var stored = Wheel with { PersistentId = "serial-1" };
        var serial = moved with { Identity = moved.Identity with { PersistentId = "serial-1" } };
        Require(DeviceMatcher.Resolve(stored, [serial, twin]).Device == serial,
            "un identifiant matériel permanent doit permettre la reconnexion automatique");
        ControlProfile profile = ControlDefaults.Hardware("Transfert");
        profile.SetBindings(new(ControlActionKind.Steering, new AxisBinding(Wheel, Axis.Code, AxisCalibration.Steering(0, 500, 1000))));
        profile.Ffb = new(FfbMode.DirectInput, new ForceFeedbackSettings(), true, 0, Wheel, Actuator.Code);
        Require(profile.ReassociateDevice(Wheel, moved.Identity) == 2 && profile.Ffb.Device == moved.Identity &&
            profile.GetBindings(ControlActionKind.Steering).Axis?.Device == moved.Identity,
            "le transfert confirmé doit déplacer les références d’entrée et de retour de force");
    }

    private static void VerifyPersistence()
    {
        string testData = Path.Combine(AppContext.BaseDirectory, HeadlessEnvironment.UniqueName("controls-test-"));
        DirectoryInfo directory = Directory.CreateDirectory(testData);
        try
        {
            var store = new ProfileStore(directory.FullName);
            ControlProfile keys = ControlDefaults.Keyboard("Clavier", new KeyboardBindings(1, 2, 3, 4, 5, 6, 7, 8, 9));
            ControlProfile wheel = ControlDefaults.Hardware("Volant");
            wheel.Transmission = TransmissionMode.HPattern;
            wheel.Ffb = new(FfbMode.DirectInput, new ForceFeedbackSettings(OutputLimit: 0.35f), true, 16, Wheel, Actuator.Code);
            wheel.SetBindings(new(ControlActionKind.Handbrake,
                new AxisBinding(Handbrake, Axis.Code, AxisCalibration.Pedal(100, 500, 0f))));
            var library = new ProfileLibrary { ActiveProfileId = keys.Id, Profiles = [keys, wheel] };
            store.Save(library);
            ProfileLibrary next = library.Clone();
            next.ActiveProfileId = wheel.Id;
            store.Save(next);
            ProfileLibrary loaded = store.Load().Library ?? throw new InvalidOperationException("bibliothèque absente");
            Require(loaded.ActiveProfile.Id == wheel.Id && loaded.ActiveProfile.Ffb == wheel.Ffb &&
                loaded.ActiveProfile.Transmission == TransmissionMode.HPattern &&
                loaded.ActiveProfile.GetBindings(ControlActionKind.Handbrake) == wheel.GetBindings(ControlActionKind.Handbrake),
                "la sauvegarde doit restaurer le profil actif et ses paramètres");
            // A profile saved before the direct drive processor (filter, 80 N·m reference) is reset to the new defaults, keeping the sign.
            string file = Path.Combine(directory.FullName, ProfileStore.FileName);
            string legacy = System.Text.RegularExpressions.Regex.Replace(File.ReadAllText(file), @"""settings"":\s*\{[^}]*\}",
                @"""settings"": { ""referenceTorqueNm"": 80, ""outputLimit"": 0.25, ""nominalGain"": 1, ""sign"": -1, ""filterHertz"": 35 }");
            File.WriteAllText(file, legacy);
            ProfileLibrary migrated = store.Load().Library ?? throw new InvalidOperationException("profil historique illisible");
            ForceFeedbackSettings migratedSettings = migrated.ActiveProfile.Ffb.Settings;
            Require(migratedSettings.ReferenceTorqueNm == 12f && migratedSettings.FilterHertz == 0f && migratedSettings.Sign == -1 &&
                migratedSettings.DirectDriveRevision == ForceFeedbackSettings.CurrentRevision && migratedSettings.NominalGain == 0.19f && migrated.ActiveProfile.Ffb.Gain == 16,
                "un profil FFB historique doit revenir aux réglages direct drive en gardant le sens et la force globale");
            // Revision 1 (direct drive, removed gains saved): the weight and the sign are kept, the removed gains and the rest are forgotten.
            string revisionOne = System.Text.RegularExpressions.Regex.Replace(File.ReadAllText(file), @"""settings"":\s*\{[^}]*\}",
                @"""settings"": { ""directDriveRevision"": 1, ""nominalGain"": 0.3, ""sign"": -1, ""outputLimit"": 0.5, ""absGain"": 2, ""lowBandGain"": 1.5, ""filterHertz"": 20 }");
            File.WriteAllText(file, revisionOne);
            ForceFeedbackSettings fromOne = store.Load().Library?.ActiveProfile.Ffb.Settings ?? throw new InvalidOperationException("profil révision 1 illisible");
            Require(fromOne.DirectDriveRevision == ForceFeedbackSettings.CurrentRevision && fromOne.NominalGain == 0.3f && fromOne.Sign == -1 &&
                fromOne.FilterHertz == 0f && fromOne.OutputLimit == 1f && fromOne.LateralGain == 1f && fromOne.DetailGain == 1f,
                "un profil de révision 1 garde le sens et le poids, oublie les gains supprimés et passe à la révision courante");
            File.WriteAllText(file, legacy);
            ProfileLibrary invalid = next.Clone();
            invalid.ActiveProfile.Name = keys.Name;
            try
            {
                store.Save(invalid);
                throw new InvalidOperationException("les noms dupliqués doivent être refusés");
            }
            catch (InvalidDataException) { }
            string path = Path.Combine(directory.FullName, ProfileStore.FileName);
            File.WriteAllText(path + ".interrupted.tmp", "{");
            Require(store.Load().Library?.ActiveProfileId == wheel.Id, "un temporaire interrompu doit être ignoré");
            File.WriteAllText(path, "{");
            Require(store.Load() is { Warning: not null, Library: { } backup } && backup.ActiveProfileId == keys.Id,
                "le chargement doit revenir à la dernière copie valide");
            store.Save(next);
            Require(store.Load().Library?.ActiveProfileId == wheel.Id && File.Exists(path + ".bak"),
                "réparer le fichier principal doit conserver sa copie valide");
        }
        finally
        {
            directory.Delete(recursive: true);
        }
    }

    private static bool Near(float value, float expected) => MathF.Abs(value - expected) < 1e-5f;

    private static void Require(bool condition, string reason)
    {
        if (!condition) throw new InvalidOperationException(reason);
    }
}
