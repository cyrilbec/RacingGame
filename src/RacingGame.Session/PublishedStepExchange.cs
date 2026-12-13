namespace RacingGame.Session;

/// <summary>
/// Single-writer/single-reader latest-value triple buffer of <see cref="PublishedStep"/>. Same protocol as
/// <c>TripleBuffer</c>, plus one trackside payload per slot, so the poses of any number of bodies are published atomically with
/// the step. Payload arrays are sized by the real body count the first time they are needed; no allocation afterwards.
/// </summary>
internal sealed class PublishedStepExchange
{
    private const int Free = 0, Writing = 1, Published = 2, Reading = 3;
    private readonly PublishedStep[] _values = new PublishedStep[3];
    private readonly TracksideMotion[][] _payloads = [[], [], []];
    private readonly int[] _states = new int[3];
    private int _publishedIndex;
    private TracksideMotion[] _readerPayload = [];

    public PublishedStepExchange(in PublishedStep initialValue)
    {
        _values[0] = initialValue;
        _states[0] = Published;
    }

    /// <summary>Publishes a complete step and copies its trackside poses. Call only from the writer thread.</summary>
    public bool TryPublish(in PublishedStep value)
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

        ReadOnlySpan<TracksideMotion> poses = value.TracksideObjects;
        TracksideMotion[] payload = _payloads[writeIndex];
        if (payload.Length < poses.Length) payload = _payloads[writeIndex] = new TracksideMotion[poses.Length];
        poses.CopyTo(payload);
        _values[writeIndex] = value with { TracksideBuffer = payload };
        Volatile.Write(ref _states[writeIndex], Published);
        int previous = Interlocked.Exchange(ref _publishedIndex, writeIndex);
        if (previous != writeIndex)
            Interlocked.CompareExchange(ref _states[previous], Free, Published);
        return true;
    }

    /// <summary>Reads the newest step; its trackside buffer is owned by the reader and stays valid until the next read. Call only from the reader thread.</summary>
    public bool TryRead(out PublishedStep value)
    {
        for (int attempt = 0; attempt < 3; attempt++)
        {
            int index = Volatile.Read(ref _publishedIndex);
            if (Interlocked.CompareExchange(ref _states[index], Reading, Published) != Published)
                continue;

            value = _values[index];
            if (value.TracksideObjectCount > 0)
            {
                if (_readerPayload.Length < value.TracksideObjectCount) _readerPayload = new TracksideMotion[value.TracksideObjectCount];
                value.TracksideObjects.CopyTo(_readerPayload);
                value = value with { TracksideBuffer = _readerPayload };
            }
            else value = value with { TracksideBuffer = null };
            Volatile.Write(ref _states[index], Free);
            return true;
        }

        value = default;
        return false;
    }
}
