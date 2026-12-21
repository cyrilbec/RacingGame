using System.Buffers.Binary;

namespace RacingGame.Race.Udp;

/// <summary>
/// Anneau d'octets à un producteur et un consommateur, préalloué, sans verrou : indices publiés par <see cref="Volatile"/>.
/// Enregistrement = <c>int</c> longueur de la trame, <c>byte</c> étiquette (destination ou source), trame ; il peut chevaucher la fin du tampon.
/// </summary>
internal sealed class ByteRing
{
    public const int RecordHeaderBytes = 5;

    private readonly byte[] _buffer;
    private readonly int _mask;
    private long _head;
    private long _tail;

    public ByteRing(int capacity)
    {
        if (capacity < 64 || (capacity & (capacity - 1)) != 0) throw new ArgumentOutOfRangeException(nameof(capacity), "Une puissance de deux.");
        _buffer = new byte[capacity];
        _mask = capacity - 1;
    }

    public int Capacity => _buffer.Length;

    /// <summary>Producteur : faux (rien écrit) s'il n'y a pas la place.</summary>
    public bool TryWrite(byte tag, ReadOnlySpan<byte> frame)
    {
        int need = RecordHeaderBytes + frame.Length;
        long tail = _tail;
        long head = Volatile.Read(ref _head);
        if (_buffer.Length - (tail - head) < need) return false;
        Span<byte> header = stackalloc byte[RecordHeaderBytes];
        BinaryPrimitives.WriteInt32LittleEndian(header, frame.Length);
        header[4] = tag;
        CopyIn(tail, header);
        CopyIn(tail + RecordHeaderBytes, frame);
        Volatile.Write(ref _tail, tail + need);
        return true;
    }

    /// <summary>Consommateur : faux s'il n'y a rien. Une trame plus longue que <paramref name="destination"/> est un enregistrement corrompu.</summary>
    public bool TryRead(Span<byte> destination, out byte tag, out int length)
    {
        tag = 0;
        length = 0;
        long head = _head;
        if (head == Volatile.Read(ref _tail)) return false;
        Span<byte> header = stackalloc byte[RecordHeaderBytes];
        CopyOut(head, header);
        length = BinaryPrimitives.ReadInt32LittleEndian(header);
        tag = header[4];
        if ((uint)length > (uint)destination.Length) throw new InvalidOperationException("Enregistrement plus long que le tampon de lecture.");
        CopyOut(head + RecordHeaderBytes, destination[..length]);
        Volatile.Write(ref _head, head + RecordHeaderBytes + length);
        return true;
    }

    public bool IsEmpty => Volatile.Read(ref _head) == Volatile.Read(ref _tail);

    private void CopyIn(long position, ReadOnlySpan<byte> source)
    {
        int start = (int)(position & _mask);
        int first = Math.Min(source.Length, _buffer.Length - start);
        source[..first].CopyTo(_buffer.AsSpan(start));
        if (first < source.Length) source[first..].CopyTo(_buffer);
    }

    private void CopyOut(long position, Span<byte> destination)
    {
        int start = (int)(position & _mask);
        int first = Math.Min(destination.Length, _buffer.Length - start);
        _buffer.AsSpan(start, first).CopyTo(destination);
        if (first < destination.Length) _buffer.AsSpan(0, destination.Length - first).CopyTo(destination[first..]);
    }
}

/// <summary>
/// File d'attente datée en pas des bancs (contrat-udp.md, section 5), dans un seul thread : une file d'octets et les pas de départ, dans l'ordre d'arrivée.
/// </summary>
internal sealed class DelayQueue
{
    private readonly ByteRing _frames;
    private readonly long[] _departures;
    private long _head;
    private long _tail;

    public DelayQueue(int byteCapacity, int recordCapacity)
    {
        _frames = new ByteRing(byteCapacity);
        _departures = new long[recordCapacity];
    }

    /// <summary>Pas de départ du dernier enregistrement posé (<see cref="long.MinValue"/> si aucun).</summary>
    public long LastDeparture { get; private set; } = long.MinValue;

    public bool TryEnqueue(long departure, byte tag, ReadOnlySpan<byte> frame)
    {
        if (_tail - _head == _departures.Length || !_frames.TryWrite(tag, frame)) return false;
        _departures[_tail++ % _departures.Length] = departure;
        LastDeparture = departure;
        return true;
    }

    /// <summary>Retire la tête si elle part au plus tard au pas <paramref name="step"/>.</summary>
    public bool TryDequeue(long step, Span<byte> destination, out byte tag, out int length)
    {
        tag = 0;
        length = 0;
        if (_tail == _head || _departures[_head % _departures.Length] > step) return false;
        _frames.TryRead(destination, out tag, out length);
        _head++;
        return true;
    }
}
