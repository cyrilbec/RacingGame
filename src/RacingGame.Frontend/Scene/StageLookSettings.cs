using RacingGame.Frontend.Content;

namespace RacingGame.Frontend.Scene;

/// <summary>Clé <c>look</c> de <c>materials_look.json</c> (Godot <c>Assembly/StageLook.cs</c>, bornes comprises). Clé absente : null, sauf ContactShadows (0).</summary>
public readonly record struct StageLookSettings(float? Exposure, float? SsaoIntensity, float ContactShadows, int? ShadowAtlasHaut)
{
    public static StageLookSettings Read(IContentStore store, string stageId) => throw new NotImplementedException();
}
