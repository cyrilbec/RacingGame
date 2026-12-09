using System.Numerics;
using RacingGame.Frontend;
using RacingGame.Host;
using RacingGame.Session;

namespace RacingGame.Physics.Headless;

// Replay télévisé sans moteur : postes sur la route, poses des plans, montage. Cas de référence de docs/plans/100-replay-tv.
internal static class ReplayTvScenarios
{
    private const float Dt = 1f / 60f;
    private const float Rest = 9.81f;

    // ---------- postes ----------

    public static void VerifyPosts()
    {
        ReplayPost[] straight = ReplayPostPlanner.Plan(Route(Straight(600)));
        Require(straight.Length == 2, $"postes : droite de 600 m, {straight.Length} postes, attendu 2");
        Require(MathF.Abs(straight[0].StationMeters - 200f) <= 2f && MathF.Abs(straight[1].StationMeters - 400f) <= 2f,
            $"postes : droite de 600 m, stations {straight[0].StationMeters} et {straight[1].StationMeters}, attendu 200 et 400 (± 2)");
        Require(straight[0].Kind == ReplayPostKind.Tele && straight[1].Kind == ReplayPostKind.Tele, "postes : droite de 600 m, postes Tele attendus");
        Require(Vector3.Distance(straight[0].EyeIso, new Vector3(200f, 14f, 4.5f)) <= 0.1f, $"postes : droite de 600 m, premier œil {straight[0].EyeIso}, attendu (200, 14, 4.5)");

        ReplayPost[] corner = ReplayPostPlanner.Plan(Route(Straight(200), Arc(MathF.PI / 2f, 30f), Straight(200)));
        Require(corner.Length == 1, $"postes : droite, arc à gauche, droite : {corner.Length} postes, attendu 1");
        Require(corner[0].Kind == ReplayPostKind.Ground, $"postes : poste de virage {corner[0].Kind}, attendu Ground");
        Require(MathF.Abs(corner[0].StationMeters - 224f) <= 4f, $"postes : poste de virage à la station {corner[0].StationMeters}, attendu 224 (± 4)");
        Require(Vector3.Distance(corner[0].EyeIso, new Vector3(226.2f, 3.8f, 0.5f)) <= 3f, $"postes : œil du poste de virage {corner[0].EyeIso}, attendu (226,2, 3,8, 0,5)");

        Require(ReplayPostPlanner.Plan(Route(Straight(200))).Length == 0, "postes : droite de 200 m, aucun poste attendu");

        ReplayPost[] lifted = ReplayPostPlanner.Plan(Route(Straight(600)), p => p.Y > 5f && p.Y < 9f ? 3f : 0f);
        Require(lifted.Length == 2, $"postes : sol relevé, {lifted.Length} postes, attendu 2");
        for (int i = 0; i < lifted.Length; i++)
            Require(MathF.Abs(lifted[i].EyeIso.Z - 7.5f) <= 0.01f, $"postes : sol relevé, œil {i} à Z = {lifted[i].EyeIso.Z}, attendu 7,5");

        Vector3 eye = new(0f, 14f, 4.5f);
        Require(!ReplayVisibility.TryLift(ref eye, Vector3.Zero, _ => 100f) && MathF.Abs(eye.Z - 12.5f) <= 0.01f,
            $"postes : TryLift sans issue, œil à Z = {eye.Z}, attendu 12,5 et faux");
    }

    // ---------- poses ----------

    public static void VerifyPoses()
    {
        CameraPose heli = ReplayShotPoses.Helicopter(Vector3.Zero, 0f);
        Near(heli.PositionIso, new Vector3(-18f, 0f, 22f), "hélicoptère : position");
        Near(Vector3.Transform(Vector3.UnitX, heli.RotationIso), new Vector3(0.7071f, 0f, -0.7071f), "hélicoptère : axe de visée");
        Require(MathF.Abs(heli.FovDegrees - 35f) <= 0.01f, $"poses : hélicoptère FOV {heli.FovDegrees}, attendu 35");

        ReplayPost tele = new(0f, new Vector3(0f, 10f, 0f), ReplayPostKind.Tele);
        ReplayPost ground = tele with { Kind = ReplayPostKind.Ground };
        CameraPose t = ReplayShotPoses.Post(in tele, Vector3.Zero, 1.3f);
        CameraPose g = ReplayShotPoses.Post(in ground, Vector3.Zero, 1.3f);
        Near(t.PositionIso, tele.EyeIso, "poste : œil");
        Require(MathF.Abs(t.FovDegrees - 46.86f) <= 0.01f, $"poses : poste Tele FOV {t.FovDegrees}, attendu 46,86");
        Require(MathF.Abs(g.FovDegrees - 29.15f) <= 0.01f, $"poses : poste Ground FOV {g.FovDegrees}, attendu 29,15");
        Near(Vector3.Transform(Vector3.UnitX, t.RotationIso), new Vector3(0f, -1f, 0f), "poste : axe de visée");

        CameraPose wheel = ReplayShotPoses.Wheel(Vector3.Zero, Quaternion.Identity);
        Near(wheel.PositionIso, new Vector3(-0.1f, 1.35f, 0.15f), "roue : position");
        Near(Vector3.Transform(Vector3.UnitX, wheel.RotationIso), new Vector3(0.922f, -0.346f, -0.173f), "roue : axe de visée");
        Require(MathF.Abs(wheel.FovDegrees - 62f) <= 0.01f, $"poses : roue FOV {wheel.FovDegrees}, attendu 62");
    }

    // ---------- montage ----------

    public static void VerifyEditing()
    {
        ReplayTrack track = Route(Straight(600));
        ReplayPost[] posts = ReplayPostPlanner.Plan(track);
        Require(posts.Length == 2, $"montage : {posts.Length} postes sur la droite de 600 m, attendu 2");

        // Voiture à 30 m/s depuis la station 0.
        List<(double At, ReplayCut Cut)> cuts = Drive(new ReplayEditor(track, posts), 20.0, t => (float)(30.0 * t), _ => Rest);
        ReplayShotKind[] kinds = [ReplayShotKind.Helicopter, ReplayShotKind.Tele, ReplayShotKind.Onboard, ReplayShotKind.Tele];
        double[] starts = [0.0, 4.0, 8.0, 11.0];
        Require(cuts.Count >= 4, $"montage : {cuts.Count} plans, attendu au moins 4");
        for (int i = 0; i < 4 && i < cuts.Count; i++)
        {
            Require(cuts[i].Cut.Shot == kinds[i], $"montage : plan {i} {cuts[i].Cut.Shot}, attendu {kinds[i]}");
            Require(Math.Abs(cuts[i].At - starts[i]) <= 0.05, $"montage : plan {i} à {cuts[i].At:F2} s, attendu {starts[i]} (± 0,05)");
        }
        Require(cuts.Count >= 4 && cuts[1].Cut.PostIndex == 0 && cuts[3].Cut.PostIndex == 1, "montage : postes 0 puis 1 attendus");

        // Voiture arrêtée : rotation, une coupe toutes les 9 s.
        List<(double At, ReplayCut Cut)> still = Drive(new ReplayEditor(track, posts), 40.0, _ => 0f, _ => Rest);
        ReplayShotKind[] rotation = [ReplayShotKind.Helicopter, ReplayShotKind.Onboard, ReplayShotKind.Chase, ReplayShotKind.Wheel, ReplayShotKind.Helicopter];
        Require(still.Count >= 5, $"montage : arrêtée, {still.Count} plans, attendu au moins 5");
        for (int i = 0; i < 5 && i < still.Count; i++)
        {
            Require(still[i].Cut.Shot == rotation[i], $"montage : arrêtée, plan {i} {still[i].Cut.Shot}, attendu {rotation[i]}");
            Require(Math.Abs(still[i].At - 9.0 * i) <= 0.05, $"montage : arrêtée, plan {i} à {still[i].At:F2} s, attendu {9 * i}");
        }

        // Saut : force nulle de 10,5 à 10,8 s pendant l'Onboard.
        List<(double At, ReplayCut Cut)> jump = Drive(new ReplayEditor(track, posts), 14.0, _ => 0f, s => s >= 10.5 && s <= 10.8 ? 0f : Rest);
        bool found = false;
        foreach ((double at, ReplayCut cut) in jump)
            if (at > 9.5 && cut.Shot == ReplayShotKind.Helicopter) { found = true; Require(Math.Abs(at - 10.65) <= 0.05, $"montage : saut, hélicoptère à {at:F2} s, attendu 10,65"); break; }
        Require(found, "montage : saut, aucun plan Helicopter après 9,5 s");

        // Déterminisme.
        List<(double At, ReplayCut Cut)> again = Drive(new ReplayEditor(track, posts), 20.0, t => (float)(30.0 * t), _ => Rest);
        bool same = again.Count == cuts.Count && cuts.Count > 0;
        for (int i = 0; same && i < cuts.Count; i++) same = cuts[i].At == again[i].At && cuts[i].Cut == again[i].Cut;
        Require(same, "montage : deux éditeurs, mêmes coupes attendues");

        // Allocation.
        ReplayEditor editor = new(track, posts);
        for (int i = 0; i < 600; i++) editor.Update(new ReplayCarSample(i * (double)Dt, i * Dt * 30f, Rest));
        long before = GC.GetAllocatedBytesForCurrentThread();
        for (int i = 600; i < 1600; i++) editor.Update(new ReplayCarSample(i * (double)Dt, MathF.Min(i * Dt * 30f, 590f), Rest));
        long allocated = GC.GetAllocatedBytesForCurrentThread() - before;
        Require(allocated == 0, $"montage : Update a alloué {allocated} octets (attendu 0)");
    }

    // ---------- hôte ----------

    public static void VerifyHost()
    {
        EngineCoordinates coordinates = new(EngineAxes.Godot);
        CameraDirector director = new() { Enabled = true };
        director.ConfigureRoad(s => new RoadFrameInfo(coordinates.Position(new Vector3(s, 0f, 0f)), coordinates.Direction(Vector3.UnitX)), 600f, 0f, coordinates);
        director.Reset();
        FrameView[] view = new FrameView[1];
        view[0].Replay.Active = 1;
        view[0].Camera.ViewIndex = 2;
        view[0].Body.Rotation = coordinates.Rotation(Quaternion.Identity);
        byte last = 255;
        List<(double At, byte Shot)> cuts = [];
        for (int i = 0; i < 20 * 60; i++)
        {
            double t = i * (double)Dt;
            view[0].Replay.SimulationSeconds = t;
            view[0].Body.Position = coordinates.Position(new Vector3((float)(30.0 * t), 0f, 0f));
            PublishedStep none = default;
            FrameContext context = new(in none, in none, 1f, Dt, coordinates, true, 1f, in view[0]);
            director.Publish(in context, ref view[0]);
            if (view[0].Camera.ReplayShot != last) { last = view[0].Camera.ReplayShot; cuts.Add((t, last)); }
        }
        byte[] shots = [5, 1, 3, 1];
        double[] starts = [0.0, 4.0, 8.0, 11.0];
        Require(cuts.Count >= 4, $"hôte : {cuts.Count} plans, attendu au moins 4");
        for (int i = 0; i < 4 && i < cuts.Count; i++)
            Require(cuts[i].Shot == shots[i] && Math.Abs(cuts[i].At - starts[i]) <= 0.05, $"hôte : plan {i} = {cuts[i].Shot} à {cuts[i].At:F2} s, attendu {shots[i]} à {starts[i]}");
    }

    private static List<(double At, ReplayCut Cut)> Drive(ReplayEditor editor, double seconds, Func<double, float> station, Func<double, float> force)
    {
        editor.Reset();
        List<(double, ReplayCut)> cuts = [];
        ReplayCut last = default;
        bool first = true;
        int steps = (int)Math.Round(seconds * 60.0);
        for (int i = 0; i < steps; i++)
        {
            double t = i * (double)Dt;
            ReplayCut cut = editor.Update(new ReplayCarSample(t, station(t), force(t)));
            if (first || cut != last) { cuts.Add((t, cut)); last = cut; first = false; }
        }
        return cuts;
    }

    // ---------- routes de test (échantillonnées tous les 2 m) ----------

    private delegate void Segment(List<Vector3> points, ref Vector3 position, ref float heading);

    private static Segment Straight(float meters) => (List<Vector3> points, ref Vector3 position, ref float heading) =>
    {
        int steps = (int)MathF.Round(meters / 2f);
        for (int i = 0; i < steps; i++)
        {
            position += new Vector3(MathF.Cos(heading), MathF.Sin(heading), 0f) * 2f;
            points.Add(position);
        }
    };

    // Angle positif : à gauche.
    private static Segment Arc(float angle, float radius) => (List<Vector3> points, ref Vector3 position, ref float heading) =>
    {
        int steps = Math.Max(1, (int)MathF.Round(MathF.Abs(angle) * radius / 2f));
        float turn = angle / steps;
        for (int i = 0; i < steps; i++)
        {
            heading += turn * 0.5f;
            position += new Vector3(MathF.Cos(heading), MathF.Sin(heading), 0f) * 2f;
            heading += turn * 0.5f;
            points.Add(position);
        }
    };

    private static ReplayTrack Route(params Segment[] segments)
    {
        List<Vector3> points = [Vector3.Zero];
        Vector3 position = Vector3.Zero;
        float heading = 0f;
        foreach (Segment segment in segments) segment(points, ref position, ref heading);
        return new ReplayTrack(points.ToArray(), 0f);
    }

    private static void Near(Vector3 actual, Vector3 expected, string what) =>
        Require(Vector3.Distance(actual, expected) <= 0.01f, $"poses : {what} {actual}, attendu {expected} (± 0,01)");

    private static void Require(bool condition, string message)
    {
        if (!condition) throw new InvalidOperationException(message);
    }
}
