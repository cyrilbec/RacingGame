using RacingGame.Physics.Threading;

namespace RacingGame.Session.Driving;

[Flags]
public enum FastAxisMask : byte { None = 0, Steering = 1, Throttle = 2, Brake = 4, Clutch = 8 }

/// <summary>Raw-normalized axes read by the worker thread, valid only for the map generation that produced them.</summary>
public readonly record struct FastAxes(long Timestamp, long Generation, FastAxisMask Valid,
    float Steering, float Throttle, float Brake, float Clutch);

/// <summary>One writer (the device worker) and two readers, the simulation thread and the display thread (each with its own copy); latest value wins.</summary>
public sealed class FastAxisChannel
{
    private readonly TripleBuffer<FastAxes> _buffer = new(default(FastAxes));
    // Second lecteur, le fil principal (affichage du volant virtuel) : sa propre copie, pour ne pas consommer celle du pilote.
    private readonly TripleBuffer<FastAxes> _display = new(default(FastAxes));

    public bool Publish(in FastAxes axes)
    {
        _display.TryPublish(in axes);
        return _buffer.TryPublish(in axes);
    }

    /// <summary>Fil principal seulement : nouvelle valeur depuis la dernière lecture d'affichage ; faux sinon (garder la précédente).</summary>
    public bool TryReadForDisplay(out FastAxes axes) => _display.TryRead(out axes);

    /// <summary>Consumes the newest value; false when nothing new has been published since the last read.</summary>
    public bool TryRead(out FastAxes axes) => _buffer.TryRead(out axes);
}
