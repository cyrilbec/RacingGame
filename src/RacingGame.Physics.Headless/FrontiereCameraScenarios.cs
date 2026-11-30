using System.Numerics;
using RacingGame.Controls;
using RacingGame.Frontend;
using RacingGame.Host;

namespace RacingGame.Physics.Headless;

/// <summary>
/// Équivalence de la caméra et du rejeu (plan 22, prompt 12) : pour chaque vue (poursuite, capot, intérieure, libre en orbite et en vol,
/// regard arrière), <see cref="CameraView"/> égale les valeurs que le client lisait sur <see cref="CameraRig"/> ; <see cref="ReplayView"/>
/// égale le <see cref="ReplayStatus"/> que lisait <c>ReplayController</c> ; sans rejeu, tout est à 0.
/// </summary>
internal static class FrontiereCameraScenarios
{
    private const float Dt = 1f / 60f;
    // Valeurs relevées sur CameraRig avant migration puis figées : poursuite à 72°, siège de 0,02 m en avant et 0,01 m en haut.
    private const float BaseFovReference = 72f;
    private const float SeatForwardReference = 0.02f, SeatUpReference = 0.01f;

    public static void Verify()
    {
        Require(CameraRig.BaseFov == BaseFovReference, "FOV de base modifié");
        EngineCoordinates coordinates = new(EngineAxes.Godot);
        CameraRig rig = new() { InteriorFovDegrees = 55f, Seat = new SeatAdjustment(SeatForwardReference, SeatUpReference, 1f) };
        CameraFrame frame = new(new Vector3(10f, 2f, 0.3f), Quaternion.Identity, new Vector3(25f, 0f, 0f),
            new Vector3(0.6f, 0f, 1f), new Vector3(0.1f, 0.35f, 1.1f), new Vector3(-2.2f, 0f, 1.1f));
        CameraView view = default;
        int checkedStates = 0;
        bool[] seen = new bool[3];

        void Check(string label)
        {
            CameraPose pose = rig.Update(in frame, default, Dt);
            FrameViewBuilder.FillCamera(rig, coordinates, ref view);
            Require(view.ViewIndex == rig.ViewIndex && view.ViewIndex == (int)rig.View, $"{label} : vue {view.ViewIndex} au lieu de {rig.ViewIndex}");
            Require(MathF.Abs(rig.FovDegrees - pose.FovDegrees) < 1e-4f, $"{label} : FOV de la pose {pose.FovDegrees} au lieu de {rig.FovDegrees}");
            Require(view.SeatForwardMeters == rig.Seat.ForwardMeters && view.SeatUpMeters == rig.Seat.UpMeters, $"{label} : siège");
            Require((view.FreeActive != 0) == rig.FreeActive, $"{label} : caméra libre active");
            Require((view.FreeFlying != 0) == rig.FreeFlying, $"{label} : caméra libre en vol");
            Require((view.LookingBack != 0) == rig.IsLookingBack, $"{label} : regard arrière");
            Require(view.FreeDistanceMeters == rig.FreeDistanceMeters && view.FreeElevationDegrees == rig.FreeElevationDegrees, $"{label} : orbite libre");
            Vector3 pivot = coordinates.Position(rig.FreePivotIso);
            Require(view.FreePivot == pivot, $"{label} : pivot {view.FreePivot} au lieu de {pivot}");
            // ShowsInterior de ChaseCamera : vue intérieure et pas de caméra libre.
            bool shows = view.FreeActive == 0 && view.ViewIndex == 2;
            Require(shows == (!rig.FreeActive && rig.View == CameraRig.CameraView.Interior), $"{label} : vue intérieure affichée");
            seen[view.ViewIndex] = true;
            checkedStates++;
        }

        for (int i = 0; i < 20; i++) Check("poursuite");
        for (int cycle = 0; cycle < 4; cycle++)
        {
            rig.ToggleView();
            for (int i = 0; i < 10; i++) Check($"cycle {cycle}");
        }
        rig.LookDirection = 3;
        for (int i = 0; i < 60; i++) Check("regard arrière");
        Require(rig.IsLookingBack, "le regard arrière doit s'établir");
        rig.LookDirection = 0;
        for (int i = 0; i < 60; i++) Check("regard normal");

        rig.ToggleFreeCamera();
        for (int i = 0; i < 10; i++) Check("caméra libre en orbite");
        Require(view.FreeActive != 0 && view.FreeFlying == 0, "orbite libre publiée");
        rig.FreeSetMode(true);
        for (int i = 0; i < 10; i++) Check("caméra libre en vol");
        Require(view.FreeFlying != 0, "vol libre publié");
        rig.FreeZoom(2f);
        rig.FreeAddAngles(0.3f, -0.2f);
        for (int i = 0; i < 10; i++) Check("caméra libre déplacée");
        rig.ToggleView();
        for (int i = 0; i < 10; i++) Check("retour de la caméra libre");
        Require(view.FreeActive == 0, "la sortie de la caméra libre doit être publiée");
        Require(seen[0] && seen[1] && seen[2], "les trois vues doivent apparaître");

        CameraRig bare = new();
        CameraFrame noSeat = frame with { InteriorPositionIso = null };
        for (int cycle = 0; cycle < 4; cycle++)
        {
            bare.Update(in noSeat, default, Dt);
            FrameViewBuilder.FillCamera(bare, coordinates, ref view);
            Require(view.ViewIndex == bare.ViewIndex && bare.ViewIndex != 2, "véhicule sans habitacle : jamais la vue intérieure");
            bare.ToggleView();
        }

        VerifyReplay();
        Console.WriteLine($"  caméra : {checkedStates} états comparés, FreeFlying et regard arrière couverts");
    }

    private static void VerifyReplay()
    {
        ReplayView replay = default;
        FrameViewBuilder.FillReplay(null, ref replay);
        Require(replay.Active == 0 && replay.TimeScale == 0d && replay.LatestTick == 0, "sans rejeu : tout à 0");
        for (int mask = 0; mask < 8; mask++)
        {
            bool paused = (mask & 1) != 0, ended = (mask & 2) != 0, awaiting = (mask & 4) != 0;
            ReplayStatus status = new(paused, ended, 0.25d * (1 + mask), 12.5d + mask, 90d, 5400, 750L + mask, 0.1f * mask, awaiting);
            FrameViewBuilder.FillReplay(status, ref replay);
            Require(replay.Active == 1 && (replay.UserPaused != 0) == status.UserPaused && (replay.Ended != 0) == status.Ended
                && (replay.AwaitingStart != 0) == status.AwaitingStart, $"rejeu {mask} : drapeaux");
            Require(replay.TimeScale == status.TimeScale && replay.SimulationSeconds == status.SimulationSeconds
                && replay.LatestTick == status.LatestTick && replay.StageProgress == status.StageProgress, $"rejeu {mask} : valeurs");
        }
        FrameViewBuilder.FillReplay(null, ref replay);
        Require(replay.Active == 0 && replay.LatestTick == 0, "fin de rejeu : remise à 0");
    }

    private static void Require(bool condition, string message)
    {
        if (!condition) throw new InvalidOperationException(message);
    }
}
