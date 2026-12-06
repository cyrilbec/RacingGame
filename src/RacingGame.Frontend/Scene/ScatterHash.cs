namespace RacingGame.Frontend.Scene;

/// <summary>Tirages stables du placement (Godot <c>GrassBlades.Hash</c>, <c>RoadScatter.Hash</c> et <c>HashChunk</c>).</summary>
public static class ScatterHash
{
    /// <summary>
    /// Paramètres du hachage, publiés dans la description de la spéciale (<c>grass.hash</c>) : <c>h = x*MulX + z*MulZ + salt*MulSalt</c> (32 bits),
    /// <c>h = (h ^ (h >> ShiftA)) * MulMix</c>, <c>h ^= h >> ShiftB</c>, résultat <c>h &amp; Mask</c>.
    /// </summary>
    public const int MulX = 374761393, MulZ = 668265263, MulSalt = 1274126177, ShiftA = 13, ShiftB = 16;
    public const uint MulMix = 1103515245u, Mask = 0xFFFFFF;

    /// <summary>24 bits bas du hachage d'une cellule : <c>Unit</c> vaut ce nombre divisé par 16 777 216.</summary>
    public static uint Hash(int x, int z, int salt)
    {
        unchecked
        {
            uint h = (uint)(x * MulX + z * MulZ + salt * MulSalt);
            h = (h ^ (h >> ShiftA)) * MulMix;
            h ^= h >> ShiftB;
            return h & Mask;
        }
    }

    /// <summary>Tirage dans [0, 1[ : <see cref="Hash"/> / 16 777 216.</summary>
    public static float Unit(int x, int z, int salt) => Hash(x, z, salt) / 16777216f;

    /// <summary>
    /// FNV-1a des octets G et B des cellules de gomme des stations [first, end) (RGB, <paramref name="width"/> stations par rangée de texture,
    /// <paramref name="lateralCells"/> cellules latérales).
    /// </summary>
    public static ulong HashChunk(ReadOnlySpan<byte> rgb, int first, int end, int lateralCells, int width)
    {
        unchecked
        {
            ulong hash = 14695981039346656037UL;
            for (int li = 0; li < lateralCells; li++)
                for (int si = first; si < end;)
                {
                    int x = si % width, run = Math.Min(end - si, width - x), pixel = (((si / width) * lateralCells + li) * width + x) * 3;
                    for (int k = 0; k < run; k++, pixel += 3)
                        hash = (hash ^ (uint)(rgb[pixel + 1] | rgb[pixel + 2] << 8)) * 1099511628211UL;
                    si += run;
                }
            return hash;
        }
    }
}
