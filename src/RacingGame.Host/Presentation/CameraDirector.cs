using RacingGame.Host.Features;
using System.Numerics;
using RacingGame.Frontend;

namespace RacingGame.Host;

/// <summary>
/// Plan 68 : caméras de rejeu (transcrites de RacingReplayCameras.cpp, Unreal) et positions capot et arrière (règles de <c>VehicleView</c>).
/// Tout le calcul est en repère ISO 8855 (m), converti en repère moteur à l'écriture de <c>view.Camera</c>.
/// </summary>
internal sealed class CameraDirector : IHostFeature, IResettableFeature
{
    public string Name => "camera";

    // RacingReplayCameras.h 24-30.
    private const float ChaseBackMeters = 6f, ChaseUpMeters = 1.8f, ChaseLookAheadMeters = 2f, ChaseFovVerticalDegrees = 60f;
    private const double ChaseSmoothSeconds = 0.3;
    private const float TvSpacingMeters = 250f, TvCurvatureProbeMeters = 10f, TvSideMeters = 18f, TvUpMeters = 5f, TvCarImageFraction = 0.15f;
    private const float TvStraightSine = 1e-3f;
    private const double TvAlternateSeconds = 8.0, ChaseAlternateSeconds = 6.0, OnboardAlternateSeconds = 6.0;
    private const float SampleStepMeters = 2f, LoopClosureMeters = 20f, DefaultCarHeightMeters = 1.3f;
    private const int InteriorViewIndex = 2, ViewWaitFrames = 15, ViewMaxTries = 4;

    private enum Shot { Tv, Chase, Onboard }

    private Vector3[] _samples = [];
    private Vector3[] _posts = [];
    private float _lapMeters;
    private ReplayTrack? _track;
    private ReplayEditor? _editor;
    private ReplayPost[] _replayPosts = [];
    private float _carHeightMeters = DefaultCarHeightMeters;

    private double _chaseYaw, _chaseYawRate, _lastSeconds;
    private bool _chaseValid;
    private int _viewWait, _viewTries;

    /// <summary>Option <c>HostOptions.ReplayCameras</c> : caméras de rejeu actives.</summary>
    internal bool Enabled { get; set; }

    /// <summary>Vrai pendant le mode photo : aucun plan de rejeu n'est publié (<c>ReplayShot</c> reste 0).</summary>
    internal bool Suspended { get; set; }

    /// <summary>Lue à chaque image pour <see cref="Suspended"/> (mode photo) ; absente, <see cref="Suspended"/> reste tel que posé.</summary>
    internal Func<bool>? SuspendedWhen { get; init; }

    /// <summary>Passe à la vue suivante de la caméra de l'hôte (l'embarquée garde la vue intérieure) ; absent : rien.</summary>
    internal Action? CycleView { get; set; }

    /// <summary>Hauteur de la caisse (m), pour le champ des plans de télévision ; 0 ou négatif : valeur par défaut.</summary>
    internal void SetCarHeight(float meters) => _carHeightMeters = meters > 0f ? meters : DefaultCarHeightMeters;

    /// <summary>
    /// Route de la spéciale : échantillons tous les 2 m et un poste de télévision tous les 250 m, en ISO. <paramref name="roadFrameAt"/>
    /// rend centre et direction en repère moteur. Sans l'option, rien n'est construit.
    /// </summary>
    internal void ConfigureRoad(Func<float, RoadFrameInfo> roadFrameAt, float lengthMeters, float startStation, EngineCoordinates coordinates,
        Func<Vector3, float?>? groundHeightIso = null)
    {
        _samples = [];
        _posts = [];
        _lapMeters = 0f;
        _track = null;
        _editor = null;
        _replayPosts = [];
        if (!Enabled || lengthMeters <= 0f) return;
        (Vector3 Center, Vector3 Forward) At(float station)
        {
            RoadFrameInfo frame = roadFrameAt(Math.Clamp(station, 0f, lengthMeters));
            Vector3 forward = coordinates.ToIsoPosition(frame.Forward);
            return (coordinates.ToIsoPosition(frame.Center), new Vector3(forward.X, forward.Y, 0f));
        }
        List<Vector3> samples = [];
        for (int i = 0; i * SampleStepMeters <= lengthMeters; i++) samples.Add(At(i * SampleStepMeters).Center);
        List<Vector3> posts = [];
        for (int i = 0; i * TvSpacingMeters < lengthMeters; i++)
        {
            float station = i * TvSpacingMeters;
            (Vector3 center, Vector3 forward) = At(station);
            posts.Add(TvPostLocation(center, forward, At(station - TvCurvatureProbeMeters).Forward, At(station + TvCurvatureProbeMeters).Forward));
        }
        Vector3 start = At(startStation).Center, end = At(lengthMeters).Center;
        _lapMeters = Vector2.Distance(new Vector2(start.X, start.Y), new Vector2(end.X, end.Y)) < LoopClosureMeters ? lengthMeters - startStation : 0f;
        _samples = [.. samples];
        _posts = [.. posts];
        // Montage : dès qu'il y a au moins un poste ; sinon le code ci-dessus (postes tous les 250 m) reste seul en jeu.
        ReplayTrack track = new(_samples, _lapMeters);
        ReplayPost[] replayPosts = ReplayPostPlanner.Plan(track, groundHeightIso);
        if (replayPosts.Length == 0) return;
        _track = track;
        _replayPosts = replayPosts;
        _editor = new ReplayEditor(track, replayPosts);
    }

    public void Reset()
    {
        _editor?.Reset();
        _chaseYaw = 0;
        _chaseYawRate = 0;
        _lastSeconds = 0;
        _chaseValid = false;
        _viewWait = 0;
        _viewTries = 0;
    }

    public void Publish(in FrameContext context, ref FrameView view)
    {
        view.Camera.ReplayShot = 0;
        if (SuspendedWhen is { } suspendedWhen) Suspended = suspendedWhen();
        if (!Enabled || Suspended || view.Replay.Active == 0) return;
        KeepInteriorView(in view.Camera);

        EngineCoordinates coordinates = context.Coordinates;
        Vector3 car = coordinates.ToIsoPosition(view.Body.Position);
        Quaternion rotation = coordinates.ToIsoRotation(view.Body.Rotation);
        Vector3 axis = Vector3.Transform(Vector3.UnitX, rotation);
        double targetYaw = axis.X * axis.X + axis.Y * axis.Y < 1e-12f ? _chaseYaw : Math.Atan2(axis.Y, axis.X);

        // Temps du rejeu et non du moteur : même pose pour la même image, quel que soit le temps de rendu.
        double seconds = view.Replay.SimulationSeconds;
        StepChase(targetYaw, seconds - _lastSeconds);
        _lastSeconds = seconds;

        if (_editor is not null && _track is not null)
        {
            PublishEdited(ref view, coordinates, car, rotation, seconds);
            return;
        }

        switch (ShotAt(seconds))
        {
            case Shot.Chase:
            {
                Vector3 forward = new((float)Math.Cos(_chaseYaw), (float)Math.Sin(_chaseYaw), 0f);
                Vector3 eye = car - forward * ChaseBackMeters + new Vector3(0f, 0f, ChaseUpMeters);
                Write(ref view.Camera, coordinates, eye, car + forward * ChaseLookAheadMeters - eye, ChaseFovVerticalDegrees, 2);
                break;
            }
            case Shot.Tv:
            {
                int post = ActiveTvPost(NearestStation(car), _posts.Length, _lapMeters);
                if (post < 0) break;
                Vector3 toCar = car - _posts[post];
                Write(ref view.Camera, coordinates, _posts[post], toCar, TvFovVerticalDegrees(toCar.Length(), _carHeightMeters), 1);
                break;
            }
            default:
                view.Camera.ReplayShot = 3;
                break;
        }
    }

    /// <summary>Plans du montage (<see cref="ReplayEditor"/>) : poursuite et embarquée gardent leur code, les autres viennent de <see cref="ReplayShotPoses"/>.</summary>
    private void PublishEdited(ref FrameView view, EngineCoordinates coordinates, Vector3 car, Quaternion rotation, double seconds)
    {
        float force = view.Dynamics.Motion.IsValid == 0 ? 9.81f : view.Dynamics.Motion.SpecificForce.Z;
        ReplayCut cut = _editor!.Update(new ReplayCarSample(seconds, _track!.NearestStation(car), force));
        switch (cut.Shot)
        {
            case ReplayShotKind.Chase:
            {
                Vector3 forward = new((float)Math.Cos(_chaseYaw), (float)Math.Sin(_chaseYaw), 0f);
                Vector3 eye = car - forward * ChaseBackMeters + new Vector3(0f, 0f, ChaseUpMeters);
                Write(ref view.Camera, coordinates, eye, car + forward * ChaseLookAheadMeters - eye, ChaseFovVerticalDegrees, 2);
                break;
            }
            case ReplayShotKind.Onboard:
                view.Camera.ReplayShot = 3;
                break;
            case ReplayShotKind.Tele or ReplayShotKind.Ground when (uint)cut.PostIndex < (uint)_replayPosts.Length:
                WritePose(ref view.Camera, coordinates, ReplayShotPoses.Post(in _replayPosts[cut.PostIndex], car, _carHeightMeters), (byte)cut.Shot);
                break;
            case ReplayShotKind.Helicopter:
                WritePose(ref view.Camera, coordinates, ReplayShotPoses.Helicopter(car, (float)_chaseYaw), (byte)cut.Shot);
                break;
            case ReplayShotKind.Wheel:
                WritePose(ref view.Camera, coordinates, ReplayShotPoses.Wheel(car, rotation), (byte)cut.Shot);
                break;
        }
    }

    private static void WritePose(ref CameraView camera, EngineCoordinates coordinates, CameraPose pose, byte shot)
    {
        camera.Pose.Position = coordinates.Position(pose.PositionIso);
        camera.Pose.Rotation = coordinates.Rotation(pose.RotationIso);
        camera.FovDegrees = pose.FovDegrees;
        camera.ReplayShot = shot;
    }

    private static Shot ShotAt(double seconds)
    {
        double t = Math.Max(0.0, seconds) % (TvAlternateSeconds + ChaseAlternateSeconds + OnboardAlternateSeconds);
        if (t < TvAlternateSeconds) return Shot.Tv;
        return t < TvAlternateSeconds + ChaseAlternateSeconds ? Shot.Chase : Shot.Onboard;
    }

    /// <summary>Cap lissé de la poursuite : ressort à amortissement critique (solution exacte), pulsation 2 / 0,3 s ; état invalide ou saut de temps : cap posé.</summary>
    private void StepChase(double targetYaw, double dt)
    {
        if (!_chaseValid || dt < 0.0 || dt > 1.0)
        {
            _chaseYaw = targetYaw;
            _chaseYawRate = 0;
            _chaseValid = true;
            return;
        }
        double omega = 2.0 / ChaseSmoothSeconds;
        double error = Unwind(_chaseYaw - targetYaw);
        double drive = _chaseYawRate + omega * error;
        double decay = Math.Exp(-omega * dt);
        _chaseYaw = Unwind(targetYaw + (error + drive * dt) * decay);
        _chaseYawRate = (_chaseYawRate - omega * drive * dt) * decay;
    }

    private static double Unwind(double radians)
    {
        radians %= Math.Tau;
        if (radians > Math.PI) radians -= Math.Tau;
        else if (radians < -Math.PI) radians += Math.Tau;
        return radians;
    }

    private void KeepInteriorView(in CameraView camera)
    {
        if (camera.ViewIndex == InteriorViewIndex && camera.FreeActive == 0) { _viewWait = 0; _viewTries = 0; return; }
        if (_viewTries > ViewMaxTries || ++_viewWait < ViewWaitFrames) return;
        _viewWait = 0;
        if (++_viewTries > ViewMaxTries) return;
        CycleView?.Invoke();
    }

    private static void Write(ref CameraView camera, EngineCoordinates coordinates, Vector3 eye, Vector3 direction, float fovDegrees, byte shot)
    {
        camera.Pose.Position = coordinates.Position(eye);
        camera.Pose.Rotation = coordinates.Rotation(LookRotation(direction));
        camera.FovDegrees = fovDegrees;
        camera.ReplayShot = shot;
    }

    /// <summary>Orientation ISO (X vers l'avant, Z vers le haut, sans roulis) qui regarde dans <paramref name="direction"/>.</summary>
    private static Quaternion LookRotation(Vector3 direction)
    {
        Vector3 x = Vector3.Normalize(direction);
        Vector3 y = Vector3.Cross(Vector3.UnitZ, x);
        y = y.LengthSquared() < 1e-12f ? Vector3.UnitY : Vector3.Normalize(y);
        Vector3 z = Vector3.Cross(x, y);
        Matrix4x4 basis = new(x.X, x.Y, x.Z, 0, y.X, y.Y, y.Z, 0, z.X, z.Y, z.Z, 0, 0, 0, 0, 1);
        return Quaternion.Normalize(Quaternion.CreateFromRotationMatrix(basis));
    }

    /// <summary>Poste de télévision : à l'extérieur du virage (à gauche en ligne droite), 18 m du centre, 5 m de haut.</summary>
    private static Vector3 TvPostLocation(Vector3 center, Vector3 forward, Vector3 before, Vector3 after)
    {
        // Repère ISO (Y vers la gauche) : produit vectoriel positif = virage à gauche, extérieur à droite.
        float turn = before.X * after.Y - before.Y * after.X;
        Vector3 left = Vector3.Normalize(new Vector3(-forward.Y, forward.X, 0f));
        float side = turn > TvStraightSine ? -1f : 1f;
        return center + left * (side * TvSideMeters) + new Vector3(0f, 0f, TvUpMeters);
    }

    /// <summary>Premier poste devant la voiture (modulo le tour sur un circuit bouclé) ; -1 sans poste.</summary>
    private static int ActiveTvPost(float carStationMeters, int postCount, float lapMeters)
    {
        if (postCount <= 0) return -1;
        int best = postCount - 1;
        float bestAhead = float.MaxValue;
        for (int i = 0; i < postCount; i++)
        {
            float ahead = i * TvSpacingMeters - carStationMeters;
            if (lapMeters > 0f) { ahead %= lapMeters; if (ahead < 0f) ahead += lapMeters; }
            if (ahead >= 0f && ahead < bestAhead) { bestAhead = ahead; best = i; }
        }
        return best;
    }

    private static float TvFovVerticalDegrees(float distanceMeters, float carHeightMeters)
    {
        double fov = 2.0 * Math.Atan(carHeightMeters / (2.0 * TvCarImageFraction * Math.Max(0.01, distanceMeters)));
        return (float)Math.Clamp(fov * 180.0 / Math.PI, 1.0, 90.0);
    }

    private float NearestStation(Vector3 position)
    {
        int best = 0;
        float bestSquared = float.MaxValue;
        for (int i = 0; i < _samples.Length; i++)
        {
            float squared = Vector3.DistanceSquared(_samples[i], position);
            if (squared < bestSquared) { bestSquared = squared; best = i; }
        }
        return best * SampleStepMeters;
    }
}
