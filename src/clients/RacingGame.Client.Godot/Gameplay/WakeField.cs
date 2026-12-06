using RacingGame.Client.Godot.Assembly;
using Godot;
using RacingGame.Host;

namespace RacingGame.Client.Godot;

/// <summary>
/// Souffle des voitures (contrat-souffle.md) : les 8 voitures rapides les plus proches de la caméra (<see cref="WakeSelector"/>) écrites
/// dans la texture globale <c>rg_wake</c> (8×2 RGBAF : position et V, puis direction) et l'entier global <c>rg_wake_count</c>, lus par
/// Wind.gdshaderinc. Image et texture réutilisées : aucune allocation par image. Compte nul : texture inchangée, les shaders ne bouclent pas.
/// </summary>
internal sealed class WakeField
{
    internal const string TextureParameter = "rg_wake";
    internal const string CountParameter = "rg_wake_count";

    private readonly Image _image = Image.CreateEmpty(SceneConstants.WakeMaxCars, 2, false, Image.Format.Rgbaf);
    private readonly ImageTexture _texture;
    private readonly WakeCar[] _cars = new WakeCar[SceneConstants.WakeMaxCars];
    private int _count = -1;

    internal WakeField()
    {
        _texture = ImageTexture.CreateFromImage(_image);
        RenderingServer.GlobalShaderParameterSet(TextureParameter, _texture);
        Present(0, []);
    }

    /// <summary>Nombre de voitures écrites à la dernière image.</summary>
    internal int Count => Math.Max(_count, 0);

    /// <summary>Voitures retenues à la dernière image (les <see cref="Count"/> premières).</summary>
    internal ReadOnlySpan<WakeCar> Cars => _cars.AsSpan(0, Count);

    /// <summary>Choisit les voitures de l'image ; effet coupé (<see cref="RenderFeature.WindWake"/>) ou sans image : compte nul.</summary>
    internal void Present(in FrameView view, bool enabled)
    {
        int count = enabled ? ClientHost.Presentation.SelectWakeCars(in view, _cars) : 0;
        Present(count, _cars);
    }

    private void Present(int count, ReadOnlySpan<WakeCar> cars)
    {
        if (count > 0)
        {
            for (int i = 0; i < count; i++)
            {
                WakeCar car = cars[i];
                _image.SetPixel(i, 0, new Color(car.Position.X, car.Position.Y, car.Position.Z, car.Speed));
                _image.SetPixel(i, 1, new Color(car.Direction.X, car.Direction.Y, car.Direction.Z, 0f));
            }
            _texture.Update(_image);
        }
        _count = count;
        RenderingServer.GlobalShaderParameterSet(CountParameter, count);
    }
}
