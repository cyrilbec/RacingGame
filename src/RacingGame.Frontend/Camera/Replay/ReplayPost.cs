using System.Numerics;

namespace RacingGame.Frontend;

public enum ReplayPostKind { Tele = 0, Ground = 1 }

public readonly record struct ReplayPost(float StationMeters, Vector3 EyeIso, ReplayPostKind Kind);

/// <summary>Placement des postes de télévision le long d'une route.</summary>
public static class ReplayPostPlanner
{
    private const float TurnThresholdRad = 25f * MathF.PI / 180f;
    private const float ApexSpacingMeters = 80f;
    private const float MaxStraightMeters = 250f;

    public static ReplayPost[] Plan(ReplayTrack track, Func<Vector3, float?>? groundHeightIso = null)
    {
        float length = track.LengthMeters;
        if (length <= 0f) return [];

        List<(float Station, float Sign)> apexes = FindApexes(track, length);
        List<ReplayPost> posts = [];
        int apexCount = 0;
        float previous = 0f;
        for (int i = 0; i <= apexes.Count; i++)
        {
            float next = i < apexes.Count ? apexes[i].Station : length;
            float gap = next - previous;
            if (gap > MaxStraightMeters)
            {
                int n = (int)MathF.Ceiling(gap / MaxStraightMeters) - 1;
                for (int k = 1; k <= n; k++)
                    posts.Add(MakePost(track, previous + gap * k / (n + 1), ReplayPostKind.Tele, 1f, groundHeightIso));
            }
            if (i < apexes.Count)
            {
                ReplayPostKind kind = apexCount % 2 == 0 ? ReplayPostKind.Ground : ReplayPostKind.Tele;
                float side = apexes[i].Sign > 0f ? -1f : 1f;
                posts.Add(MakePost(track, next, kind, side, groundHeightIso));
                apexCount++;
                previous = next;
            }
        }
        return posts.ToArray();
    }

    private static List<(float Station, float Sign)> FindApexes(ReplayTrack track, float length)
    {
        List<(float Station, float Sign)> apexes = [];
        int lastIndex = (int)MathF.Floor((length - 20f) / ReplayTrack.StepMeters);
        if (lastIndex < 10) return apexes;

        float[] turns = new float[lastIndex + 1];
        for (int k = 10; k <= lastIndex; k++) turns[k] = TurnAt(track, k * ReplayTrack.StepMeters);

        int index = 10;
        while (index <= lastIndex)
        {
            if (MathF.Abs(turns[index]) < TurnThresholdRad)
            {
                index++;
                continue;
            }

            float sign = MathF.Sign(turns[index]);
            int first = index;
            float max = 0f;
            while (index <= lastIndex && MathF.Abs(turns[index]) >= TurnThresholdRad && MathF.Sign(turns[index]) == sign)
            {
                max = MathF.Max(max, MathF.Abs(turns[index]));
                index++;
            }
            int last = index - 1;

            int low = -1, high = -1;
            for (int j = first; j <= last; j++)
            {
                if (MathF.Abs(turns[j]) < max - 0.001f) continue;
                if (low < 0) low = j;
                high = j;
            }
            float middle = (low + high) * ReplayTrack.StepMeters / 2f;
            float apex = MathF.Round(middle / ReplayTrack.StepMeters) * ReplayTrack.StepMeters;

            if (apexes.Count > 0 && apex - apexes[^1].Station < ApexSpacingMeters) continue;
            apexes.Add((apex, sign));
        }
        return apexes;
    }

    private static float TurnAt(ReplayTrack track, float station)
    {
        Vector3 a = track.ForwardAt(station - 20f);
        Vector3 b = track.ForwardAt(station + 20f);
        return MathF.Atan2(a.X * b.Y - a.Y * b.X, a.X * b.X + a.Y * b.Y);
    }

    private static ReplayPost MakePost(ReplayTrack track, float station, ReplayPostKind kind, float side, Func<Vector3, float?>? groundHeightIso)
    {
        Vector3 centre = track.CenterAt(station);
        Vector3 forward = track.ForwardAt(station);
        Vector3 left = new(-forward.Y, forward.X, 0f);
        Vector3 eye = kind == ReplayPostKind.Tele
            ? centre + left * side * 14f + new Vector3(0f, 0f, 4.5f)
            : centre + left * side * 7f + new Vector3(0f, 0f, 0.5f);

        if (groundHeightIso is not null)
        {
            float[] offsets = [-60f, 0f, 30f];
            foreach (float offset in offsets)
                ReplayVisibility.TryLift(ref eye, track.CenterAt(station + offset), groundHeightIso);
        }
        return new ReplayPost(station, eye, kind);
    }
}

/// <summary>Visibilité de la voiture depuis un poste.</summary>
public static class ReplayVisibility
{
    private const int MaxLifts = 8;

    public static bool TryLift(ref Vector3 eye, Vector3 car, Func<Vector3, float?> groundHeightIso)
    {
        for (int lift = 0; ; lift++)
        {
            if (IsVisible(eye, car, groundHeightIso)) return true;
            if (lift == MaxLifts) return false;
            eye.Z += 1f;
        }
    }

    private static bool IsVisible(Vector3 eye, Vector3 car, Func<Vector3, float?> groundHeightIso)
    {
        Vector3 target = car + new Vector3(0f, 0f, 0.8f);
        for (int k = 1; k <= 9; k++)
        {
            float t = k * 0.1f;
            Vector3 point = eye + (target - eye) * t;
            float? ground = groundHeightIso(point);
            if (ground is float height && point.Z < height + 0.3f) return false;
        }
        return true;
    }
}
