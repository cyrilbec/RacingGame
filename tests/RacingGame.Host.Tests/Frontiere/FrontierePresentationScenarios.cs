using RacingGame.Physics;
using RacingGame.Host.Features;
using System.Numerics;
using System.Text;
using RacingGame.Frontend;
using RacingGame.Host;
using RacingGame.Physics.Dashboard;
using RacingGame.Session;
using DashboardScreenLayout = RacingGame.Host.Presentation.DashboardScreenLayout;
using DashExpandedScreen = RacingGame.Host.Presentation.DashExpandedScreen;

namespace RacingGame.Host.Tests;

/// <summary>
/// Plan 68, prompt 02 : équivalence des six publieurs de présentation avec les règles aujourd'hui dans le client Godot (et Unreal pour
/// les caméras de rejeu). Chaque scénario construit une <see cref="FrameView"/> d'entrée synthétique, appelle le publieur et compare
/// chaque sortie à une valeur écrite en dur : texte exact, couleur à 1 unité près, flottants à 1e-4 relatif. Les valeurs attendues
/// viennent de la lecture du code du client (fichier et lignes en commentaire), pas du code testé ; les nombres issus d'une intégration
/// ont été calculés à part par une réimplémentation indépendante de ces lignes.
/// Les textes sont comparés tronqués à la capacité du champ (<see cref="Fit"/>), comme l'écrira le publieur.
/// </summary>
internal static class FrontierePresentationScenarios
{
    private const float Dt = 0.02f;

    // ------------------------------------------------------------------ outils

    /// <summary>Compteur d'écarts : toutes les comparaisons sont faites, l'échec les liste (aucune exception de montage).</summary>
    private sealed class Checks(string domain)
    {
        private readonly List<string> _failures = [];
        private string _case = "";

        public void Case(string name) => _case = name;

        public void Near(double actual, double expected, string what)
        {
            double tolerance = 1e-4 * Math.Abs(expected) + 1e-9;
            if (!(Math.Abs(actual - expected) <= tolerance)) _failures.Add($"{_case} / {what} : {actual:R} au lieu de {expected:R}");
        }

        public void Equal(long actual, long expected, string what)
        {
            if (actual != expected) _failures.Add($"{_case} / {what} : {actual} au lieu de {expected}");
        }

        public void Text(string actual, string expected, string what, int capacityBytes = 32)
        {
            string fitted = Fit(expected, capacityBytes);
            if (actual != fitted) _failures.Add($"{_case} / {what} : « {actual} » au lieu de « {fitted} »");
        }

        /// <summary>Couleur sRGB 8 bits comparée à une valeur attendue sur 0..255, à 1 unité près.</summary>
        public void Color(HudColor actual, double r, double g, double b, string what)
        {
            if (Math.Abs(actual.R - r) > 1.0 || Math.Abs(actual.G - g) > 1.0 || Math.Abs(actual.B - b) > 1.0)
                _failures.Add($"{_case} / {what} : ({actual.R}, {actual.G}, {actual.B}) au lieu de ({r:0.#}, {g:0.#}, {b:0.#})");
        }

        public void Done()
        {
            if (_failures.Count > 0)
                throw new InvalidOperationException($"équivalence {domain} : {_failures.Count} écart(s) : {string.Join(" ; ", _failures.Take(14))}");
        }
    }

    /// <summary>Texte tronqué à <paramref name="capacityBytes"/> - 1 octets sur une frontière de caractère (dernier octet nul du champ).</summary>
    private static string Fit(string text, int capacityBytes)
    {
        StringBuilder result = new();
        int bytes = 0;
        foreach (Rune rune in text.EnumerateRunes())
        {
            if (bytes + rune.Utf8SequenceLength > capacityBytes - 1) break;
            bytes += rune.Utf8SequenceLength;
            result.Append(rune.ToString());
        }
        return result.ToString();
    }

    private static string Read(ReadOnlySpan<byte> bytes)
    {
        int end = bytes.IndexOf((byte)0);
        return System.Text.Encoding.UTF8.GetString(end < 0 ? bytes : bytes[..end]);
    }

    private static void Publish(IHostFeature publisher, FrameView[] view, float dt, EngineAxes axes = EngineAxes.Godot, bool replay = false, float timeScale = 1f)
    {
        PublishedStep none = default;
        FrameContext context = new(in none, in none, 1f, dt, new EngineCoordinates(axes), replay, timeScale, in view[0]);
        publisher.Publish(in context, ref view[0]);
    }

    private static void SetSurfaces(FrameView[] view, params int[] surfaces)
    {
        view[0].Tyres.Presence |= 1 << 7;
        for (int wheel = 0; wheel < 4; wheel++) view[0].Tyres.Emissions[wheel].Surface = surfaces[wheel];
    }

    // ------------------------------------------------------------------ surface

    /// <summary>Vue d'état de surface après <paramref name="frames"/> images à vitesse (signée) et pluie constantes.</summary>
    private static VehicleSurfaceView RunSurface(int frames, Func<int, float> speed, float rain, int[] surfaces, float dt = Dt, SurfacePublisher? publisher = null)
    {
        publisher ??= new SurfacePublisher();
        FrameView[] view = new FrameView[1];
        for (int i = 0; i < frames; i++)
        {
            view[0].Dynamics.SpeedMps = speed(i);
            view[0].Weather.Rain01 = rain;
            SetSurfaces(view, surfaces);
            Publish(publisher, view, dt);
        }
        return view[0].Surface;
    }

    public static void Surface()
    {
        Checks c = new("surface");
        int[] dry = [0, 0, 0, 0];

        // VehicleSurfaceState.cs 94-120 (Integrate) : valeurs d'une réimplémentation indépendante de ces lignes, dt = 0,02 s.
        c.Case("repos");
        VehicleSurfaceView rest = RunSurface(1, _ => 0f, 0f, dry);
        c.Near(rest.Spray, 0, "Spray"); c.Near(rest.Front, 0, "Front"); c.Near(rest.Top, 0, "Top"); c.Near(rest.Wet, 0, "Wet");
        c.Near(rest.Dust, 0, "Dust"); c.Near(rest.Bugs, 0, "Bugs"); c.Near(rest.Rubber, 0, "Rubber"); c.Near(rest.Scratch, 0, "Scratch");
        // WaterFilm.cs 9-12, 43-60 : gains constants, ClearFilm vrai à la première image (pas de lecture avant), dt borné à 1/30 s.
        c.Near(rest.WaterFilm.RainGain, 0.25, "RainGain"); c.Near(rest.WaterFilm.FlowGain, 0.6, "FlowGain");
        c.Near(rest.WaterFilm.MergeGain, 0.15, "MergeGain"); c.Near(rest.WaterFilm.ClearFilm, 1, "ClearFilm 1re image");
        c.Near(rest.WaterFilm.Dt, 0.02, "Dt"); c.Near(rest.WaterFilm.Wet, 0, "Wet du film");
        c.Near(rest.WaterFilm.AccelXMps2, 0, "AccelX"); c.Near(rest.WaterFilm.AccelYMps2, 0, "AccelY");

        c.Case("50 m/s sec, 1000 images");   // 1000 m : gerbe 1000/300000, avant 1000/150000, poussière 1000/100000
        VehicleSurfaceView fast = RunSurface(1000, _ => 50f, 0f, dry);
        c.Near(fast.Spray, 0.003333333, "Spray"); c.Near(fast.Front, 0.006666667, "Front"); c.Near(fast.Dust, 0.01, "Dust");
        c.Near(fast.Top, 0, "Top"); c.Near(fast.Wet, 0, "Wet");
        c.Near(fast.Bugs, 0.006644516, "Bugs");       // (1 - (1 - 50 · 0,02 / 150 000)^1000), au-dessus de 15 m/s
        c.Near(fast.Rubber, 0.003327789, "Rubber");   // idem /300 000, aucune roue hors piste
        c.Near(fast.WaterFilm.ClearFilm, 0, "ClearFilm après la 1re image");

        c.Case("4 roues sur gravier, 30 m/s, 200 images");   // hors piste : 1/400 en plus par mètre ; pavé 1/2000 ; gomme figée
        VehicleSurfaceView gravel = RunSurface(200, _ => 30f, 0f, [3, 3, 3, 3]);
        c.Near(gravel.Spray, 0.3004, "Spray"); c.Near(gravel.Top, 0.06, "Top"); c.Near(gravel.Front, 0.0008, "Front");
        c.Near(gravel.Dust, 0.0012, "Dust"); c.Near(gravel.Bugs, 0.000799682, "Bugs"); c.Near(gravel.Rubber, 0, "Rubber (hors piste)");
        c.Near(gravel.Wet, 0, "Wet");

        c.Case("pluie 1, 20 m/s, 500 images");   // cible mouillée 1 (pluie · 1,5 bornée), tau 20 s : 1 - exp(-10/20) ; toit : la pluie le lave
        VehicleSurfaceView rain = RunSurface(500, _ => 20f, 1f, dry);
        c.Near(rain.Wet, 0.39346934, "Wet"); c.Near(rain.Spray, 0.005666667, "Spray (mouillé 1/40 000)"); c.Near(rain.Top, 0, "Top lavé");
        c.Near(rain.WaterFilm.Wet, 1, "Wet du film");

        c.Case("pluie 0,3, 2 roues sur herbe, 40 m/s, 300 images");
        VehicleSurfaceView mixed = RunSurface(300, _ => 40f, 0.3f, [0, 0, 2, 2]);
        c.Near(mixed.Wet, 0.18142725, "Wet"); c.Near(mixed.Spray, 0.3068, "Spray"); c.Near(mixed.Top, 0.057, "Top");
        c.Near(mixed.WaterFilm.Wet, 0.3, "Wet du film"); c.Near(mixed.Rubber, 0, "Rubber (une roue hors piste)");

        c.Case("bitume mouillé, 25 m/s, 200 images");   // wetTarmac : 1/40 000 par mètre sans pluie
        VehicleSurfaceView wetTarmac = RunSurface(200, _ => 25f, 0f, [1, 1, 1, 1]);
        c.Near(wetTarmac.Spray, 0.002833333, "Spray"); c.Near(wetTarmac.Wet, 0, "Wet"); c.Near(wetTarmac.Rubber, 0.000333278, "Rubber");

        c.Case("marche arrière 20 m/s, 100 images");   // valeur absolue pour la saleté ; insectes et gomme exigent une vitesse signée > 15
        VehicleSurfaceView reverse = RunSurface(100, _ => -20f, 0f, dry);
        c.Near(reverse.Spray, 0.000133333, "Spray"); c.Near(reverse.Front, 0.000266667, "Front"); c.Near(reverse.Dust, 0.0004, "Dust");
        c.Near(reverse.Bugs, 0, "Bugs"); c.Near(reverse.Rubber, 0, "Rubber");

        c.Case("freinage 40 -> 39,8 m/s");   // accélération : (39,8 - 40) / 0,02 = -10 lissée, tau 0,08 s : -10 · (1 - exp(-0,25))
        VehicleSurfaceView braking = RunSurface(2, i => i == 0 ? 40f : 39.8f, 0f, dry);
        c.Near(braking.WaterFilm.AccelYMps2, -2.21199217, "AccelY"); c.Near(braking.WaterFilm.AccelXMps2, 0, "AccelX (pas de lacet)");
        c.Near(braking.WaterFilm.ClearFilm, 0, "ClearFilm");

        c.Case("virage à gauche 8 m/s², 2 images");   // force spécifique ISO (Y à gauche) -> accélération latérale, droite positive : -8 · (1 - exp(-0,5)) après deux lissages de tau 0,08 s
        {
            FrameView[] view = new FrameView[1];
            SurfacePublisher publisher = new();
            for (int i = 0; i < 2; i++)
            {
                view[0].Dynamics.Motion.IsValid = 1;
                view[0].Dynamics.Motion.SpecificForce = new Vector3(0f, 8f, 9.80665f);
                Publish(publisher, view, Dt);
            }
            c.Near(view[0].Surface.WaterFilm.AccelXMps2, -8 * (1 - Math.Exp(-0.5)), "AccelX");
        }

        c.Case("image longue : dt borné");
        VehicleSurfaceView longFrame = RunSurface(1, _ => 0f, 0f, dry, dt: 0.05f);
        c.Near(longFrame.WaterFilm.Dt, 1.0 / 30.0, "Dt borné à 1/30 s");

        c.Case("disques 450, 600, 750, 1000 °C");   // Glow : SmoothStep(450, 900, T), couleur par morceaux, énergie 6 g² (VehicleSurfaceState.cs 148-164)
        {
            FrameView[] view = new FrameView[1];
            SurfacePublisher publisher = new();
            view[0].Tyres.Presence |= 1 << 3;
            view[0].Tyres.BrakeDiscTemperatureC = new Vector4(450f, 600f, 750f, 1000f);
            Publish(publisher, view, Dt);
            double[,] expected = { { 0, 0, 0, 0 }, { 0.8, 0.2, 0.025, 0.40329218 }, { 1, 0.35, 0.05, 3.29218107 }, { 1, 0.65, 0.3, 6 } };
            for (int wheel = 0; wheel < 4; wheel++)
            {
                HudColorF glow = view[0].Surface.DiscGlow[wheel];
                c.Near(glow.R, expected[wheel, 0], $"disque {wheel} R"); c.Near(glow.G, expected[wheel, 1], $"disque {wheel} G");
                c.Near(glow.B, expected[wheel, 2], $"disque {wheel} B"); c.Near(glow.Energy, expected[wheel, 3], $"disque {wheel} énergie");
            }
        }

        c.Case("disques sans température publiée");   // bit 3 absent : aucune lueur
        {
            FrameView[] view = new FrameView[1];
            view[0].Tyres.BrakeDiscTemperatureC = new Vector4(900f, 900f, 900f, 900f);
            Publish(new SurfacePublisher(), view, Dt);
            for (int wheel = 0; wheel < 4; wheel++) c.Near(view[0].Surface.DiscGlow[wheel].Energy, 0, $"disque {wheel} énergie");
        }

        c.Case("rayures");   // écrasement / 0,05 m borné à 1 ; zones Floor et Roof sans effet (VehicleSurfaceState.cs 123-139) ; plus forte direction
        {
            FrameView[] view = new FrameView[1];
            SurfacePublisher publisher = new();
            view[0].Damage.CrushMeters[0] = 0.025f;    // Front
            view[0].Damage.CrushMeters[4] = 0.01f;     // Right
            view[0].Damage.CrushMeters[8] = 0.5f;      // Floor
            Publish(publisher, view, Dt);
            c.Near(view[0].Surface.Scratch, 0.5, "Scratch");
            view[0].Damage.CrushMeters[7] = 0.2f;      // Rear : rayure pleine
            Publish(publisher, view, Dt);
            c.Near(view[0].Surface.Scratch, 1, "Scratch plein");
        }

        c.Case("nouvel essai");   // Reset : tout à zéro, film vidé à nouveau
        {
            SurfacePublisher publisher = new();
            RunSurface(200, _ => 30f, 1f, [3, 3, 3, 3], publisher: publisher);
            publisher.Reset();
            VehicleSurfaceView again = RunSurface(1, _ => 0f, 0f, dry, publisher: publisher);
            c.Near(again.Spray, 0, "Spray"); c.Near(again.Wet, 0, "Wet"); c.Near(again.WaterFilm.ClearFilm, 1, "ClearFilm");
        }
        c.Done();
    }

    // ------------------------------------------------------------------ HUD

    private const string HelpReplay = "Espace pause · Page haut / bas vitesse · Retour arrière : début · Échap : options";

    public static void Hud()
    {
        Checks c = new("HUD");
        HudPublisher publisher = new();
        FrameView[] view = new FrameView[1];
        HudView Run(Action<FrameView[]> setup)
        {
            view[0] = default;
            setup(view);
            Publish(publisher, view, Dt);
            return view[0].Hud;
        }

        // MinimalHud.cs 296-300 (texte), 368-375 (rapport), 365-366 (temps : minutes = ⌊s/60⌋, secondes à 2 décimales).
        c.Case("neutre, vitesse nulle, départ");
        HudView hud = Run(v => { v[0].Dynamics.EngineRpm = 850f; v[0].Dynamics.Gear = 0; });
        c.Text(hud.Speed.Text(), "000 km/h", "Speed"); c.Text(hud.Rpm.Text(), "RPM  0850", "Rpm"); c.Text(hud.Gear.Text(), "GEAR  N", "Gear");
        c.Text(hud.Stage.Text(), "SPÉCIALE  Rejoindre le départ", "Stage", 64);

        c.Case("100 km/h, 3e, chrono en cours");
        hud = Run(v =>
        {
            v[0].Dynamics.SpeedMps = 27.7778f; v[0].Dynamics.EngineRpm = 7234.4f; v[0].Dynamics.Gear = 3;
            v[0].Stage.State = 1; v[0].Stage.ElapsedSeconds = 65.43; v[0].Stage.Progress01 = 0.42f; v[0].Stage.CheckpointsPassed = 3; v[0].Stage.CheckpointCount = 8;
        });
        c.Text(hud.Speed.Text(), "100 km/h", "Speed"); c.Text(hud.Rpm.Text(), "RPM  7234", "Rpm"); c.Text(hud.Gear.Text(), "GEAR  3", "Gear");
        c.Text(hud.Stage.Text(), "CHRONO  01:05.43  •  42%  •  3/8 CP", "Stage (ligne de 42 octets : tronquée à capacityBytes)", 64);

        c.Case("marche arrière, arrivée");
        hud = Run(v =>
        {
            v[0].Dynamics.SpeedMps = 2.5f; v[0].Dynamics.Gear = -1;
            v[0].Stage.State = 2; v[0].Stage.ElapsedSeconds = 123.456; v[0].Stage.BestSeconds = 121.2; v[0].Stage.Flags = 2;
        });
        c.Text(hud.Speed.Text(), "009 km/h", "Speed"); c.Text(hud.Gear.Text(), "GEAR  R", "Gear");
        c.Text(hud.Stage.Text(), "ARRIVÉE  02:03.46  •  meilleur 02:01.20", "Stage meilleur", 64);
        hud = Run(v => { v[0].Stage.State = 2; v[0].Stage.ElapsedSeconds = 123.456; });
        c.Text(hud.Stage.Text(), "ARRIVÉE  02:03.46  •  meilleur 02:03.46", "Stage sans meilleur temps", 64);

        // MinimalHud.cs 279-288 : L = kg / max(densité ; 0,1), orange (1 ; 0,55 ; 0,15) si LowFuel > 0,5, sinon (0,80 ; 0,83 ; 0,82).
        c.Case("essence normale");
        hud = Run(v => SetFuel(v, 40f, 0f));   // 40 / 0,745 = 53,69
        c.Text(hud.Fuel.Text(), "ESSENCE  54 L", "Fuel"); c.Color(hud.FuelColor, 204, 211.65, 209.1, "FuelColor normale");
        c.Case("essence basse");
        hud = Run(v => SetFuel(v, 3.2f, 1f));   // 3,2 / 0,745 = 4,30
        c.Text(hud.Fuel.Text(), "ESSENCE  4 L", "Fuel"); c.Color(hud.FuelColor, 255, 140.25, 38.25, "FuelColor orange");
        c.Case("essence absente ou négative");
        hud = Run(v => { });
        c.Text(hud.Fuel.Text(), "", "Fuel sans signal");
        hud = Run(v => SetFuel(v, -2f, 0f));
        c.Text(hud.Fuel.Text(), "ESSENCE  0 L", "Fuel négatif borné à 0");

        // MinimalHud.cs 244-258 : fraction = clamp(angle volant / verrouillage, ±1) ; degrés entiers, roues au dixième, fr-FR, côté G (positif) ou D.
        c.Case("volant 90° à gauche");
        hud = Run(v => { v[0].Inputs.SteeringWheelRadians = MathF.PI / 2f; v[0].SteeringLockRad = MathF.PI; v[0].Wheels[0].SteerRadians = 0.05f; v[0].Wheels[1].SteerRadians = 0.05f; });
        c.Near(hud.SteeringFraction, 0.5, "SteeringFraction");
        Contains(c, hud.Steering.Text(), "90°", "Steering degrés"); Contains(c, hud.Steering.Text(), " G", "Steering côté");
        Contains(c, hud.RoadWheels.Text(), "2,9°", "RoadWheels dixièmes, virgule fr-FR"); Contains(c, hud.RoadWheels.Text(), " G", "RoadWheels côté");
        c.Case("volant à droite, butée dépassée");
        hud = Run(v => { v[0].Inputs.SteeringWheelRadians = -2f * MathF.PI; v[0].SteeringLockRad = MathF.PI; v[0].Wheels[0].SteerRadians = -0.1f; v[0].Wheels[1].SteerRadians = -0.1f; });
        c.Near(hud.SteeringFraction, -1, "SteeringFraction bornée");
        Contains(c, hud.Steering.Text(), "360°", "Steering"); Contains(c, hud.Steering.Text(), " D", "Steering côté");
        Contains(c, hud.RoadWheels.Text(), "5,7°", "RoadWheels"); Contains(c, hud.RoadWheels.Text(), " D", "RoadWheels côté");
        c.Case("volant centré, verrouillage inconnu");
        hud = Run(v => { v[0].Inputs.SteeringWheelRadians = 1f; v[0].SteeringLockRad = 0f; });
        c.Near(hud.SteeringFraction, 0, "SteeringFraction sans verrouillage");

        // MinimalHud.cs 265-276, 396-430 : fenêtre avant X/Y, arrière Z/W ; transition max(0,7 (max - min) ; 12) ; gris sans fenêtre valide ou sans mesure.
        c.Case("températures de pneus : sous, dans, au-dessus, à la borne");
        hud = Run(v => SetTires(v, 1 | 16, new Vector4(60f, 90f, 110f, 70f), new Vector4(80f, 100f, 70f, 95f), 90f));
        c.Color(hud.TireTiles[0], 61.2, 135.15, 237.15, "tuile avant gauche (bleu)");
        c.Color(hud.TireTiles[1], 76.5, 229.5, 117.3, "tuile avant droite (vert)");
        c.Color(hud.TireTiles[2], 220.76, 87.43, 56.1, "tuile arrière gauche (vers le rouge)");
        c.Color(hud.TireTiles[3], 76.5, 229.5, 117.3, "tuile arrière droite (borne basse : vert)");
        c.Case("bandes : maximum par bande, cellule non finie");
        hud = Run(v =>
        {
            SetTires(v, 1 | 16, new Vector4(90f), new Vector4(80f, 100f, 70f, 95f), 85f);
            v[0].Tyres.Cells[0 * 24 + 2 * 8 + 3] = new Vector2(105f, 0f);   // roue 0, bande 2
            v[0].Tyres.Cells[3 * 24 + 1 * 8 + 0] = new Vector2(float.NaN, 0f);   // roue 3, bande 1
            for (int cell = 24; cell < 96; cell++) if (cell != 3 * 24 + 8) v[0].Tyres.Cells[cell] = new Vector2(90f, 0f);
        });
        c.Color(hud.TireBands[0], 76.5, 229.5, 117.3, "roue 0 bande 0"); c.Color(hud.TireBands[1], 76.5, 229.5, 117.3, "roue 0 bande 1");
        c.Color(hud.TireBands[2], 136.61, 170.3, 91.8, "roue 0 bande 2 (105 °C, fenêtre 80-100)");
        c.Color(hud.TireBands[3 * 3 + 0], 76.5, 229.5, 117.3, "roue 3 bande 0"); c.Color(hud.TireBands[3 * 3 + 1], 76.5, 81.6, 86.7, "roue 3 bande 1 (NaN : gris)");
        c.Color(hud.TireBands[2 * 3 + 2], 76.5, 229.5, 117.3, "roue 2 bande 2 (90 dans 70-95)");
        c.Case("fenêtre avant invalide, sans cellules");
        hud = Run(v => SetTires(v, 1 | 16, new Vector4(90f, 90f, 80f, 80f), new Vector4(100f, 80f, 70f, 95f), 85f));
        c.Color(hud.TireTiles[0], 170.85, 175.95, 178.5, "tuile avant (fenêtre min >= max : gris)");
        c.Color(hud.TireTiles[2], 76.5, 229.5, 117.3, "tuile arrière valide");
        c.Color(hud.TireBands[0], 76.5, 81.6, 86.7, "bande avant sans fenêtre");
        hud = Run(v => SetTires(v, 1, new Vector4(90f), new Vector4(80f, 100f, 70f, 95f), 85f));
        c.Color(hud.TireTiles[1], 170.85, 175.95, 178.5, "tuile sans cellules publiées"); c.Color(hud.TireBands[4], 76.5, 81.6, 86.7, "bande sans cellules");
        c.Case("température moyenne absente");
        hud = Run(v => SetTires(v, 16, new Vector4(90f), new Vector4(80f, 100f, 70f, 95f), 90f));
        c.Color(hud.TireTiles[0], 170.85, 175.95, 178.5, "tuile sans mesure"); c.Color(hud.TireBands[0], 76.5, 229.5, 117.3, "bande avec cellules");

        // RacingGameRoot.Presentation.cs 38-43 ; MinimalHud.cs 213-228 : « PLUIE xx % » borné 0-100, flèche, état du sol, pneus ou « pneus par défaut ».
        c.Case("météo : pluie montante, sol mouillé");
        hud = Run(v => SetWeather(v, 45f, 0, 2, "pneus pluie"));
        c.Equal(hud.WeatherVisible, 1, "WeatherVisible"); c.Text(hud.Weather.Text(), "PLUIE 45% ↗ · Mouillé · pneus pluie", "Weather", 64);
        c.Case("météo : sec, stable, pneus par défaut");
        hud = Run(v => SetWeather(v, 0f, 1, 0, ""));
        c.Text(hud.Weather.Text(), "PLUIE 0% → · Sec · pneus par défaut", "Weather", 64);
        c.Case("météo : 130 % borné, décroissante, détrempé");
        hud = Run(v => SetWeather(v, 130f, 2, 3, "slick"));
        c.Text(hud.Weather.Text(), "PLUIE 100% ↘ · Détrempé · slick", "Weather", 64);
        c.Case("météo : humide, masquée sans chronologie");
        hud = Run(v => SetWeather(v, 12f, 1, 1, "x"));
        c.Text(hud.Weather.Text(), "PLUIE 12% → · Humide · x", "Weather", 64);
        hud = Run(v => { });
        c.Equal(hud.WeatherVisible, 0, "WeatherVisible sans météo");

        // ReplayController.cs 75-94, 136-146 : statut, avertissement (verdict + « Appuyez… » en attente de départ), aide.
        publisher.ReplayDurationSeconds = 90.0;
        publisher.ReplayVerdictMessage = "Version différente.";
        void Replay(Action<FrameView[]> setup, out HudView result)
        {
            view[0] = default;
            view[0].Replay.Active = 1;
            setup(view);
            Publish(publisher, view, Dt, replay: true);
            result = view[0].Hud;
        }
        c.Case("rejeu en lecture");
        Replay(v => { v[0].Replay.TimeScale = 1.0; v[0].Replay.SimulationSeconds = 5.04; }, out hud);
        c.Text(Read(hud.ReplayStatus), "REJEU · LECTURE · ×1 · 0:05.0 / 1:30.0", "ReplayStatus", 64);
        c.Text(Read(hud.ReplayWarning), "Version différente.", "ReplayWarning", 64);
        c.Text(Read(hud.ReplayHelp), HelpReplay, "ReplayHelp", 64); c.Equal(hud.ReplayEnded, 0, "ReplayEnded");
        c.Case("rejeu en pause au ralenti");
        Replay(v => { v[0].Replay.TimeScale = 0.25; v[0].Replay.UserPaused = 1; v[0].Replay.SimulationSeconds = 75.26; }, out hud);
        c.Text(Read(hud.ReplayStatus), "REJEU · PAUSE · ×0.25 · 1:15.3 / 1:30.0", "ReplayStatus", 64);
        c.Case("rejeu en attente de départ");
        Replay(v => { v[0].Replay.TimeScale = 2.0; v[0].Replay.AwaitingStart = 1; }, out hud);
        c.Text(Read(hud.ReplayStatus), "REJEU · LECTURE · ×2 · 0:00.0 / 1:30.0", "ReplayStatus", 64);
        c.Text(Read(hud.ReplayWarning), "Version différente. Appuyez sur Espace pour lancer la lecture.", "ReplayWarning (tronqué à 63 octets)", 64);
        c.Case("rejeu terminé");
        Replay(v => { v[0].Replay.TimeScale = 1.0; v[0].Replay.Ended = 1; v[0].Replay.UserPaused = 1; v[0].Replay.SimulationSeconds = 90.0; }, out hud);
        c.Text(Read(hud.ReplayStatus), "REJEU · TERMINÉ · ×1 · 1:30.0 / 1:30.0", "ReplayStatus", 64); c.Equal(hud.ReplayEnded, 1, "ReplayEnded");
        c.Done();

        static void SetFuel(FrameView[] v, float kg, float low)
        {
            v[0].Dashboard.Values[(int)DashboardSignalId.FuelKg] = kg; v[0].Dashboard.AvailableMask |= 1UL << (int)DashboardSignalId.FuelKg;
            v[0].Dashboard.Values[(int)DashboardSignalId.LowFuel] = low; v[0].Dashboard.AvailableMask |= 1UL << (int)DashboardSignalId.LowFuel;
        }

        static void SetTires(FrameView[] v, int presenceBits, Vector4 means, Vector4 window, float cellTemperature)
        {
            v[0].Tyres.Presence = (byte)presenceBits;
            v[0].Tyres.TemperatureC = means;
            v[0].Tyres.OptimalTemperatureC = window;
            for (int cell = 0; cell < 96; cell++) v[0].Tyres.Cells[cell] = new Vector2(cellTemperature, 0f);
        }

        static void SetWeather(FrameView[] v, float percent, int trend, int level, string compound)
        {
            v[0].Weather.HudVisible = 1; v[0].Weather.HudIntensityPercent = percent; v[0].Weather.HudTrend = trend; v[0].Weather.HudWaterLevel = level;
            System.Text.Encoding.UTF8.GetBytes(compound, v[0].Weather.TireCompound);
        }
    }

    private static void Contains(Checks c, string actual, string part, string what)
    {
        if (!actual.Contains(part, StringComparison.Ordinal)) c.Text(actual, part, $"{what} (doit contenir « {part} »)", 64);
    }

    // ------------------------------------------------------------------ écrans

    public static void Ecrans()
    {
        Checks c = new("écrans");
        // Écran décrit comme dans vehicle.json : mêmes formats que les anciennes mises en page codées (DashboardScreen.cs 156-160 « m:ss.000 » ;
        // LapTimerDashboardScreen.cs 24-28 et Gt3DashboardScreen.cs 213-215 « +0.00;-0.00;0.00 », vert si <= 0, rouge sinon, prédit seulement en
        // course ; Gt3DashboardScreen.cs 140-148 vitesse arrondie, R, N ; 267 « 0.0 L », densité 0,745 ; 235 « 0° »).
        // Vert (0,18 ; 0,90 ; 0,40) = #2EE666, rouge (1 ; 0,20 ; 0,12) = #FF331F.
        string[] templates = ["{lapTimeSeconds:time}", "{bestSeconds:time}", "{deltaSeconds:+0.00;-0.00;0.00}", "{predictedSeconds:time}",
            "{speedKph:0}", "{gear:gear}", "{fuelLiters:0.0} L", "{waterTempC:0}°", "{oilTempC:0}°"];
        List<DashboardScreenElementConfiguration> elements = [.. templates.Select((t, i) => new DashboardScreenElementConfiguration
        {
            Type = DashboardElementType.Text, Text = t, X = 10, Y = 30 + 30 * i, Color = "#2EE666",
            Cases = i == 2 ? [new DashboardCaseConfiguration { When = new() { Source = DashboardSource.DeltaSeconds, Op = ">", Value = 0f }, Color = "#FF331F" }] : null,
        })];
        // Présence : une LED par source, visible tant que la source est disponible.
        string[] presence = [DashboardSource.LapTimeSeconds, DashboardSource.BestSeconds, DashboardSource.DeltaSeconds, "speedKph", "oilTempC", DashboardSource.FuelLiters];
        elements.AddRange(presence.Select(source => new DashboardScreenElementConfiguration
        {
            Type = DashboardElementType.Led, W = 10, H = 10, When = new() { Source = source, Available = true },
        }));
        DashboardDisplayConfiguration config = new() { Node = "Ecran", Pages = [new() { Id = "essai", Elements = elements }] };
        config.Validate();
        (DashExpandedScreen? screen, _) = DashboardScreenLayout.Expand(config, null);
        int[] slots = [.. screen!.Pages[0].Select(e => e.Slot)];
        DashboardPublisher publisher = new();
        publisher.Configure(screen, null, DashboardLimits.Default);
        FrameView[] view = new FrameView[1];
        DashboardScreenView Run(Action<FrameView[]> setup)
        {
            publisher.Reset();
            view[0] = default;
            setup(view);
            Publish(publisher, view, Dt);
            return view[0].DashScreen;
        }
        string T(in DashboardScreenView d, int element) => d.Elements[slots[element]].Text.Text();
        HudColor Col(in DashboardScreenView d, int element) => d.Elements[slots[element]].Color;
        int Present(in DashboardScreenView d, string source) => d.Elements[slots[templates.Length + Array.IndexOf(presence, source)]].Visible;
        const int Lap = 0, Best = 1, Delta = 2, Predicted = 3, Speed = 4, Gear = 5, Fuel = 6, Water = 7, Oil = 8;

        c.Case("course en cours, meilleur et écart négatif");
        DashboardScreenView dash = Run(v =>
        {
            v[0].Stage.State = 1; v[0].Stage.ElapsedSeconds = 83.4567; v[0].Stage.BestSeconds = 80.1; v[0].Stage.DeltaSeconds = -0.43; v[0].Stage.Flags = 3 | 4;
        });
        c.Text(T(in dash, Lap), "1:23.457", "LapTime"); c.Text(T(in dash, Best), "1:20.100", "BestLap");
        c.Text(T(in dash, Delta), "-0.43", "Delta"); c.Color(Col(in dash, Delta), 45.9, 229.5, 102, "Delta vert");
        c.Text(T(in dash, Predicted), "1:19.670", "Predicted");
        c.Equal(dash.DeltaPresent, 1, "DeltaPresent"); c.Near(dash.DeltaSeconds, -0.43, "DeltaSeconds");
        c.Equal(Present(in dash, DashboardSource.LapTimeSeconds), 1, "LapTime présent"); c.Equal(Present(in dash, DashboardSource.DeltaSeconds), 1, "Delta présent");

        c.Case("écart positif");
        dash = Run(v => { v[0].Stage.State = 1; v[0].Stage.ElapsedSeconds = 30.0; v[0].Stage.BestSeconds = 29.18; v[0].Stage.DeltaSeconds = 0.82; v[0].Stage.Flags = 3; });
        c.Text(T(in dash, Delta), "+0.82", "Delta"); c.Color(Col(in dash, Delta), 255, 51, 30.6, "Delta rouge");
        c.Text(T(in dash, Predicted), "0:30.000", "Predicted (29,18 + 0,82 = 30,0 s)");
        c.Case("écart nul");
        dash = Run(v => { v[0].Stage.State = 1; v[0].Stage.ElapsedSeconds = 30.0; v[0].Stage.BestSeconds = 30.0; v[0].Stage.DeltaSeconds = 0.0; v[0].Stage.Flags = 3; });
        c.Text(T(in dash, Delta), "0.00", "Delta"); c.Color(Col(in dash, Delta), 45.9, 229.5, 102, "Delta nul : vert");

        c.Case("spéciale non démarrée, sans meilleur ni écart");
        dash = Run(v => { });
        c.Text(T(in dash, Lap), "—", "LapTime"); c.Text(T(in dash, Best), "—", "BestLap");
        c.Text(T(in dash, Delta), "—", "Delta"); c.Text(T(in dash, Predicted), "—", "Predicted");
        c.Equal(dash.DeltaPresent, 0, "DeltaPresent"); c.Equal(Present(in dash, DashboardSource.BestSeconds), 0, "BestLap absent");
        c.Equal(Present(in dash, DashboardSource.DeltaSeconds), 0, "Delta absent");

        c.Case("spéciale terminée");   // temps final affiché, pas de prédit
        dash = Run(v => { v[0].Stage.State = 2; v[0].Stage.ElapsedSeconds = 100.0; v[0].Stage.BestSeconds = 99.5; v[0].Stage.DeltaSeconds = 0.5; v[0].Stage.Flags = 3; });
        c.Text(T(in dash, Lap), "1:40.000", "LapTime"); c.Text(T(in dash, Predicted), "—", "Predicted");
        c.Text(T(in dash, Delta), "+0.50", "Delta");

        c.Case("vitesse, rapport, carburant, températures");
        dash = Run(v =>
        {
            Signal(v, DashboardSignalId.SpeedKph, 187.6f); Signal(v, DashboardSignalId.Gear, 3f); Signal(v, DashboardSignalId.FuelKg, 30f);
            Signal(v, DashboardSignalId.WaterTempC, 87.4f);
        });
        c.Text(T(in dash, Speed), "188", "Speed"); c.Text(T(in dash, Gear), "3", "Gear");
        c.Text(T(in dash, Fuel), "40.3 L", "FuelLiters (30 / 0,745)"); c.Text(T(in dash, Water), "87°", "WaterTemperature");
        c.Text(T(in dash, Oil), "—", "OilTemperature absente"); c.Equal(Present(in dash, "oilTempC"), 0, "OilTemperature absente");
        c.Equal(Present(in dash, "speedKph"), 1, "Speed présent");
        c.Case("marche arrière et point mort");
        dash = Run(v => Signal(v, DashboardSignalId.Gear, -1f));
        c.Text(T(in dash, Gear), "R", "Gear marche arrière");
        dash = Run(v => Signal(v, DashboardSignalId.Gear, 0f));
        c.Text(T(in dash, Gear), "N", "Gear point mort");
        c.Case("sans signaux");
        dash = Run(v => { });
        c.Text(T(in dash, Fuel), "—", "FuelLiters sans signal"); c.Equal(Present(in dash, DashboardSource.FuelLiters), 0, "FuelLiters absent");

        Animations(c);
        c.Done();

        static void Signal(FrameView[] v, DashboardSignalId id, float value)
        {
            v[0].Dashboard.Values[(int)id] = value;
            v[0].Dashboard.AvailableMask |= 1UL << (int)id;
        }
    }

    /// <summary>
    /// Valeurs locales, interpolation linéaire, transformation, séquence d'images, mélange de couleur et fraction par expression, calculés à la main :
    /// horloge par pas de 0,25 s en images de 1/32 s (exactes en binaire, sous le plafond d'image de l'hôte), interpolation de 1 s vers la vitesse.
    /// </summary>
    private static void Animations(Checks c)
    {
        c.Case("valeurs, interpolations, transformations");
        DashboardDisplayConfiguration config = new()
        {
            Node = "Ecran",
            Values = new() { ["double"] = "speedKph * 2" },
            Animations = new() { ["anim"] = new DashboardAnimationConfiguration { Target = "speedKph", DurationSeconds = 1f, Easing = "linear" } },
            Pages = [new() { Id = "essai", Elements = [
                new() { Type = DashboardElementType.Text, Text = "{double:0}" },
                new() { Type = DashboardElementType.Text, Text = "{anim:0}",
                    Transform = new() { OffsetX = "anim / 10", Scale = "2", RotationDeg = "-90", Opacity = "1.5" } },
                new() { Type = DashboardElementType.Image, W = 10, H = 10, Images = ["a.png", "b.png", "c.png"], Frame = "speedKph / 10 + 0.5" },
                new() { Type = DashboardElementType.Rect, W = 10, H = 10, Color = "#000000", ColorTo = "#FFFFFF", ColorMix = "anim / 100" },
                new() { Type = DashboardElementType.Bar, W = 10, H = 10, Value = new() { Expr = "max(speedKph, 0) / 2", Max = 100f } },
            ]}],
        };
        config.Validate();
        (DashExpandedScreen? screen, _) = DashboardScreenLayout.Expand(config, null);
        int[] slots = [.. screen!.Pages[0].Select(e => e.Slot)];
        DashboardPublisher publisher = new();
        publisher.Configure(screen, null, DashboardLimits.Default);
        FrameView[] view = new FrameView[1];
        DashboardScreenView Step(float speed, int images = 8)
        {
            for (int i = 0; i < images; i++)
            {
                view[0] = default;
                view[0].Dashboard.Values[(int)DashboardSignalId.SpeedKph] = speed;
                view[0].Dashboard.AvailableMask |= 1UL << (int)DashboardSignalId.SpeedKph;
                Publish(publisher, view, 1f / 32f);
            }
            return view[0].DashScreen;
        }
        Step(0f);                                       // t = 0,25 : l'interpolation part de sa première cible
        Step(100f, 1);                                  // nouvelle cible, départ de 0
        DashboardScreenView d = Step(100f);             // t = 0,75 : 25 %
        c.Text(d.Elements[slots[0]].Text.Text(), "200", "valeur locale speedKph * 2");
        c.Text(d.Elements[slots[1]].Text.Text(), "25", "interpolation à 25 %");
        d = Step(100f);                                 // t = 1,0 : 50 %
        DashElementView moved = d.Elements[slots[1]];
        c.Text(moved.Text.Text(), "50", "interpolation à 50 %");
        c.Near(moved.OffsetX, 5.0, "offsetX = anim / 10"); c.Near(moved.OffsetY, 0.0, "offsetY neutre");
        c.Near(moved.Scale, 2.0, "scale"); c.Near(moved.RotationDegrees, -90.0, "rotationDeg"); c.Near(moved.Opacity, 1.0, "opacity bornée à 1");
        c.Equal(d.Elements[slots[2]].Frame, 1, "image floor(10,5) mod 3");
        c.Color(d.Elements[slots[3]].Color, 127.5, 127.5, 127.5, "mélange à 50 %");
        c.Near(d.Elements[slots[4]].Value, 0.5, "fraction par expression");
        c.Near(d.Elements[slots[0]].Scale, 1.0, "échelle neutre sans transformation"); c.Near(d.Elements[slots[0]].Opacity, 1.0, "opacité neutre");
        Step(100f);
        d = Step(100f);                                 // t = 1,5 : arrivée
        c.Text(d.Elements[slots[1]].Text.Text(), "100", "interpolation arrivée");
    }

    // ------------------------------------------------------------------ météo de présentation

    private static WeatherFxView RunWeatherFx(WeatherFxPublisher publisher, int frames, float dt, Action<FrameView[], int> setup)
    {
        FrameView[] view = new FrameView[1];
        for (int i = 0; i < frames; i++)
        {
            setup(view, i);
            Publish(publisher, view, dt);
        }
        return view[0].WeatherFx;
    }

    public static void MeteoPresentation()
    {
        Checks c = new("météo de présentation");
        const float NoRain = 0f;

        // RacingGameRoot.Presentation.cs 66-82 : clamp((T - 18)/17) x clamp(SunFactor) x (1 - clamp(OffRoadWetness)) x (1 - clamp(Rain01)).
        (string Name, float Temperature, float Sun, float Wet, float Rain, double Expected)[] haze =
        [
            ("18 °C : seuil", 18f, 1.4f, 0f, 0f, 0.0),
            ("10 °C : sous la fenêtre", 10f, 1.4f, 0f, 0f, 0.0),
            ("35 °C, plein soleil, sec", 35f, 1.4f, 0f, 0f, 1.0),
            ("50 °C, soleil 3 : bornés à 1", 50f, 3f, 0f, 0f, 1.0),
            ("26,5 °C : (26,5 - 18) / 17 = 0,5", 26.5f, 1.4f, 0f, 0f, 0.5),
            ("26,5 °C, soleil 0,7, sol 0,2, pluie 0,5", 26.5f, 0.7f, 0.2f, 0.5f, 0.1),
            ("35 °C, pluie 1", 35f, 1.4f, 0f, 1f, 0.0),
            ("35 °C, sol entièrement mouillé", 35f, 1.4f, 1f, 0f, 0.0),
        ];
        foreach (var h in haze)
        {
            c.Case($"mirage : {h.Name}");
            WeatherFxPublisher publisher = new();
            WeatherFxView fx = RunWeatherFx(publisher, 1, Dt, (v, _) =>
            {
                v[0].Weather.AirTemperatureC = h.Temperature; v[0].Weather.Look.SunFactor = h.Sun / 1.4f;
                v[0].Weather.Look.OffRoadWetness = h.Wet; v[0].Weather.Rain01 = h.Rain;
            });
            c.Near(fx.HeatHaze01, h.Expected, "HeatHaze01");
        }

        // RainParticles.cs 13-16, 133-155 : relatif = (0, -9, 0) - vitesse caméra (repère Godot), durée = clamp(30 / |relatif| ; 0,12 ; 3,5),
        // traînée = clamp(|relatif| / 40 ; 0,3 ; 2,2) ; vitesse caméra par différence de positions, nulle à la 1re image et au-dessus de 150 m/s
        // (RacingGameRoot.Presentation.cs 48-61). Valeurs : |relatif| = 9 ; sqrt(81 + 900) = 31,32092.
        c.Case("pluie : caméra immobile");
        {
            WeatherFxView fx = RunWeatherFx(new WeatherFxPublisher(), 2, Dt, (v, _) => { v[0].Weather.Rain01 = 1f; });
            c.Near(fx.RainAmount01, 1, "RainAmount01"); c.Near(fx.RainLifetimeSeconds, 3.33333333, "RainLifetimeSeconds"); c.Near(fx.RainStreakMeters, 0.3, "RainStreakMeters (borne basse)");
            c.Near(fx.CameraAirVelocity.Length(), 0, "CameraAirVelocity");
        }
        c.Case("pluie : caméra à 30 m/s vers l'avant");   // -0,6 m en Z Godot en 0,02 s
        {
            WeatherFxView fx = RunWeatherFx(new WeatherFxPublisher(), 2, Dt, (v, i) => { v[0].Weather.Rain01 = 1f; v[0].Camera.Pose.Position = new Vector3(0f, 1f, -0.6f * i); });
            c.Near(fx.RainLifetimeSeconds, 0.95782629, "RainLifetimeSeconds"); c.Near(fx.RainStreakMeters, 0.78302299, "RainStreakMeters");
            c.Near(fx.CameraAirVelocity.Z, -30, "CameraAirVelocity.Z"); c.Near(fx.CameraAirVelocity.X, 0, "CameraAirVelocity.X"); c.Near(fx.CameraAirVelocity.Y, 0, "CameraAirVelocity.Y");
        }
        c.Case("pluie : téléportation (200 m/s ignorés)");
        {
            WeatherFxView fx = RunWeatherFx(new WeatherFxPublisher(), 2, Dt, (v, i) => { v[0].Weather.Rain01 = 0.5f; v[0].Camera.Pose.Position = new Vector3(0f, 1f, -4f * i); });
            c.Near(fx.RainAmount01, 0.5, "RainAmount01"); c.Near(fx.RainLifetimeSeconds, 3.33333333, "RainLifetimeSeconds"); c.Near(fx.CameraAirVelocity.Length(), 0, "CameraAirVelocity");
        }
        c.Case("pluie : 0 et valeur hors borne");
        {
            WeatherFxView none = RunWeatherFx(new WeatherFxPublisher(), 1, Dt, (v, _) => { v[0].Weather.Rain01 = NoRain; });
            c.Near(none.RainAmount01, 0, "RainAmount01 à 0");
            WeatherFxView over = RunWeatherFx(new WeatherFxPublisher(), 1, Dt, (v, _) => { v[0].Weather.Rain01 = 1.7f; });
            c.Near(over.RainAmount01, 1, "RainAmount01 borné à 1");
        }

        // CloudField.cs 16-25, 56-79 : décalage -= direction x max(3 ; 1,5 Um) x dt, modulo 12 000 m ; direction du vent (x, z) ou 45° par défaut
        // (sin 45°, -cos 45°) ; couverture : 1re valeur directe, puis lissage 10 s, NaN = inchangée, bornée à [0, 1].
        c.Case("nuages : sans vent, 10 s");   // 3 m/s à 45° : (-21,2132 ; +21,2132) -> (11978,7868 ; 21,2132)
        {
            WeatherFxView fx = RunWeatherFx(new WeatherFxPublisher(), 500, Dt, (v, _) => { });
            c.Near(fx.CloudOffsetMeters.X, 11978.7868, "CloudOffset.X"); c.Near(fx.CloudOffsetMeters.Y, 21.2132, "CloudOffset.Y");
        }
        c.Case("nuages : vent de +X, moyenne 8 m/s, 5 s");   // 12 m/s : (-60 ; 0)
        {
            WeatherFxView fx = RunWeatherFx(new WeatherFxPublisher(), 250, Dt, (v, _) => { v[0].Weather.WindVelocity = new Vector3(10f, 0f, 0f); v[0].Weather.WindMeanMps = 8f; });
            c.Near(fx.CloudOffsetMeters.X, 11940, "CloudOffset.X"); c.Near(fx.CloudOffsetMeters.Y, 0, "CloudOffset.Y");
        }
        c.Case("nuages : vent de -Z, moyenne 1 m/s (vitesse mini 3), 4 s");   // direction (0, -1) : (0 ; +12)
        {
            WeatherFxView fx = RunWeatherFx(new WeatherFxPublisher(), 200, Dt, (v, _) => { v[0].Weather.WindVelocity = new Vector3(0f, 0f, -4f); v[0].Weather.WindMeanMps = 1f; });
            c.Near(fx.CloudOffsetMeters.X, 0, "CloudOffset.X"); c.Near(fx.CloudOffsetMeters.Y, 12, "CloudOffset.Y");
        }
        c.Case("nuages : couverture lissée sur 10 s");   // 0,8 puis cible 0,2 pendant 10 s : 0,2 + 0,6 exp(-1)
        {
            WeatherFxPublisher publisher = new();
            WeatherFxView first = RunWeatherFx(publisher, 1, Dt, (v, _) => { v[0].Weather.CloudCover01 = 0.8f; });
            c.Near(first.CloudCover01, 0.8, "CloudCover01 1re valeur");
            WeatherFxView later = RunWeatherFx(publisher, 500, Dt, (v, _) => { v[0].Weather.CloudCover01 = 0.2f; });
            c.Near(later.CloudCover01, 0.42072766, "CloudCover01 lissée");
        }
        c.Case("nuages : NaN et hors borne");
        {
            WeatherFxPublisher publisher = new();
            WeatherFxView nan = RunWeatherFx(publisher, 1, Dt, (v, _) => { v[0].Weather.CloudCover01 = float.NaN; });
            c.Near(nan.CloudCover01, 0.2, "CloudCover01 NaN à la 1re image : 0,2 initial");
            RunWeatherFx(publisher, 1, Dt, (v, _) => { v[0].Weather.CloudCover01 = 0.6f; });
            WeatherFxView kept = RunWeatherFx(publisher, 1, Dt, (v, _) => { v[0].Weather.CloudCover01 = float.NaN; });
            c.Near(kept.CloudCover01, 0.6, "CloudCover01 inchangée sur NaN");
            WeatherFxView clamped = RunWeatherFx(new WeatherFxPublisher(), 1, Dt, (v, _) => { v[0].Weather.CloudCover01 = 1.7f; });
            c.Near(clamped.CloudCover01, 1, "CloudCover01 bornée à 1");
        }
        c.Done();
    }

    // ------------------------------------------------------------------ émissions

    private static EffectsView RunEmissions(EffectsPublisher publisher, FrameView[] view, int[] surfaces, Func<int, TireEmissionView> counters)
    {
        view[0].Tyres.Presence |= 1 << 7;
        for (int wheel = 0; wheel < 4; wheel++)
        {
            TireEmissionView e = counters(wheel);
            e.Surface = surfaces[wheel];
            view[0].Tyres.Emissions[wheel] = e;
        }
        Publish(publisher, view, Dt);
        return view[0].Effects;
    }

    public static void Emissions()
    {
        Checks c = new("émissions");
        int[] mixed = [(int)HostSurfaceKind.Sand, (int)HostSurfaceKind.TarmacDry, (int)HostSurfaceKind.Grass, (int)HostSurfaceKind.Gravel];

        // EmissionParticleBudget.Take : 1re lecture = référence (0), puis floor(différence / masse par particule), reliquat reporté, plafond par image.
        // Masses (VehicleTireEmissions.cs 27-36, 48-49, 214-232) : fumée 0,00015, vapeur 0,002, poussière 0,002, grains sable 0,0012, gravier 0,006, herbe 0,008
        // (brins d'herbe 0,0012) ; plafonds : fumée, vapeur, poussière 48, grains 160, brins 60.
        c.Case("première lecture : référence, rien émis");
        {
            EffectsPublisher publisher = new(); FrameView[] view = new FrameView[1];
            EffectsView fx = RunEmissions(publisher, view, mixed, _ => new TireEmissionView { RubberSmokeKg = 5, SteamKg = 5, SoilDustKg = 5, SoilDebrisKg = 5 });
            for (int w = 0; w < 4; w++)
            {
                c.Equal(fx.Spawns[w].Smoke, 0, $"roue {w} Smoke"); c.Equal(fx.Spawns[w].Steam, 0, $"roue {w} Steam"); c.Equal(fx.Spawns[w].Dust, 0, $"roue {w} Dust");
                c.Equal(fx.Spawns[w].Debris, 0, $"roue {w} Debris"); c.Equal(fx.Spawns[w].Grass, 0, $"roue {w} Grass");
            }
        }
        c.Case("différences : sable, bitume, herbe, gravier");
        {
            EffectsPublisher publisher = new(); FrameView[] view = new FrameView[1];
            RunEmissions(publisher, view, mixed, _ => default);
            EffectsView fx = RunEmissions(publisher, view, mixed, w => w switch
            {
                0 => new TireEmissionView { RubberSmokeKg = 0.0046, SteamKg = 0.0105, SoilDustKg = 0.0105, SoilDebrisKg = 0.0066 },
                1 => new TireEmissionView { RubberSmokeKg = 0.0046 },
                2 => new TireEmissionView { SoilDebrisKg = 0.0066 },
                _ => new TireEmissionView { SoilDebrisKg = 0.0066 },
            });
            c.Equal(fx.Spawns[0].Smoke, 30, "sable Smoke (0,0046 / 0,00015)"); c.Equal(fx.Spawns[0].Steam, 5, "sable Steam (0,0105 / 0,002)");
            c.Equal(fx.Spawns[0].Dust, 5, "sable Dust (0,0105 / 0,002)"); c.Equal(fx.Spawns[0].Debris, 5, "sable Debris (0,0066 / 0,0012)");
            c.Equal(fx.Spawns[1].Smoke, 30, "bitume Smoke"); c.Equal(fx.Spawns[1].Debris, 0, "bitume Debris");
            c.Equal(fx.Spawns[2].Grass, 5, "herbe Grass (0,0066 / 0,0012)"); c.Equal(fx.Spawns[2].Debris, 0, "herbe Debris (0,0066 / 0,008 < 1)");
            c.Equal(fx.Spawns[3].Debris, 1, "gravier Debris (0,0066 / 0,006)"); c.Equal(fx.Spawns[3].Grass, 0, "gravier Grass");
        }
        c.Case("plafond par image");
        {
            EffectsPublisher publisher = new(); FrameView[] view = new FrameView[1];
            RunEmissions(publisher, view, mixed, _ => default);
            EffectsView fx = RunEmissions(publisher, view, mixed, w => w switch
            {
                0 => new TireEmissionView { RubberSmokeKg = 0.1, SoilDebrisKg = 1.0 },
                2 => new TireEmissionView { SoilDebrisKg = 1.0 },
                _ => default,
            });
            c.Equal(fx.Spawns[0].Smoke, 48, "Smoke plafonnée"); c.Equal(fx.Spawns[0].Debris, 160, "Debris plafonnés"); c.Equal(fx.Spawns[2].Grass, 60, "Grass plafonné");
        }
        c.Case("reliquat reporté d'une image à l'autre");   // pas de 0,00013 kg : 0,87 -> 0 ; 1,73 -> 1 (reste 0,00011) ; reste + pas = 0,00024 -> 1 (sans report : 0)
        {
            EffectsPublisher publisher = new(); FrameView[] view = new FrameView[1];
            int[] counts = new int[4];
            for (int step = 0; step < 4; step++)
            {
                int stepIndex = step;
                EffectsView fx = RunEmissions(publisher, view, mixed, _ => new TireEmissionView { RubberSmokeKg = stepIndex * 0.00013 });
                counts[step] = fx.Spawns[1].Smoke;
            }
            c.Equal(counts[0], 0, "image 0 (référence)"); c.Equal(counts[1], 0, "image 1"); c.Equal(counts[2], 1, "image 2"); c.Equal(counts[3], 1, "image 3 (0,00024 / 0,00015 avec reliquat)");
        }
        c.Case("compteur qui décroît, nouvel essai");
        {
            EffectsPublisher publisher = new(); FrameView[] view = new FrameView[1];
            RunEmissions(publisher, view, mixed, _ => new TireEmissionView { RubberSmokeKg = 1.0 });
            EffectsView fx = RunEmissions(publisher, view, mixed, _ => new TireEmissionView { RubberSmokeKg = 0.5 });
            c.Equal(fx.Spawns[0].Smoke, 0, "compteur en baisse : nouvelle référence");
            publisher.Reset();
            fx = RunEmissions(publisher, view, mixed, _ => new TireEmissionView { RubberSmokeKg = 0.6 });
            c.Equal(fx.Spawns[0].Smoke, 0, "1re lecture après Reset");
            fx = RunEmissions(publisher, view, mixed, _ => new TireEmissionView { RubberSmokeKg = 0.6046 });
            c.Equal(fx.Spawns[0].Smoke, 30, "lecture suivante");
        }
        c.Case("émissions non publiées");   // VehicleTireEmissions.cs 168-174 : bit 7 de présence absent, rien
        {
            EffectsPublisher publisher = new(); FrameView[] view = new FrameView[1];
            Publish(publisher, view, Dt);
            view[0].Tyres.Emissions[0] = new TireEmissionView { RubberSmokeKg = 1.0 };
            Publish(publisher, view, Dt);
            c.Equal(view[0].Effects.Spawns[0].Smoke, 0, "Smoke sans bit 7");
        }
        c.Case("style de sol par roue");   // StyleOf : grain sable 0,0012, gravier 0,006, terre 0,0015, herbe 0,008 (brin 0,0012), autre 0,004
        {
            EffectsPublisher publisher = new(); FrameView[] view = new FrameView[1];
            int[] surfaces = [(int)HostSurfaceKind.Sand, (int)HostSurfaceKind.Gravel, (int)HostSurfaceKind.Dirt, (int)HostSurfaceKind.Grass];
            EffectsView fx = RunEmissions(publisher, view, surfaces, _ => default);
            double[] grain = [0.0012, 0.006, 0.0015, 0.008];
            for (int w = 0; w < 4; w++) c.Near(fx.Styles[w].GrainKg, grain[w], $"roue {w} GrainKg");
            c.Near(fx.Styles[3].GrassGrainKg, 0.0012, "herbe GrassGrainKg"); c.Near(fx.Styles[0].GrassGrainKg, 0, "sable GrassGrainKg");
            fx = RunEmissions(publisher, view, [0, 6, 1, 0], _ => default);
            c.Near(fx.Styles[0].GrainKg, 0.004, "bitume GrainKg"); c.Near(fx.Styles[1].GrainKg, 0.004, "vibreur GrainKg");
        }
        c.Done();
    }

    // ------------------------------------------------------------------ caméras

    public static void Cameras()
    {
        Checks c = new("caméras");
        // RacingReplayCameras.cpp 27-34 (plan par défaut : TV 8 s, poursuite 6 s, embarquée 6 s, période 20 s), 36-47 (cap lissé : ressort critique, pulsation
        // 2 / 0,3, état invalide = cap posé), 50-55 (poursuite : 6 m derrière, 1,8 m au-dessus, visée 2 m devant, champ 60°), 176-205 (Update : temps du rejeu,
        // embarquée = caméra de l'hôte). Repère Unreal : 100 unités par mètre. Les plans de TV (postes, route) exigent la route : prochain prompt.
        Vector3 hostPosition = new(5f, 6f, 7f);
        const float HostFov = 70f;

        CameraView Run(CameraDirector director, FrameView[] view, double seconds, Vector3 car, float yawRad, bool replay = true)
        {
            view[0].Replay.Active = (byte)(replay ? 1 : 0);
            view[0].Replay.SimulationSeconds = seconds;
            view[0].Body.Position = car;
            view[0].Body.Rotation = Quaternion.CreateFromAxisAngle(Vector3.UnitZ, yawRad);
            view[0].Camera.Pose.Position = hostPosition;
            view[0].Camera.FovDegrees = HostFov;
            Publish(director, view, Dt, EngineAxes.Unreal, replay);
            return view[0].Camera;
        }
        void Forward(CameraView camera, double x, double y, double z, string what)
        {
            Vector3 f = Vector3.Transform(Vector3.UnitX, camera.Pose.Rotation);
            c.Near(f.X, x, $"{what} X"); c.Near(f.Y, y, $"{what} Y"); c.Near(f.Z, z, $"{what} Z");
        }
        void Host(CameraView camera, string what)
        {
            c.Near(camera.Pose.Position.X, 5, $"{what} X"); c.Near(camera.Pose.Position.Y, 6, $"{what} Y"); c.Near(camera.Pose.Position.Z, 7, $"{what} Z");
            c.Near(camera.FovDegrees, HostFov, $"{what} champ");
        }
        Vector3 car = new(1000f, 200f, 50f);

        c.Case("option désactivée");
        {
            CameraDirector director = new() { Enabled = false };
            CameraView camera = Run(director, new FrameView[1], 10.0, car, 0f);
            c.Equal(camera.ReplayShot, 0, "ReplayShot"); Host(camera, "pose de l'hôte");
        }
        c.Case("rejeu inactif");
        {
            CameraDirector director = new() { Enabled = true };
            CameraView camera = Run(director, new FrameView[1], 10.0, car, 0f, replay: false);
            c.Equal(camera.ReplayShot, 0, "ReplayShot"); Host(camera, "pose de l'hôte");
        }
        c.Case("poursuite à 10 s, cap 0");   // œil : (1000 - 600, 200, 50 + 180) ; visée (1200, 200, 50) : direction (800, 0, -180) / 820
        {
            CameraDirector director = new() { Enabled = true };
            CameraView camera = Run(director, new FrameView[1], 10.0, car, 0f);
            c.Equal(camera.ReplayShot, 2, "ReplayShot"); c.Near(camera.FovDegrees, 60, "champ");
            c.Near(camera.Pose.Position.X, 400, "œil X"); c.Near(camera.Pose.Position.Y, 200, "œil Y"); c.Near(camera.Pose.Position.Z, 230, "œil Z");
            Forward(camera, 0.97560976, 0, -0.21951220, "axe de visée");
        }
        c.Case("embarquée à 16 s : caméra de l'hôte");   // 14 <= 16 < 20
        {
            CameraDirector director = new() { Enabled = true };
            CameraView camera = Run(director, new FrameView[1], 16.0, car, 0f);
            c.Equal(camera.ReplayShot, 3, "ReplayShot"); Host(camera, "pose de l'hôte");
        }
        c.Case("période suivante : poursuite à 28,5 s");   // 28,5 mod 20 = 8,5
        {
            CameraDirector director = new() { Enabled = true };
            CameraView camera = Run(director, new FrameView[1], 28.5, car, 0f);
            c.Equal(camera.ReplayShot, 2, "ReplayShot"); c.Near(camera.FovDegrees, 60, "champ");
        }
        c.Case("poursuite : cap lissé après un quart de tour en 0,1 s");   // cap 0,22667345 rad (ressort critique) : œil (1000 - 600 cos, 200 - 600 sin, 230)
        {
            CameraDirector director = new() { Enabled = true };
            FrameView[] view = new FrameView[1];
            Run(director, view, 10.0, car, 0f);
            CameraView camera = Run(director, view, 10.1, car, MathF.PI / 2f);
            c.Equal(camera.ReplayShot, 2, "ReplayShot");
            c.Near(camera.Pose.Position.X, 415.34837, "œil X"); c.Near(camera.Pose.Position.Y, 65.157608, "œil Y"); c.Near(camera.Pose.Position.Z, 230, "œil Z");
            Forward(camera, 0.95065306, 0.21925592, -0.21951220, "axe de visée");
        }
        c.Case("poursuite : saut de temps de plus d'une seconde, cap posé sans lissage");
        {
            CameraDirector director = new() { Enabled = true };
            FrameView[] view = new FrameView[1];
            Run(director, view, 10.0, car, 0f);
            CameraView camera = Run(director, view, 12.0, car, MathF.PI / 2f);   // 2 s : cap = 90° (œil derrière la voiture selon -Y)
            c.Near(camera.Pose.Position.X, 1000, "œil X"); c.Near(camera.Pose.Position.Y, -400, "œil Y"); c.Near(camera.Pose.Position.Z, 230, "œil Z");
        }
        c.Done();
    }
}
