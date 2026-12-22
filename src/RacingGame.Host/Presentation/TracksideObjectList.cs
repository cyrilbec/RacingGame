using System.Numerics;
using RacingGame.Host.Contract;
using RacingGame.Physics.Track;
using RacingGame.Session;

namespace RacingGame.Host.Presentation;

/// <summary>Objets de bord de piste annoncés au client : barrières de pneus, objets mobiles et leurs pièces, triés par identifiant.</summary>
internal static class TracksideObjectList
{
    public static IReadOnlyList<TracksideObjectInfo> Build(StageSetup stage)
    {
        List<TracksideObjectInfo> objects = new(stage.TireBarriers.Length + stage.MobileObjects.Sum(x => 1 + x.Pieces.Length));
        foreach (TireBarrierDefinition barrier in stage.TireBarriers)
            objects.Add(new TracksideObjectInfo(barrier.Id, null, 1, Array.AsReadOnly(barrier.VisualBindings))
            { PositionMeters = barrier.FaceMeters, Forward = barrier.Normal, Up = barrier.Up,
              ClipCenterMeters = barrier.ClipCenterMeters, ClipHalfSizeMeters = barrier.ClipHalfSizeMeters,
              HalfSizeMeters = new(barrier.VisualDepthMeters * .5f, barrier.HalfWidthMeters, barrier.HalfHeightMeters) });
        foreach (MobileObjectDefinition mobile in stage.MobileObjects)
        {
            objects.Add(new TracksideObjectInfo(mobile.Id, null, 2, Array.AsReadOnly(mobile.VisualBindings))
            { PositionMeters = mobile.PositionMeters, Forward = mobile.Forward, Up = mobile.Up, HalfSizeMeters = mobile.HalfSizeMeters,
              VisualOriginOffsetMeters = mobile.VisualOriginOffsetMeters });
            foreach (MobilePieceDefinition piece in mobile.Pieces)
            {
                Vector3 side = Vector3.Normalize(Vector3.Cross(mobile.Up, mobile.Forward));
                Matrix4x4 basis = new(mobile.Forward.X, mobile.Forward.Y, mobile.Forward.Z, 0,
                    side.X, side.Y, side.Z, 0, mobile.Up.X, mobile.Up.Y, mobile.Up.Z, 0, 0, 0, 0, 1);
                Quaternion rotation = Quaternion.Normalize(Quaternion.CreateFromRotationMatrix(basis));
                objects.Add(new TracksideObjectInfo($"{mobile.Id}/{piece.Id}", mobile.Id, 2, [])
                { PositionMeters = mobile.PositionMeters + Vector3.Transform(piece.OffsetMeters, rotation), Forward = mobile.Forward,
                    Up = mobile.Up, HalfSizeMeters = piece.HalfSizeMeters, LocalOffsetMeters = piece.OffsetMeters });
            }
        }
        objects.Sort(static (a, b) => StringComparer.Ordinal.Compare(a.Id, b.Id));
        return objects.AsReadOnly();
    }
}
