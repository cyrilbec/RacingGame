namespace RacingGame.Reference.Tests;

internal static class Traces
{
    public static ReferenceChannel Speed(params double[] values) => new("speed_mps", "m/s", 0.02, 0.001, values);

    public static ReferenceTrace Of(params ReferenceChannel[] channels) => new("x", "essai", 100, 20, channels);

    public static ReferenceTrace Of(int hz, int sampleHz, params ReferenceChannel[] channels) => new("x", "essai", hz, sampleHz, channels);

    public static double[] Constant(int count, double value) => Enumerable.Repeat(value, count).ToArray();
}
