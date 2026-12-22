namespace RacingGame.Harness;

/// <summary>Algèbre dense minimale pour le calage sur données publiques (<see cref="PublicFitSolver"/>) : systèmes, inverse et valeurs propres de petites matrices symétriques.</summary>
internal static class PublicFitMatrix
{
    public static double[][] Zeros(int n)
    {
        double[][] matrix = new double[n][];
        for (int i = 0; i < n; i++) matrix[i] = new double[n];
        return matrix;
    }

    public static double[][] Identity(int n)
    {
        double[][] matrix = Zeros(n);
        for (int i = 0; i < n; i++) matrix[i][i] = 1.0;
        return matrix;
    }

    /// <summary>Résout <c>a x = b</c> par élimination de Gauss à pivot partiel ; <c>null</c> si la matrice est singulière.</summary>
    public static double[]? Solve(double[][] a, double[] b)
    {
        int n = b.Length;
        double[][] work = new double[n][];
        for (int i = 0; i < n; i++)
        {
            work[i] = new double[n + 1];
            Array.Copy(a[i], work[i], n);
            work[i][n] = b[i];
        }
        if (!Eliminate(work, n, n + 1)) return null;
        double[] x = new double[n];
        for (int i = 0; i < n; i++) x[i] = work[i][n];
        return x;
    }

    /// <summary>Inverse de <paramref name="a"/> par Gauss-Jordan ; <c>null</c> si la matrice est singulière.</summary>
    public static double[][]? Inverse(double[][] a)
    {
        int n = a.Length;
        double[][] work = new double[n][];
        for (int i = 0; i < n; i++)
        {
            work[i] = new double[2 * n];
            Array.Copy(a[i], work[i], n);
            work[i][n + i] = 1.0;
        }
        if (!Eliminate(work, n, 2 * n)) return null;
        double[][] inverse = Zeros(n);
        for (int i = 0; i < n; i++)
            for (int j = 0; j < n; j++) inverse[i][j] = work[i][n + j];
        return inverse;
    }

    /// <summary>Gauss-Jordan sur les <paramref name="n"/> premières colonnes d'un système augmenté de <paramref name="columns"/> colonnes.</summary>
    private static bool Eliminate(double[][] work, int n, int columns)
    {
        for (int col = 0; col < n; col++)
        {
            int pivot = col;
            for (int row = col + 1; row < n; row++)
                if (Math.Abs(work[row][col]) > Math.Abs(work[pivot][col])) pivot = row;
            if (Math.Abs(work[pivot][col]) < 1e-300) return false;
            (work[col], work[pivot]) = (work[pivot], work[col]);
            double divisor = work[col][col];
            for (int k = 0; k < columns; k++) work[col][k] /= divisor;
            for (int row = 0; row < n; row++)
            {
                if (row == col) continue;
                double factor = work[row][col];
                if (factor == 0.0) continue;
                for (int k = 0; k < columns; k++) work[row][k] -= factor * work[col][k];
            }
        }
        return true;
    }

    /// <summary>Valeurs et vecteurs propres d'une matrice symétrique par la méthode de Jacobi ; les vecteurs sont les colonnes de <c>Vectors</c>, valeurs en ordre croissant.</summary>
    public static (double[] Values, double[][] Vectors) EigenSymmetric(double[][] symmetric)
    {
        int n = symmetric.Length;
        double[][] a = new double[n][];
        for (int i = 0; i < n; i++) a[i] = (double[])symmetric[i].Clone();
        double[][] v = Identity(n);
        for (int sweep = 0; sweep < 60; sweep++)
        {
            double off = 0.0;
            for (int i = 0; i < n; i++)
                for (int j = i + 1; j < n; j++) off += a[i][j] * a[i][j];
            if (off < 1e-24) break;
            for (int p = 0; p < n - 1; p++)
            {
                for (int q = p + 1; q < n; q++)
                {
                    if (Math.Abs(a[p][q]) < 1e-300) continue;
                    double theta = (a[q][q] - a[p][p]) / (2.0 * a[p][q]);
                    double t = Math.Sign(theta == 0.0 ? 1.0 : theta) / (Math.Abs(theta) + Math.Sqrt(theta * theta + 1.0));
                    double c = 1.0 / Math.Sqrt(t * t + 1.0), s = t * c;
                    for (int k = 0; k < n; k++)
                    {
                        double akp = a[k][p], akq = a[k][q];
                        a[k][p] = c * akp - s * akq;
                        a[k][q] = s * akp + c * akq;
                    }
                    for (int k = 0; k < n; k++)
                    {
                        double apk = a[p][k], aqk = a[q][k];
                        a[p][k] = c * apk - s * aqk;
                        a[q][k] = s * apk + c * aqk;
                    }
                    for (int k = 0; k < n; k++)
                    {
                        double vkp = v[k][p], vkq = v[k][q];
                        v[k][p] = c * vkp - s * vkq;
                        v[k][q] = s * vkp + c * vkq;
                    }
                }
            }
        }
        int[] order = Enumerable.Range(0, n).OrderBy(i => a[i][i]).ThenBy(i => i).ToArray();
        double[] values = new double[n];
        double[][] vectors = Zeros(n);
        for (int rank = 0; rank < n; rank++)
        {
            values[rank] = a[order[rank]][order[rank]];
            for (int k = 0; k < n; k++) vectors[k][rank] = v[k][order[rank]];
        }
        return (values, vectors);
    }
}
