# Chantier « gomme sur la piste et traces de glisse » — index

Orchestrateur : Sonnet, thinking medium

Objectif : carte de gomme (gomme fine et billes) en coordonnées route, déposée par le solveur et qui module l'adhérence ; carte de référence par circuit, état de piste par session, rendu de la gomme et des traces de glisse, rejeu déterministe. Sans bloc `rubber` ou avec la piste « neuve », adhérence identique à aujourd'hui (détail dans [contexte.md](contexte.md)).

## Prompt de lancement (à coller dans une nouvelle session)

> Exécute le premier prompt « À faire » de `docs/plans/02-gomme-piste/index.md`, sur la branche `feature/gomme-piste`. Lis seulement cet index et le fichier du prompt ; `AGENTS.md` fait foi.

## Règles communes

- Branche `feature/gomme-piste` ; les prompts d'une même vague tournent en parallèle, chacun dans son worktree (voir « Orchestration »).
- Godot seulement aux prompts 05 et 06 (script ciblé) et 09.
- Nouveaux scénarios dans un nouveau `*Scenarios.cs` propre au prompt, inscrits au catalogue de `src/RacingGame.Physics.Headless/README.md` (procédure : `docs/CONTRIBUTING.md`, « Ajouter un scénario headless »).
- Repères : ISO 8855 dans la physique (+X avant, +Y gauche, +Z haut) ; `CoordinateConverter` pour Godot `(x, y, z) → (-y, z, -x)`.
- Compte rendu : lister les scénarios ajoutés.

## Contrats figés

Ces signatures permettent aux prompts parallèles de compiler indépendamment. Un prompt peut ajouter des membres, pas renommer ni changer ceux-ci.

### Physique (`src/RacingGame.Physics/Track/`, créés par le prompt 01)

```csharp
namespace RacingGame.Physics.Track;

/// Grille en coordonnées route. Station bouclée sur la longueur du circuit, écart latéral signé (+ à gauche).
public sealed class RubberGrid
{
    public const float StationCellMeters = 0.5f, LateralCellMeters = 0.125f;
    public RubberGrid(float lengthMeters, float halfWidthMeters);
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
    public float GripFactor(SurfaceMaterialId material, bool wet, float station, float offset);
    /// Instantané quantifié pour le rendu ; null avant la première publication.
    public RubberSnapshot? Latest { get; }
    public void PublishIfDue(double simulatedSeconds);
    public void Reset(RubberGrid initial);
}

/// Octets RG8 (gomme, billes) ligne par station ; Version croissante.
public sealed record RubberSnapshot(int Version, int StationCells, int LateralCells, float HalfWidthMeters, byte[] Rg8);
```

`SimulationSetup` reçoit un paramètre optionnel nommé `TrackRubberState? Rubber = null` (prompt 01). `StageSetup` expose `RubberGrid? RubberBaseline` et `RubberSettings RubberSettings` (prompt 01).

Formule d'adhérence (prompt 01) : `facteur = 1 + c.DryGain·rubber − c.MarblesLoss·marbles` sur le sec, `1 − c.WetLoss·rubber − c.MarblesLoss·marbles` sous la pluie, borné à [0,5 ; 1,2]. `c` = coefficients du matériau (`Curb` pour les vibreurs, `Asphalt` sinon ; aucun effet sur herbe, gravier, etc.). Pluie = `Surface == TarmacWet` ou `WaterDepthMeters > 0`.

### Session (`src/RacingGame.Session/`, créés par le prompt 04)

```csharp
namespace RacingGame.Session;

public readonly record struct SkidMarkSample(
    long Attempt, int Wheel,              // FL, FR, RL, RR = 0..3
    Vector3 PositionMeters,               // ISO, point de contact
    Vector3 NormalUp,                     // normale de surface
    Vector2 HeadingXY,                    // direction unitaire du déplacement du contact
    float WidthMeters, float Intensity01,
    bool OnCurb, bool StartsStrip);       // StartsStrip : début d'un nouveau ruban (pas de liaison au précédent)

public sealed class SkidMarkQueue          // un producteur (thread physique), un consommateur (thread principal), sans verrou
{
    public const int DefaultCapacity = 16384;
    public bool TryEnqueue(in SkidMarkSample sample);
    public bool TryDequeue(out SkidMarkSample sample);
}

public sealed record SkidMarkSettings
{
    public float SpacingMeters { get; init; } = 0.05f;
    public float StartWatts { get; init; } = 4_000f;    // puissance de glissement où la trace apparaît
    public float FullWatts { get; init; } = 30_000f;    // puissance où l'intensité vaut 1
    public float FrontWidthMeters { get; init; } = 0.30f;
    public float RearWidthMeters { get; init; } = 0.33f;
}

// Dans PhysicsSession :
public SkidMarkQueue SkidMarks { get; }
public void ConfigureSkidMarks(SkidMarkSettings settings);
```

Puissance de glissement d'une roue (utilisée par le prompt 02 et prompt 04, à factoriser dans `RacingGame.Physics` par le prompt 01 sous `TireSlidingPower.Watts(in WheelTelemetry, float speedMps)` si les données suffisent ; sinon prompt 02 calcule la sienne dans le solveur) : `|Fx|·|κ|·v + |Fy|·|tan α|·v`.

---

## Acquis

- Aucun prompt fait pour l'instant.

## Prompts

- [Prompt 01 — Modèle de données et adhérence](prompt-01.md) — À faire — vague 1, en parallèle avec prompt 04
- [Prompt 04 — Émission des traces de glisse](prompt-04.md) — À faire — vague 1, en parallèle avec prompt 01
- [Prompt 02 — Dépôt dans le solveur et rejeu](prompt-02.md) — À faire — vague 2, après prompt 01, en parallèle avec prompt 05, prompt 06
- [Prompt 05 — Rendu des traces de glisse](prompt-05.md) — À faire — vague 2, après prompt 04, en parallèle avec prompt 02, prompt 06
- [Prompt 06 — Rendu de la gomme sur la piste](prompt-06.md) — À faire — vague 2, après prompt 01, en parallèle avec prompt 02, prompt 05
- [Prompt 03 — Outil de carte de référence et carte d'Imola](prompt-03.md) — À faire — vague 3, après prompt 02, en parallèle avec prompt 08
- [Prompt 08 — État de piste dans le menu](prompt-08.md) — À faire — vague 3, après prompt 02, en parallèle avec prompt 03
- [Prompt 09 — Validation complète et cohérence](prompt-09.md) — À faire — vague 4, après tous les autres

## Orchestration

- Branche de travail `feature/gomme-piste`, créée depuis `main` une fois la branche courante fusionnée.
- Les prompts d'une même vague tournent en parallèle, chacun dans son worktree (`isolation: "worktree"`), et committent sur leur propre branche. L'orchestrateur fusionne les branches dans `feature/gomme-piste` entre deux vagues. Seuls conflits attendus : une ligne d'enregistrement de scénario dans `Program.cs` et des sections de doc, à résoudre en gardant les deux.
- Un agent qui échoue deux fois sur le même point s'arrête et rend compte ; l'orchestrateur relance le prompt avec sonnet si c'était un prompt haiku.
- Après le prompt 09 : enchaîner sur le plan 03 selon « Suite : chantier surfaces hors piste » de [contexte.md](contexte.md).
