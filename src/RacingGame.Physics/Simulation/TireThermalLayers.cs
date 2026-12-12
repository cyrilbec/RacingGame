namespace RacingGame.Physics.Simulation;

/// <summary>
/// Thermique à couches du mode nouveau (contrat C5 du plan 107) : surface (une cellule par secteur et bande), masse (une température par
/// bande), carcasse, gaz. Un arbre : chaque cellule échange avec sa bande, les bandes avec la carcasse, la carcasse avec le gaz. Schéma
/// d'Euler linéairement implicite résolu par élimination directe des feuilles vers la racine : aucune itération, stable pour tout pas,
/// conservatif (<c>Σ C T</c> ne change que par l'air, la route et les puissances déclarées) et sans allocation sur le tas.
/// Les paramètres sont des estimations de simulation, pas des mesures.
/// </summary>
internal static class TireThermalLayers
{
    /// <summary>Capacités (J/°C) et conductances (W/°C) d'un pneu ; les conductances de cellule et de bande sont par élément.</summary>
    internal readonly record struct Parameters(
        double CellCapacity, double CellToBand, double BandCapacity, double BandToCarcass,
        double CarcassCapacity, double CarcassToAir, double CarcassToGas, double GasCapacity, double GasToAir);

    /// <summary>Part de la capacité de la gomme hors surface portée par la masse (le reste est la carcasse).</summary>
    internal const double MassShare = .5;
    /// <summary>Conductance masse vers carcasse, en multiple de la conductance surface vers masse.</summary>
    internal const double BandToCarcassFactor = 1.0;

    /// <summary>
    /// Intègre un pas de <paramref name="dt"/> secondes. <paramref name="cells"/> se répartit en parts égales entre les bandes.
    /// <paramref name="cellPower"/>, <paramref name="cellToAir"/> et <paramref name="cellToRoad"/> sont par cellule (W, W/°C, W/°C) ;
    /// <paramref name="bandPower"/> par bande (W).
    /// </summary>
    internal static void Step(Span<float> cells, Span<float> bands, ref float carcass, ref float gas, in Parameters p,
        ReadOnlySpan<double> cellPower, ReadOnlySpan<double> cellToAir, ReadOnlySpan<double> cellToRoad,
        ReadOnlySpan<double> bandPower, double airC, double roadC, double dt)
    {
        int perBand = cells.Length / bands.Length;
        double cellInv = p.CellCapacity / dt, bandInv = p.BandCapacity / dt;
        Span<double> alpha = stackalloc double[bands.Length], beta = stackalloc double[bands.Length];
        double carcassSource = 0d, carcassSink = 0d;
        for (int band = 0; band < bands.Length; band++)
        {
            double sumA = 0d, sumOneMinusB = 0d;
            for (int k = 0; k < perBand; k++)
            {
                int i = band * perBand + k;
                double d = cellInv + cellToAir[i] + cellToRoad[i] + p.CellToBand;
                sumA += (cellInv * cells[i] + cellPower[i] + cellToAir[i] * airC + cellToRoad[i] * roadC) / d;
                sumOneMinusB += 1d - p.CellToBand / d;
            }
            double dm = bandInv + p.CellToBand * sumOneMinusB + p.BandToCarcass;
            alpha[band] = (bandInv * bands[band] + bandPower[band] + p.CellToBand * sumA) / dm;
            beta[band] = p.BandToCarcass / dm;
            carcassSource += p.BandToCarcass * alpha[band];
            carcassSink += p.BandToCarcass * (1d - beta[band]);
        }
        double carcassInv = p.CarcassCapacity / dt, gasInv = p.GasCapacity / dt;
        double dc = carcassInv + carcassSink + p.CarcassToGas + p.CarcassToAir;
        double gamma = (carcassInv * carcass + carcassSource + p.CarcassToAir * airC) / dc, delta = p.CarcassToGas / dc;
        double dg = gasInv + p.CarcassToGas * (1d - delta) + p.GasToAir;
        double gasNext = (gasInv * gas + p.CarcassToGas * gamma + p.GasToAir * airC) / dg;
        double carcassNext = gamma + delta * gasNext;
        for (int band = 0; band < bands.Length; band++)
        {
            double bandNext = alpha[band] + beta[band] * carcassNext;
            for (int k = 0; k < perBand; k++)
            {
                int i = band * perBand + k;
                double d = cellInv + cellToAir[i] + cellToRoad[i] + p.CellToBand;
                cells[i] = (float)((cellInv * cells[i] + cellPower[i] + cellToAir[i] * airC + cellToRoad[i] * roadC + p.CellToBand * bandNext) / d);
            }
            bands[band] = (float)bandNext;
        }
        carcass = (float)carcassNext;
        gas = (float)gasNext;
    }
}
