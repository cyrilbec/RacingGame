# Contrat — fichiers : ligne version 2, enveloppe, empreintes, révisions

Lu par les prompts 01, 02, 04, 06 et 09. Un prompt peut ajouter un membre, jamais en renommer un. JSON indenté, camelCase, source générée, flottants en aller-retour exact, comme `LearnedLineFile`.

## 1. Ligne apprise, version 2 (`src/RacingGame.AI/LearnedLine.cs`)

- `LearnedLine.CurrentSchemaVersion` vaut 2. `LearnedLineFile.Check` accepte les versions 1 et 2. Un fichier de version 1 se lit avec `Limit` nul.
- Les champs existants gardent leur sens : ils décrivent le pilote historique. Un couple sans ligne historique validée y met le repli de `AiLineSource` (`Learned` faux).
- Deux membres nouveaux : `LimitLine? Limit` et `string? LimitVerdict` (raison pour laquelle l'outil n'a pas livré de bloc, nul sinon).

```csharp
public enum LimitKind { Refined, Optimized }          // cran 1, cran 2

public sealed record LimitCorridor(float InsetMeters, float ObstacleGapMeters, float MaxStepMeters, float MaxCurbHeightMeters, bool AllowCurbs)
{
    public CorridorOptions ToOptions(in VehicleSpecs specs);
    // EdgeMarginMeters = CarHalfWidthMeters + InsetMeters ; KeepPinches = KeepEdges = true ; matériaux Asphalt, plus Curb si AllowCurbs
}

public sealed record LimitLine                         // src/RacingGame.AI/Limit/LimitLine.cs
{
    public required LimitRevisions Revisions { get; init; }       // § 4
    public LimitKind Kind { get; init; }
    public required string PhysicsHash { get; init; }             // § 3
    public required string ModelSignature { get; init; }
    public required string CourseHash { get; init; }              // § 3
    public required string EnvelopeHash { get; init; }            // § 3
    public string? Compound { get; init; }
    public float MassKg { get; init; }
    public required LimitCorridor SearchCorridor { get; init; }   // couloir de la ligne
    public required LimitCorridor DriveCorridor { get; init; }    // couloir du pilote : InsetMeters 0
    public LimitUse Use { get; init; }
    public float SlipTarget { get; init; } = .08f;
    public float HybridKilojoules { get; init; }                  // kJ par tour tirés du stockage ; 0 sans hybride ou si le fichier ne le dit pas
    public required float[] OffsetsMeters { get; init; }
    public required float[] SpeedScale { get; init; }
    public required float[] BrakeScale { get; init; }
    public double[] ValidationLapSeconds { get; init; } = [];     // conditions du jeu, 10 tours
    public double[] HotLapSeconds { get; init; } = [];            // pneus à mi-fenêtre, comparaison à la pole
    public bool WetValidated { get; init; }
}
```

- `LimitUse` se sérialise avec ses quatre membres. `LimitTuning` se reconstruit des trois tableaux.

## 2. Enveloppe (`src/RacingGame.AI/Limit/LimitEnvelopeFile.cs`)

```csharp
public sealed record LimitEnvelopeRecord
{
    public const int CurrentSchemaVersion = 1;
    public int SchemaVersion { get; init; } = CurrentSchemaVersion;
    public int ProbeRevision { get; init; }            // § 4
    public required string VehicleId { get; init; }
    public string? Compound { get; init; }
    public float MassKg { get; init; }                 // VehicleSpecs.MassKg de la mesure
    public required string PhysicsHash { get; init; }
    public required string ModelSignature { get; init; }
    public float SlipTarget { get; init; } = .08f;
    public required LimitEnvelopeData Data { get; init; }
}
```

- Contenu : `content/vehicles/<véhicule>/ai/<gomme>.envelope.json`, une par gomme du véhicule, avec le carburant et le pilote par défaut.
- Cache : `<cache>/envelopes/<véhicule>/<gomme>-<masse arrondie à 10 kg>.envelope.json`.
- Utilisable si : schéma, révision de la sonde, empreinte physique, signature et gomme égaux, et `0,98 × MassKg ≤ masse de la voiture ≤ 1,01 × MassKg`. La borne basse couvre le carburant brûlé dans un relais prouvé (26 kg sur 1 262 kg pour la Cup, soit 2 %).
- **Critère de la plage** : à chaque borne, médiane de l'écart absolu de l'enveloppe livrée (100 %) à la voiture mesurée de 2 % au plus, sur `LateralMps2` et `BrakeMps2`. Mesuré, médiane de l'écart absolu : à 0,97, Cup freinage 2,17 % (dépassé, d'où 0,98), latéral 1,07 % ; IndyCar 1,14 % et 0,78 % ; à 0,98, Cup freinage 1,33 %, latéral 0,82 % ; à 1,01, Cup 0,88 % et 0,50 %, IndyCar 0,36 % et 0,26 %. Surestimation p90 : Cup latéral 2,9 % à 0,98 et 1,1 % à 1,01, freinage 1,9 % à 1,01 ; IndyCar au plus 0,7 %.

## 3. Empreintes (`src/RacingGame.AI/Limit/LimitFingerprint.cs`)

- `string Physics(string vehicleJsonPath)` : SHA-256 en hexadécimal minuscule de l'UTF-8 de `physicsModel` puis `physics`, chacun réécrit sans blancs par `System.Text.Json` (un nœud absent compte pour `null`). Changer `dashboardDisplay` ou un blanc ne change rien ; changer une valeur de `physics` change tout.
- `string Course(DrivableCorridor corridor)` : SHA-256 des octets de `Count`, `SpacingMeters`, puis, nœud par nœud : `Centre`, `LowerOffset`, `UpperOffset`, `Grade`, `Bank`, `VerticalCurvature`. Il capte le relief, les vibreurs et les murs. Couloir : `DriveCorridor`.
- `string Envelope(LimitEnvelopeData data)` : SHA-256 du texte JSON des données.

## 4. Révisions du code producteur (`src/RacingGame.AI/Limit/LimitRevisions.cs`)

`public readonly record struct LimitRevisions(int Probe, int Optimizer, int Pilot)`, avec `static LimitRevisions Current` = (1, 1, 1) au départ. Les fichiers livrés **et** les caches les portent.

| Révision | Sources couvertes |
|---|---|
| `Probe` | `LimitEnvelopeProbe`, `LimitEnvelope`, `SlipRegulator`, `GearSelector` |
| `Optimizer` | `LimitLineOptimizer`, `LimitPath`, `LimitProfile`, `DrivableCorridor` |
| `Pilot` | `LimitControl`, `LimitControl.Recovery.cs`, `HybridPlan`, `LimitCourse`, `CornerConfidence`, `LimitTuning`, `AiDriver.Limit.cs`, `SlipRegulator`, `GearSelector` |

- **Garde contre l'oubli.** `tests/RacingGame.Architecture.Tests/LimitRevisionTests.cs` calcule, par révision, le SHA-256 des sources couvertes (fins de ligne ramenées à `\n`) et le compare à `tests/RacingGame.Architecture.Tests/Data/limit-revisions.json` (révision et empreinte). Écart : échec, avec le message « résultat changé : augmenter la révision et régénérer ; résultat identique : mettre à jour l'empreinte seule ». Une source pas encore créée s'ajoute par le prompt qui la crée.
- Avant la génération finale (prompts 03 à 07), un changement qui modifie le résultat augmente la révision concernée. Le prompt régénère alors les données livrées qu'elle couvre : `--ai-envelopes` pour `Probe`, puis, dès que le prompt 04 est fait, `--ai-limit --import` pour les deux couples de test.

## 5. Contrôle du bloc

`LimitStatus LimitLine.Check(LimitLine line, DrivableCorridor drive, in VehicleSpecs specs, string physicsHash, string modelSignature, string envelopeHash)`, avec `enum LimitStatus { Usable, BadSchema, StaleRevision, StalePhysics, StaleCourse, StaleEnvelope, OtherConfiguration }`. Contrôles dans cet ordre :

1. `BadSchema` : tableaux de tailles différentes de `drive.Count`, valeur non finie, `Use` hors de ]0, 1], couloir non bouclé.
2. `StaleRevision` : une des trois révisions diffère de `LimitRevisions.Current`.
3. `StalePhysics` : empreinte physique ou signature. 4. `StaleCourse`. 5. `StaleEnvelope`.
6. `OtherConfiguration` : gomme différente, ou masse hors de la plage du § 2.

Aucune de ces méthodes ne lève d'exception sur un contenu faux : la lecture qui échoue rend le repli.
