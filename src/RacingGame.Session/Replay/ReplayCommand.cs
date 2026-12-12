using RacingGame.Physics.Contracts;

namespace RacingGame.Session.Replay;

/// <summary>
/// Représentation sans perte d'une commande : douze mots de 32 bits (valeurs flottantes en bits exacts, dont la palette de récupération hybride) et un mot de
/// drapeaux (dix booléens dont le feu de pluie, le push-to-pass et le déploiement hybride,cinq présences de champs du cockpit, la position de l'essuie-glace sur deux bits et l'impulsion de balayage). Sert à la fois à comparer et à coder.
/// </summary>
public static class ReplayCommand
{
    internal const int WordCount = 12;
    /// <summary>Nombre de mots des formats 3 et 4 (avant la palette de récupération hybride, plan 112) ; le mot absent se lit à zéro.</summary>
    internal const int LegacyWordCount = 11;
    /// <summary>Plans d'octets de drapeaux du format : 24 bits, dont les 18 bas sont attribués ; les bits 18 à 23 sont réservés et refusés à la lecture.</summary>
    internal const int FlagPlanes = 3;
    internal const int KnownFlags = 0x3FFFF;

    /// <summary>Vrai si les deux commandes ont exactement les mêmes bits (NaN, -0 et champs cockpit absents compris).</summary>
    public static bool AreIdentical(in DriverInputs a, in DriverInputs b)
    {
        Span<uint> wa = stackalloc uint[WordCount], wb = stackalloc uint[WordCount];
        return Pack(in a, wa) == Pack(in b, wb) && wa.SequenceEqual(wb);
    }

    internal static int Pack(in DriverInputs c, Span<uint> w)
    {
        int f = 0;
        if (c.AntiLagEnabled) f |= 1 << 0;
        if (c.RestartEngine) f |= 1 << 1;
        if (c.PitLimiter) f |= 1 << 2;
        if (c.ActiveAeroRequested) f |= 1 << 3;
        if (c.DigitalClutch) f |= 1 << 4;
        if (c.ManualClutch) f |= 1 << 5;
        if (c.ManualGate) f |= 1 << 6;
        f |= ((int)c.Wipers & 3) << 12;
        if (c.WiperSweep) f |= 1 << 14;
        if (c.RainLight) f |= 1 << 15;
        if (c.PushToPass) f |= 1 << 16;
        if (c.HybridDeploy) f |= 1 << 17;
        w[11] = BitConverter.SingleToUInt32Bits(c.HybridRegen);
        w[0] = BitConverter.SingleToUInt32Bits(c.SteeringWheelAngleRad);
        w[1] = BitConverter.SingleToUInt32Bits(c.Throttle);
        w[2] = BitConverter.SingleToUInt32Bits(c.Brake);
        w[3] = BitConverter.SingleToUInt32Bits(c.Handbrake);
        w[4] = BitConverter.SingleToUInt32Bits(c.Clutch);
        w[5] = (uint)c.RequestedGear;
        CockpitSelection k = c.Cockpit;
        w[6] = w[7] = w[8] = w[9] = w[10] = 0;
        if (k.AbsLevel is int abs) { f |= 1 << 7; w[6] = (uint)abs; }
        if (k.TcLevel is int tc) { f |= 1 << 8; w[7] = (uint)tc; }
        if (k.BrakeBiasOffsetPercent is float bias) { f |= 1 << 9; w[8] = BitConverter.SingleToUInt32Bits(bias); }
        if (k.ThrottleLevel is int shape) { f |= 1 << 10; w[9] = (uint)shape; }
        if (k.EngineMap is int map) { f |= 1 << 11; w[10] = (uint)map; }
        return f;
    }

    internal static DriverInputs Unpack(int f, ReadOnlySpan<uint> w) => new()
    {
        AntiLagEnabled = (f & 1 << 0) != 0,
        RestartEngine = (f & 1 << 1) != 0,
        PitLimiter = (f & 1 << 2) != 0,
        ActiveAeroRequested = (f & 1 << 3) != 0,
        DigitalClutch = (f & 1 << 4) != 0,
        ManualClutch = (f & 1 << 5) != 0,
        ManualGate = (f & 1 << 6) != 0,
        Wipers = (RacingGame.Physics.Presentation.WiperMode)((f >> 12) & 3),
        WiperSweep = (f & 1 << 14) != 0,
        RainLight = (f & 1 << 15) != 0,
        PushToPass = (f & 1 << 16) != 0,
        HybridDeploy = (f & 1 << 17) != 0,
        HybridRegen = BitConverter.UInt32BitsToSingle(w[11]),
        SteeringWheelAngleRad = BitConverter.UInt32BitsToSingle(w[0]),
        Throttle = BitConverter.UInt32BitsToSingle(w[1]),
        Brake = BitConverter.UInt32BitsToSingle(w[2]),
        Handbrake = BitConverter.UInt32BitsToSingle(w[3]),
        Clutch = BitConverter.UInt32BitsToSingle(w[4]),
        RequestedGear = (int)w[5],
        Cockpit = new CockpitSelection
        {
            AbsLevel = (f & 1 << 7) != 0 ? (int)w[6] : null,
            TcLevel = (f & 1 << 8) != 0 ? (int)w[7] : null,
            BrakeBiasOffsetPercent = (f & 1 << 9) != 0 ? BitConverter.UInt32BitsToSingle(w[8]) : null,
            ThrottleLevel = (f & 1 << 10) != 0 ? (int)w[9] : null,
            EngineMap = (f & 1 << 11) != 0 ? (int)w[10] : null
        }
    };
}
