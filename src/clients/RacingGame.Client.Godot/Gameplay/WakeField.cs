using Godot;
using RacingGame.Host;

namespace RacingGame.Client.Godot;

/// <summary>
/// Souffle des voitures (contrat-souffle.md) : les voitures publiées par l'hôte (<see cref="FrameView.Wake"/>) écrites dans la texture
/// globale <c>rg_wake</c> (8×2 RGBAF : position et V, puis direction) et l'entier global <c>rg_wake_count</c>, lus par
/// Wind.gdshaderinc. Image et texture réutilisées : aucune allocation par image. Compte nul : texture inchangée, les shaders ne bouclent pas.
/// </summary>
internal sealed class WakeField
{
    internal const string TextureParameter = "rg_wake";
    internal const string CountParameter = "rg_wake_count";

    private readonly Image _image = Image.CreateEmpty(SceneConstants.WakeMaxCars, 2, false, Image.Format.Rgbaf);
    private readonly ImageTexture _texture;
    private static readonly StringName CountName = CountParameter;
    private int _publishedCount;

    internal WakeField()
    {
        _texture = ImageTexture.CreateFromImage(_image);
        RenderingServer.GlobalShaderParameterSet(TextureParameter, _texture);
        RenderingServer.GlobalShaderParameterSet(CountParameter, 0);
    }

    /// <summary>Écrit les voitures de l'image ; effet coupé (<see cref="RenderFeature.WindWake"/>) : compte nul.</summary>
    internal void Present(in FrameView view, bool enabled)
    {
        int count = enabled ? view.Wake.Count : 0;
        for (int i = 0; i < count; i++)
        {
            WakeCar car = view.Wake.Cars[i];
            _image.SetPixel(i, 0, new Color(car.Position.X, car.Position.Y, car.Position.Z, car.Speed));
            _image.SetPixel(i, 1, new Color(car.Direction.X, car.Direction.Y, car.Direction.Z, 0f));
        }
        if (count > 0) _texture.Update(_image);
        if (count == _publishedCount) return;
        _publishedCount = count;
        RenderingServer.GlobalShaderParameterSet(CountName, count);
    }
}
