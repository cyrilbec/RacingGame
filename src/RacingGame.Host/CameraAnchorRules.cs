using System.Numerics;

namespace RacingGame.Host;

/// <summary>Positions capot et arrière de la caméra d'après la boîte de la caisse (règles de <c>VehicleView</c>, plan 68), ISO en mètres dans le repère de la voiture.</summary>
public static class CameraAnchorRules
{
    /// <summary>
    /// Plancher à 2,75 rayons de roue au-dessus de l'origine du modèle (à la hauteur du centre de masse, moins l'affaissement) ; capot : 0,10 m sous le toit,
    /// 0,12 empattement derrière l'essieu avant ; arrière : 0,15 m sous le toit, 0,05 m derrière le point le plus en arrière (au moins l'origine).
    /// </summary>
    public static (Vector3 Hood, Vector3 Rear) Compute(float frontAxleOffsetMeters, float wheelbaseMeters, float wheelRadiusMeters, float centerOfMassHeightMeters,
        float staticSagMeters, float centerOfMassLateralOffsetMeters, Vector3 minMeters, Vector3 maxMeters)
    {
        float floor = -(centerOfMassHeightMeters - staticSagMeters) + 2.75f * wheelRadiusMeters;
        float lateral = -centerOfMassLateralOffsetMeters;
        Vector3 hood = new(frontAxleOffsetMeters - 0.12f * wheelbaseMeters, lateral, MathF.Max(floor, maxMeters.Z - 0.10f));
        Vector3 rear = new(-(MathF.Max(0f, -minMeters.X) + 0.05f), lateral, MathF.Max(floor, maxMeters.Z) - 0.15f);
        return (hood, rear);
    }
}
