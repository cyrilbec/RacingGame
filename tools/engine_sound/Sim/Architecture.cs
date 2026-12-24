using RacingGame.Audio;

namespace EngineSound.Sim;

public enum CylinderLayout { Inline, Vee, Flat }

public enum Crank { Even, Shared, Crossplane }

/// <summary>
/// Architectures génériques : nombre de cylindres, disposition, angle du V et vilebrequin donnent l'ordre d'allumage, les bancs
/// et les écarts entre allumages. Aucune valeur propre à une voiture.
/// </summary>
public static class Architecture
{
    public static readonly int[] Counts = [1, 2, 3, 4, 5, 6, 8, 10, 12, 16];

    private static int[] InlineOrder(int n) => n switch
    {
        1 => [1], 2 => [1, 2], 3 => [1, 3, 2], 4 => [1, 3, 4, 2], 5 => [1, 2, 4, 5, 3], 6 => [1, 5, 3, 6, 2, 4], 8 => [1, 6, 2, 5, 8, 3, 7, 4],
        _ => Enumerable.Range(0, n).Select(i => i % 2 == 0 ? i / 2 + 1 : n - i / 2).ToArray()
    };

    /// <summary>Copie de <paramref name="source"/> avec cette architecture ; les réglages de timbre sont gardés.</summary>
    public static EngineSynthSpec Apply(EngineSynthSpec source, int cylinders, CylinderLayout layout, double angleDeg, Crank crank)
    {
        EngineSynthSpec spec = Calibration.Copy(source);
        spec.CylinderPattern = [];
        spec.HeaderPattern = [];
        spec.FiringIntervals = [];
        if (layout == CylinderLayout.Inline || cylinders < 2 || cylinders % 2 != 0)
        {
            spec.FiringOrder = InlineOrder(cylinders);
            spec.BankOfCylinder = new int[cylinders];
            // Vilebrequin croisé en ligne : bicylindre calé à 270 degrés, quatre-cylindres à 90 degrés.
            if (crank == Crank.Crossplane && cylinders == 2) spec.FiringIntervals = [270, 450];
            if (crank == Crank.Crossplane && cylinders == 4) spec.FiringIntervals = [270, 180, 90, 180];
            // Manetons partagés : les pistons montent par paires.
            if (crank == Crank.Shared && cylinders == 2) spec.FiringIntervals = [180, 540];
            return Checked(spec);
        }

        int half = cylinders / 2;
        spec.BankAngleDeg = layout == CylinderLayout.Flat ? 180 : angleDeg;
        spec.BankOfCylinder = Enumerable.Range(0, cylinders).Select(i => i < half ? 0 : 1).ToArray();
        int[] order = InlineOrder(half), firing = new int[cylinders];
        // Vilebrequin croisé en V : deux allumages de suite reviennent sur le même banc, d'où le grondement.
        int[] banks = crank == Crank.Crossplane && cylinders % 8 == 0
            ? Enumerable.Range(0, cylinders).Select(i => new[] { 0, 1, 0, 0, 1, 0, 1, 1 }[i % 8]).ToArray()
            : Enumerable.Range(0, cylinders).Select(i => i % 2).ToArray();
        int[] used = new int[2];
        for (int i = 0; i < cylinders; i++) firing[i] = order[used[banks[i]]++] + banks[i] * half;
        spec.FiringOrder = firing;
        if (crank == Crank.Shared)
        {
            // Deux bielles par maneton : l'angle du V décale le second banc.
            double step = 720.0 / half, offset = (layout == CylinderLayout.Flat ? 180 : angleDeg) % step;
            if (cylinders == 2) offset = 360 - angleDeg;
            if (offset > 5 && offset < step - 5)
                spec.FiringIntervals = Enumerable.Range(0, cylinders).Select(i => i % 2 == 0 ? offset : step - offset).ToArray();
        }
        return Checked(spec);
    }

    private static EngineSynthSpec Checked(EngineSynthSpec spec)
    {
        spec.Validate();
        return spec;
    }
}
