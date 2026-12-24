using System.Text.Json;
using RacingGame.Harness.PhysicsView;
using RacingGame.Tests.Support;
using Xunit;

namespace RacingGame.Physics.Tests;

/// <summary>Enregistrements de l'outil de visualisation (tools/physics_view) : complets, finis et fidèles à l'état du solveur.</summary>
public sealed class PhysicsViewTests
{
    public static TheoryData<string> Vehicles => ["2024_porsche_992_gt3_r", "indycar_2026_road", "mercedes_amg_gt3", "porsche_992_gt3_cup"];

    private static PhysicsViewClip Record(string vehicle, string maneuver) =>
        PhysicsViewRecorder.Record(vehicle, TestVehicles.Specs(vehicle), PhysicsViewManeuvers.Find(maneuver));

    [Theory(DisplayName = "visualisation : à l'arrêt, canaux finis et charges des pneus égales au poids")]
    [MemberData(nameof(Vehicles))]
    public void Arret_ChargesEgalesAuPoids(string vehicle)
    {
        PhysicsViewClip clip = Record(vehicle, "arret");
        foreach ((string name, PhysicsViewChannel channel) in clip.Channels)
        {
            Assert.Equal(clip.Frames * channel.Width, channel.Values.Count);
            Assert.True(channel.Values.TrueForAll(float.IsFinite), name);
        }
        float load = 0f;
        for (int wheel = 0; wheel < 4; wheel++) load += clip.Value("load", 100, wheel);
        float weight = clip.Value("mass", 100) * 9.80665f;
        Assert.InRange(load, weight * .98f, weight * 1.02f);
    }

    [Theory(DisplayName = "visualisation : ressort, amortisseur, barre et troisième ressort redonnent l'effort publié")]
    [MemberData(nameof(Vehicles))]
    public void Vibreur_PartsDeSuspension(string vehicle)
    {
        PhysicsViewClip clip = Record(vehicle, "vibreur");
        float damper = 0f;
        for (int frame = 0; frame < clip.Frames; frame++)
            for (int wheel = 0; wheel < 4; wheel++)
            {
                float sum = clip.Value("springForce", frame, wheel) + clip.Value("damperForce", frame, wheel)
                    + clip.Value("antiRollForce", frame, wheel) + clip.Value("heaveForce", frame, wheel);
                Assert.InRange(sum - clip.Value("suspensionForce", frame, wheel), -1f, 1f);
                damper = MathF.Max(damper, MathF.Abs(clip.Value("damperForce", frame, wheel)));
            }
        Assert.True(damper > 200f, $"Amortisseur au plus à {damper:F0} N sur le vibreur.");
        // Route lisse avant le vibreur : les roues ne bougent presque pas, l'amortisseur non plus. Un oubli dans les autres parts y tomberait.
        for (int wheel = 0; wheel < 4; wheel++) Assert.InRange(clip.Value("damperForce", 30, wheel), -150f, 150f);
    }

    [Fact(DisplayName = "visualisation : le vibreur ne touche que les roues gauches")]
    public void Vibreur_Profil()
    {
        Assert.Equal(0f, PhysicsViewTrack.Height(10f, -.8f));
        Assert.Equal(0f, PhysicsViewTrack.Height(-1f, .8f));
        Assert.Equal(0f, PhysicsViewTrack.Height(PhysicsViewTrack.KerbLength, .8f));
        Assert.InRange(PhysicsViewTrack.Height(10f, .8f), PhysicsViewTrack.KerbHeight, PhysicsViewTrack.KerbHeight + PhysicsViewTrack.ToothHeight);
    }

    [Fact(DisplayName = "visualisation : fichier d'une manœuvre lisible par la page, étapes en ordre")]
    public void Fichier_Lisible()
    {
        PhysicsViewClip clip = Record("mercedes_amg_gt3", "vibreur");
        using MemoryStream stream = new();
        clip.Write(stream);
        using JsonDocument document = JsonDocument.Parse(stream.ToArray());
        JsonElement root = document.RootElement;
        Assert.Equal(PhysicsViewClip.Version, root.GetProperty("version").GetInt32());
        Assert.Equal(clip.Frames, root.GetProperty("frames").GetInt32());
        Assert.True(root.TryGetProperty("kerb", out _));
        foreach (JsonProperty channel in root.GetProperty("channels").EnumerateObject())
            Assert.Equal(clip.Frames * channel.Value.GetProperty("n").GetInt32(), channel.Value.GetProperty("v").GetArrayLength());
        foreach (PhysicsViewManeuver maneuver in PhysicsViewManeuvers.All)
        {
            Assert.Equal(0f, maneuver.Steps[0].Seconds);
            Assert.True(maneuver.Steps.Zip(maneuver.Steps.Skip(1)).All(pair => pair.First.Seconds < pair.Second.Seconds), maneuver.Id);
            Assert.True(maneuver.Steps[^1].Seconds < maneuver.Seconds, maneuver.Id);
        }
    }
}
