namespace RacingGame.Frontend.Scene;

/// <summary>Tirages stables du placement (Godot <c>GrassBlades.Hash</c>, <c>RoadScatter.Hash</c> et <c>HashChunk</c>).</summary>
public static class ScatterHash
{
    /// <summary>24 bits bas du hachage d'une cellule : <c>Unit</c> vaut ce nombre divisé par 16 777 216.</summary>
    public static uint Hash(int x, int z, int salt) => throw new NotImplementedException();

    /// <summary>Tirage dans [0, 1[ : <see cref="Hash"/> / 16 777 216.</summary>
    public static float Unit(int x, int z, int salt) => throw new NotImplementedException();

    /// <summary>
    /// FNV-1a des octets G et B des cellules de gomme des stations [first, end) (RGB, <paramref name="width"/> stations par rangée de texture,
    /// <paramref name="lateralCells"/> cellules latérales).
    /// </summary>
    public static ulong HashChunk(ReadOnlySpan<byte> rgb, int first, int end, int lateralCells, int width) => throw new NotImplementedException();
}
