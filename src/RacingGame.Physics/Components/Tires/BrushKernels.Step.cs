using System.Runtime.CompilerServices;
using System.Runtime.InteropServices;
using System.Runtime.Intrinsics;

namespace RacingGame.Physics.Components.Tires;

/// <summary>
/// Tampons compacts des éléments chargés de la brosse d'une ligne (<c>DiscreteBrushModel.Step</c>), du bord d'attaque vers l'arrière, réécrits à chaque
/// pas : ni état ni instantané. Un élément sans charge n'y figure pas (il n'ajoutait que des zéros aux sommes). La capacité est un multiple de
/// <see cref="BrushKernels.Lanes"/>.
/// </summary>
internal sealed class StepCells
{
    public readonly double[] Tau, D0X, D0Y, Mx, My, Ratio, InvRatio, Limit, G0, Xh, U, DeltaX, DeltaY, Fx, Fy, Moment;
    public readonly int[] Index;
    public readonly bool[] Sliding;

    public StepCells(int capacity)
    {
        ArgumentOutOfRangeException.ThrowIfNotEqual(capacity % BrushKernels.Lanes, 0);
        Tau = new double[capacity]; D0X = new double[capacity]; D0Y = new double[capacity]; Mx = new double[capacity]; My = new double[capacity];
        Ratio = new double[capacity]; InvRatio = new double[capacity]; Limit = new double[capacity]; G0 = new double[capacity]; Xh = new double[capacity];
        U = new double[capacity]; DeltaX = new double[capacity]; DeltaY = new double[capacity]; Fx = new double[capacity]; Fy = new double[capacity];
        Moment = new double[capacity];
        Index = new int[capacity]; Sliding = new bool[capacity];
    }
}

/// <summary>Sommes du système de Newton de la carcasse : efforts (X, Y) et jacobien (J00, J01, J10, J11).</summary>
internal struct NewtonSums
{
    public double SumX, SumY, J00, J01, J10, J11;
}

/// <summary>
/// Noyaux de la brosse discrétisée : le calcul de chaque élément en blocs de <see cref="Lanes"/> voies fixes (<c>Vector256&lt;double&gt;</c>), jamais
/// <c>Vector&lt;T&gt;</c> dont la largeur dépend du processeur. Seules des opérations élémentaires IEEE (addition, produit, quotient, racine carrée,
/// comparaison, sélection) y figurent : aucune fusion multiplication-addition, aucune estimation d'inverse, aucune fonction transcendante. Chaque noyau a un
/// jumeau scalaire (<c>vector</c> faux) qui fait les mêmes opérations dans le même ordre, et les sommes se font toujours une voie après l'autre dans
/// l'ordre des éléments : le résultat est identique au bit avec ou sans accélération matérielle (et à l'ancien calcul élément par élément).
/// </summary>
internal static partial class BrushKernels
{
    /// <summary>Largeur logique fixe des noyaux (voies de <c>double</c>).</summary>
    internal const int Lanes = 4;

    /// <summary>
    /// Classe de chaque élément au glissement d'essai (<paramref name="vsx"/>, <paramref name="vsy"/>) : limite <c>c.G0</c> de l'ellipse glissante et
    /// <c>c.Sliding</c> (l'élément dépasse sa limite).
    /// </summary>
    internal static void StepClassify(StepCells c, int count, double kx, double ky, double vsx, double vsy, double kappaY, double kappaX, double expSlide,
        bool vector)
    {
        if (!vector)
        {
            for (int k = 0; k < count; k++)
            {
                double nx = kx * (c.D0X[k] + vsx * c.Tau[k]) / c.Mx[k], ny = ky * (c.D0Y[k] + vsy * c.Tau[k]) / c.My[k];
                double u2 = nx * nx + ny * ny, u = Math.Sqrt(u2);
                double kappa = u > 0d ? kappaY + (kappaX - kappaY) * nx * nx / u2 : kappaY;
                c.G0[k] = kappa + (1d - kappa) * expSlide;
                c.Sliding[k] = u > c.G0[k];
            }
            return;
        }
        Vector256<double> vkx = Vector256.Create(kx), vky = Vector256.Create(ky), tx = Vector256.Create(vsx), ty = Vector256.Create(vsy);
        Vector256<double> ky0 = Vector256.Create(kappaY), spread = Vector256.Create(kappaX - kappaY), one = Vector256<double>.One, slide = Vector256.Create(expSlide);
        for (int o = 0; o < count; o += Lanes)
        {
            Vector256<double> tau = Load(c.Tau, o);
            Vector256<double> nx = vkx * (Load(c.D0X, o) + tx * tau) / Load(c.Mx, o), ny = vky * (Load(c.D0Y, o) + ty * tau) / Load(c.My, o);
            Vector256<double> u2 = nx * nx + ny * ny, u = Vector256.Sqrt(u2);
            Vector256<double> kappa = Vector256.ConditionalSelect(Vector256.GreaterThan(u, Vector256<double>.Zero), ky0 + spread * nx * nx / u2, ky0);
            Vector256<double> g0 = kappa + (one - kappa) * slide;
            g0.CopyTo(c.G0.AsSpan(o));
            Vector256<double> over = Vector256.GreaterThan(u, g0);
            for (int l = 0, lanes = Math.Min(Lanes, count - o); l < lanes; l++) c.Sliding[o + l] = over.GetElement(l) != 0d;
        }
    }

    /// <summary>Sommes d'une itération de Newton de la brosse d'une ligne (même contrat que <see cref="BandNewton"/>, formules de l'ancien calcul).</summary>
    internal static NewtonSums StepNewton(StepCells c, int count, double kx, double ky, double vsbx, double vsby, bool vector)
    {
        NewtonSums s = default;
        if (!vector)
        {
            for (int k = 0; k < count; k++)
            {
                double tau = c.Tau[k], dx = c.D0X[k] + vsbx * tau, dy = c.D0Y[k] + vsby * tau;
                double nx = kx * dx / c.Mx[k], ny = ky * dy / c.My[k], u = Math.Sqrt(nx * nx + ny * ny), limit = c.Limit[k];
                if (u > limit)
                {
                    double scale = limit / u, hx = nx / u, hy = ny / u, cross = -scale * hx * hy;
                    s.SumX += kx * dx * scale;
                    s.SumY += ky * dy * scale;
                    s.J00 += tau * kx * scale * (1d - hx * hx);
                    s.J11 += tau * ky * scale * (1d - hy * hy);
                    s.J01 += tau * c.Ratio[k] * cross * ky;
                    s.J10 += tau * c.InvRatio[k] * cross * kx;
                }
                else
                {
                    s.SumX += kx * dx;
                    s.SumY += ky * dy;
                    s.J00 += tau * kx;
                    s.J11 += tau * ky;
                }
            }
            return s;
        }
        Vector256<double> vkx = Vector256.Create(kx), vky = Vector256.Create(ky), bx = Vector256.Create(vsbx), by = Vector256.Create(vsby), one = Vector256<double>.One;
        Span<double> terms = stackalloc double[6 * Lanes];
        for (int o = 0; o < count; o += Lanes)
        {
            Vector256<double> tau = Load(c.Tau, o), limit = Load(c.Limit, o);
            Vector256<double> dx = Load(c.D0X, o) + bx * tau, dy = Load(c.D0Y, o) + by * tau;
            Vector256<double> nx = vkx * dx / Load(c.Mx, o), ny = vky * dy / Load(c.My, o), u = Vector256.Sqrt(nx * nx + ny * ny);
            Vector256<double> over = Vector256.GreaterThan(u, limit);
            Vector256<double> scale = limit / u, hx = nx / u, hy = ny / u, cross = -scale * hx * hy;
            Vector256<double> kxdx = vkx * dx, kydy = vky * dy, taukx = tau * vkx, tauky = tau * vky;
            Vector256.ConditionalSelect(over, kxdx * scale, kxdx).CopyTo(terms);
            Vector256.ConditionalSelect(over, kydy * scale, kydy).CopyTo(terms[Lanes..]);
            Vector256.ConditionalSelect(over, taukx * scale * (one - hx * hx), taukx).CopyTo(terms[(2 * Lanes)..]);
            ((tau * Load(c.Ratio, o) * cross * vky) & over).CopyTo(terms[(3 * Lanes)..]);
            Vector256.ConditionalSelect(over, tauky * scale * (one - hy * hy), tauky).CopyTo(terms[(4 * Lanes)..]);
            ((tau * Load(c.InvRatio, o) * cross * vkx) & over).CopyTo(terms[(5 * Lanes)..]);
            int lanes = Math.Min(Lanes, count - o);
            for (int l = 0; l < lanes; l++)
            {
                s.SumX += terms[l];
                s.SumY += terms[Lanes + l];
                s.J00 += terms[2 * Lanes + l];
                s.J01 += terms[3 * Lanes + l];
                s.J11 += terms[4 * Lanes + l];
                s.J10 += terms[5 * Lanes + l];
            }
        }
        return s;
    }

    /// <summary>Éléments de la brosse d'une ligne au glissement final de la base (même contrat que <see cref="BandFinal"/>).</summary>
    internal static void StepFinal(StepCells c, int count, double kx, double ky, double vsbx, double vsby, double starY, bool vector)
    {
        if (!vector)
        {
            for (int k = 0; k < count; k++)
            {
                double tau = c.Tau[k], dx = c.D0X[k] + vsbx * tau, dy = c.D0Y[k] + vsby * tau;
                double nx = kx * dx / c.Mx[k], ny = ky * dy / c.My[k], u = Math.Sqrt(nx * nx + ny * ny);
                double deltaX = 0d, deltaY = 0d;
                if (u > 0d)
                {
                    double scale = Math.Min(1d, c.Limit[k] / u);
                    deltaX = dx * scale;
                    deltaY = dy * scale;
                }
                double fx = kx * deltaX, fy = ky * deltaY;
                c.U[k] = u; c.DeltaX[k] = deltaX; c.DeltaY[k] = deltaY; c.Fx[k] = fx; c.Fy[k] = fy;
                c.Moment[k] = c.Xh[k] * fy - (starY + deltaY) * fx;
            }
            return;
        }
        Vector256<double> vkx = Vector256.Create(kx), vky = Vector256.Create(ky), bx = Vector256.Create(vsbx), by = Vector256.Create(vsby);
        Vector256<double> one = Vector256<double>.One, star = Vector256.Create(starY);
        for (int o = 0; o < count; o += Lanes)
        {
            Vector256<double> tau = Load(c.Tau, o);
            Vector256<double> dx = Load(c.D0X, o) + bx * tau, dy = Load(c.D0Y, o) + by * tau;
            Vector256<double> nx = vkx * dx / Load(c.Mx, o), ny = vky * dy / Load(c.My, o), u = Vector256.Sqrt(nx * nx + ny * ny);
            Vector256<double> positive = Vector256.GreaterThan(u, Vector256<double>.Zero);
            Vector256<double> scale = MinWithOne(Load(c.Limit, o) / u, one);
            Vector256<double> deltaX = (dx * scale) & positive, deltaY = (dy * scale) & positive;
            Vector256<double> fx = vkx * deltaX, fy = vky * deltaY;
            u.CopyTo(c.U.AsSpan(o)); deltaX.CopyTo(c.DeltaX.AsSpan(o)); deltaY.CopyTo(c.DeltaY.AsSpan(o)); fx.CopyTo(c.Fx.AsSpan(o)); fy.CopyTo(c.Fy.AsSpan(o));
            (Load(c.Xh, o) * fy - (star + deltaY) * fx).CopyTo(c.Moment.AsSpan(o));
        }
    }

    /// <summary>Charge quatre valeurs consécutives à partir de <paramref name="offset"/> (la capacité des tampons est un multiple de quatre).</summary>
    [MethodImpl(MethodImplOptions.AggressiveInlining)]
    private static Vector256<double> Load(double[] values, int offset) =>
        Vector256.LoadUnsafe(ref MemoryMarshal.GetArrayDataReference(values), (nuint)offset);

    /// <summary><c>Math.Min(1, q)</c> par voie, y compris pour un NaN (qui se propage, comme dans <see cref="Math.Min(double, double)"/>).</summary>
    [MethodImpl(MethodImplOptions.AggressiveInlining)]
    private static Vector256<double> MinWithOne(Vector256<double> q, Vector256<double> one) =>
        Vector256.ConditionalSelect(Vector256.GreaterThanOrEqual(q, one), one, q);
}
