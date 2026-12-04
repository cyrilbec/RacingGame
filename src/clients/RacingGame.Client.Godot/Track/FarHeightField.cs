using System.Text;
using Godot;
using FileAccess = global::Godot.FileAccess;

namespace RacingGame.Client.Godot.Track;

/// <summary>
/// Plan 37, prompt 21 (contrat-ombres-lointaines.md) : champ de hauteur lointain du circuit, lu dans <c>far_height.bin</c> (écrit par
/// <see cref="FarHeightBaker"/>) et exposé en texture half-float à <see cref="CloudShadowEffect"/>. Fichier absent ou invalide : aucun champ, aucun effet.
/// </summary>
internal sealed class FarHeightField
{
    /// <summary>Champ du circuit chargé (nul sans fichier) ; posé par <see cref="StageCatalog.LoadVisual"/>.</summary>
    internal static FarHeightField? Current { get; set; }

    internal int Width { get; }
    internal int Height { get; }
    internal float OriginX { get; }
    internal float OriginZ { get; }
    internal float Cell { get; }
    internal float BaseY { get; }
    internal ImageTexture Texture { get; }

    private FarHeightField(int width, int height, float originX, float originZ, float cell, float baseY, ImageTexture texture)
    {
        Width = width; Height = height; OriginX = originX; OriginZ = originZ; Cell = cell; BaseY = baseY; Texture = texture;
    }

    /// <summary>Lit <c>far_height.bin</c> du dossier du package (chemin res://) ; null si absent ou invalide.</summary>
    internal static FarHeightField? Load(string packageDirectory)
    {
        string path = packageDirectory.PathJoin(FarHeightBaker.FileName);
        if (!FileAccess.FileExists(path)) return null;
        byte[] bytes = FileAccess.GetFileAsBytes(path);
        if (bytes.Length < FarHeightBaker.HeaderBytes || Encoding.ASCII.GetString(bytes, 0, 4) != "RGFH"
            || BitConverter.ToInt32(bytes, 4) != FarHeightBaker.Version)
        {
            GD.PushWarning($"{path} : en-tête invalide, ombres lointaines désactivées.");
            return null;
        }
        int width = BitConverter.ToInt32(bytes, 8), height = BitConverter.ToInt32(bytes, 12);
        if (width <= 0 || height <= 0 || bytes.Length != FarHeightBaker.HeaderBytes + 2L * width * height)
        {
            GD.PushWarning($"{path} : taille inattendue, ombres lointaines désactivées.");
            return null;
        }
        byte[] data = new byte[2 * width * height];
        System.Buffer.BlockCopy(bytes, FarHeightBaker.HeaderBytes, data, 0, data.Length);
        Image image = Image.CreateFromData(width, height, false, Image.Format.Rh, data);
        return new FarHeightField(width, height, BitConverter.ToSingle(bytes, 16), BitConverter.ToSingle(bytes, 20),
            BitConverter.ToSingle(bytes, 24), BitConverter.ToSingle(bytes, 28), ImageTexture.CreateFromImage(image));
    }
}
