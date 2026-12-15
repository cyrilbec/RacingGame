using RacingGame.Physics.Contracts;
using RacingGame.Physics.Components.Tires;
using RacingGame.Physics.Surfaces;
using RacingGame.Physics.Track;
using System.Numerics;

namespace RacingGame.Physics.Headless;

internal static class OffTrackGripScenarios
{
    private const float Dt = 1f / 400f;

    private static void Require(bool condition, string message) { if (!condition) throw new Exception(message); }
    public static void Contamination()
    {
        var model = new TireContaminationModel();
        TireContaminationSpec spec = SurfaceCatalog.Default.Contamination;
        model.Step(0, 1f, 0f, 0f, 0f, 0f, 10f, 0f, 0f, spec);
        float before = model.Amount(0), shed = 0f;
        for (int i = 0; i < 500; i++)
        {
            model.Step(0, 0f, 0f, 0f, 0f, 1f, 1f, 0f, 0f, spec);
            shed += model.TakeShed(0, out SurfaceType origin);
            if (origin != SurfaceType.Grass) throw new Exception("Origine de contamination incorrecte.");
        }
        float after = model.Amount(0);
        if (MathF.Abs(shed - (before - after)) > .01f * before || after >= .05f * before)
            throw new Exception("Nettoyage ou bilan de contamination incorrect.");
        if (model.Amount(1) != 0f || model.TakeShed(0, out _) != 0f)
            throw new Exception("Contamination inattendue ou dépôt non remis à zéro.");
        if (!new OffTrackGripFactors().IsValid || new OffTrackGripFactors(Grass: .49f).IsValid)
            throw new Exception("Bornes des facteurs de pneu incorrectes.");
    }
}
