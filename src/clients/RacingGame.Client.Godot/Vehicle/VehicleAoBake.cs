using Godot;

namespace RacingGame.Client.Godot.Vehicle;

/// <summary>
/// Baked ambient occlusion of a car (plan 36, contrat-ao.md): a R8 volume in the model frame and a R8 contact-shadow mask on the ground.
/// Saved as <c>vehicles/&lt;id&gt;/ao.res</c> by <see cref="VehicleAoBaker"/>; absent file = neutral occlusion.
/// </summary>
[GlobalClass]
public partial class VehicleAoBake : Resource
{
    private ImageTexture? _decal;

    [Export] public ImageTexture3D? Volume { get; set; }
    [Export] public Vector3 BoundsMin { get; set; }
    [Export] public Vector3 BoundsSize { get; set; } = Vector3.One;
    [Export] public ImageTexture? Ground { get; set; }
    /// <summary>Extent of the ground mask in metres (X by Z).</summary>
    [Export] public Vector2 GroundSize { get; set; } = Vector2.One;
    /// <summary>Centre of the ground mask in the model frame (y = ground).</summary>
    [Export] public Vector3 GroundCenter { get; set; }

    /// <summary>Black RGBA image whose alpha is the ground mask times <paramref name="opacity"/> (built once, shared by every car of the model).</summary>
    internal ImageTexture? DecalTexture(float opacity)
    {
        if (_decal is not null || Ground?.GetImage() is not { } mask) return _decal;
        Image source = mask;
        if (source.GetFormat() != Image.Format.R8) { source = (Image)source.Duplicate(); source.Convert(Image.Format.R8); }
        byte[] gray = source.GetData();
        byte[] rgba = new byte[gray.Length * 4];
        for (int i = 0; i < gray.Length; i++) rgba[i * 4 + 3] = (byte)Mathf.RoundToInt(gray[i] * opacity);
        _decal = ImageTexture.CreateFromImage(Image.CreateFromData(source.GetWidth(), source.GetHeight(), false, Image.Format.Rgba8, rgba));
        return _decal;
    }
}
