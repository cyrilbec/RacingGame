using System.Text;
using RacingGame.Physics.Components.Chassis;

namespace RacingGame.Physics.Contracts;

/// <summary>
/// Révision du mode de calcul « nouveau » (bloc <c>physicsModel</c> du manifeste, plan 108). À incrémenter quand une empreinte de
/// <c>fingerprints/solver-m1.json</c> change volontairement ; indépendante de <see cref="SolverRevision.Current"/>, qui ne bouge que
/// si une empreinte du mode historique change.
/// </summary>
public static class PhysicsModelRevision
{
    public const int Current = 25;

    /// <summary>Fréquence des adversaires du mode nouveau (Hz) ; un adversaire avance au plus à la fréquence du joueur.</summary>
    public const int OpponentHz = 550;

    /// <summary>Éléments de la brosse discrétisée du joueur (contrat-brosse, « Réglé par le prototype »).</summary>
    public const int ElementCount = 32;

    /// <summary>Éléments de la brosse discrétisée des adversaires (repli de coût du plan 123, prompt 07 ; écart de MzRatio à 32 éléments : 0,0199 au plus).</summary>
    public const int OpponentElementCount = 10;

    /// <summary>Révision portée par une voiture historique (sans bloc).</summary>
    public const int Historical = 0;
}

/// <summary>Une voiture de la grille (joueur d'abord) et la révision de son mode : 0 pour l'historique.</summary>
public readonly record struct PhysicsModelCar(string VehicleId, int Revision);

/// <summary>
/// Identité du mode de calcul d'une session, portée par l'en-tête du rejeu et par les fichiers de trajectoire optimale :
/// <c>legacy</c> si la grille est entièrement historique, sinon <c>m&lt;révision&gt;|opp=&lt;Hz&gt;|&lt;idVoiture&gt;:&lt;révision&gt;,…</c>
/// en ordre de grille, joueur d'abord (une voiture historique de la grille porte la révision 0).
/// </summary>
public static class PhysicsModelSignature
{
    public const string Legacy = "legacy";

    public static string Build(IReadOnlyList<PhysicsModelCar> grid)
    {
        ArgumentNullException.ThrowIfNull(grid);
        bool any = false;
        foreach (PhysicsModelCar car in grid) any |= car.Revision != PhysicsModelRevision.Historical;
        if (!any) return Legacy;
        StringBuilder text = new();
        text.Append('m').Append(PhysicsModelRevision.Current).Append("|opp=").Append(PhysicsModelRevision.OpponentHz).Append('|');
        for (int i = 0; i < grid.Count; i++)
        {
            if (i > 0) text.Append(',');
            text.Append(grid[i].VehicleId).Append(':').Append(grid[i].Revision);
        }
        return text.ToString();
    }
}

/// <summary>Optionnel : un solveur qui déclare le mode de calcul de sa voiture (absent = historique).</summary>
public interface IPhysicsModelSource
{
    /// <summary>Révision du bloc <c>physicsModel</c> de la voiture, 0 pour le mode historique.</summary>
    int PhysicsModelRevision { get; }
}

/// <summary>Producteur des tables de cinématique du mode nouveau.</summary>
public enum PhysicsModelSuspensionProducer : byte
{
    /// <summary>Bloc <c>suspension</c> absent : suspension historique.</summary>
    Historical = 0,
    /// <summary>Tables issues des points durs de <c>physics.suspension.*.kinematics</c>.</summary>
    Tables = 1,
    /// <summary>Tables des deux essieux et au moins un essieu lié (<c>kinematics.linked</c> : poutre de torsion ou pont rigide).</summary>
    Linkage = 2
}

/// <summary>Paramètres d'un essieu du bloc <c>physicsModel</c> (unités SI ; les dérivées ne se saisissent jamais).</summary>
public sealed class PhysicsModelAxleSpecs
{
    /// <summary>Raideur de brosse longitudinale <c>c_px</c> (N/m²).</summary>
    public float BrushStiffnessLongitudinalNPerM2 { get; init; }
    /// <summary>Raideur de brosse latérale <c>c_py</c> (N/m²).</summary>
    public float BrushStiffnessLateralNPerM2 { get; init; }
    /// <summary>Raideur de carcasse longitudinale <c>c_x</c> (N/m).</summary>
    public float CarcassLongitudinalStiffnessNPerM { get => _carcassLongitudinalStiffness; init => _carcassLongitudinalStiffness = value; }
    private float _carcassLongitudinalStiffness;
    /// <summary>Raideur de carcasse latérale <c>c_y</c> (N/m).</summary>
    public float CarcassLateralStiffnessNPerM { get; init; }
    /// <summary>Raideur de torsion de carcasse <c>c_ψ</c> (N·m/rad).</summary>
    public float CarcassTorsionalStiffnessNmPerRad { get; init; }
    /// <summary>Non-linéarité radiale <c>k_2</c> (1/m) ; null = absente.</summary>
    public float? RadialNonlinearityPerM { get; init; }
    /// <summary>Poussée de carrossage <c>C_γ</c> (1/rad) ; null = absente.</summary>
    public float? CamberThrustPerRad { get; init; }
    /// <summary>Bras du couple de carrossage <c>k_γ</c> (m) : <c>M_z = ∓ k_γ γ F_z (1 − saturation)</c> ; null = absent.
    /// Internal : l'empreinte des contrats ne lit que les membres publics.</summary>
    internal float? CamberAligningMomentArmMeters { get; init; }
    /// <summary>Carrossage optimal <c>γ_opt</c> (rad) ; null = absent.</summary>
    public float? CamberOptimumRad { get; init; }
    /// <summary>Courbure <c>k_γ</c> (1/rad²) ; null = absente.</summary>
    public float? CamberCurvaturePerRad2 { get; init; }
    /// <summary>Frein à l'intérieur du train (réaction au châssis) ; null = non précisé.</summary>
    public bool? BrakeInboard { get; init; }

    // Compliance des silentblocs (C5, prompt 12 du plan 109). Internal : l'empreinte par réflexion des contrats ne liste que les membres publics.
    /// <summary>Ouverture du pincement par newton d'effort latéral vers l'intérieur <c>C_t</c> (rad/N) ; 0 = rigide.</summary>
    internal float MountToeLateralRadPerN { get; init; }
    /// <summary>Pincement par newton d'effort longitudinal (rad/N, signé).</summary>
    internal float MountToeLongitudinalRadPerN { get; init; }
    /// <summary>Carrossage (haut vers l'extérieur) par newton d'effort latéral vers l'intérieur (rad/N, signé).</summary>
    internal float MountCamberLateralRadPerN { get; init; }
    /// <summary>Recul du moyeu vers l'arrière par newton de freinage (m/N, signé).</summary>
    internal float MountSetbackLongitudinalMPerN { get; init; }
    /// <summary>Constante de temps <c>τ_c</c> de la compliance (s).</summary>
    internal float MountTimeConstantSeconds { get; init; } = (float)Components.Chassis.MountComplianceDynamics.DefaultTau;

    // Pression du pneu (MF-Tyre 6.1, plan 123, contrat-pression). Internal : l'empreinte des contrats ne lit que les membres publics.
    /// <summary>Facteur de raideur radiale <c>p_fz1</c> (plage 0 à 1).</summary>
    internal float PressureRadialStiffnessFactor { get; init; }
    /// <summary>Facteur de raideur de carcasse longitudinale <c>p_cfx3</c> (plage -1 à 2).</summary>
    internal float PressureCarcassLongitudinalFactor { get; init; }
    /// <summary>Facteur de raideur de carcasse latérale <c>p_cfy3</c> (plage -1 à 2).</summary>
    internal float PressureCarcassLateralFactor { get; init; }
    /// <summary>Terme linéaire de μ longitudinal <c>p_px3</c> (plage -1 à 1).</summary>
    internal float PressureGripLongitudinalLinear { get; init; }
    /// <summary>Terme quadratique de μ longitudinal <c>p_px4</c> (plage -1 à 1).</summary>
    internal float PressureGripLongitudinalQuadratic { get; init; }
    /// <summary>Terme linéaire de μ latéral <c>p_py3</c> (plage -1 à 1).</summary>
    internal float PressureGripLateralLinear { get; init; }
    /// <summary>Terme quadratique de μ latéral <c>p_py4</c> (plage -1 à 1).</summary>
    internal float PressureGripLateralQuadratic { get; init; }

    // Ceinture du pneu (anneau rigide, Pacejka chap. 9). Internal : l'empreinte des contrats ne lit que les membres publics.
    /// <summary>Ceinture de l'essieu (clé <c>belt</c>) ; null = absente, pneu sans dynamique de ceinture.</summary>
    internal Components.Tires.TireBeltSpecs? Belt { get => _belt; init => _belt = value; }
    private Components.Tires.TireBeltSpecs? _belt;

    /// <summary>Copie de l'essieu avec une autre ceinture (null : sans ceinture), pour les essais de l'absence de la clé.</summary>
    internal PhysicsModelAxleSpecs WithBelt(Components.Tires.TireBeltSpecs? belt)
    {
        PhysicsModelAxleSpecs copy = (PhysicsModelAxleSpecs)MemberwiseClone();
        copy._belt = belt;
        return copy;
    }

    /// <summary>Copie de l'essieu dont la raideur de carcasse longitudinale vaut <paramref name="value"/> (N/m) : le solveur y retire la part de souplesse portée par la ceinture.</summary>
    internal PhysicsModelAxleSpecs WithCarcassLongitudinalStiffness(float value)
    {
        PhysicsModelAxleSpecs copy = (PhysicsModelAxleSpecs)MemberwiseClone();
        copy._carcassLongitudinalStiffness = value;
        return copy;
    }

    // Empreinte en largeur et adhérence locale (deuxième vague, chantier « empreinte »). Internal : l'empreinte des contrats ne lit que les membres publics.
    /// <summary>Empreinte en bandes (<c>contactPatch</c>) ; null = une seule ligne, calcul historique du mode nouveau.</summary>
    internal PhysicsModelContactPatchSpecs? ContactPatch { get; init; }
    /// <summary>Adhérence locale par élément (<c>localFriction</c>) ; null = chute commune g(v) et facteur de température global.</summary>
    internal PhysicsModelLocalFrictionSpecs? LocalFriction { get; init; }

    internal Components.Chassis.MountComplianceCoefficients MountCompliance => new(MountToeLateralRadPerN, MountToeLongitudinalRadPerN,
        MountCamberLateralRadPerN, MountSetbackLongitudinalMPerN, MountTimeConstantSeconds);
}

/// <summary>Mode de calcul « nouveau » d'une voiture, lu du bloc <c>physicsModel</c> de son manifeste (null = historique).</summary>
public sealed class PhysicsModelSpecs
{
    /// <summary>Révision du bloc, au plus <see cref="PhysicsModelRevision.Current"/>.</summary>
    public int Revision { get; init; }
    public required PhysicsModelAxleSpecs Front { get => _front; init => _front = value; }
    public required PhysicsModelAxleSpecs Rear { get => _rear; init => _rear = value; }
    private PhysicsModelAxleSpecs _front = null!, _rear = null!;

    /// <summary>Copie du bloc avec d'autres essieux (le solveur retire de la carcasse longitudinale la part portée par la ceinture).</summary>
    internal PhysicsModelSpecs WithAxles(PhysicsModelAxleSpecs front, PhysicsModelAxleSpecs rear)
    {
        PhysicsModelSpecs copy = (PhysicsModelSpecs)MemberwiseClone();
        copy._front = front;
        copy._rear = rear;
        return copy;
    }
    public PhysicsModelSuspensionProducer SuspensionProducer { get; init; }
}
