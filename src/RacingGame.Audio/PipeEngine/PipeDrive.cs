namespace RacingGame.Audio;

/// <summary>
/// Moteur et transmission calculés ailleurs, que <see cref="PipeEngine"/> suit : le régime, la charge et la force de chaque allumage
/// viennent d'ici, le modèle n'ajoute que le gaz et les conduits. Lu par le seul thread de rendu.
/// </summary>
public abstract class PipeDrive
{
    public double Rpm { get; protected set; }
    /// <summary>Angle du vilebrequin dans le cycle, 0 à l'allumage du premier cylindre ; négatif : inconnu.</summary>
    public double CrankDeg { get; protected set; } = -1;
    /// <summary>Couple indiqué demandé, en part de celui de la pleine charge, coupures non comprises.</summary>
    public double Combustion01 { get; protected set; }
    public double Throttle01 { get; protected set; }
    /// <summary>Suralimentation au-dessus de l'atmosphère (bar).</summary>
    public double BoostBar { get; protected set; }
    /// <summary>Couple de la machine électrique, moteur ou générateur, en part de son maximum.</summary>
    public double Hybrid01 { get; protected set; }
    public double InputRpm { get; protected set; }
    /// <summary>Couple des arbres vu de l'entrée de boîte (N·m).</summary>
    public double ShaftTorqueNm { get; protected set; }
    /// <summary>Choc des dents quand le jeu vient de se rattraper, de 0 à 1 ; nul le reste du temps.</summary>
    public double Knock { get; protected set; }
    public double SpeedMps { get; protected set; }
    public int Gear { get; protected set; }
    public bool Running { get; protected set; }
    /// <summary>Allumage seul coupé, injection maintenue : les charges partent imbrûlées à l'échappement.</summary>
    public bool IgnitionCut { get; protected set; }

    /// <summary>Force du dernier allumage de chaque cylindre, dans l'ordre d'allumage : 1 = couple moyen demandé, 0 = coupé.</summary>
    public double[] Strength { get; } = Filled();

    /// <summary>Retard de combustion des mêmes allumages (degrés de vilebrequin) ; nul pour une combustion ordinaire.</summary>
    public double[] BurnLagDeg { get; } = new double[PipeEngine.MaxCylinders];

    /// <summary>Avance d'un échantillon audio.</summary>
    public abstract void Next();

    private static double[] Filled()
    {
        double[] strength = new double[PipeEngine.MaxCylinders];
        Array.Fill(strength, 1);
        return strength;
    }
}
