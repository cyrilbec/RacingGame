using RacingGame.Physics;
using System.Numerics;
using RacingGame.Host;

namespace RacingGame.Harness;

public static partial class WindScenarios
{
    /// <summary>
    /// Souffle des voitures (contrat-souffle.md) : choix des 8 voitures rapides les plus proches de la caméra lues dans FrameView,
    /// compte nul à l'arrêt, sans image ou sous 10 m/s, ordre par distance, direction unitaire, 0 allocation.
    /// </summary>
    public static void VerifyWake()
    {
        FrameView view = new() { Version = FrameView.CurrentVersion };
        view.Camera.Pose.Position = new Vector3(100f, 2f, 0f);
        Span<WakeCar> chosen = stackalloc WakeCar[WakeSelector.MaxCars];

        // Voiture 0 (joueur) et 11 adversaires à 20 m/s, à x = 100 + 5 i ; l'adversaire 5 est à l'arrêt, l'adversaire 6 à 9,9 m/s.
        view.OpponentCount = 11;
        SetCar(ref view, 0, new Vector3(100f, 0f, 3f), new Vector3(20f, 0f, 0f));
        for (int i = 1; i <= 11; i++)
            SetCar(ref view, i, new Vector3(100f + 5f * i, 0f, 3f), new Vector3(0f, 0f, 20f));
        SetCar(ref view, 6, new Vector3(130f, 0f, 3f), Vector3.Zero);
        SetCar(ref view, 7, new Vector3(135f, 0f, 3f), new Vector3(9.9f, 0f, 0f));

        int count = WakeSelector.Select(in view, chosen);
        Require(count == WakeSelector.MaxCars, $"souffle : {count} voitures retenues, attendu {WakeSelector.MaxCars}");
        // Retenues : joueur (0), puis 1 à 5, puis 8 et 9 (6 à l'arrêt, 7 lente) ; ordre croissant de distance.
        float[] expectedX = [100f, 105f, 110f, 115f, 120f, 125f, 140f, 145f];
        for (int i = 0; i < count; i++)
            Require(MathF.Abs(chosen[i].Position.X - expectedX[i]) < 1e-3f, $"souffle : rang {i} en x = {chosen[i].Position.X}, attendu {expectedX[i]}");
        Require(MathF.Abs(chosen[0].Speed - 20f) < 1e-4f && MathF.Abs(chosen[0].Direction.Length() - 1f) < 1e-5f
            && MathF.Abs(chosen[0].Direction.X - 1f) < 1e-5f, "souffle : vitesse ou direction du joueur");
        Require(MathF.Abs(chosen[1].Direction.Z - 1f) < 1e-5f, "souffle : direction d'un adversaire");

        // Moins de huit voitures rapides : seules celles-là.
        view.OpponentCount = 2;
        count = WakeSelector.Select(in view, chosen);
        Require(count == 3, $"souffle : {count} voitures avec 2 adversaires, attendu 3");

        // À l'arrêt : compte nul. Sans image (Version 0) : compte nul.
        for (int i = 0; i <= 2; i++) view.SprayCars[i].Velocity = Vector3.Zero;
        Require(WakeSelector.Select(in view, chosen) == 0, "souffle : compte non nul à l'arrêt");
        SetCar(ref view, 0, Vector3.Zero, new Vector3(30f, 0f, 0f));
        view.Version = 0;
        Require(WakeSelector.Select(in view, chosen) == 0, "souffle : compte non nul sans image");
        view.Version = FrameView.CurrentVersion;

        // Zéro allocation.
        long before = GC.GetAllocatedBytesForCurrentThread();
        for (int i = 0; i < 1000; i++) WakeSelector.Select(in view, chosen);
        long allocated = GC.GetAllocatedBytesForCurrentThread() - before;
        Require(allocated == 0, $"souffle : {allocated} octets alloués");
    }

    private static void SetCar(ref FrameView view, int index, Vector3 position, Vector3 velocity)
    {
        if (index == 0) view.Body.Position = position;
        else view.Opponents[index - 1].Body.Position = position;
        view.SprayCars[index].Velocity = velocity;
    }
}
