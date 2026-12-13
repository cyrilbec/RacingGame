using System.Numerics;
using System.Text.Json.Nodes;
using RacingGame.Physics.Configuration;
using RacingGame.Host.Presentation;
using RacingGame.Physics.Presentation;
using KeychainPendulumSettings = RacingGame.Physics.Presentation.KeychainPendulumSettings;

namespace RacingGame.Physics.Headless;

/// <summary>Capybara plush on its string, in the vehicle model axes (+X right, +Y up, +Z backwards) with the pivot at the origin.</summary>
internal static class KeychainScenarios
{
    private const float Dt = 1f / 120f, G = 9.81f;
    private static readonly Vector3 Rest = new(0f, G, 0f);

    // Contact volumes in the pivot frame, as VehicleKeychain derives them from the Porsche meshes (visual.nodes.centerMirror and windshield of vehicle.json):
    // mirror box x -0.163..0.164, y 0..0.052, z 0..0.070; windscreen diagonal from (y 0.827, z -0.948) to (y 1.167, z -0.252) about a pivot at (y 1.0245, z -0.3037).
    private static readonly KeychainBox Mirror = new(new Vector3(-0.1634f, 0f, 0f), new Vector3(0.1634f, 0.0524f, 0.0699f));
    private static readonly KeychainPlane Glass = new(new Vector3(0f, -0.0275f, -0.2963f), Vector3.Normalize(new Vector3(0f, -0.696f, 0.340f)));

    public static void RestAndDirections()
    {
        KeychainPendulumDynamics rest = Settle(3f, Rest);
        float length = rest.LengthMeters;
        Require(rest.IsTaut && (rest.PositionMeters - new Vector3(0f, -length, 0f)).Length() < 1e-4f && rest.VelocityMps.Length() < 1e-4f && MathF.Abs(rest.TwistRad) < 1e-4f,
            "au repos la peluche doit pendre verticalement, fil tendu, immobile");

        // Left-hand corner at 1.5 g with 1 g vertical: the apparent gravity tilts by atan(1.5) = 56.3° to the right (+X).
        KeychainPendulumDynamics corner = Settle(14f, new Vector3(-1.5f * G, G, 0f));
        float angle = MathF.Atan2(corner.PositionMeters.X, -corner.PositionMeters.Y) * 180f / MathF.PI;
        Require(MathF.Abs(angle - 56.3f) < 3f && MathF.Abs(corner.PositionMeters.Z) < 1e-3f, $"virage à gauche : la peluche doit pencher d’environ 56° vers la droite ({angle:F1}°)");
        // 1 g braking: the specific force points backwards (+Z), the plush swings forward (-Z) by 45°.
        KeychainPendulumDynamics braking = Settle(14f, new Vector3(0f, G, G));
        float forward = MathF.Atan2(-braking.PositionMeters.Z, -braking.PositionMeters.Y) * 180f / MathF.PI;
        Require(MathF.Abs(forward - 45f) < 3f, $"freinage à 1 g : la peluche doit pencher de 45° vers l’avant ({forward:F1}°)");
        // Acceleration: it swings backwards.
        Require(Settle(14f, new Vector3(0f, G, -0.5f * G)).PositionMeters.Z > 0.03f, "accélération : la peluche doit partir vers l’arrière");
    }

    public static void OscillationAndDamping()
    {
        // Release from a 0.3 g corner: small amplitude, so the period is that of the pendulum, 2π·sqrt(L/g).
        KeychainPendulumDynamics plush = Settle(14f, new Vector3(-0.3f * G, G, 0f));
        float length = plush.LengthMeters, expectedPeriod = 2f * MathF.PI * MathF.Sqrt(length / G);
        List<float> downCrossings = [], peaks = [];
        float previous = plush.PositionMeters.X, previousVelocity = plush.VelocityMps.X, time = 0f;
        for (int i = 0; i < 20 * 120; i++)
        {
            plush.Step(Dt, Rest);
            time += Dt;
            float x = plush.PositionMeters.X;
            if (previous > 0f && x <= 0f) downCrossings.Add(time);
            if (previousVelocity > 0f && plush.VelocityMps.X <= 0f && x > 0f) peaks.Add(x);
            previous = x;
            previousVelocity = plush.VelocityMps.X;
        }
        Require(downCrossings.Count >= 8 && peaks.Count >= 6, $"la peluche doit osciller plusieurs fois ({downCrossings.Count} passages)");
        float period = (downCrossings[6] - downCrossings[2]) / 4f;
        Require(MathF.Abs(period - expectedPeriod) < 0.05f * expectedPeriod, $"période {period:F3} s, attendue {expectedPeriod:F3} s");
        // The amplitude decays like exp(−c·t/2), c = damping / mass.
        KeychainPendulumSettings defaults = new();
        float rate = defaults.DampingNsPerM / defaults.MassKg / 2f;
        float measured = MathF.Log(peaks[1] / peaks[5]) / (4f * period);
        Require(MathF.Abs(measured - rate) < 0.25f * rate, $"décroissance {measured:F3}/s, réglée à {rate:F3}/s");
        int visible = peaks.Count(p => p > 0.1f * peaks[0]);
        Require(visible is >= 5 and <= 11, $"il faut 5 à 10 oscillations avant de passer sous 10 % ({visible})");
    }

    public static void SlackAndTightening()
    {
        // 0 g for 0.1 s then 2 g, from a swing: the plush floats, then is caught; the string never stretches.
        KeychainPendulumDynamics swing = Settle(14f, new Vector3(-0.3f * G, G, 0f));
        float length = swing.LengthMeters;
        float maxDistance = Max(swing, 12, Rest);
        maxDistance = MathF.Max(maxDistance, Max(swing, 12, Vector3.Zero));
        maxDistance = MathF.Max(maxDistance, Max(swing, 240, new Vector3(0f, 2f * G, 0f)));
        Require(maxDistance <= length + 1e-3f, "le fil ne doit pas s’allonger");

        // Dropping faster than free fall (negative vertical force) throws the plush towards the pivot: the string goes slack.
        KeychainPendulumDynamics drop = Settle(3f, Rest);
        float minDistance = length;
        maxDistance = 0f;
        for (int i = 0; i < 12; i++)
        {
            drop.Step(Dt, new Vector3(0f, -10f, 0f));
            minDistance = MathF.Min(minDistance, drop.DistanceMeters);
            maxDistance = MathF.Max(maxDistance, drop.DistanceMeters);
            Require(float.IsFinite(drop.DistanceMeters), "NaN");
        }
        Require(minDistance < length - 0.02f && drop.Slackness > 0.1f, $"la peluche doit flotter, fil détendu ({minDistance * 1000:F0} mm)");
        bool tautAgain = false;
        for (int i = 0; i < 240; i++)
        {
            drop.Step(Dt, new Vector3(0f, 2f * G, 0f));
            maxDistance = MathF.Max(maxDistance, drop.DistanceMeters);
            tautAgain |= drop.IsTaut;
        }
        Require(tautAgain, "le fil doit se retendre");
        Require(maxDistance <= length + 1e-3f, $"la longueur ne doit jamais dépasser L ({maxDistance * 1000:F2} mm)");
    }

    public static void TwistAndBounds()
    {
        KeychainPendulumDynamics plush = Settle(2f, Rest);
        float max = 0f, min = 0f, limit = new KeychainPendulumSettings().MaxTwistRad;
        for (int i = 0; i < 25 * 120; i++)
        {
            plush.Step(Dt, i < 18 ? new Vector3(-12f, G, 4f) : Rest); // a 0.15 s lateral and longitudinal jerk
            max = MathF.Max(max, plush.TwistRad);
            min = MathF.Min(min, plush.TwistRad);
            Require(MathF.Abs(plush.TwistRad) <= limit + 1e-4f, "la vrille doit rester bornée");
        }
        Require(max > 0.05f && min < -0.05f, $"la vrille doit démarrer puis s’inverser ({min:F2}..{max:F2} rad)");
        Require(MathF.Max(max, -min) < 2f, $"la vrille doit rester raisonnable ({min:F2}..{max:F2} rad)");
        // Rough input for a minute: everything stays bounded.
        KeychainPendulumDynamics rough = new(null, [Glass], [Mirror]);
        uint seed = 7;
        for (int i = 0; i < 60 * 120; i++)
        {
            rough.Step(Dt, new Vector3(Noise(ref seed) * 40f, G + Noise(ref seed) * 30f, Noise(ref seed) * 40f));
            Require(MathF.Abs(rough.TwistRad) <= limit + 1e-4f && rough.DistanceMeters <= rough.LengthMeters + 1e-3f, "vrille et longueur doivent rester bornées");
        }
    }

    public static void ContactsAndDeterminism()
    {
        // Thrown forward and up by an apparent gravity pointing at the windscreen: the centre never crosses the glass, the plush squashes.
        KeychainPendulumDynamics plush = new(null, [Glass], [Mirror]);
        float worst = float.MaxValue, squash = 0f;
        for (int i = 0; i < 6 * 120; i++)
        {
            plush.Step(Dt, new Vector3(0f, -G, G));
            worst = MathF.Min(worst, Vector3.Dot(plush.PositionMeters - Glass.Point, Glass.Normal));
            squash = MathF.Max(squash, plush.Squash);
        }
        Require(worst >= -1e-5f, $"la peluche ne doit jamais traverser le pare-brise ({worst * 1000:F2} mm)");
        Require(squash > 0.02f, $"la peluche doit s’écraser contre le pare-brise ({squash:F3})");
        Require(plush.VelocityMps.Length() < 0.05f, $"contact mou : la peluche doit se poser sans rebond ({plush.VelocityMps.Length():F3} m/s)");
        // Pushed up into the mirror: the centre stays out of its box.
        KeychainPendulumDynamics up = new(null, [Glass], [Mirror]);
        for (int i = 0; i < 4 * 120; i++)
        {
            up.Step(Dt, new Vector3(0f, -G, -3f));
            Vector3 p = up.PositionMeters;
            Require(!(p.X > Mirror.Min.X && p.X < Mirror.Max.X && p.Y > Mirror.Min.Y && p.Y < Mirror.Max.Y && p.Z > Mirror.Min.Z && p.Z < Mirror.Max.Z),
                "la peluche ne doit pas entrer dans le rétroviseur");
        }

        Require(Replay() == Replay(), "la dynamique doit être reproductible");
        KeychainPendulumDynamics invalid = Settle(3f, new Vector3(-12f, G, 0f));
        invalid.Step(Dt, new Vector3(float.NaN, 0f, 0f));
        Require(invalid.PositionMeters == new Vector3(0f, -invalid.LengthMeters, 0f) && invalid.TwistRad == 0f, "une entrée non finie doit réinitialiser la peluche");
        KeychainPendulumDynamics extreme = Settle(5f, new Vector3(5000f, 5000f, 5000f));
        Require(float.IsFinite(extreme.PositionMeters.X) && extreme.DistanceMeters <= extreme.LengthMeters + 1e-3f, "entrée extrême : déplacement borné");
        KeychainPendulumDynamics slow = new(), fast = new();
        for (int i = 0; i < 4 * 60; i++) slow.Step(1f / 60f, new Vector3(-0.3f * G, G, 0f));
        for (int i = 0; i < 4 * 240; i++) fast.Step(1f / 240f, new Vector3(-0.3f * G, G, 0f));
        Require((slow.PositionMeters - fast.PositionMeters).Length() < 0.004f, "le résultat doit peu dépendre du pas d’affichage");
    }

    public static void Configuration(string porscheManifest)
    {
        // Les manifestes livrés désactivent la peluche : la section est vérifiée sur une variante qui la réactive.
        string shipped = File.ReadAllText(porscheManifest);
        Require(Load(shipped).Visual.Keychain is { Enabled: false } && !Load(shipped).Visual.KeychainEnabled,
            "le manifeste livré doit désactiver visual.keychain");
        string text = With(shipped, keychain => keychain["enabled"] = true);
        VehiclePackageDefinition porsche = Load(text);
        Require(porsche.Visual.Keychain?.Enabled == true && porsche.Visual.KeychainEnabled, "la Porsche doit activer visual.keychain");

        JsonNode removed = JsonNode.Parse(text)!;
        removed["visual"]!.AsObject().Remove("keychain");
        VehiclePackageDefinition absent = Load(removed.ToJsonString());
        Require(absent.Visual.Keychain is null && !absent.Visual.KeychainEnabled, "section absente : pas de peluche (donnée manquante = fonction désactivée)");
        Require(porsche.Visual.Keychain?.Model == "props/capybara_plush.glb", "la Porsche doit déclarer visual.keychain.model");
        Require(!Load(With(text, keychain => keychain.Remove("model"))).Visual.KeychainEnabled, "sans visual.keychain.model, pas de peluche");
        RejectsPath(With(text, keychain => keychain["model"] = "../plush.glb"), "visual.keychain.model");

        VehicleVisualNodes nodes = porsche.Visual.Nodes ?? throw new InvalidOperationException("la Porsche doit déclarer visual.nodes");
        Require(nodes.Harness is not null && nodes.WindowNet is not null && nodes.CenterMirror is not null &&
                nodes.Windshield is not null && nodes.SideMirrors is { Count: 2 }, "la Porsche doit déclarer tous les visual.nodes");
        JsonNode noNodes = JsonNode.Parse(text)!;
        noNodes["visual"]!.AsObject().Remove("nodes");
        Require(Load(noNodes.ToJsonString()).Visual.Nodes is null, "visual.nodes absent : toutes les fonctions du modèle sont désactivées");
        foreach (string field in new[] { "harness", "windowNet", "centerMirror", "windshield" })
        {
            JsonNode bad = JsonNode.Parse(text)!;
            bad["visual"]!["nodes"]![field] = "Asset/../Root";
            RejectsPath(bad.ToJsonString(), $"visual.nodes.{field}");
        }
        JsonNode badSides = JsonNode.Parse(text)!;
        badSides["visual"]!["nodes"]!["sideMirrors"] = new JsonArray("Asset/MIRROR_L", "");
        RejectsPath(badSides.ToJsonString(), "visual.nodes.sideMirrors");
        Require(nodes.Cabin is { Count: > 0 }, "la Porsche doit déclarer visual.nodes.cabin (pièces de l'habitacle)");
        JsonNode badCabin = JsonNode.Parse(text)!;
        badCabin["visual"]!["nodes"]!["cabin"] = new JsonArray("Asset/COCKPIT", "../Asset");
        RejectsPath(badCabin.ToJsonString(), "visual.nodes.cabin");
        JsonNode noCabin = JsonNode.Parse(text)!;
        noCabin["visual"]!["nodes"]!.AsObject().Remove("cabin");
        Require(Load(noCabin.ToJsonString()).Visual.Nodes?.Cabin is null, "visual.nodes.cabin absent : la sonde d'habitacle n'est pas restreinte");
        JsonNode unknown = JsonNode.Parse(text)!;
        unknown["visual"]!["nodes"]!["wiper"] = "Asset/WIPER_329";
        try
        {
            Load(unknown.ToJsonString());
            throw new InvalidOperationException("un champ inconnu de visual.nodes doit être rejeté");
        }
        catch (System.Text.Json.JsonException)
        {
        }

        Require(!Load(With(text, keychain => keychain["enabled"] = false)).Visual.KeychainEnabled, "enabled: false doit être lu");
        VehicleKeychainConfiguration custom = Load(With(text, keychain => { keychain["lengthMeters"] = 0.2; keychain["dampingNsPerM"] = 0.03; })).Visual.Keychain!;
        KeychainPendulumSettings settings = custom.ToSettings();
        Require(settings.LengthMeters == 0.2f && settings.DampingNsPerM == 0.03f && settings.MassKg == new KeychainPendulumSettings().MassKg,
            "les surcharges doivent s’appliquer aux valeurs par défaut");

        foreach ((string key, double value, string word) in new (string, double, string)[]
                 { ("lengthMeters", 0, "length"), ("lengthMeters", -0.1, "length"), ("massKg", 0, "mass"), ("dampingNsPerM", -1, "damping"),
                   ("stringRestitution", 1.5, "restitution"), ("twistPeriodSeconds", 0, "twist period") })
        {
            try
            {
                Load(With(text, keychain => keychain[key] = value));
            }
            catch (InvalidDataException exception)
            {
                Require(exception.Message.Contains("visual.keychain") && exception.Message.Contains(word, StringComparison.OrdinalIgnoreCase),
                    $"message d’erreur peu clair pour {key} : {exception.Message}");
                continue;
            }
            throw new InvalidOperationException($"visual.keychain.{key} = {value} doit être rejeté");
        }
    }

    private static void RejectsPath(string json, string field)
    {
        try
        {
            Load(json);
        }
        catch (InvalidDataException exception)
        {
            Require(exception.Message.Contains(field), $"message d’erreur peu clair pour {field} : {exception.Message}");
            return;
        }
        throw new InvalidOperationException($"{field} invalide doit être rejeté");
    }

    private static string With(string text, Action<JsonObject> change)
    {
        JsonNode root = JsonNode.Parse(text)!;
        change(root["visual"]!["keychain"]!.AsObject());
        return root.ToJsonString();
    }

    private static VehiclePackageDefinition Load(string json)
    {
        using MemoryStream stream = new(System.Text.Encoding.UTF8.GetBytes(json));
        return VehicleConfigLoader.LoadPackage(stream);
    }

    private static Vector3 Replay()
    {
        KeychainPendulumDynamics plush = new(null, [Glass], [Mirror]);
        uint seed = 42;
        for (int i = 0; i < 20 * 120; i++)
            plush.Step(Dt, new Vector3(Noise(ref seed) * 20f, G + Noise(ref seed) * 10f, Noise(ref seed) * 20f));
        return plush.PositionMeters;
    }

    private static float Noise(ref uint seed)
    {
        seed = seed * 1664525u + 1013904223u;
        return (seed >> 8) / (float)(1 << 24) * 2f - 1f;
    }

    private static float Max(KeychainPendulumDynamics plush, int steps, Vector3 force)
    {
        float max = plush.DistanceMeters;
        for (int i = 0; i < steps; i++)
        {
            plush.Step(Dt, force);
            max = MathF.Max(max, plush.DistanceMeters);
        }
        return max;
    }

    private static KeychainPendulumDynamics Settle(float seconds, Vector3 force)
    {
        KeychainPendulumDynamics plush = new();
        for (int i = 0; i < (int)(seconds / Dt); i++) plush.Step(Dt, force);
        return plush;
    }

    private static void Require(bool condition, string message)
    {
        if (!condition) throw new InvalidOperationException(message);
    }
}
