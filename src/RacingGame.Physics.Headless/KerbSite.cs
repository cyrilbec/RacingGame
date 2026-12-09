using System.Numerics;
using RacingGame.Physics.Track;

namespace RacingGame.Physics.Headless;

/// <summary>
/// Premier vibreur franchissable en ligne droite du circuit : départ sur l'asphalte, cap qui coupe le vibreur en biais.
/// Remplace les coordonnées fixes de l'ancien vibreur rapide d'Imola ; recherche déterministe le long de la route.
/// </summary>
internal static class KerbSite
{
    public static (Vector3 Start, Vector3 Heading) Find(ImportedTrack terrain, RoadAlignment road)
    {
        for (float station = 150f; station < road.Length - 150f; station += 4f)
        {
            RoadFrame frame = road.At(station);
            if (MathF.Abs(road.At(station - 20f).Curvature) > .002f || MathF.Abs(road.At(station + 20f).Curvature) > .002f
                || MathF.Abs(frame.Curvature) > .002f)
                continue;
            foreach (float side in new[] { 1f, -1f })
            {
                Vector2 lateral = frame.Left * side;
                for (float offset = 3f; offset <= 9f; offset += .25f)
                {
                    Vector2 point = frame.XY + lateral * offset;
                    if (!terrain.TryQuery(new Vector3(point, 0), out TrackSurfaceSample edge) || edge.MaterialId != SurfaceMaterialId.Curb)
                        continue;
                    Vector2 direction = Vector2.Normalize(frame.Forward + lateral * .14f);
                    Vector2 origin = point - direction * 8f;
                    if (!terrain.TryQuery(new Vector3(origin, 0), out TrackSurfaceSample ground) || ground.MaterialId != SurfaceMaterialId.Asphalt)
                        break;
                    return (new Vector3(origin, 0f), new Vector3(direction, 0f));
                }
            }
        }
        throw new InvalidOperationException("Aucun vibreur franchissable en ligne droite sur la route.");
    }
}
