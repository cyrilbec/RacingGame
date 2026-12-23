using System.Globalization;

namespace RacingGame.Harness;

/// <summary>Paramètre libre : valeur initiale (moyenne a priori), bornes physiques et écart type a priori.</summary>
public sealed record FitParameter(string Id, double Initial, double Min, double Max, double PriorSigma);

/// <summary>
/// Cible : valeur publique, incertitude (écart type) et indicateur « sourced » (garde-fou : jamais dégradée). <paramref name="HeldOut"/> : cible de contrôle,
/// mesurée et rapportée mais absente du coût et de l'information, pour déceler un surajustement ; la proposition est rejetée si le calage l'éloigne.
/// </summary>
public sealed record FitTarget(string Id, double Value, double Sigma, bool Sourced, bool HeldOut = false);

/// <summary>Réglages du moindres carrés régularisé.</summary>
public sealed record FitSettings
{
    public int MaxIterations { get; init; } = 15;

    /// <summary>Demi-pas des dérivées finies centrées, en fraction de l'écart type a priori.</summary>
    public double StepFraction { get; init; } = 0.3;

    /// <summary>Un paramètre dont les données retirent moins de cette part de la variance a priori n'est pas identifiable.</summary>
    public double IdentifiabilityThreshold { get; init; } = 0.25;

    /// <summary>Une cible sourced est dégradée si son écart normalisé augmente de plus que ceci (en écarts types) et dépasse <see cref="SourcedFloorSigma"/>.</summary>
    public double SourcedToleranceSigma { get; init; } = 0.1;

    /// <summary>Un écart de cible sourced sous ce seuil (en écarts types) reste dans son incertitude déclarée : jamais une dégradation (une cible exacte avant le calage n'est pas intouchable).</summary>
    public double SourcedFloorSigma { get; init; } = 0.5;

    /// <summary>Départs : le premier est la valeur initiale, les suivants la perturbent d'une loi normale semée par <see cref="Seed"/>.</summary>
    public int Starts { get; init; } = 1;

    public int Seed { get; init; } = 1;

    /// <summary>Fils pour les évaluations ; le résultat ne dépend pas de ce nombre.</summary>
    public int Threads { get; init; } = 1;

    public double Tolerance { get; init; } = 1e-8;

    /// <summary>Une cible de contrôle (hors calage) est dégradée si son écart augmente de plus que ceci, en écarts types, et dépasse 1 écart type.</summary>
    public double HeldOutToleranceSigma { get; init; } = 0.5;
}

/// <summary><see cref="Identifiable"/> faux : le paramètre est figé à sa valeur initiale (<see cref="After"/> = <see cref="Before"/>), jamais ajusté.</summary>
public sealed record FitParameterResult(string Id, double Before, double After, double PriorSigma, double PosteriorSigma,
    double InformationFraction, bool Identifiable, string Bound);

public sealed record FitTargetResult(string Id, double Value, double Sigma, bool Sourced, double MeasureBefore, double MeasureAfter,
    double ZBefore, double ZAfter, bool Degraded, bool HeldOut = false);

/// <summary>Combinaison de paramètres que les données ne déterminent pas (valeur propre de l'information des données, en unités de l'a priori).</summary>
public sealed record FitDirection(double Eigenvalue, double InformationFraction, IReadOnlyList<KeyValuePair<string, double>> Loadings);

public sealed record FitResult(IReadOnlyList<FitParameterResult> Parameters, IReadOnlyList<FitTargetResult> Targets, double CostBefore,
    double CostAfter, int Iterations, int Evaluations, bool Converged, IReadOnlyList<FitDirection> WeakDirections, IReadOnlyList<string> Violations)
{
    /// <summary>Effet d'un écart type a priori de chaque paramètre (ligne) sur chaque cible (colonne), en écarts types de la cible, au point final.</summary>
    public IReadOnlyList<IReadOnlyList<double>> Sensitivity { get; init; } = [];

    /// <summary>Alertes qui ne rejettent pas la proposition (paramètre identifiable à une borne).</summary>
    public IReadOnlyList<string> Warnings { get; init; } = [];

    /// <summary>Vrai si aucun garde-fou n'est violé : la proposition peut être écrite et appliquée.</summary>
    public bool Accepted => Violations.Count == 0;
}

/// <summary>
/// Moindres carrés pondérés régularisés par l'a priori (Levenberg-Marquardt, dérivées finies centrées). Variables réduites u = (θ - θ0) / s :
/// résidus (mesure - cible) / incertitude pour chaque cible, plus u pour chaque paramètre. Le résultat est déterministe et indépendant du nombre
/// de fils : les évaluations parallèles sont indépendantes et rangées par indice. Les incertitudes a posteriori sont celles de Laplace,
/// l'inverse de J^T J (données et a priori). Un paramètre que les cibles ne déterminent pas est FIGÉ à sa valeur initiale : on ne l'ajuste jamais,
/// et l'état évalué au rapport est exactement celui que la proposition écrit. Les cibles de contrôle (<see cref="FitTarget.HeldOut"/>) n'entrent ni dans
/// le coût ni dans l'information.
/// </summary>
public static class PublicFitSolver
{
    public static FitResult Solve(IReadOnlyList<FitParameter> parameters, IReadOnlyList<FitTarget> targets, Func<double[], double[]> measure, FitSettings settings)
    {
        ArgumentNullException.ThrowIfNull(parameters);
        ArgumentNullException.ThrowIfNull(targets);
        ArgumentNullException.ThrowIfNull(measure);
        ArgumentNullException.ThrowIfNull(settings);
        Validate(parameters, targets, settings);
        Problem problem = new(parameters, targets, measure, settings);

        double[] zero = new double[parameters.Count];
        double[] measuresBefore = problem.Evaluate(zero);
        if (measuresBefore.Any(value => !double.IsFinite(value)))
            throw new InvalidOperationException("Mesure non finie à la valeur initiale : " + string.Join(", ",
                targets.Where((_, i) => !double.IsFinite(measuresBefore[i])).Select(t => t.Id)));

        // Tri : seuls les paramètres que les cibles déterminent au point de départ sont libres ; les autres restent à leur valeur initiale.
        bool[] free = problem.Screen(problem.DataJacobian(zero, measuresBefore, null));
        Run best;
        Analysis analysis;
        for (int round = 0; ; round++)
        {
            problem.Free = free;
            best = problem.Optimize(zero, measuresBefore);
            for (int start = 1; start < settings.Starts; start++)
            {
                Random random = new(settings.Seed + start);
                double[] u = new double[parameters.Count];
                for (int j = 0; j < u.Length; j++)
                    u[j] = free[j] ? Math.Clamp(Gaussian(random) * 0.5, problem.Low[j], problem.High[j]) : 0.0;
                double[] m = problem.Evaluate(u);
                if (m.Any(value => !double.IsFinite(value))) continue;
                Run run = problem.Optimize(u, m);
                if (run.Cost < best.Cost) best = run;
            }
            analysis = problem.Analyse(best);
            bool[] still = free.Select((f, j) => f && analysis.Identifiable[j]).ToArray();
            if (still.SequenceEqual(free) || round >= parameters.Count) break;
            free = still; // un paramètre libre que l'optimum ne détermine plus est figé, et on recommence
        }
        return problem.Finish(best, analysis, measuresBefore, free);
    }

    private static double Gaussian(Random random)
    {
        double a = 1.0 - random.NextDouble(), b = random.NextDouble();
        return Math.Sqrt(-2.0 * Math.Log(a)) * Math.Cos(2.0 * Math.PI * b);
    }

    private static void Validate(IReadOnlyList<FitParameter> parameters, IReadOnlyList<FitTarget> targets, FitSettings settings)
    {
        if (parameters.Count == 0 || targets.Count == 0) throw new ArgumentException("Au moins un paramètre et une cible sont requis.");
        if (settings.Threads < 1 || settings.MaxIterations < 0 || settings.Starts < 1 || settings.StepFraction <= 0.0)
            throw new ArgumentException("Réglages invalides (fils, départs et pas positifs, itérations non négatives).");
        foreach (FitParameter p in parameters)
            if (!(p.PriorSigma > 0.0) || !(p.Min <= p.Initial) || !(p.Initial <= p.Max) || !(p.Min < p.Max))
                throw new ArgumentException($"Paramètre {p.Id} : bornes ou écart type a priori invalides.");
        foreach (FitTarget t in targets)
            if (!(t.Sigma > 0.0) || !double.IsFinite(t.Value)) throw new ArgumentException($"Cible {t.Id} : incertitude ou valeur invalide.");
    }

    private readonly record struct Run(double[] U, double[] Measures, double Cost, int Iterations, bool Converged);

    /// <summary>Information des cibles de calage au point final : jacobien complet, variance a posteriori, fraction retirée, statut identifiable.</summary>
    private sealed record Analysis(double[][] Jacobian, double[][] Information, double[][]? Covariance, double[] Fraction, bool[] Identifiable);

    private sealed class Problem
    {
        private readonly IReadOnlyList<FitParameter> _parameters;
        private readonly IReadOnlyList<FitTarget> _targets;
        private readonly Func<double[], double[]> _measure;
        private readonly FitSettings _settings;
        private readonly ParallelOptions _parallel;
        private readonly bool[] _active;
        private int _evaluations;

        public double[] Low { get; }

        public double[] High { get; }

        /// <summary>Paramètres ajustés ; les autres restent à leur valeur initiale.</summary>
        public bool[] Free { get; set; }

        public Problem(IReadOnlyList<FitParameter> parameters, IReadOnlyList<FitTarget> targets, Func<double[], double[]> measure, FitSettings settings)
        {
            _parameters = parameters;
            _targets = targets;
            _measure = measure;
            _settings = settings;
            _parallel = new ParallelOptions { MaxDegreeOfParallelism = settings.Threads };
            _active = targets.Select(t => !t.HeldOut).ToArray();
            Free = Enumerable.Repeat(true, parameters.Count).ToArray();
            Low = parameters.Select(p => (p.Min - p.Initial) / p.PriorSigma).ToArray();
            High = parameters.Select(p => (p.Max - p.Initial) / p.PriorSigma).ToArray();
        }

        public double[] Theta(double[] u)
        {
            double[] theta = new double[u.Length];
            for (int j = 0; j < u.Length; j++) theta[j] = _parameters[j].Initial + _parameters[j].PriorSigma * u[j];
            return theta;
        }

        public double[] Evaluate(double[] u)
        {
            Interlocked.Increment(ref _evaluations);
            double[] result = _measure(Theta(u));
            if (result.Length != _targets.Count) throw new InvalidOperationException("Le nombre de mesures ne correspond pas au nombre de cibles.");
            return result;
        }

        public double Cost(double[] u, double[] measures)
        {
            double sum = 0.0;
            for (int i = 0; i < measures.Length; i++)
            {
                if (!_active[i]) continue;
                if (!double.IsFinite(measures[i])) return double.PositiveInfinity;
                double r = (measures[i] - _targets[i].Value) / _targets[i].Sigma;
                sum += r * r;
            }
            foreach (double value in u) sum += value * value;
            return 0.5 * sum;
        }

        /// <summary>
        /// Jacobien des résidus de données en variables réduites (lignes : cibles, colonnes : paramètres), par différences centrées de pas <see cref="FitSettings.StepFraction"/>
        /// (ramené à la borne la plus proche). Les mesures de simulation sont en escalier à petite échelle (enveloppe d'adhérence mesurée à 1 000 Hz, seuils de
        /// régime) : un pas de 1 % de σ ne voit parfois aucune variation, ou une variation trois fois trop forte. Colonnes de <paramref name="columns"/>
        /// (toutes si <c>null</c>) évaluées en parallèle ; les autres sont nulles. Le jacobien au point de départ est gardé en cache.
        /// </summary>
        public double[][] DataJacobian(double[] u, double[] measures, bool[]? columns)
        {
            int n = u.Length, m = measures.Length;
            bool atStart = u.All(value => value == 0.0);
            if (atStart && _startJacobian is { } cached)
                return cached.Select(row => row.Select((value, j) => columns is null || columns[j] ? value : 0.0).ToArray()).ToArray();
            double[][] columnValues = new double[n][];
            double[][] plus = new double[n][], minus = new double[n][];
            double[] stepUp = new double[n], stepDown = new double[n];
            List<int> work = [];
            for (int j = 0; j < n; j++)
            {
                columnValues[j] = new double[m];
                if (columns is not null && !columns[j]) continue;
                double h = Math.Min(_settings.StepFraction, 0.5 * (High[j] - Low[j]));
                stepUp[j] = Math.Min(h, High[j] - u[j]);
                stepDown[j] = Math.Min(h, u[j] - Low[j]);
                if (stepUp[j] + stepDown[j] <= 0.0) continue;
                work.Add(2 * j);
                work.Add(2 * j + 1);
            }
            Parallel.For(0, work.Count, _parallel, k =>
            {
                int j = work[k] / 2;
                bool up = work[k] % 2 == 0;
                double[] shifted = (double[])u.Clone();
                shifted[j] += up ? stepUp[j] : -stepDown[j];
                if ((up ? stepUp[j] : stepDown[j]) <= 0.0) return;
                double[] other = Evaluate(shifted);
                if (up) plus[j] = other; else minus[j] = other;
            });
            for (int j = 0; j < n; j++)
            {
                double width = (plus[j] is null ? 0.0 : stepUp[j]) + (minus[j] is null ? 0.0 : stepDown[j]);
                if (width <= 0.0) continue;
                for (int i = 0; i < m; i++)
                {
                    double high = plus[j] is null ? measures[i] : plus[j][i], low = minus[j] is null ? measures[i] : minus[j][i];
                    columnValues[j][i] = double.IsFinite(high) && double.IsFinite(low) ? (high - low) / (width * _targets[i].Sigma) : 0.0;
                }
            }
            double[][] jacobian = new double[m][];
            for (int i = 0; i < m; i++)
            {
                jacobian[i] = new double[n];
                for (int j = 0; j < n; j++) jacobian[i][j] = columnValues[j][i];
            }
            if (atStart && columns is null) _startJacobian = jacobian;
            return jacobian;
        }

        private double[][]? _startJacobian;

        private double[][] InformationOf(double[][] jacobian)
        {
            int n = _parameters.Count;
            double[][] information = PublicFitMatrix.Zeros(n);
            for (int i = 0; i < jacobian.Length; i++)
            {
                if (!_active[i]) continue;
                for (int j = 0; j < n; j++)
                    for (int k = 0; k < n; k++) information[j][k] += jacobian[i][j] * jacobian[i][k];
            }
            return information;
        }

        /// <summary>Paramètres que les cibles déterminent au moins du seuil d'identifiabilité (variance a priori retirée), d'après le jacobien <paramref name="jacobian"/>.</summary>
        public bool[] Screen(double[][] jacobian) => Analyse(jacobian).Identifiable;

        public Analysis Analyse(Run run) => Analyse(DataJacobian(run.U, run.Measures, null));

        private Analysis Analyse(double[][] jacobian)
        {
            int n = _parameters.Count;
            double[][] information = InformationOf(jacobian);
            double[][] posteriorMatrix = PublicFitMatrix.Identity(n);
            for (int j = 0; j < n; j++)
                for (int k = 0; k < n; k++) posteriorMatrix[j][k] += information[j][k];
            double[][]? covariance = PublicFitMatrix.Inverse(posteriorMatrix);
            double[] fraction = new double[n];
            bool[] identifiable = new bool[n];
            for (int j = 0; j < n; j++)
            {
                fraction[j] = 1.0 - (covariance is null ? 1.0 : Math.Clamp(covariance[j][j], 0.0, 1.0));
                identifiable[j] = information[j][j] > 0.0 && fraction[j] >= _settings.IdentifiabilityThreshold;
            }
            return new Analysis(jacobian, information, covariance, fraction, identifiable);
        }

        public Run Optimize(double[] start, double[] startMeasures)
        {
            int n = start.Length, m = startMeasures.Length;
            double[] u = (double[])start.Clone(), measures = startMeasures;
            double cost = Cost(u, measures), lambda = 1e-2;
            int iterations = 0;
            bool converged = false;
            double[] factors = [0.1, 1.0, 10.0];
            for (; iterations < _settings.MaxIterations; iterations++)
            {
                double[][] jacobian = DataJacobian(u, measures, Free);
                double[][] normal = PublicFitMatrix.Identity(n);
                double[] gradient = (double[])u.Clone();
                for (int i = 0; i < m; i++)
                {
                    if (!_active[i]) continue;
                    double r = (measures[i] - _targets[i].Value) / _targets[i].Sigma;
                    for (int j = 0; j < n; j++)
                    {
                        gradient[j] += jacobian[i][j] * r;
                        for (int k = 0; k < n; k++) normal[j][k] += jacobian[i][j] * jacobian[i][k];
                    }
                }
                double[][] trialU = new double[factors.Length][];
                double[][] trialMeasures = new double[factors.Length][];
                double[] trialCost = new double[factors.Length];
                int best = -1;
                for (int attempt = 0; attempt < 4 && best < 0; attempt++)
                {
                    Array.Clear(trialU);
                    Array.Clear(trialMeasures);
                    Array.Fill(trialCost, double.PositiveInfinity);
                    double baseLambda = lambda;
                    Parallel.For(0, factors.Length, _parallel, k =>
                    {
                        double damping = baseLambda * factors[k];
                        double[][] damped = new double[n][];
                        for (int j = 0; j < n; j++)
                        {
                            damped[j] = (double[])normal[j].Clone();
                            damped[j][j] += damping * normal[j][j];
                        }
                        double[] negativeGradient = gradient.Select(g => -g).ToArray();
                        double[]? step = PublicFitMatrix.Solve(damped, negativeGradient);
                        if (step is null) return;
                        double[] candidate = new double[n];
                        bool moved = false;
                        for (int j = 0; j < n; j++)
                        {
                            candidate[j] = Free[j] ? Math.Clamp(u[j] + step[j], Low[j], High[j]) : u[j];
                            moved |= candidate[j] != u[j];
                        }
                        if (!moved) return;
                        trialU[k] = candidate;
                        trialMeasures[k] = Evaluate(candidate);
                        trialCost[k] = Cost(candidate, trialMeasures[k]);
                    });
                    for (int k = 0; k < factors.Length; k++)
                        if (trialU[k] is not null && trialCost[k] < cost && (best < 0 || trialCost[k] < trialCost[best])) best = k;
                    if (best < 0)
                    {
                        if (trialU.All(candidate => candidate is null)) break;
                        lambda *= 100.0;
                    }
                }
                if (best < 0) { converged = true; break; }
                double decrease = (cost - trialCost[best]) / Math.Max(cost, 1e-300);
                lambda = Math.Max(lambda * factors[best] * 0.3, 1e-9);
                u = trialU[best];
                measures = trialMeasures[best];
                cost = trialCost[best];
                if (decrease < _settings.Tolerance) { converged = true; iterations++; break; }
            }
            return new Run(u, measures, cost, iterations, converged);
        }

        public FitResult Finish(Run run, Analysis analysis, double[] measuresBefore, bool[] free)
        {
            int n = _parameters.Count, m = _targets.Count;
            double[] theta = Theta(run.U);
            double[][] covariance = analysis.Covariance ?? PublicFitMatrix.Identity(n);

            List<FitParameterResult> parameterResults = [];
            List<string> violations = [], warnings = [];
            for (int j = 0; j < n; j++)
            {
                FitParameter p = _parameters[j];
                double variance = analysis.Covariance is null ? 1.0 : Math.Clamp(covariance[j][j], 0.0, 1.0);
                bool identifiable = free[j] && analysis.Identifiable[j];
                string bound = run.U[j] <= Low[j] + 1e-9 ? "min" : run.U[j] >= High[j] - 1e-9 ? "max" : "";
                if (theta[j] < p.Min - 1e-12 || theta[j] > p.Max + 1e-12)
                    violations.Add(string.Create(CultureInfo.InvariantCulture, $"paramètre {p.Id} hors bornes : {theta[j]:G6} pour [{p.Min:G6} ; {p.Max:G6}]"));
                if (identifiable && bound.Length > 0 && Math.Abs(run.U[j]) > 1e-9)
                    warnings.Add(string.Create(CultureInfo.InvariantCulture, $"paramètre {p.Id} à la borne {bound} ({theta[j]:G6}) : le modèle ne colle pas sans sortir de la plage physique, ou un autre paramètre compense"));
                parameterResults.Add(new FitParameterResult(p.Id, p.Initial, theta[j], p.PriorSigma, p.PriorSigma * Math.Sqrt(variance), analysis.Fraction[j], identifiable, bound));
            }

            List<FitTargetResult> targetResults = [];
            for (int i = 0; i < m; i++)
            {
                FitTarget t = _targets[i];
                double zBefore = Math.Abs(measuresBefore[i] - t.Value) / t.Sigma, zAfter = Math.Abs(run.Measures[i] - t.Value) / t.Sigma;
                bool degraded = t.HeldOut ? zAfter > zBefore + _settings.HeldOutToleranceSigma && zAfter > 1.0
                    : t.Sourced && zAfter > zBefore + _settings.SourcedToleranceSigma && zAfter > _settings.SourcedFloorSigma;
                if (degraded)
                    violations.Add(string.Create(CultureInfo.InvariantCulture, $"cible {(t.HeldOut ? "de contrôle (hors calage)" : "sourced")} {t.Id} dégradée : écart {zBefore:F2} σ avant, {zAfter:F2} σ après"));
                targetResults.Add(new FitTargetResult(t.Id, t.Value, t.Sigma, t.Sourced, measuresBefore[i], run.Measures[i], zBefore, zAfter, degraded, t.HeldOut));
            }
            if (analysis.Covariance is null) violations.Add("information singulière : incertitudes a posteriori non calculables");

            List<FitDirection> weak = [];
            (double[] values, double[][] vectors) = PublicFitMatrix.EigenSymmetric(analysis.Information);
            for (int rank = 0; rank < n; rank++)
            {
                double value = Math.Max(values[rank], 0.0), fraction = value / (1.0 + value);
                if (fraction >= _settings.IdentifiabilityThreshold) continue;
                List<KeyValuePair<string, double>> loadings = [];
                for (int j = 0; j < n; j++)
                    if (Math.Abs(vectors[j][rank]) >= 0.2) loadings.Add(new(_parameters[j].Id, vectors[j][rank]));
                loadings.Sort((a, b) => Math.Abs(b.Value).CompareTo(Math.Abs(a.Value)));
                weak.Add(new FitDirection(value, fraction, loadings));
            }
            IReadOnlyList<double>[] sensitivity = Enumerable.Range(0, n).Select(j => (IReadOnlyList<double>)Enumerable.Range(0, m).Select(i => analysis.Jacobian[i][j]).ToArray()).ToArray();
            double costBefore = Cost(new double[n], measuresBefore);
            return new FitResult(parameterResults, targetResults, costBefore, run.Cost, run.Iterations, _evaluations, run.Converged, weak, violations)
            {
                Sensitivity = sensitivity,
                Warnings = warnings,
            };
        }
    }
}
