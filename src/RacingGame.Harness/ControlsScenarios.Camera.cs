using RacingGame.Controls;
using System.Numerics;
using RacingGame.ForceFeedback;

namespace RacingGame.Harness;

public static partial class ControlsScenarios
{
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

}
