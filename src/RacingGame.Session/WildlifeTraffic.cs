using System.Numerics;
using System.Runtime.CompilerServices;

namespace RacingGame.Session;

/// <summary>Une voiture vue par les oiseaux, repère ISO 8855.</summary>
public readonly record struct WildlifeCar(Vector3 PositionMeters, Vector3 VelocityMps);

/// <summary>Joueur à l'indice 0, puis les adversaires.</summary>
[InlineArray(1 + PhysicsSession.MaxOpponents)]
public struct WildlifeCars
{
    private WildlifeCar _element0;
}

/// <summary>Prélèvement des voitures à un tick ; seules les <c>CarCount</c> premières entrées de <c>Cars</c> valent.</summary>
public struct WildlifeTrafficSample
{
    public long Attempt;
    public long Tick;
    public double TimeSeconds;
    public byte CarCount;
    public WildlifeCars Cars;
}

/// <summary>File bornée sans verrou, un producteur et un consommateur ; pleine, elle abandonne le nouvel échantillon.</summary>
public sealed class WildlifeTrafficQueue
{
    public const int DefaultCapacity = 256;
    private readonly WildlifeTrafficSample[] _items;
    private long _write, _read, _dropped;

    public WildlifeTrafficQueue(int capacity = DefaultCapacity)
    {
        if (capacity < 2) throw new ArgumentOutOfRangeException(nameof(capacity));
        _items = new WildlifeTrafficSample[capacity];
    }

    public long Dropped => Interlocked.Read(ref _dropped);

    public bool TryEnqueue(in WildlifeTrafficSample sample)
    {
        long write = _write;
        if (write - Volatile.Read(ref _read) >= _items.Length) { Interlocked.Increment(ref _dropped); return false; }
        _items[(int)(write % _items.Length)] = sample;
        Volatile.Write(ref _write, write + 1);
        return true;
    }

    public bool TryDequeue(out WildlifeTrafficSample sample)
    {
        long read = _read;
        if (read >= Volatile.Read(ref _write)) { sample = default; return false; }
        sample = _items[(int)(read % _items.Length)];
        Volatile.Write(ref _read, read + 1);
        return true;
    }
}
