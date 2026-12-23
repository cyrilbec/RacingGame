using System.Text.Json;
using RacingGame.Tests.Support;
using Xunit;

namespace RacingGame.Physics.Tests;

/// <summary>Identité des trois voitures GT3 : carrossage et pincement statiques de l'axe de roue, inertie moteur cohérente.
/// Convention de KinematicPose : carrossage = −asin(z/|axe|), pincement rentrant = atan2(x, y) pour la roue gauche.</summary>
public sealed class IdentiteVoituresTests
{
    private const float Deg = MathF.PI / 180f;

    private static readonly string[] Gt3 = ["2024_porsche_992_gt3_r", "mercedes_amg_gt3", "porsche_992_gt3_cup"];

    private static JsonElement Physics(string id)
    {
        using JsonDocument document = JsonDocument.Parse(File.ReadAllText(TestPaths.VehicleManifest(id)),
            new JsonDocumentOptions { AllowTrailingCommas = true, CommentHandling = JsonCommentHandling.Skip });
        return document.RootElement.GetProperty("physics").Clone();
    }

    private static (float CamberDeg, float ToeInDeg) StaticAlignment(string id, string axle)
    {
        JsonElement axis = Physics(id).GetProperty("suspension").GetProperty(axle).GetProperty("kinematics").GetProperty("wheelAxis");
        float x = axis[0].GetSingle(), y = axis[1].GetSingle(), z = axis[2].GetSingle();
        float length = MathF.Sqrt(x * x + y * y + z * z);
        return (-MathF.Asin(z / length) / Deg, MathF.Atan2(x, y) / Deg);
    }

    [Fact(DisplayName = "identité : carrossage statique négatif sur les deux essieux des trois GT3")]
    public void Identite_CarrossageStatiqueNegatif()
    {
        foreach (string id in Gt3)
            foreach (string axle in new[] { "front", "rear" })
            {
                (float camber, _) = StaticAlignment(id, axle);
                Assert.InRange(camber, -5f, -1.5f);
            }
    }

    [Fact(DisplayName = "identité : pincement arrière rentrant et avant nul ou sortant, légers, sur les trois GT3")]
    public void Identite_PincementLeger()
    {
        foreach (string id in Gt3)
        {
            (_, float rear) = StaticAlignment(id, "rear");
            (_, float front) = StaticAlignment(id, "front");
            Assert.InRange(rear, 0.05f, 0.2f);
            Assert.InRange(front, -0.12f, 0f);
        }
    }

    [Fact(DisplayName = "identité : inertie moteur des flat-6 Porsche cohérente (GT3 R et Cup à 25 % près) et AMG V8 entre 0,15 et 0,24")]
    public void Identite_InertieMoteurCoherente()
    {
        float Inertia(string id) => Physics(id).GetProperty("engine").GetProperty("dynamics").GetProperty("inertiaKgM2").GetSingle();
        float gt3R = Inertia("2024_porsche_992_gt3_r"), cup = Inertia("porsche_992_gt3_cup"), amg = Inertia("mercedes_amg_gt3");
        Assert.InRange(gt3R / cup, 0.8f, 1.25f);
        Assert.InRange(amg, 0.15f, 0.24f);
    }
}
