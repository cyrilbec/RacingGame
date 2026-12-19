using Godot;
using RacingGame.Host;
using NVector3 = System.Numerics.Vector3;

namespace RacingGame.Client.Godot.Track;

/// <summary>Scene fixture for the skid mark rendering check.</summary>
public partial class SkidMarkVerifier : Node3D
{
    private SkidMarkRenderer _renderer = null!;
    private IGameSession? _host;

    public override void _Ready()
    {
        _host = WetTrackVerifier.OpenHost("sebring");
        StageInfo stage = _host.Info.Stage;
        AddChild(StageVisualLoader.Load(stage.Id, _host.Info.StageScene!.VisualModel));
        AddChild(new DirectionalLight3D { RotationDegrees = new(-50, 30, 0) });
        RoadFrameInfo frame = stage.RoadFrameAt(stage.RoadLengthMeters * .25f);
        NVector3 center = new(frame.Center.X, frame.Center.Y, frame.Center.Z);
        NVector3 forward = new(frame.Forward.X, frame.Forward.Y, frame.Forward.Z);
        NVector3 side = new(-forward.Z, 0, forward.X);
        Vector3 godotCenter = new(center.X, center.Y, center.Z);
        Vector3 godotForward = new(forward.X, forward.Y, forward.Z);
        Camera3D camera = new() { Current = true, Far = 1500, Position = godotCenter - godotForward * 10 + Vector3.Up * 10 };
        AddChild(camera);
        camera.LookAt(godotCenter + godotForward * 4, Vector3.Up);
        _renderer = new SkidMarkRenderer();
        AddChild(_renderer);
        List<SkidPointView> points = [];
        for (int i = 0; i < 41; i++)
            for (int wheel = 0; wheel < 2; wheel++)
            {
                // A ribbon is a run of points with the same id; the wheel is the id modulo 4. Wheel 1 starts a new ribbon every 8 points.
                uint ribbon = (uint)(wheel == 1 ? 1 + 4 * (i / 8) : 0);
                points.Add(new SkidPointView
                {
                    Position = center + forward * (i * .25f) + side * (wheel * 1.5f), Normal = NVector3.UnitY,
                    Width = .3f, Intensity01 = .9f, RibbonId = ribbon
                });
            }
        _renderer.Drain(points.ToArray());
    }

    public override void _ExitTree() => _host?.Dispose();

    public int QuadCount() => _renderer.QuadCount;

    /// <summary>
    /// Mises à jour partielles des surfaces : le tracé de <see cref="_Ready"/> puis un très long ruban (tour complet des 64 chunks) donnent les mêmes
    /// tampons qu'un envoi complet, et un envoi qui prolonge un ruban n'alloue aucune mémoire gérée. Rend "" ou le premier écart.
    /// </summary>
    public string CheckIncrementalUpload()
    {
        string error = _renderer.VerifyAgainstFullUpload();
        if (error != "") return "premier tracé : " + error;
        NVector3 start = _host!.Info.Stage.RoadFrameAt(_host.Info.Stage.RoadLengthMeters * .25f).Center;
        SkidPointView Point(uint ribbon, int i) => new()
        {
            Position = new NVector3(start.X + 4 + i * .3f, start.Y, start.Z + ribbon), Normal = new NVector3(.1f, .98f, -.05f),
            Width = .3f, Intensity01 = .55f + (i % 7) * .05f, RibbonId = ribbon
        };
        // Un ruban qui grandit de deux points par image : chaque envoi ne touche qu'un bloc, parfois deux (queue d'un chunk précédent).
        SkidPointView[][] frames = new SkidPointView[200][];
        for (int f = 0; f < frames.Length; f++) frames[f] = [Point(8, f * 2), Point(8, f * 2 + 1), Point(9, f * 2), Point(9, f * 2 + 1)];
        for (int f = 0; f < 10; f++) _renderer.Drain(frames[f]);
        long before = GC.GetAllocatedBytesForCurrentThread();
        for (int f = 10; f < frames.Length; f++) _renderer.Drain(frames[f]);
        long allocated = GC.GetAllocatedBytesForCurrentThread() - before;
        if (allocated != 0) return $"envois partiels : {allocated} octets alloués sur {frames.Length - 10} envois (attendu 0)";
        error = _renderer.VerifyAgainstFullUpload();
        if (error != "") return "ruban prolongé : " + error;
        // Plus de quads que les 64 chunks n'en portent : les chunks sont réécrits, le plus ancien en premier.
        const int Points = SkidMarkRenderer.ChunkCount * SkidMarkRenderer.QuadsPerChunk + 700;
        SkidPointView[] wrap = new SkidPointView[Points];
        for (int i = 0; i < Points; i++) wrap[i] = Point(10, i);
        _renderer.Drain(wrap);
        error = _renderer.VerifyAgainstFullUpload();
        return error == "" ? "" : "tour des chunks : " + error;
    }
}
