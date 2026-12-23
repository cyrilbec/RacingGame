using System.Numerics;
using RacingGame.Physics.Track;

namespace RacingGame.Session;

public sealed partial class PhysicsSession
{
    private string[] _tracksideBindingIds = [];
    // Un seul tampon de travail, dimensionné au nombre réel de corps à la configuration (aucune borne fixe, aucune allocation par pas).
    // L'indice de liaison de chaque corps est fixé une fois : la pose s'écrit directement à son rang, sans tri ni recherche par pas.
    private TracksideMotion[] _tracksideWork = [];
    private int[] _barrierBindings = [];
    private int[] _mobileBindings = [];

    private void RefreshTracksideBindingIds()
    {
        if (Attempt != 0) throw new InvalidOperationException("Configure trackside objects before the first reset.");
        string[] ids = new string[_tireBarriers.Length + (_mobileWorld?.Ids.Length ?? 0)];
        for (int i = 0; i < _tireBarriers.Length; i++) ids[i] = _tireBarriers[i].Id;
        if (_mobileWorld is { } mobiles) mobiles.Ids.CopyTo(ids.AsSpan(_tireBarriers.Length));
        Array.Sort(ids, StringComparer.Ordinal);
        for (int i = 1; i < ids.Length; i++)
            if (StringComparer.Ordinal.Equals(ids[i - 1], ids[i])) throw new InvalidDataException($"Duplicate trackside identity: {ids[i]}.");
        _tracksideBindingIds = ids;
        _barrierBindings = new int[_tireBarriers.Length];
        for (int i = 0; i < _barrierBindings.Length; i++) _barrierBindings[i] = Array.BinarySearch(ids, _tireBarriers[i].Id, StringComparer.Ordinal);
        _mobileBindings = new int[_mobileWorld?.Ids.Length ?? 0];
        for (int i = 0; i < _mobileBindings.Length; i++) _mobileBindings[i] = Array.BinarySearch(ids, _mobileWorld!.Ids[i], StringComparer.Ordinal);
        _tracksideWork = new TracksideMotion[ids.Length];
    }

    private void CaptureTrackside()
    {
        TracksideMotion[] objects = _tracksideWork;
        for (int i = 0; i < _tireBarriers.Length; i++)
        {
            TireBarrierDefinition barrier = _tireBarriers[i];
            Vector3 side = Vector3.Normalize(Vector3.Cross(barrier.Up, barrier.Normal));
            Matrix4x4 basis = new(barrier.Normal.X, barrier.Normal.Y, barrier.Normal.Z, 0,
                side.X, side.Y, side.Z, 0, barrier.Up.X, barrier.Up.Y, barrier.Up.Z, 0, 0, 0, 0, 1);
            int binding = _barrierBindings[i];
            objects[binding] = new TracksideMotion
            {
                BindingIndex = (uint)binding,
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
                int binding = _mobileBindings[i];
                objects[binding] = new TracksideMotion
                {
                    BindingIndex = (uint)binding,
                    PositionMeters = state.PositionMeters,
                    Orientation = state.Orientation,
                    Family = 2,
                    Flags = flags
                };
            }
    }

    /// <summary>Captures the trackside states of this step and returns the shared work buffer (published with the step).</summary>
    private TracksideMotion[] CaptureTracksideBuffer()
    {
        CaptureTrackside();
        return _tracksideWork;
    }

    private PublishedStep PublishTrackside(PublishedStep published)
    {
        CaptureTrackside();
        return published with { TracksideBuffer = _tracksideWork, TracksideObjectCount = _tracksideWork.Length };
    }
}
