namespace RacingGame.Physics.Contracts;

/// <summary>Optional snapshot of everything that influences a future step, restorable bit for bit. External solvers need not implement it.</summary>
public interface ISimulationStateStore
{
    /// <summary>Bytes written by <see cref="SaveState"/>; fixed after construction.</summary>
    int StateSizeBytes { get; }

    /// <summary>Writes the state into <paramref name="destination"/> (length at least <see cref="StateSizeBytes"/>); allocates nothing.</summary>
    void SaveState(Span<byte> destination);

    /// <summary>Restores a state written by <see cref="SaveState"/> on an instance built with the same configuration.</summary>
    void LoadState(ReadOnlySpan<byte> source);
}
