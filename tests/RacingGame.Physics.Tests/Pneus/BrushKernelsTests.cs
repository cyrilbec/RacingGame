using RacingGame.Physics.Components.Tires;
using Xunit;

namespace RacingGame.Physics.Tests;

/// <summary>Noyaux de la brosse d'une ligne : voies fixes (blocs de quatre) contre calcul élément par élément, au bit près, pour tout nombre d'éléments et des valeurs limites.</summary>
public sealed class BrushKernelsTests
{
    private static StepCells Cells(int count, int seed)
    {
        Random random = new(seed);
        StepCells c = new(DiscreteBrushModel.MaxElements);
        double Scaled(double scale) => (random.NextDouble() - .5) * 2d * scale;
        for (int k = 0; k < count; k++)
        {
            c.Tau[k] = random.Next(4) == 0 ? .00137 * random.NextDouble() : .001;
            c.D0X[k] = random.Next(5) == 0 ? 0d : Scaled(.004);
            c.D0Y[k] = random.Next(5) == 0 ? 0d : Scaled(.012);
            c.Mx[k] = random.Next(9) == 0 ? 1e-9 : 900d + 2500d * random.NextDouble();
            c.My[k] = random.Next(9) == 0 ? 1e-9 : 1100d + 3000d * random.NextDouble();
            c.Ratio[k] = c.Mx[k] / c.My[k]; c.InvRatio[k] = c.My[k] / c.Mx[k];
            c.Limit[k] = random.Next(3) == 0 ? .55 + .4 * random.NextDouble() : 1d;
            c.Xh[k] = Scaled(.1);
        }
        return c;
    }

    private static void SameBits(ReadOnlySpan<double> expected, ReadOnlySpan<double> actual, int count, string what)
    {
        for (int k = 0; k < count; k++)
            Assert.True(BitConverter.DoubleToInt64Bits(expected[k]) == BitConverter.DoubleToInt64Bits(actual[k]), $"{what}[{k}] : {expected[k]:R} contre {actual[k]:R}");
    }

    [Fact(DisplayName = "noyaux de la brosse : classe, Newton et éléments finaux identiques au bit entre voies et calcul scalaire, de 0 à 32 éléments")]
    public void Les_noyaux_vectoriels_sont_identiques_aux_noyaux_scalaires()
    {
        const double kx = 5.1e5, ky = 7.3e5;
        for (int count = 0; count <= DiscreteBrushModel.MaxElements; count++)
            for (int seed = 0; seed < 25; seed++)
            {
                StepCells scalar = Cells(count, 31 * seed + count), vectorized = Cells(count, 31 * seed + count);
                double vsx = .6 * seed - 7d, vsy = 3d - .35 * seed, expSlide = Math.Exp(-Math.Sqrt(vsx * vsx + vsy * vsy) / 4d);
                BrushKernels.StepClassify(scalar, count, kx, ky, vsx, vsy, .7, .6, expSlide, vector: false);
                BrushKernels.StepClassify(vectorized, count, kx, ky, vsx, vsy, .7, .6, expSlide, vector: true);
                SameBits(scalar.G0, vectorized.G0, count, "G0");
                for (int k = 0; k < count; k++) Assert.Equal(scalar.Sliding[k], vectorized.Sliding[k]);
                for (int k = 0; k < count; k++) scalar.Limit[k] = vectorized.Limit[k] = scalar.Sliding[k] ? scalar.G0[k] : 1d;
                double vsbx = vsx * .8, vsby = vsy * 1.1;
                NewtonSums a = BrushKernels.StepNewton(scalar, count, kx, ky, vsbx, vsby, vector: false), b = BrushKernels.StepNewton(vectorized, count, kx, ky, vsbx, vsby, vector: true);
                SameBits([a.SumX, a.SumY, a.J00, a.J01, a.J10, a.J11], [b.SumX, b.SumY, b.J00, b.J01, b.J10, b.J11], 6, "sommes");
                BrushKernels.StepFinal(scalar, count, kx, ky, vsbx, vsby, .0021, vector: false);
                BrushKernels.StepFinal(vectorized, count, kx, ky, vsbx, vsby, .0021, vector: true);
                SameBits(scalar.U, vectorized.U, count, "U"); SameBits(scalar.DeltaX, vectorized.DeltaX, count, "DeltaX"); SameBits(scalar.DeltaY, vectorized.DeltaY, count, "DeltaY");
                SameBits(scalar.Fx, vectorized.Fx, count, "Fx"); SameBits(scalar.Fy, vectorized.Fy, count, "Fy"); SameBits(scalar.Moment, vectorized.Moment, count, "Moment");
            }
    }
}
