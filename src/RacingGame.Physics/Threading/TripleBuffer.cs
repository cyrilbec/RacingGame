using System.Threading;

namespace RacingGame.Physics.Threading;

/// <summary>
/// Single-writer/single-reader, latest-value triple buffer for value-type snapshots.
/// Publish can return false if the reader is still holding a slot and no slot is free.
/// No locks or per-operation managed allocations are used.
/// </summary>
public sealed class TripleBuffer<T> where T : struct
{
    private const int Free = 0, Writing = 1, Published = 2, Reading = 3;
    private readonly T[] _values = new T[3];
    private readonly int[] _states = new int[3];
    private int _publishedIndex;

    public TripleBuffer(in T initialValue)
    {
        _values[0] = initialValue;
        _states[0] = Published;
        _states[1] = Free;
        _states[2] = Free;
    }

    /// <summary>Publish a complete value. Call only from the designated writer thread.</summary>
    public bool TryPublish(in T value)
    {
        int writeIndex = -1;
        for (int i = 0; i < 3; i++)
        {
            if (Interlocked.CompareExchange(ref _states[i], Writing, Free) == Free)
            {
                writeIndex = i;
                break;
            }
        }
        if (writeIndex < 0) return false;

        _values[writeIndex] = value;
        Volatile.Write(ref _states[writeIndex], Published);
        int previous = Interlocked.Exchange(ref _publishedIndex, writeIndex);
        if (previous != writeIndex)
            Interlocked.CompareExchange(ref _states[previous], Free, Published);
        return true;
    }

    /// <summary>Read the newest complete value. Call only from the designated reader thread.</summary>
    public bool TryRead(out T value)
    {
        for (int attempt = 0; attempt < 3; attempt++)
        {
            int index = Volatile.Read(ref _publishedIndex);
            if (Interlocked.CompareExchange(ref _states[index], Reading, Published) != Published)
                continue;

            value = _values[index];
            Volatile.Write(ref _states[index], Free);
            return true;
        }

        value = default;
        return false;
    }
}
