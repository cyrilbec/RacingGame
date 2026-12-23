using System.Numerics;
using RacingGame.Physics.Contracts;
using RacingGame.Physics.Track;

namespace RacingGame.Session.Hosting;

/// <summary>Poses de grille des adversaires.</summary>
public static class GridSpawns
{
    public const float RowSpacingMeters = 8f;
    public const float ColumnOffsetMeters = 2f;

    /// <summary>
    /// <paramref name="count"/> poses derrière le joueur le long du parcours : rangées de 2 voitures espacées de 8 m,
    /// colonnes à ±2 m de l'axe (gauche puis droite). Sur un circuit, une rangée avant le point 0 est reculée d'un tour (et non de la longueur de la route, qui déborde de la ligne : la grille passerait devant le joueur).
    /// </summary>
    public static VehicleSpawn[] Behind(StageSetup stage, VehicleSpawn player, int count)
    {
        ArgumentOutOfRangeException.ThrowIfNegative(count);
        RoadAlignment road = stage.Course.Road;
        float length = road.Length, lap = stage.Course.TryGetLapLength(out double lapLength) ? (float)lapLength : length;
        RoadProjection projection = road.Project(new Vector2(player.PositionMeters.X, player.PositionMeters.Y));
        RoadFrame reference = road.At(projection.Station);
        float heightAboveRoad = player.PositionMeters.Z - reference.Center.Z;
        float referenceYaw = MathF.Atan2(reference.Forward.Y, reference.Forward.X);
        VehicleSpawn[] spawns = new VehicleSpawn[count];
        for (int i = 0; i < count; i++)
        {
            float station = projection.Station - RowSpacingMeters * (i / 2 + 1);
            if (station < 0) station += lap;
            station = Math.Clamp(station, 0f, length);
            RoadFrame frame = road.At(station);
            float lateral = (i % 2 == 0 ? 1f : -1f) * ColumnOffsetMeters;
            Vector3 point = frame.AtOffset(lateral);
            point.Z += heightAboveRoad;
            float yaw = MathF.Atan2(frame.Forward.Y, frame.Forward.X);
            Quaternion orientation = Quaternion.Normalize(Quaternion.CreateFromAxisAngle(Vector3.UnitZ, yaw - referenceYaw) * player.Orientation);
            spawns[i] = new VehicleSpawn(point, orientation, player.InitialGear);
        }
        return spawns;
    }
}
