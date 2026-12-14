using RacingGame.Physics.Contracts;

namespace RacingGame.Physics.Components.Tires;

/// <summary>
/// Brosse discrétisée avec carcasse (plan 123, contrat-brosse). Squelette : <see cref="Step"/> renvoie <c>default</c>, la logique vient au prompt 05.
/// Les tableaux sont ceux de <c>PhysicsModelState</c> (même instance).
/// </summary>
internal sealed class DiscreteBrushModel
{
    public const int MaxElements = 32;

    private readonly float[] _carcassDeflection, _carcassTwist, _brushDeflection;
    private readonly int[] _slidingMask;

    internal DiscreteBrushModel(float[] carcassDeflection, float[] carcassTwist, float[] brushDeflection, int[] slidingMask, int elementCount)
    {
        ArgumentOutOfRangeException.ThrowIfLessThan(elementCount, 1);
        ArgumentOutOfRangeException.ThrowIfGreaterThan(elementCount, MaxElements);
        _carcassDeflection = carcassDeflection;
        _carcassTwist = carcassTwist;
        _brushDeflection = brushDeflection;
        _slidingMask = slidingMask;
        ElementCount = elementCount;
    }

    internal int ElementCount { get; }

    internal TangentResult Step(int wheel, in TireTangentInput input, PhysicsModelAxleSpecs axle) => default;

    internal void ReleaseCarcass(int wheel, float dt)
    {
    }
}
