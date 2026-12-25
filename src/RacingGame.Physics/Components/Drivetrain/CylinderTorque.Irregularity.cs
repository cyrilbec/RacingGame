using RacingGame.Physics.Contracts;

namespace RacingGame.Physics.Components.Drivetrain;

// Défauts à l'essai (EngineIrregularitySpecs). Tailles estimées. Leurs tirages sont à part : ils ne changent pas ceux du modèle.
internal sealed partial class CylinderTorque
{
    /// <summary>Écart type de la durée de combustion (degrés de vilebrequin), au ralenti et à pleine charge.</summary>
    private const float IdleBurnDeg = 7f, FullLoadBurnDeg = 4f, EarliestDeg = -8f, LatestDeg = 24f;
    /// <summary>Couple perdu par degré carré d'écart à la combustion idéale.</summary>
    private const float LagLoss = 6e-4f;
    /// <summary>Écart lent d'un cylindre : durée (s), écart type de sa force et de son retard (degrés).</summary>
    private const float DriftSeconds = 0.5f, DriftStrength = 0.06f, DriftLagDeg = 4f;
    /// <summary>Temps que met l'essence déposée dans les conduits à suivre les gaz : d'ici là, le mélange est pauvre.</summary>
    private const float FilmSeconds = 0.15f;
    private const uint ChanceSeed = 0x2545F491u;

    private readonly float[] _burnLagDeg, _drift, _wasBurning;
    private float _film;
    private uint _chance = ChanceSeed;

    /// <summary>Retard de la dernière combustion de chaque cylindre (degrés de vilebrequin) ; nul sans défauts.</summary>
    public ReadOnlySpan<float> BurnLagDeg => _burnLagDeg;

    private void ResetIrregularity()
    {
        Array.Clear(_burnLagDeg);
        Array.Clear(_drift);
        Array.Clear(_wasBurning);
        (_film, _chance) = (0f, ChanceSeed);
    }

    private void FollowFilm(float load, float dt) => _film += (load - _film) * (1f - MathF.Exp(-dt / FilmSeconds));

    /// <summary>Travail de la combustion à cet angle, décalé du retard de ce cylindre.</summary>
    private float Burnt(int c, float deg) => Work(_combustionWork, _burnLagDeg[c] == 0f ? deg : Math.Clamp(deg - _burnLagDeg[c], 0f, CycleDeg));

    /// <summary>Gâte l'allumage du cylindre <paramref name="c"/> : sa force et son retard.</summary>
    private void Spoil(int c, EngineIrregularitySpecs defects, float burning, float load, float rpm)
    {
        float before = _wasBurning[c], lag = 0f, scale = 1f;
        _wasBurning[c] = burning;

        // Bruit filtré, d'écart type 1 : un cycle court le déplace peu.
        float share = MathF.Min(1f, 120f / (MathF.Max(60f, rpm) * DriftSeconds));
        _drift[c] += -share * _drift[c] + MathF.Sqrt(share * (2f - share)) * Bell();
        scale -= defects.Drift * DriftStrength * _drift[c];
        lag += defects.Drift * DriftLagDeg * _drift[c];

        // Plus de combustions traînantes que de très rapides.
        float bell = Bell();
        lag += defects.Burn * float.Lerp(IdleBurnDeg, FullLoadBurnDeg, load) * (bell + 0.35f * (bell * bell - 1f));

        float lean = Math.Clamp((load - _film - 0.1f) / 0.6f, 0f, 1f), luck = Chance(), size = Chance();
        if (burning > 0f && (luck < 0.3f * lean * defects.Transients || before <= 0f && luck < 0.4f * defects.Transients))
        {
            float lost = 0.3f + 0.5f * size;
            scale *= 1f - lost;
            lag += 14f * lost;
        }
        _burnLagDeg[c] = lag = Math.Clamp(lag, EarliestDeg, LatestDeg);
        _strength[c] *= MathF.Max(0f, scale) * (1f - LagLoss * lag * lag);
        // Coupure : l'essence déjà injectée peut encore brûler une fois.
        if (burning <= 0f && before > 0.5f && luck < 0.3f * defects.Transients) _strength[c] = 0.2f + 0.5f * size;
    }

    private float Bell() => (Chance() + Chance() - 1f) * 2.4494897f;

    private float Chance()
    {
        _chance ^= _chance << 13;
        _chance ^= _chance >> 17;
        _chance ^= _chance << 5;
        return (_chance >> 8) * (1f / (1 << 24));
    }
}
