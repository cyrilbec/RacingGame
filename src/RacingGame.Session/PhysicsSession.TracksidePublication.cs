using System.Numerics;
using RacingGame.Physics.Track;

namespace RacingGame.Session;

public sealed partial class PhysicsSession
{
    private string[] _tracksideBindingIds = [];

    private void RefreshTracksideBindingIds()
    {
        if (Attempt != 0) throw new InvalidOperationException("Configure trackside objects before the first reset.");
        string[] ids = new string[_tireBarriers.Length + (_mobileWorld?.Ids.Length ?? 0)];
        for (int i = 0; i < _tireBarriers.Length; i++) ids[i] = _tireBarriers[i].Id;
        if (_mobileWorld is { } mobiles) mobiles.Ids.CopyTo(ids.AsSpan(_tireBarriers.Length));
        Array.Sort(ids, StringComparer.Ordinal);
        if (ids.Length > TracksideMotionArray.Capacity) throw new InvalidDataException("Trackside publication capacity exceeded.");
        for (int i = 1; i < ids.Length; i++)
            if (StringComparer.Ordinal.Equals(ids[i - 1], ids[i])) throw new InvalidDataException($"Duplicate trackside identity: {ids[i]}.");
        _tracksideBindingIds = ids;
    }

    private (TracksideMotionArray Objects, byte Count) CaptureTrackside()
    {
        TracksideMotionArray objects = default;
        int count = 0;
        string[] ids = _tracksideBindingIds;
        for (int i = 0; i < _tireBarriers.Length; i++)
        {
            TireBarrierDefinition barrier = _tireBarriers[i];
            Vector3 side = Vector3.Normalize(Vector3.Cross(barrier.Up, barrier.Normal));
            Matrix4x4 basis = new(barrier.Normal.X, barrier.Normal.Y, barrier.Normal.Z, 0,
                side.X, side.Y, side.Z, 0, barrier.Up.X, barrier.Up.Y, barrier.Up.Z, 0, 0, 0, 0, 1);
            objects[count++] = new TracksideMotion
            {
                BindingIndex = (uint)Array.BinarySearch(ids, barrier.Id, StringComparer.Ordinal),
                PositionMeters = barrier.FaceMeters,
                Orientation = Quaternion.Normalize(Quaternion.CreateFromRotationMatrix(basis)),
                CompressionMeters = _tireCompression[i],
                Family = 1,
                Flags = 1
            };
        }
        if (_mobileWorld is { } world)
            for (int i = 0; i < world.States.Length; i++)
            {
                MobileObjectState state = world.States[i];
                byte flags = (byte)((state.Active ? 1 : 0) | (state.Sleeping ? 2 : 0) | (state.Broken ? 4 : 0));
                objects[count++] = new TracksideMotion
                {
                    BindingIndex = (uint)Array.BinarySearch(ids, world.Ids[i], StringComparer.Ordinal),
                    PositionMeters = state.PositionMeters,
                    Orientation = state.Orientation,
                    Family = 2,
                    Flags = flags
                };
            }
        // The frame buffer is traversed by binding index, independent of the order in which
        // fixed barriers and mobile bodies are configured.
        for (int i = 1; i < count; i++)
        {
            TracksideMotion value = objects[i];
            int j = i;
            while (j > 0 && objects[j - 1].BindingIndex > value.BindingIndex)
            {
                objects[j] = objects[j - 1];
                j--;
            }
            objects[j] = value;
        }
        if (count > TracksideMotionArray.Capacity) throw new InvalidOperationException("Trackside publication exceeds its byte count.");
        return (objects, (byte)count);
    }

    private PublishedStep PublishTrackside(PublishedStep published)
    {
        (TracksideMotionArray objects, byte count) = CaptureTrackside();
        return published with { TracksideObjects = objects, TracksideObjectCount = count };
    }
}
