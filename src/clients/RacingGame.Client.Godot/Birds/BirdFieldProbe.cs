using Godot;
using GodotDictionary = global::Godot.Collections.Dictionary;
using RacingGame.Host;

namespace RacingGame.Client.Godot.Wildlife;

/// <summary>Jeu d'essai de tools/godot/verify_wildlife.gd : espèces et maillages simples injectés, aucun modèle de contenu.</summary>
internal sealed partial class BirdFieldProbe : RefCounted
{
    /// <summary>Vrai si une description sans espèce ne crée rien.</summary>
    public bool EmptyCreatesNothing() => BirdField.TryCreate(new BirdSceneInfo([])) is null;

    /// <summary>Champ de <paramref name="species"/> espèces, maillages simples aux quatre emplacements.</summary>
    public Node3D Build(int species)
    {
        BirdSpeciesInfo[] infos = [.. Enumerable.Range(0, species).Select(i => new BirdSpeciesInfo($"essai{i}", $"wildlife/essai{i}/essai{i}.glb",
            0.05f, 0.1f, 0.3f, 0.1f, 0.2f, 40f))];
        return BirdField.TryCreate(new BirdSceneInfo(infos), _ => new Mesh?[,] { { Box(), Box() }, { Box(), Box() } })!;
    }

    /// <summary>Publie <paramref name="count"/> oiseaux répartis par espèce, maillage et niveau (espèce i % S, maillage (i / S) % 2, niveau 1 si i % 3 = 0).</summary>
    public void Present(Node3D field, int count, int species)
    {
        BirdInstanceView[] birds = new BirdInstanceView[count];
        for (int i = 0; i < count; i++)
            birds[i] = new BirdInstanceView
            {
                Position = new System.Numerics.Vector3(i, 1f, 0f), Orientation = System.Numerics.Quaternion.Identity, Scale = 1f,
                FlapPhase01 = 0.25f, FlapAmplitude01 = 1f, Head01 = 0.5f, Species = (byte)(i % species), Mesh = (byte)(i / species % 2),
                Lod = (byte)(i % 3 == 0 ? 1 : 0)
            };
        ((BirdField)field).Present(birds);
    }

    public GodotDictionary Stats(Node3D field) => ((BirdField)field).Stats();

    private static BoxMesh Box() => new() { Size = new Vector3(0.1f, 0.1f, 0.2f) };
}
