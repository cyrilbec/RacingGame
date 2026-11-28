# Contrat — modèle de données et adhérence de la gomme

Lu par les prompts 01, 02, 03, 06, 08. Un prompt peut ajouter des membres, pas renommer ni changer ceux-ci.

## Physique (`src/RacingGame.Physics/Track/`, créés par le prompt 01)

```csharp
namespace RacingGame.Physics.Track;

/// Géométrie d'une grille en coordonnées route, partagée par la gomme et l'eau (plan 15-pluie). Station bouclée.
public readonly record struct RoadGridLayout(float LengthMeters, float HalfWidthMeters, float StationCellMeters, float LateralCellMeters)
{
    public int StationCells { get; }   // ceil(LengthMeters / StationCellMeters)
    public int LateralCells { get; }   // ceil(2 · HalfWidthMeters / LateralCellMeters)
    /// Cellule basse et fractions bilinéaires ; faux hors bande.
    public bool TryLocate(float station, float offset, out int stationCell, out int lateralCell, out float stationFraction, out float lateralFraction);
}

/// Grille en coordonnées route. Station bouclée sur la longueur du circuit, écart latéral signé (+ à gauche).
public sealed class RubberGrid
{
    public const float StationCellMeters = 0.5f, LateralCellMeters = 0.125f;
    public RubberGrid(float lengthMeters, float halfWidthMeters);
    public RoadGridLayout Layout { get; } // Sample et Splat passent par Layout.TryLocate
    public float LengthMeters { get; }
    public float HalfWidthMeters { get; }
    public int StationCells { get; }
    public int LateralCells { get; }
    public Span<float> Rubber { get; }    // [station * LateralCells + lateral], valeurs 0..1
    public Span<float> Marbles { get; }   // idem
    public void Sample(float station, float offset, out float rubber, out float marbles); // bilinéaire, 0 hors bande
    public void Splat(float station, float offset, float rubber, float marbles, float radiusMeters); // ajout borné à 1
    public RubberGrid Clone();
    public void Scale(float factor);
    public static RubberGrid Read(Stream stream);  // format "RRB1", cf. prompt 01
    public void Write(Stream stream);
    public byte[] ContentHash();                   // SHA-256 du contenu écrit
}

public readonly record struct RubberSurfaceCoefficients(float DryGain, float WetLoss, float MarblesLoss);

public sealed record RubberSettings
{
    public RubberSurfaceCoefficients Asphalt { get; init; } = new(0.04f, 0.10f, 0.35f);
    public RubberSurfaceCoefficients Curb { get; init; } = new(0.01f, 0.20f, 0.35f);
    public float DepositPerJoule { get; init; }          // gomme fine par joule de glissement et par cellule ; 0 = pas de dépôt
    public float MarblesPerJoule { get; init; }          // billes par joule au-delà du seuil
    public float MarblesThresholdWatts { get; init; } = 15_000f;
    public float MarblesThrowMeters { get; init; } = 1.2f;
    public float MarblesSweepPerMeter { get; init; } = 0.05f; // fraction balayée par mètre roulé sous charge
    public float PublishIntervalSeconds { get; init; } = 0.25f;
}

/// État mutable propre à une session (jamais partagé entre solveurs).
public sealed class TrackRubberState
{
    public TrackRubberState(RoadAlignment road, RubberGrid initial, RubberSettings settings);
    public RubberGrid Grid { get; }
    public RubberSettings Settings { get; }
    public RoadAlignment Road { get; }
    /// Facteur multiplicatif d'adhérence pour un échantillon de contact, au point projeté (station, offset).
    /// wetness : 0 sec, 1 mouillé ; continu à partir du plan 15-pluie.
    public float GripFactor(SurfaceMaterialId material, float wetness, float station, float offset);
    /// Instantané quantifié pour le rendu ; null avant la première publication.
    public RubberSnapshot? Latest { get; }
    public void PublishIfDue(double simulatedSeconds);
    public void Reset(RubberGrid initial);
}

/// Octets RG8 (gomme, billes) ligne par station ; Version croissante.
public sealed record RubberSnapshot(int Version, int StationCells, int LateralCells, float HalfWidthMeters, byte[] Rg8);
```

`SimulationSetup` reçoit un paramètre optionnel nommé `TrackRubberState? Rubber = null` (prompt 01). `StageSetup` expose `RubberGrid? RubberBaseline` et `RubberSettings RubberSettings` (prompt 01).

Formule d'adhérence (prompt 01) : `facteur = 1 + c.DryGain·rubber·(1 − w) − c.WetLoss·rubber·w − c.MarblesLoss·marbles`, borné à [0,5 ; 1,2], avec `w` = `wetness`. `c` = coefficients du matériau (`Curb` pour les vibreurs, `Asphalt` sinon ; aucun effet sur herbe, gravier, etc.). Dans ce plan, `w` = 1 si `Surface == TarmacWet` ou `WaterDepthMeters > 0`, sinon 0.
