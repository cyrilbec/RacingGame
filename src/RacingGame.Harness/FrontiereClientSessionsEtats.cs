using System.Numerics;
using RacingGame.AI;
using RacingGame.Controls;
using RacingGame.Frontend.Settings;
using RacingGame.Host;
using RacingGame.Physics.Contracts;
using RacingGame.Physics.Presentation;
using RacingGame.Physics.Track;
using RacingGame.Physics.Weather;
using RacingGame.Session;
using RacingGame.Session.Replay;

namespace RacingGame.Harness;

// Sessions factices des états que ni la base ni les premières sessions ne provoquent : journée chaude, commandes du pilote, pluie derrière un adversaire.
public static partial class FrontiereClientScenarios
{
    // ---- Chaud : rejeu d'une journée chaude et claire, voiture turbo à aéro active, relevé de pied à haut régime, freinage -------------

    public static DriverInputs[] HotScript()
    {
        // Gaz et rapports montants jusqu'à haut régime, relevé de pied (postcombustion de l'antiretard), puis freinage avec embrayage et frein à main.
        DriverInputs[] commands = new DriverInputs[12_000];
        for (int i = 0; i < commands.Length; i++)
        {
            double seconds = i / 1000d;
            commands[i] = new DriverInputs
            {
                RequestedGear = seconds < 1.5 ? 1 : seconds < 3.5 ? 2 : 3,
                Throttle = seconds < .2 || seconds is > 7 and < 9 || seconds > 10 ? 0f : 1f,
                AntiLagEnabled = true,
                Brake = seconds is > 9.2 and < 10 ? .6f : 0f,
                Clutch = seconds is > 10.2 and < 11 ? .5f : 0f,
                Handbrake = seconds is > 10.5 and < 11.5 ? .4f : 0f,
            };
        }
        return commands;
    }

    public static Played RunHot(string clientRoot, string userData)
    {
        string path = Path.Combine(userData, "chaud.rgreplay");
        // Journée chaude et claire : aucune chronologie des préréglages ne dépasse 18 °C, la météo vient donc de l'en-tête du rejeu.
        ReplayConditions hot = new(new WeatherTimeline([new WeatherKey(0, 0, .1f, 32f)]), InitialTrackWater.Dry, null);
        using (GameHost probe = GameHost.Create(Options(clientRoot, Path.Combine(userData, "enregistrement"), null, null, TurboAeroId)))
        {
            probe.Compose();
            new ReplayFile(new ReplayHeader { VehicleId = TurboAeroId, StageId = StageId, PhysicsHz = 1000 }.With(in hot), probe.Spawn, HotScript()).Save(path);
        }
        SteppedHost pace = new();
        HostOptions options = Options(clientRoot, Path.Combine(userData, "lecture"), pace, null, TurboAeroId) with
        {
            ReplayPath = path,
            ReplayVerdictMessage = "Rejeu possible, mais le résultat peut différer : essai factice.",
        };
        return Drive(ProbeScript.Hot, options, pace, 60 * 13, null, null);
    }

    // ---- Commandes : pédales, volant et frein à main tenus par le clavier, rapport refusé -----------------------------------------------

    public static Played RunControls(string clientRoot, string userData)
    {
        SteppedHost pace = new();
        HashSet<int> held = [];
        HostOptions options = Options(clientRoot, userData, pace, null) with { IsKeyDown = held.Contains };
        return Drive(ProbeScript.Controls, options, pace, 400, host =>
        {
            ControlProfile draft = host.Controls.ActiveProfile.Clone();
            draft.Transmission = TransmissionMode.Sequential;
            draft.Bindings.Add(new ActionBindings(ControlActionKind.ShiftDown, Primary: new DigitalBinding(ControlDefaults.KeyboardDevice, HostKeys.Z)));
            draft.SetBindings(draft.GetBindings(ControlActionKind.Clutch) with { Primary = new DigitalBinding(ControlDefaults.KeyboardDevice, HostKeys.K) });
            string? error = host.Controls.Apply(draft);
            if (error is not null) throw new InvalidOperationException($"profil refusé : {error}");
        }, (GameHost host, int i, in FrameView _) =>
        {
            host.UpdateControls(Frame); // lecture des périphériques, comme le client à chaque image
            if (i == 10) { held.Add(HostKeys.Left); held.Add(HostKeys.Down); held.Add(HostKeys.Space); held.Add(HostKeys.K); }
            if (i == 60) { held.Remove(HostKeys.Down); held.Add(HostKeys.Up); }
            // Boîte au point mort au départ : le rétrogradage accélérateur enfoncé demande la marche arrière, refusée.
            if (i == 100) { held.Add(HostKeys.Z); host.NotifyKeyPress(HostKeys.Z, host.Loop!.Clock.GetTimestamp()); }
            if (i == 140) held.Remove(HostKeys.Z);
            if (i == 200) host.OnSideAction(ControlActionKind.Telemetry); // la touche de télémétrie : l'hôte publie TelemetryPanelVisible
            return true;
        });
    }

    /// <summary>
    /// Pilote qui « calcule » 1,5 ms de temps virtuel tous les 50 pas (budget d'un lot : 1 ms) : durée de calcul, lots hors budget et
    /// retard de la boucle deviennent non nuls sans dépendre de la vitesse de la machine.
    /// </summary>
    public sealed class CostlyDriver(IDriverCommandSource inner, VirtualClock clock) : IDriverCommandSource
    {
        public bool ReadsSharedTrackState => inner.ReadsSharedTrackState;
        public void Reset() => inner.Reset();

        public DriverInputs GetCommand(in DriverStep step, in DriverObservation observation)
        {
            if (step.StepNumber % 50 == 0) clock.Consume(clock.Ticks(.0015));
            return inner.GetCommand(in step, in observation);
        }
    }

    // ---- Groupe motopropulseur et écran animé : véhicule de test sous la pluie derrière un adversaire (push-to-pass, hybride, transformation, images, second écran, gerbe) ----------

    public const string AnimatedDashId = "test_tableau_anime";

    /// <summary>L'IA suit la route ; les commandes du groupe motopropulseur sont ajoutées par-dessus, à heure fixe.</summary>
    public sealed class PowertrainDriver(IDriverCommandSource ai) : IDriverCommandSource
    {
        public bool ReadsSharedTrackState => true;
        public void Reset() => ai.Reset();

        public DriverInputs GetCommand(in DriverStep step, in DriverObservation observation)
        {
            double seconds = step.StepNumber / 1000d;
            return ai.GetCommand(in step, in observation) with
            {
                // Deux fronts : activation à 1 s, arrêt à 3 s (le délai de réactivation court alors).
                PushToPass = seconds is (> 1 and < 1.2) or (> 3 and < 3.2),
                HybridDeploy = seconds is > 1 and < 8,
                HybridRegen = seconds > 8 ? 1f : 0f,
            };
        }
    }

    public static Played RunPowertrain(string clientRoot, string userData)
    {
        SteppedHost pace = new();
        GameHost? created = null;
        IDriverCommandSource driver = new PowertrainDriver(new LateDriver(() =>
        {
            VehicleSpecs specs = created!.Specs;
            RacingLine line = RacingLine.Constant(new DrivableCorridor(created.Stage), 0);
            return new AiDriver(in specs, line, AiDriverScenarios.CapabilityOf(VehicleId, in specs), .85f);
        }));
        // Piste détrempée et adversaire de l'IA devant : le joueur le suit dans sa gerbe, qui mouille le pare-brise.
        HostOptions options = Options(clientRoot, userData, pace, driver, AnimatedDashId) with
        {
            Opponents = [VehicleId],
            OpponentCapability = (id, specs) => AiDriverScenarios.CapabilityOf(id, in specs),
            Conditions = new HostConditions(HostWeatherPreset.Constant, 90f, 1, 1d, HostInitialWater.Soaked, "wet"),
        };
        return Drive(ProbeScript.Powertrain, options, pace, 60 * 20, null, null,
            host => created = host);
    }

    // ---- Course : trois tours contre un adversaire, départ anticipé du joueur (pénalité), sortie de piste après le départ (avertissement), écart ----

    /// <summary>L'IA suit la route sans attendre les feux (départ anticipé) ; un coup de volant à heure fixe la sort de la piste (limites de piste).</summary>
    public sealed class RaceDriver(IDriverCommandSource ai) : IDriverCommandSource
    {
        /// <summary>Vitesse au-delà de laquelle le joueur lève le pied (43 km/h) : le plafond ne dépend pas de l'adhérence ni du modèle de pneu.</summary>
        public const float CruiseSpeedMps = 12f;

        public bool ReadsSharedTrackState => true;
        public void Reset() => ai.Reset();

        public DriverInputs GetCommand(in DriverStep step, in DriverObservation observation)
        {
            double seconds = step.StepNumber / 1000d;
            DriverInputs inputs = ai.GetCommand(in step, in observation);
            // Allure plafonnée : quelle que soit la physique, l'adversaire (à son allure de course) double le joueur bien avant les deux minutes de la session.
            if (observation.SpeedMps > CruiseSpeedMps) inputs = inputs with { Throttle = 0f, Brake = .15f };
            return seconds is > 9 and < 10.5 ? inputs with { SteeringWheelAngleRad = inputs.SteeringWheelAngleRad + 1f } : inputs;
        }
    }

    public static Played RunRace(string clientRoot, string userData)
    {
        SteppedHost pace = new();
        GameHost? created = null;
        // Joueur plus lent que l'adversaire (allure .1, vitesse plafonnée à RaceDriver.CruiseSpeedMps) : celui-ci le double, d'où l'écart à la voiture de devant.
        // L'adversaire part derrière lui, sur l'axe et sans perception : le joueur roule 3 m à côté pour lui laisser le passage.
        IDriverCommandSource driver = new RaceDriver(new LateDriver(() =>
        {
            VehicleSpecs specs = created!.Specs;
            RacingLine line = RacingLine.Constant(new DrivableCorridor(created.Stage), 3f);
            return new AiDriver(in specs, line, AiDriverScenarios.CapabilityOf(VehicleId, in specs), .1f);
        }));
        HostOptions options = Options(clientRoot, userData, pace, driver) with
        {
            Opponents = [VehicleId],
            OpponentCapability = (id, specs) => AiDriverScenarios.CapabilityOf(id, in specs),
            RaceLaps = 3,
        };
        // Jouée jusqu'à ce que l'écart à la voiture de devant soit publié (au plus deux minutes) : la durée du dépassement dépend de l'IA.
        return Drive(ProbeScript.Race, options, pace, 60 * 120, null,
            (GameHost host, int i, in FrameView last) => i < 60 * 15 || last.Race.GapAhead[0] == 0,
            host => created = host);
    }

    // ---- Pluie : piste détrempée, départ en patinage, adversaire de l'IA qui double sous la pluie, balai au ressort affaibli -----------

    public static Played RunRain(string clientRoot, string userData)
    {
        // Heure choisie (mode date, site de Sebring) : seule session qui écrit FrameView.Sky en mode 1.
        SteppedHost pace = new();
        HostOptions options = RainOptions(clientRoot, userData, pace, [VehicleId], null);
        // Un volant lu à chaque image : la lecture est horodatée comme le fait l'axe rapide, et la latence se mesure par le chemin normal
        // (pas physique, envoi du couple simulé, image construite), sans écrire aucun champ de la vue.
        WheelReadDriver wheel = new(options.DriverOverride!, pace.Clock);
        return Drive(ProbeScript.Rain, options with { DriverOverride = wheel }, pace, 60 * 30, RainSetup, (GameHost _, int _, in FrameView _) =>
        {
            wheel.Read();
            return true;
        });
    }

    /// <summary>
    /// Pilote dont chaque lecture de volant est horodatée sur l'horloge de la boucle : <see cref="Read"/> est la lecture du périphérique que le client
    /// fait à chaque image, <see cref="InputTimestamp"/> l'instant que le pas physique qui la consomme remet à la mesure de latence.
    /// </summary>
    public sealed class WheelReadDriver(IDriverCommandSource inner, TimeProvider clock) : IDriverCommandSource
    {
        private long _stamp;

        public bool UsesTarmacAssist => inner.UsesTarmacAssist;
        public bool ReadsSharedTrackState => inner.ReadsSharedTrackState;
        public float SteeringLockExcessRadians => inner.SteeringLockExcessRadians;
        public long InputTimestamp => Volatile.Read(ref _stamp);

        /// <summary>Lecture du volant : horodatage courant.</summary>
        public void Read() => Volatile.Write(ref _stamp, clock.GetTimestamp());

        public void Reset() => inner.Reset();

        public DriverInputs GetCommand(in DriverStep step, in DriverObservation observation) => inner.GetCommand(in step, in observation);
    }

    /// <summary>Options de la session de pluie (écrit l'heure choisie dans <paramref name="userData"/>), partagées avec « hôte : vue rejouée identique ».</summary>
    public static HostOptions RainOptions(string clientRoot, string userData, SteppedHost pace, string[] opponents, HostBirdDensity? birds)
    {
        new TimeSettingsFile { Mode = 1, DayNumber = new DateOnly(2026, 12, 24).DayNumber, LocalMinutes = 1230 }.Save(userData);   // 20 h 30 un soir de décembre (pleine lune) : nuit, soleil sous l'horizon, étoiles et éclairage des circuits, décalage d'exposition non nul
        DriverInputs[] commands = new DriverInputs[60_000];
        for (int i = 0; i < commands.Length; i++)
        {
            double seconds = i / 1000d;
            commands[i] = new DriverInputs
            {
                RequestedGear = seconds < 4 ? 1 : seconds < 6 ? 2 : 3,
                // Départ retenu par les freins avant (répartition tout à l'avant), gaz à fond : les roues arrière patinent sur l'eau.
                Brake = seconds < 3 ? 1f : 0f,
                Cockpit = seconds < 3 ? new CockpitSelection { AbsLevel = 0, TcLevel = 0, BrakeBiasOffsetPercent = 100f } : default,
                Throttle = seconds < 4 ? 1f : .3f,
                SteeringWheelAngleRad = seconds < 6 ? 0f : .5f * MathF.Sin((float)(seconds * 2)),
                RainLight = true,
                Wipers = WiperMode.High,
            };
        }
        return Options(clientRoot, userData, pace, new CostlyDriver(new ScriptedDriver(commands), pace.Clock)) with
        {
            Birds = birds,
            Opponents = opponents,
            OpponentCapability = (id, specs) => AiDriverScenarios.CapabilityOf(id, in specs),
            Conditions = new HostConditions(HostWeatherPreset.Constant, 90f, 1, 1d, HostInitialWater.Soaked, "wet"),
            WiperGeometryProvider = () => new WiperGeometry([new WiperBladeGeometry(Quaternion.Identity, new Vector3(.6f, 0f, .9f))], new Vector3(.6f, .3f, .9f)),
            // Ressort du balai de 5 rad/s² au lieu de 220 : la portance de l'air et l'inertie le soulèvent à vitesse de roulage (celui du manifeste ne le soulève jamais jusqu'à 340 km/h).
            WiperSpecsOverride = specs => specs with { Dynamics = specs.Dynamics with { SpringPreloadRadPerSec2 = 5f } },
        };
    }

    public static void RainSetup(GameHost host)
    {
        // Retour de force simulé : le travailleur envoie les couples, le délai de publication à l'envoi est mesuré.
        ControlProfile draft = host.Controls.ActiveProfile.Clone();
        draft.Ffb = draft.Ffb with { Mode = FfbMode.Simulated, Gain = 100 };
        string? error = host.Controls.Apply(draft);
        if (error is not null) throw new InvalidOperationException($"profil refusé : {error}");
        host.SetFocused(true);
    }

    // ---- Saisons : Sebring un jour d'automne (couleurs) et un jour de printemps (floraison et poussée), seules sessions qui écrivent Season.Autumn, Bloom et SpringFlush -----

    public static Played RunSeason(ProbeScript script, string clientRoot, string userData, DateOnly date)
    {
        new TimeSettingsFile { Mode = 1, DayNumber = date.DayNumber, LocalMinutes = 13 * 60 }.Save(userData);
        SteppedHost pace = new();
        return Drive(script, Options(clientRoot, userData, pace, null), pace, 120, null, null);
    }
}
