using System.Globalization;
using System.Numerics;
using System.Text;
using System.Text.Json.Nodes;
using RacingGame.Audio;
using RacingGame.Physics.Configuration;
using RacingGame.Physics.Contracts;
using RacingGame.Physics.Track;

namespace RacingGame.Audio.Tests;

/// <summary>Tyre squeal: from the simulated tyres of a shipped car to the level of the skid loops, then the mapping and the <c>squeal</c> block of a compound.</summary>
internal static class TireSquealScenarios
{
    private const int Hz = 400;
    private static readonly CultureInfo C = CultureInfo.InvariantCulture;

    /// <summary><paramref name="shared"/> adds the vehicle-independent checks (mapping, refused values).</summary>
    public static void Verify(string manifestPath, bool shared = true)
    {
        VehiclePackageDefinition package = VehicleConfigLoader.LoadPackage(manifestPath);
        Cornering(package);
        Compounds(package);
        if (!shared) return;
        Mapping();
        Refused(File.ReadAllText(manifestPath));
    }

    private static AudioProfile Profile(VehiclePackageDefinition package, string? compound, VehicleSpecs specs) =>
        AudioProfile.FromVehicle(package.Audio).WithTires(package.Physics.TireSqueal(compound), specs.MassKg);

    /// <summary>Constant-radius corner on the default compound: silent while the tyres hold, heard once the car runs wide.</summary>
    private static void Cornering(VehiclePackageDefinition package)
    {
        const float Radius = 100f, Share = .92f; // au-delà, l'avant glisse par instants une fois les pneus chauds
        VehicleSpecs specs = package.Physics.ToVehicleSpecs();
        StudioAudioMapper mapper = new(Profile(package, null, specs));
        float wide = 0f, held = 0f, heldSaturation = 0f;
        float limit = WetTireScenarios.Circle(specs, SurfaceType.TarmacDry, null, Radius, null, 70f, .8f,
            (t, _) => wide = MathF.Max(wide, Loudest(mapper, t))).PeakSpeed;
        int tick = 0;
        float heldG = WetTireScenarios.Circle(specs, SurfaceType.TarmacDry, null, Radius, Share * limit, 25f, observe: (t, _) =>
        {
            if (++tick <= 10 * Hz) return;
            held = MathF.Max(held, Loudest(mapper, t));
            heldSaturation = MathF.Max(heldSaturation, MathF.Max(MathF.Max(t.FrontLeft.TireSaturation, t.FrontRight.TireSaturation),
                MathF.Max(t.RearLeft.TireSaturation, t.RearRight.TireSaturation)));
        }).MeanG;
        Console.WriteLine(string.Create(C, $"  {specs.TireCompoundName}, R {Radius:F0} m : limite {limit:F1} m/s ; appui tenu à {Share * limit:F1} m/s ({heldG:F2} g) saturation {heldSaturation:F2}, niveau {held:F2} ; sortie large niveau {wide:F2}"));
        Require(held == 0f, $"appui tenu à {Share:P0} de la vitesse limite : les pneus qui tiennent ne crissent pas (niveau {held:F2})");
        Require(wide > StudioAudioMapper.SkidOn, $"voiture qui sort large : le crissement doit s'entendre (niveau {wide:F2})");
    }

    private static float Loudest(StudioAudioMapper mapper, in PhysicsTelemetry t) =>
        MathF.Max(MathF.Max(mapper.RawSkid(AudioRuntime.Wheel(true, t.FrontLeft)), mapper.RawSkid(AudioRuntime.Wheel(true, t.FrontRight))),
            MathF.Max(mapper.RawSkid(AudioRuntime.Wheel(true, t.RearLeft)), mapper.RawSkid(AudioRuntime.Wheel(true, t.RearRight))));

    /// <summary>A slick stays silent until its whole contact patch slides; a treaded compound of the same car starts earlier.</summary>
    private static void Compounds(VehiclePackageDefinition package)
    {
        VehicleConfiguration physics = package.Physics;
        TireSquealSpecs? slick = null;
        foreach (TireCompoundOption option in physics.TireCompoundOptions)
        {
            TireSquealSpecs squeal = physics.TireSqueal(option.Name);
            bool treaded = physics.ToVehicleSpecs(tireCompound: option.Name).TreadDepthMeters > 0f;
            Console.WriteLine(string.Create(C, $"  {option.Name} : crissement de la saturation {squeal.OnsetSaturation:F2} à {squeal.FullSaturation:F2}, glissement de {squeal.OnsetSlideSpeedMps:F1} à {squeal.FullSlideSpeedMps:F1} m/s"));
            if (!treaded)
            {
                slick = squeal;
                // Mode nouveau : la saturation publiée est plafonnée à 1 (min(u, 1)), le glissement de toute l'empreinte la porte à 1 sans la dépasser ;
                // le départ d'un slick se place donc juste sous 1 (une valeur au-dessus rendrait la voiture muette).
                float floor = PhysicsModelConfiguration.RevisionOf(physics) > 0 ? .95f : 1f;
                Require(squeal.OnsetSaturation >= floor, $"{option.Name} : un slick ne crisse pas avant le glissement de toute son empreinte (onsetSaturation {squeal.OnsetSaturation:F2})");
                if (floor < 1f) Require(squeal.FullSaturation <= 1f + 1e-6f, $"{option.Name} : mode nouveau, la saturation plafonne à 1 : fullSaturation {squeal.FullSaturation:F2} ne serait jamais atteinte");
            }
            else if (slick is not null)
                Require(squeal.OnsetSaturation < slick.Value.OnsetSaturation, $"{option.Name} : un pneu sculpté crisse plus tôt que le slick ({squeal.OnsetSaturation:F2} contre {slick.Value.OnsetSaturation:F2})");
        }
        Require(physics.TireSqueal(null) == physics.TireSqueal(physics.DefaultTireCompound), "sans nom, le crissement est celui du composé par défaut");
    }

    private static AudioWheelState Wheel(float saturation, float slideSpeedMps, float loadNewtons, SurfaceType surface = SurfaceType.TarmacDry) =>
        new(true, true, Vector3.Zero, saturation, slideSpeedMps, loadNewtons, surface);

    private static void Mapping()
    {
        AudioProfile profile = new();
        TireSquealSpecs squeal = profile.TireSqueal;
        float load = profile.TireReferenceLoadNewtons, fast = 2f * squeal.FullSlideSpeedMps, far = 2f * squeal.FullSaturation;
        StudioAudioMapper mapper = new(profile);
        Require(mapper.RawSkid(Wheel(squeal.OnsetSaturation, fast, load)) == 0f && mapper.RawSkid(Wheel(.5f * squeal.OnsetSaturation, fast, load)) == 0f,
            "sous la saturation de départ, silence quelle que soit la vitesse de glissement");
        Require(mapper.RawSkid(Wheel(far, squeal.OnsetSlideSpeedMps, load)) == 0f, "une gomme qui glisse lentement (manœuvre) ne crisse pas");
        Require(mapper.RawSkid(Wheel(far, fast, load)) == 1f, "empreinte en glissement complet et rapide, roue chargée : plein niveau");
        float middle = .5f * (squeal.OnsetSaturation + squeal.FullSaturation), middleSpeed = .5f * (squeal.OnsetSlideSpeedMps + squeal.FullSlideSpeedMps);
        float partial = mapper.RawSkid(Wheel(middle, fast, load));
        Require(partial is > .4f and < .6f && mapper.RawSkid(Wheel(middle, middleSpeed, load)) < partial,
            $"le niveau croît avec la saturation et avec la vitesse de glissement ({partial:F2})");
        float light = mapper.RawSkid(Wheel(far, fast, .3f * load));
        Require(MathF.Abs(light - .3f) < 1e-3f && mapper.RawSkid(Wheel(far, fast, 3f * load)) == 1f, $"une roue délestée crisse en proportion de sa charge ({light:F2}), une roue surchargée reste bornée à 1");
        Require(mapper.RawSkid(Wheel(far, fast, load, SurfaceType.Grass)) == 0f && mapper.RawSkid(Wheel(far, fast, load, SurfaceType.Curb)) == 1f,
            "pas de crissement hors revêtement (herbe) ; un vibreur crisse");
        float half = mapper.RawSkid(Wheel(far, fast, load) with { SurfaceWeights0To3 = new Vector4(.5f, 0f, .5f, 0f) });
        Require(MathF.Abs(half - .5f) < 1e-3f, $"empreinte à moitié dans l'herbe : demi-niveau ({half:F2})");
        Require(mapper.RawSkid(Wheel(float.NaN, fast, load)) == 0f && mapper.RawSkid(Wheel(far, float.NaN, load)) == 0f, "entrées non finies : silence");

        // Standing burnout: the car does not move, the tread does.
        AudioWheelState spinning = Wheel(far, fast, load), still = Wheel(0f, 0f, load);
        AudioVehicleState burnout = new(1, 1, true, true, true, 6000f, 9000f, 1f, 0f, false, Vector3.Zero, Vector3.Zero, still, still, spinning, spinning);
        ConditionedAudioState conditioned = new AudioConditioner().Process(in burnout, .02f);
        StudioFrame frame = default;
        for (int i = 0; i < 30; i++) mapper.Update(in burnout, in conditioned, 0f, .016f, out frame);
        Require(frame.SkidActive2 && frame.SkidActive3 && !frame.SkidActive0 && frame.Skid2 > .9f, "patinage à l'arrêt : les roues motrices crissent, les autres non");

        // A treaded compound starts while the slick is still silent.
        StudioAudioMapper treaded = new(profile with { TireSqueal = squeal with { OnsetSaturation = .8f * squeal.OnsetSaturation } });
        AudioWheelState atOnset = Wheel(squeal.OnsetSaturation, fast, load);
        Require(treaded.RawSkid(atOnset) > 0f && mapper.RawSkid(atOnset) == 0f, "un composé au départ plus bas crisse là où le slick se tait");

        AudioProfile heavy = profile.WithTires(squeal, 1600f);
        Require(MathF.Abs(heavy.TireReferenceLoadNewtons - 1600f * 9.80665f / 4f) < .01f && profile.WithTires(squeal, float.NaN).TireReferenceLoadNewtons == load,
            "la charge de référence est la charge statique d'une roue ; masse invalide : valeur conservée");
    }

    private static void Refused(string json)
    {
        VehicleConfiguration Load(string squeal)
        {
            JsonNode root = JsonNode.Parse(json)!;
            root["physics"]!["tires"]!["compounds"]!["list"]![0]!["squeal"] = JsonNode.Parse(squeal);
            return VehicleConfigLoader.LoadPackage(new MemoryStream(Encoding.UTF8.GetBytes(root.ToJsonString()))).Physics;
        }
        VehicleConfiguration partial = Load("""{ "onsetSaturation": 0.7 }""");
        string first = partial.TireCompoundOptions[0].Name;
        Require(partial.TireSqueal(first) == TireSquealSpecs.Default with { OnsetSaturation = .7f },
            "un champ absent du bloc squeal garde sa valeur par défaut");
        foreach (string bad in new[]
                 {
                     """{ "onsetSaturation": 0.1 }""", """{ "onsetSaturation": 2, "fullSaturation": 2 }""", """{ "fullSaturation": 11 }""",
                     """{ "onsetSlideSpeedMps": -1 }""", """{ "onsetSlideSpeedMps": 9 }""", """{ "fullSlideSpeedMps": 61 }"""
                 })
        {
            string? message = null;
            try { Load(bad); }
            catch (InvalidDataException exception) { message = exception.Message; }
            Require(message?.Contains("squeal", StringComparison.Ordinal) == true, $"bloc squeal {bad} : doit être refusé");
        }
        string? unknown = null;
        try { partial.TireSqueal("inconnu"); }
        catch (ArgumentException exception) { unknown = exception.Message; }
        Require(unknown is not null, "composé inconnu : refusé");
    }

    private static void Require(bool condition, string message)
    {
        if (!condition) throw new InvalidOperationException(message);
    }
}
