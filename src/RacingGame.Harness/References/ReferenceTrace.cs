namespace RacingGame.Harness.References;

public sealed record ReferenceChannel(string Name, string Unit, double Abs, double Rel, double[] Values);

public sealed record ReferenceTrace(string Id, string Description, int Hz, int SampleHz, ReferenceChannel[] Channels);

/// <summary>Premier échantillon hors tolérance d'un canal ; Count = nombre d'échantillons hors tolérance de ce canal.</summary>
public sealed record ReferenceDeviation(string Channel, string Unit, int Sample, double TimeSeconds,
    double Actual, double Expected, double Tolerance, double Excess, int Count);
