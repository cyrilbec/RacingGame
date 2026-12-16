namespace RacingGame.Physics.Configuration;

/// <summary>
/// <c>visual.liveries</c>: the liveries the player can choose between. Presentation only (the solver never reads it): each
/// <see cref="VehicleLiveryItem.Texture"/> replaces the base-colour texture of the glTF material <see cref="Material"/>.
/// </summary>
public sealed class VehicleLiveriesConfiguration
{
    /// <summary>Exact glTF name of the material whose base-colour texture is replaced.</summary>
    public required string Material { get; init; }

    /// <summary>Id of the livery used when none is chosen or when the saved one no longer exists.</summary>
    public required string Default { get; init; }

    public required VehicleLiveryItem[] Items { get; init; }

    /// <summary>The item named <paramref name="id"/>, else the default one.</summary>
    public VehicleLiveryItem Resolve(string? id) =>
        Items.FirstOrDefault(item => item.Id == id) ?? Items.First(item => item.Id == Default);

    /// <summary>
    /// Id of the livery worn by opponent <paramref name="opponentIndex"/>: the catalogue in manifest order without the livery
    /// <paramref name="playerId"/> (null when the player drives another car), cycled by index. Deterministic, so every client shows the same grid.
    /// </summary>
    public string OpponentLivery(string? playerId, int opponentIndex)
    {
        VehicleLiveryItem[] pool = playerId is null ? Items : [.. Items.Where(item => item.Id != playerId)];
        if (pool.Length == 0) pool = Items;
        return pool[(int)((uint)opponentIndex % (uint)pool.Length)].Id;
    }

    internal void Validate()
    {
        if (string.IsNullOrWhiteSpace(Material))
            throw new InvalidDataException("visual.liveries.material must name a glTF material.");
        if (Items is null || Items.Length == 0)
            throw new InvalidDataException("visual.liveries.items must hold at least one livery.");
        HashSet<string> seen = [];
        foreach (VehicleLiveryItem item in Items)
        {
            if (string.IsNullOrWhiteSpace(item.Id) || !item.Id.All(c => c is >= 'a' and <= 'z' or >= '0' and <= '9' or '_'))
                throw new InvalidDataException($"visual.liveries: the id \"{item.Id}\" must use a-z, 0-9 and '_'.");
            if (!seen.Add(item.Id))
                throw new InvalidDataException($"visual.liveries: the id \"{item.Id}\" appears twice.");
            if (string.IsNullOrWhiteSpace(item.DisplayName))
                throw new InvalidDataException($"visual.liveries: the livery \"{item.Id}\" has no displayName.");
            if (string.IsNullOrWhiteSpace(item.Texture) || !VehicleVisualConfiguration.IsRelativePath(item.Texture))
                throw new InvalidDataException($"visual.liveries: the texture of \"{item.Id}\" must be a relative path inside the vehicle directory.");
        }

        if (!seen.Contains(Default))
            throw new InvalidDataException($"visual.liveries.default \"{Default}\" is not one of the items.");
    }
}

/// <summary>One livery of <see cref="VehicleLiveriesConfiguration.Items"/>.</summary>
public sealed class VehicleLiveryItem
{
    public required string Id { get; init; }
    public required string DisplayName { get; init; }

    /// <summary>Image relative to the package folder, laid out like the texture of the model.</summary>
    public required string Texture { get; init; }
}
