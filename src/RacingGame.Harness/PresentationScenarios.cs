using RacingGame.Physics;
using System.Numerics;
using RacingGame.Host;
using RacingGame.Physics.Contracts;
using RacingGame.Physics.Track;
using RacingGame.Session;

namespace RacingGame.Harness;

public static class PresentationScenarios
{
    public static void SpacedPublications()
    {
        VehiclePresentationInterpolator interpolator = new();
        PublishedStep first = Step(1, 2, 0f);
        PublishedStep latest = Step(1, 6, 10f);
        Require(interpolator.TrySample(1, first, 0, out _), "première publication absente");

        Require(interpolator.TrySample(1, latest, 0, out var presentation) &&
            !presentation.AttemptChanged && presentation.Latest.SameAs(in latest) &&
            Math.Abs(presentation.Vehicle.State.PositionMeters.X - 5f) < 1e-5f,
            "interpolation sur quatre ticks ou publication brute incorrecte");

        Require(interpolator.TrySample(1, first, PhysicsSession.ReferenceStepSeconds, out presentation) &&
            presentation.Latest.SameAs(in latest) &&
            Math.Abs(presentation.Vehicle.State.PositionMeters.X - 7.5f) < 1e-5f,
            "horloge ou rejet d’une publication plus ancienne incorrect");

        Require(interpolator.TrySample(1, null, 1, out presentation) && presentation.Vehicle.SameAs(latest.Vehicle),
            "la présentation doit s’arrêter au dernier état disponible");
    }

    /// <summary>Rejeu en pause : l'horloge de présentation s'arrête, la rotation des roues (intégrée sur son avance) aussi.</summary>
    public static void PausedClockStopsAdvancing()
    {
        double step = PhysicsSession.ReferenceStepSeconds;
        VehiclePresentationInterpolator interpolator = new();
        Require(interpolator.TrySample(1, Step(1, 2, 0f), 0.016, out _) && interpolator.AdvancedSeconds == 0d,
            "nouvel essai : aucune avance");
        Require(interpolator.TrySample(1, Step(1, 6, 10f), step, out _) && interpolator.AdvancedSeconds >= step - 1e-9,
            $"lecture : avance {interpolator.AdvancedSeconds} s, au moins {step} s attendus");
        Require(interpolator.TrySample(1, null, 0.016, out _) && interpolator.AdvancedSeconds <= 4 * step + 1e-9,
            $"rattrapage borné à la dernière publication : {interpolator.AdvancedSeconds} s");
        for (int frame = 0; frame < 3; frame++)
            Require(interpolator.TrySample(1, null, 0.016, out _) && interpolator.AdvancedSeconds == 0d,
                $"pause, image {frame} : l'horloge avance encore de {interpolator.AdvancedSeconds} s");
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
            presentation.AttemptChanged && presentation.Vehicle.SameAs(first.Vehicle) && presentation.Latest.SameAs(in first),
            "le nouvel essai doit repartir de sa première publication reçue");

        PublishedStep next = Step(2, 8, 10f);
        Require(interpolator.TrySample(2, next, PhysicsSession.ReferenceStepSeconds, out presentation) &&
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
        Require(interpolator.TrySample(1, Step(1, 6, 0f, emissions: Set(3)), PhysicsSession.ReferenceStepSeconds, out sample) &&
            sample.Vehicle.Presentation.TireEmissions == Set(3), "compteurs figés au milieu de l'intervalle");

        Require(interpolator.TrySample(2, Step(2, 4, 0f, emissions: Set(0)), 0, out sample) &&
            sample.AttemptChanged && sample.Vehicle.Presentation.TireEmissions == Set(0),
            "un nouvel essai doit repartir des compteurs du premier échantillon reçu, sans mélange avec l'ancien");

        VehiclePresentationInterpolator legacy = new();
        Require(legacy.TrySample(1, Step(1, 1, 0f), 0, out sample) && sample.Vehicle.Presentation.TireEmissions is null,
            "des émissions non publiées doivent rester explicitement absentes");
    }

    public static void EmissionParticleBudget()
    {
        const double mass = 0.002;
        EmissionParticleBudget budget = new();
        Require(budget.Take(5.0, mass) == 0, "la première lecture doit seulement fixer la référence");
        Require(budget.Take(5.0 + 2.5 * mass, mass) == 2, "2,5 particules de masse : 2 émises");
        Require(budget.Take(5.0 + 3.75 * mass, mass) == 1, "le reste de 0,5 doit se cumuler avec la masse suivante");

        // Même masse totale, cadences d'affichage différentes : même nombre de particules.
        EmissionParticleBudget fine = new(), coarse = new();
        fine.Take(0.0, mass);
        coarse.Take(0.0, mass);
        int fineTotal = 0;
        for (int i = 1; i <= 100; i++) fineTotal += fine.Take(i * 0.375 * mass, mass);
        int coarseTotal = coarse.Take(100 * 0.375 * mass, mass, int.MaxValue);
        Require(fineTotal == coarseTotal && fineTotal == 37, $"la masse émise ne doit pas dépendre de la cadence ({fineTotal} contre {coarseTotal})");

        EmissionParticleBudget capped = new();
        capped.Take(0.0, mass);
        Require(capped.Take(1000 * mass + 0.5 * mass, mass) == RacingGame.Host.EmissionParticleBudget.MaxPerFrame,
            "le nombre de particules par image doit être plafonné");
        Require(capped.Take(1000.5 * mass + 0.4 * mass, mass) == 0, "l'excédent au-delà du plafond ne doit pas être reporté");

        EmissionParticleBudget reset = new();
        reset.Take(10.0, mass);
        Require(reset.Take(1.0, mass) == 0 && reset.Take(1.0 + 3.5 * mass, mass) == 3,
            "un compteur qui décroît doit servir de nouvelle référence sans rien émettre");
        reset.Take(1.0 + 4.0 * mass, mass);
        reset.Reset();
        Require(reset.Take(50.0, mass) == 0 && reset.Take(50.0 + mass, mass) == 1,
            "après Reset, la première lecture ne doit rien émettre et le reste doit être oublié");
        Require(budget.Take(double.NaN, mass) == 0 && budget.Take(9.0, 0.0) == 0, "valeurs invalides sans émission");
    }

    private static PublishedStep Step(long attempt, long tick, float x, Vector4? tireDeflection = null, Vector4? flatSpotMm = null, TireEmissionSet? emissions = null)
    {
        double time = tick * PhysicsSession.ReferenceStepSeconds;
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
