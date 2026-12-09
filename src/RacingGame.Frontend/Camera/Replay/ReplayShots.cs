using System.Numerics;

namespace RacingGame.Frontend;

/// <summary>Valeurs identiques à <c>CameraView.ReplayShot</c>.</summary>
public enum ReplayShotKind { Tele = 1, Chase = 2, Onboard = 3, Ground = 4, Helicopter = 5, Wheel = 6 }

/// <summary>Poses des plans du montage.</summary>
public static class ReplayShotPoses
{
    private const float HelicopterBackMeters = 18f;
    private const float HelicopterHeightMeters = 22f;
    private const float HelicopterAheadMeters = 4f;
    private const float HelicopterFovDegrees = 35f;
    private const float WheelFovDegrees = 62f;
    private static readonly Vector3 WheelEyeLocal = new(-0.1f, 1.35f, 0.15f);
    private static readonly Vector3 WheelTargetLocal = new(1.5f, 0.75f, -0.15f);

    public static CameraPose Post(in ReplayPost post, Vector3 car, float carHeightMeters)
    {
        float fraction = post.Kind == ReplayPostKind.Tele ? 0.15f : 0.25f;
        float distance = MathF.Max(Vector3.Distance(post.EyeIso, car), 1e-3f);
        float fov = 2f * MathF.Atan(carHeightMeters / (2f * fraction * distance)) * (180f / MathF.PI);
        return new CameraPose(post.EyeIso, LookRotation(car - post.EyeIso), Math.Clamp(fov, 8f, 75f));
    }

    public static CameraPose Helicopter(Vector3 car, float yawRad)
    {
        Vector3 f = new(MathF.Cos(yawRad), MathF.Sin(yawRad), 0f);
        Vector3 eye = car - f * HelicopterBackMeters + new Vector3(0f, 0f, HelicopterHeightMeters);
        Vector3 target = car + f * HelicopterAheadMeters;
        return new CameraPose(eye, LookRotation(target - eye), HelicopterFovDegrees);
    }

    public static CameraPose Wheel(Vector3 car, Quaternion carRotation)
    {
        Vector3 eye = car + Vector3.Transform(WheelEyeLocal, carRotation);
        Quaternion look = LookRotation(WheelTargetLocal - WheelEyeLocal);
        return new CameraPose(eye, carRotation * look, WheelFovDegrees);
    }

    /// <summary>Copie de <c>CameraDirector.LookRotation</c> : X vers la cible, Z monde en haut.</summary>
    private static Quaternion LookRotation(Vector3 direction)
    {
        Vector3 x = Vector3.Normalize(direction);
        Vector3 y = Vector3.Cross(Vector3.UnitZ, x);
        y = y.LengthSquared() < 1e-12f ? Vector3.UnitY : Vector3.Normalize(y);
        Vector3 z = Vector3.Cross(x, y);
        Matrix4x4 basis = new(x.X, x.Y, x.Z, 0, y.X, y.Y, y.Z, 0, z.X, z.Y, z.Z, 0, 0, 0, 0, 1);
        return Quaternion.Normalize(Quaternion.CreateFromRotationMatrix(basis));
    }
}

/// <summary>Force verticale en m/s² : force spécifique de la caisse, 9,81 au repos.</summary>
public readonly record struct ReplayCarSample(double Seconds, float StationMeters, float VerticalForceMps2);

/// <summary><c>PostIndex</c> vaut -1 hors poste.</summary>
public readonly record struct ReplayCut(ReplayShotKind Shot, int PostIndex);

/// <summary>Montage automatique du rejeu. Sans allocation par <see cref="Update"/>.</summary>
public sealed class ReplayEditor
{
    private const double MinShotSeconds = 3.0;
    private const double MaxShotSeconds = 9.0;
    private const double JumpSeconds = 0.15;
    private const double JumpMinAgeSeconds = 1.0;
    private const double ResetGapSeconds = 1.0;
    private const float JumpForceMps2 = 3f;
    private const float ApproachMeters = 80f;
    private const float OvertakeMeters = 40f;
    private static readonly ReplayShotKind[] Rotation = [ReplayShotKind.Helicopter, ReplayShotKind.Onboard, ReplayShotKind.Chase, ReplayShotKind.Wheel];

    private readonly ReplayTrack _track;
    private readonly ReplayPost[] _posts;
    private bool _started;
    private double _last;
    private double _cutAt;
    private ReplayShotKind _shot;
    private int _postIndex;
    private int _lastPost;
    private int _rotation;
    private double _lowSince;
    private bool _jumpFired;
    private bool _jumpLatched;

    public ReplayEditor(ReplayTrack track, ReplayPost[] posts)
    {
        _track = track;
        _posts = posts;
        Reset();
    }

    public void Reset()
    {
        _started = false;
        _last = 0.0;
        _cutAt = 0.0;
        _shot = default;
        _postIndex = -1;
        _lastPost = -1;
        _rotation = 0;
        _lowSince = -1.0;
        _jumpFired = false;
        _jumpLatched = false;
    }

    public ReplayCut Update(in ReplayCarSample car)
    {
        double t = car.Seconds;
        bool fresh = !_started || t < _last || t - _last > ResetGapSeconds;
        if (fresh)
        {
            Reset();
            _started = true;
        }
        _last = t;
        TrackJump(car.VerticalForceMps2, t);

        if (fresh)
        {
            _cutAt = t;
            Choose(car);
        }
        else if (_jumpLatched && (_shot == ReplayShotKind.Onboard || _shot == ReplayShotKind.Wheel) && t - _cutAt >= JumpMinAgeSeconds)
        {
            _jumpLatched = false;
            _shot = ReplayShotKind.Helicopter;
            _postIndex = -1;
            _cutAt = t;
        }
        else if (ShouldCut(car, t - _cutAt))
        {
            Choose(car);
            _cutAt = t;
        }
        return new ReplayCut(_shot, _postIndex);
    }

    /// <summary>Saut : force verticale sous le seuil pendant au moins 0,15 s.</summary>
    private void TrackJump(float force, double t)
    {
        if (force >= JumpForceMps2)
        {
            _lowSince = -1.0;
            _jumpFired = false;
            return;
        }
        if (_lowSince < 0.0) _lowSince = t;
        if (!_jumpFired && t - _lowSince >= JumpSeconds)
        {
            _jumpFired = true;
            _jumpLatched = true;
        }
    }

    private bool ShouldCut(in ReplayCarSample car, double age)
    {
        if (age >= MaxShotSeconds) return true;
        if (age < MinShotSeconds) return false;
        if (_postIndex >= 0) return PostOvertaken(car.StationMeters) > OvertakeMeters;
        return ApproachIndex(car.StationMeters) >= 0;
    }

    /// <summary>Distance signée de la voiture après le poste courant (ramenée à ±tour/2 si bouclé).</summary>
    private float PostOvertaken(float station)
    {
        float d = _track.AheadMeters(_posts[_postIndex].StationMeters, station);
        float lap = _track.LapMeters;
        if (lap > 0f && d > lap / 2f) d -= lap;
        return d;
    }

    private int ApproachIndex(float station)
    {
        int best = -1;
        float bestAhead = float.MaxValue;
        for (int i = 0; i < _posts.Length; i++)
        {
            if (i == _lastPost) continue;
            float ahead = _track.AheadMeters(station, _posts[i].StationMeters);
            if (ahead >= 0f && ahead <= ApproachMeters && ahead < bestAhead)
            {
                bestAhead = ahead;
                best = i;
            }
        }
        return best;
    }

    private void Choose(in ReplayCarSample car)
    {
        _jumpLatched = false;
        int approach = ApproachIndex(car.StationMeters);
        if (approach >= 0)
        {
            _postIndex = approach;
            _lastPost = approach;
            _shot = _posts[approach].Kind == ReplayPostKind.Tele ? ReplayShotKind.Tele : ReplayShotKind.Ground;
            return;
        }

        ReplayShotKind next = Rotation[_rotation];
        if (next == _shot)
        {
            _rotation = (_rotation + 1) % Rotation.Length;
            next = Rotation[_rotation];
        }
        _rotation = (_rotation + 1) % Rotation.Length;
        _postIndex = -1;
        _shot = next;
    }
}
