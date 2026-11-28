using System.Numerics;
using RacingGame.Physics.Contracts;
using RacingGame.Physics.Track;
using RacingGame.Session;

namespace RacingGame.Physics.Headless;

internal static class PresentationScenarios
{
    public static void SpacedPublications()
    {
        VehiclePresentationInterpolator interpolator = new();
        PublishedStep first = Step(1, 2, 0f);
        PublishedStep latest = Step(1, 6, 10f);
        Require(interpolator.TrySample(1, first, 0, out _), "première publication absente");

        Require(interpolator.TrySample(1, latest, 0, out var presentation) &&
            !presentation.AttemptChanged && presentation.Latest == latest &&
            Math.Abs(presentation.Vehicle.State.PositionMeters.X - 5f) < 1e-5f,
            "interpolation sur quatre ticks ou publication brute incorrecte");

        Require(interpolator.TrySample(1, first, PhysicsSession.DefaultStepSeconds, out presentation) &&
            presentation.Latest == latest &&
            Math.Abs(presentation.Vehicle.State.PositionMeters.X - 7.5f) < 1e-5f,
            "horloge ou rejet d’une publication plus ancienne incorrect");

        Require(interpolator.TrySample(1, null, 1, out presentation) && presentation.Vehicle == latest.Vehicle,
            "la présentation doit s’arrêter au dernier état disponible");
    }

    public static void AttemptChange()
    {
        VehiclePresentationInterpolator interpolator = new();
        PublishedStep old = Step(1, 100, 100f);
        Require(interpolator.TrySample(1, old, 0, out var presentation) && presentation.AttemptChanged,
            "la première présentation doit initialiser l’essai");
        Require(!interpolator.TrySample(2, old, 0, out _), "une publication de l’ancien essai a été présentée");

        PublishedStep first = Step(2, 6, 0f);
        Require(interpolator.TrySample(2, first, 0, out presentation) &&
            presentation.AttemptChanged && presentation.Vehicle == first.Vehicle && presentation.Latest == first,
            "le nouvel essai doit repartir de sa première publication reçue");

        PublishedStep next = Step(2, 8, 10f);
        Require(interpolator.TrySample(2, next, PhysicsSession.DefaultStepSeconds, out presentation) &&
            !presentation.AttemptChanged && Math.Abs(presentation.Vehicle.State.PositionMeters.X - 5f) < 1e-5f,
            "l’horloge doit repartir du temps de simulation du nouvel essai");
    }

    public static void TireDeflectionPresentation()
    {
        VehiclePresentationInterpolator interpolator = new();
        PublishedStep older = Step(1, 2, 0f, new Vector4(.01f, .02f, .03f, .04f));
        PublishedStep newer = Step(1, 6, 0f, new Vector4(.03f, .04f, .05f, .06f));
        Require(interpolator.TrySample(1, older, 0, out _), "première télémétrie de pneus absente");
        Require(interpolator.TrySample(1, newer, 0, out var sample) &&
            sample.Vehicle.Presentation.TireDeflectionMeters is { } values &&
            MathF.Abs(values.X - .02f) < 1e-6f && MathF.Abs(values.Y - .03f) < 1e-6f &&
            MathF.Abs(values.Z - .04f) < 1e-6f && MathF.Abs(values.W - .05f) < 1e-6f,
            "les quatre déflexions AVG/AVD/ARG/ARD doivent suivre l’interpolation de présentation");

        VehiclePresentationInterpolator legacy = new();
        Require(legacy.TrySample(1, Step(1, 1, 0f), 0, out sample) &&
            sample.Vehicle.Presentation.TireDeflectionMeters is null,
            "une déflexion indisponible doit rester explicitement absente");
    }

    public static void TireFlatSpotPresentation()
    {
        VehiclePresentationInterpolator interpolator = new();
        PublishedStep older = Step(1, 2, 0f, flatSpotMm: new Vector4(.1f, .2f, .3f, .4f));
        PublishedStep newer = Step(1, 6, 0f, flatSpotMm: new Vector4(1f, 2f, 3f, 4f));
        Require(interpolator.TrySample(1, older, 0, out _), "première publication du plat absente");
        Require(interpolator.TrySample(1, newer, 0, out var sample) &&
            sample.Vehicle.Presentation.TireFlatSpotDepthMm is { } values &&
            values == new Vector4(1f, 2f, 3f, 4f),
            "le plat doit suivre la publication la plus récente, sans interpolation");

        VehiclePresentationInterpolator legacy = new();
        Require(legacy.TrySample(1, Step(1, 1, 0f), 0, out sample) &&
            sample.Vehicle.Presentation.TireFlatSpotDepthMm is null,
            "un plat non publié doit rester explicitement absent");
    }

    public static void TireEmissionPresentation()
    {
        static TireEmissionSet Set(double smoke) => new(Emission(smoke), Emission(smoke * 2), Emission(smoke * 3), Emission(smoke * 4));
        static TireEmission Emission(double smoke) => new(smoke, 0, 0, 0, 0, Vector3.Zero, SurfaceType.TarmacDry, true);
        VehiclePresentationInterpolator interpolator = new();
        Require(interpolator.TrySample(1, Step(1, 2, 0f, emissions: Set(1)), 0, out _), "première publication des émissions absente");
        Require(interpolator.TrySample(1, Step(1, 6, 0f, emissions: Set(3)), 0, out var sample) &&
            sample.Vehicle.Presentation.TireEmissions == Set(3),
            "les compteurs doivent être ceux du plus récent des deux échantillons, jamais une moyenne");
        Require(interpolator.TrySample(1, Step(1, 6, 0f, emissions: Set(3)), PhysicsSession.DefaultStepSeconds, out sample) &&
            sample.Vehicle.Presentation.TireEmissions == Set(3), "compteurs figés au milieu de l'intervalle");

        Require(interpolator.TrySample(2, Step(2, 4, 0f, emissions: Set(0)), 0, out sample) &&
            sample.AttemptChanged && sample.Vehicle.Presentation.TireEmissions == Set(0),
            "un nouvel essai doit repartir des compteurs du premier échantillon reçu, sans mélange avec l'ancien");

        VehiclePresentationInterpolator legacy = new();
        Require(legacy.TrySample(1, Step(1, 1, 0f), 0, out sample) && sample.Vehicle.Presentation.TireEmissions is null,
            "des émissions non publiées doivent rester explicitement absentes");
    }

    private static PublishedStep Step(long attempt, long tick, float x, Vector4? tireDeflection = null, Vector4? flatSpotMm = null, TireEmissionSet? emissions = null)
    {
        double time = tick * PhysicsSession.DefaultStepSeconds;
        return new(attempt, tick, time,
            new VehicleFrame(new VehicleState(new Vector3(x, 0, 0), Quaternion.Identity, Vector3.Zero, Vector3.Zero, 0f, 1),
                new VehiclePresentation(TireDeflectionMeters: tireDeflection) { TireFlatSpotDepthMm = flatSpotMm, TireEmissions = emissions }),
            new(true, false, 0, 3, time, null, 0f));
    }

    private static void Require(bool condition, string message)
    {
        if (!condition) throw new InvalidOperationException(message);
    }
}
