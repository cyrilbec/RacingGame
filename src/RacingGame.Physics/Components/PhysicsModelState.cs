using RacingGame.Physics.Threading;
using RacingGame.Physics.Components.Tires;

namespace RacingGame.Physics.Components;

/// <summary>
/// États du mode de calcul « nouveau » d'une voiture (contrat C2 du plan 107) : un tableau plat par état, préalloué à la composition,
/// remis à sa valeur initiale par <see cref="Reset"/> et sauvegardé par le snapshot du solveur. Une voiture historique n'en porte pas
/// (le solveur garde alors <c>null</c> : aucune lecture, aucun calcul, mêmes bits). Les écrivains sont ceux du contrat :
/// débattement et vitesse de roue (intégration, étape 9), déflexion et torsion de carcasse, compliance de silentbloc (tangent,
/// étape 4), sous-cadence (étape 11). Les prompts 03 à 05 y branchent leurs calculs ; ce composant n'en contient aucun.
/// </summary>
internal sealed class PhysicsModelState(int revision, int brushRibs = 1, bool laneSlipHeating = false)
{
    private const int Magic = 0x32534D50; // « PMS2 », écrit au début du bloc : une voiture historique le reconnaît et refuse.

    public int Revision { get; } = revision;

    /// <summary>Bandes de l'empreinte portées par l'état de brosse (1 à 7) : le plus grand <c>contactPatch.ribs</c> des deux essieux, 1 sans empreinte en largeur et pour les adversaires.</summary>
    public int BrushRibs { get; } = Math.Clamp(brushRibs, 1, Contracts.PhysicsModelContactPatchSpecs.MaxRibs);

    /// <summary>Vrai si l'état porte l'énergie de glissement par bande thermique (<see cref="TireLaneSlipJoules"/>).</summary>
    public bool HasLaneSlipHeating { get; } = laneSlipHeating;

    /// <summary>Débattement <c>q</c> de chaque roue (m, compression positive en bosse).</summary>
    public readonly float[] WheelTravelMeters = new float[4];
    /// <summary>Vitesse de débattement <c>q̇</c> (m/s).</summary>
    public readonly float[] WheelTravelRateMps = new float[4];
    /// <summary>Déflexion de carcasse <c>e = (e_x, e_y)</c> par roue (m) : indices <c>2 × roue</c> et <c>2 × roue + 1</c>.</summary>
    public readonly float[] CarcassDeflectionMeters = new float[8];
    /// <summary>Torsion de carcasse <c>ψ</c> (rad).</summary>
    public readonly float[] CarcassTwistRadians = new float[4];
    /// <summary>Compliance de silentbloc par roue <c>δ = (Δpincement, Δcarrossage, recul)</c> (rad, rad, m) : indices <c>3 × roue</c> à <c>3 × roue + 2</c>.</summary>
    public readonly float[] MountCompliance = new float[12];
    /// <summary>Diagnostic : bit <c>1 &lt;&lt; roue</c> levé si la compliance de cette roue a saturé à son dernier pas (non sauvegardé, recalculé à chaque pas).</summary>
    public int MountComplianceSaturationMask;
    /// <summary>Température de masse de la gomme (°C), une par bande et par roue : indices <c>3 × roue</c> à <c>3 × roue + 2</c>.</summary>
    public readonly float[] TireMassTemperatureC = new float[12];
    /// <summary>Température de jante (°C), une par roue : <c>T_jante</c> de C5, nœud qui échange avec la carcasse (G_j) et l'air.</summary>
    public readonly float[] TireRimTemperatureC = new float[4];
    /// <summary>Grandeurs accumulées à chaque pas et consommées par l'étape 11 (voir <see cref="TireAccumulator"/>), <see cref="TireAccumulator.Stride"/> par roue.</summary>
    public readonly float[] TireAccumulated = new float[4 * TireAccumulator.Stride];
    /// <summary>Temps accumulé de la sous-cadence thermique, usure, plats et salissure (s).</summary>
    public double SubRateSeconds;
    /// <summary>Phase de la sous-cadence en ticks de session (0 à N − 1) : <c>indice de grille mod N</c>, posée par <c>SetTireSubRatePhase</c>.</summary>
    public int SubRatePhase;

    /// <summary>Déflexion des éléments de brosse par roue (plan 123) : <c>2 × MaxElements × BrushRibs</c> flottants par roue, la bande <c>b</c> à partir de <c>b × 2 × MaxElements</c>.</summary>
    public readonly float[] BrushDeflectionMeters = new float[4 * DiscreteBrushModel.MaxElements * 2 * Math.Clamp(brushRibs, 1, Contracts.PhysicsModelContactPatchSpecs.MaxRibs)];
    /// <summary>Masque des éléments glissants, un entier par roue et par bande (<c>roue × BrushRibs + bande</c>).</summary>
    public readonly int[] BrushSlidingMask = new int[4 * Math.Clamp(brushRibs, 1, Contracts.PhysicsModelContactPatchSpecs.MaxRibs)];
    /// <summary>Énergie de glissement (J) accumulée par bande thermique et par roue depuis la dernière intégration de la sous-cadence : indices <c>3 × roue</c> à <c>3 × roue + 2</c>. Longueur 0 sans empreinte en largeur (aucun octet d'état en plus).</summary>
    public readonly float[] TireLaneSlipJoules = new float[laneSlipHeating ? 12 : 0];

    /// <summary>Souplesses (chantier « souplesses ») : frottement sec des amortisseurs (effort de Dahl à l'amortisseur, N, une valeur par roue) puis
    /// torsion de châssis (angle relatif avant/arrière en rad, vitesse en rad/s). Zéro sans les clés.</summary>
    public readonly float[] SoftnessState = new float[SoftnessStateCount];
    public const int SoftnessStateCount = 4 + 2;
    /// <summary>Ceinture du pneu (anneau rigide) : écrite à la fin du bloc, après toutes les autres sections.</summary>
    public readonly TireBeltState Belt = new();

    /// <summary>Octets écrits par <see cref="Save"/> : fixes une fois la voiture composée.</summary>
    public int SizeBytes => BlockSizeBytes + TireBeltState.SizeBytes;

    /// <summary>Taille du bloc, écrit en fin d'instantané (fonction de <see cref="BrushRibs"/> et de <see cref="HasLaneSlipHeating"/>).</summary>
    public int BlockSizeBytes => 2 * sizeof(int) + (4 + 4 + 8 + 4 + 12 + 12 + 4 + 4 * TireAccumulator.Stride + BrushDeflectionMeters.Length + TireLaneSlipJoules.Length) * sizeof(float)
        + BrushSlidingMask.Length * sizeof(int) + sizeof(double) + sizeof(int) + SoftnessStateCount * sizeof(float);

    /// <summary>Valeur initiale de chaque état. L'équilibre statique (essai E4) de <c>q</c> est posé par le prompt 03 : 0 d'ici là.</summary>
    public void Reset()
    {
        Array.Clear(WheelTravelMeters);
        Array.Clear(WheelTravelRateMps);
        Array.Clear(CarcassDeflectionMeters);
        Array.Clear(CarcassTwistRadians);
        Array.Clear(MountCompliance);
        Array.Clear(TireMassTemperatureC);
        Array.Clear(TireRimTemperatureC);
        Array.Clear(TireAccumulated);
        Array.Clear(BrushDeflectionMeters);
        Array.Clear(BrushSlidingMask);
        Array.Clear(TireLaneSlipJoules);
        Array.Clear(SoftnessState);
        Belt.Reset();
        MountComplianceSaturationMask = 0;
        SubRateSeconds = 0d;
        SubRatePhase = 0;
    }

    public void Save(ref StateWriter w)
    {
        w.Write(Magic);
        w.Write(Revision);
        w.WriteArray(WheelTravelMeters); w.WriteArray(WheelTravelRateMps);
        w.WriteArray(CarcassDeflectionMeters); w.WriteArray(CarcassTwistRadians); w.WriteArray(MountCompliance);
        w.WriteArray(TireMassTemperatureC); w.WriteArray(TireRimTemperatureC); w.WriteArray(TireAccumulated);
        w.WriteArray(BrushDeflectionMeters); w.WriteArray(BrushSlidingMask); w.WriteArray(TireLaneSlipJoules);
        w.Write(SubRateSeconds); w.Write(SubRatePhase);
        w.WriteArray(SoftnessState);
        Belt.Save(ref w);
    }

    public void Load(ref StateReader r)
    {
        r.ReadInt32(); r.ReadInt32(); // marque et révision, déjà contrôlées par Validate
        r.ReadArray(WheelTravelMeters); r.ReadArray(WheelTravelRateMps);
        r.ReadArray(CarcassDeflectionMeters); r.ReadArray(CarcassTwistRadians); r.ReadArray(MountCompliance);
        r.ReadArray(TireMassTemperatureC); r.ReadArray(TireRimTemperatureC); r.ReadArray(TireAccumulated);
        r.ReadArray(BrushDeflectionMeters); r.ReadArray(BrushSlidingMask); r.ReadArray(TireLaneSlipJoules);
        SubRateSeconds = r.ReadDouble(); SubRatePhase = r.ReadInt32();
        r.ReadArray(SoftnessState);
        Belt.Load(ref r);
    }

    /// <summary>Refuse, avant toute écriture, un bloc qui n'est pas celui du mode nouveau de cette révision.</summary>
    public void Validate(ReadOnlySpan<byte> block)
    {
        if (block.Length < 2 * sizeof(int) || !HasMagic(block))
            throw new InvalidDataException("Cet état est celui d'une voiture historique : une voiture du mode nouveau le refuse.");
        int revision = System.Buffers.Binary.BinaryPrimitives.ReadInt32LittleEndian(block[sizeof(int)..]);
        if (revision != Revision)
            throw new InvalidDataException($"Cet état est du mode nouveau de révision {revision}, la voiture est de révision {Revision}.");
    }

    /// <summary>Vrai si <paramref name="block"/> commence par la marque d'un état de mode nouveau.</summary>
    public static bool HasMagic(ReadOnlySpan<byte> block) =>
        block.Length >= sizeof(int) && System.Buffers.Binary.BinaryPrimitives.ReadInt32LittleEndian(block) == Magic;

    /// <summary>Révision écrite dans le bloc (à n'appeler qu'après <see cref="HasMagic"/>).</summary>
    public static int RevisionOf(ReadOnlySpan<byte> block) =>
        block.Length >= 2 * sizeof(int) ? System.Buffers.Binary.BinaryPrimitives.ReadInt32LittleEndian(block[sizeof(int)..]) : 0;
}
