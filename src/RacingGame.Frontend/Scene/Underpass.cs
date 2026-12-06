using System.Numerics;
using System.Text.Json;
using RacingGame.Frontend.Content;

namespace RacingGame.Frontend.Scene;

/// <summary>Passage couvert (Godot <c>WorldEnvironmentBuilder.Underpass</c>), positions et direction en repère ISO 8855, mètres.</summary>
public readonly record struct Underpass(float Station, Vector3 CenterMeters, Vector3 Forward, float LengthMeters, float WidthMeters,
    float CeilingMeters, float SkewMeters, float Ambient)
{
    /// <summary>Taille du tableau de volumes abrités du shader de pluie.</summary>
    public const int Max = 16;

    public static Underpass[] Read(IContentStore store, string stageId)
    {
        using JsonDocument? document = SceneJson.Open(store, stageId, SceneJson.LookFileName);
        if (document is null || !document.RootElement.TryGetProperty("underpasses", out JsonElement entries)) return [];
        List<Underpass> passes = [];
        try
        {
            static float Number(JsonElement e, string name, float fallback) => e.TryGetProperty(name, out JsonElement v) ? v.GetSingle() : fallback;
            foreach (JsonElement e in entries.EnumerateArray().Take(Max))
            {
                JsonElement center = e.GetProperty("center"), forward = e.GetProperty("forward");
                Vector3 godotForward = Vector3.Normalize(new Vector3(forward[0].GetSingle(), 0f, forward[1].GetSingle()));
                passes.Add(new Underpass(Number(e, "station", 0f),
                    SceneJson.ToIso(new Vector3(center[0].GetSingle(), center[1].GetSingle(), center[2].GetSingle())),
                    SceneJson.ToIso(godotForward), e.GetProperty("length").GetSingle(), e.GetProperty("width").GetSingle(),
                    e.GetProperty("ceiling").GetSingle(), Number(e, "skew", 0f), Number(e, "ambient", 0f)));
            }
        }
        catch (Exception ex) when (ex is InvalidOperationException or FormatException or KeyNotFoundException or IndexOutOfRangeException)
        {
            return [];
        }
        return passes.ToArray();
    }
}
