# Chantier « gomme sur la piste et traces de glisse » — plan par lots

Orchestrateur : Sonnet, thinking medium

Plan d'exécution destiné à des sous-agents peu coûteux. Chaque lot est un prompt autonome : l'orchestrateur copie la section du lot (avec la section « Règles communes » et « Contrats figés ») dans le prompt de l'agent.

## Objectif

1. **Carte de gomme** en coordonnées route (station `s`, écart latéral `d`) avec deux couches : `rubber` (gomme fine de la trajectoire) et `marbles` (billes hors trajectoire). Elle modifie l'adhérence : gain sur le sec, perte sous la pluie, forte perte sur les billes. Coefficients distincts pour l'asphalte et les vibreurs.
2. **Dépôt** calculé dans le solveur à partir de l'énergie de glissement de chaque roue ; billes projetées vers l'extérieur du glissement ; balayage par les passages et la pluie.
3. **Carte de référence** précalculée par circuit (outil headless) et **état de piste** choisi par session (neuve, essais, course).
4. **Rendu** de la gomme (surcouche générique sur la route et les vibreurs) et des **traces de glisse** (rubans par roue : blocage, ABS haché, dérive, patinage).
5. **Rejeu** déterministe avec une carte non vide.

Comportement inchangé par défaut : sans bloc `rubber` dans `stage.json`, ou avec l'état de piste « neuve » (niveau 0), l'adhérence est strictement identique à aujourd'hui. Toutes les assertions existantes doivent rester vertes.

## Vagues et modèles

| Vague | Lot | Modèle | Dépend de | Parallélisable avec |
|---|---|---|---|---|
| 1 | L0 Modèle de données et adhérence | sonnet | — | L3 |
| 1 | L3 Émission des traces de glisse | sonnet | — | L0 |
| 2 | L1 Dépôt dans le solveur et rejeu | sonnet | L0 | L4, L5 |
| 2 | L4 Rendu des traces de glisse | sonnet | L3 | L1, L5 |
| 2 | L5 Rendu de la gomme | sonnet | L0 | L1, L4 |
| 3 | L2 Outil de carte de référence + Imola | haiku | L1 | L7 |
| 3 | L7 Choix de l'état de piste dans le menu | haiku | L1 | L2 |
| 4 | L8 Validation complète et cohérence de la doc | haiku | tous | — |

Orchestration :
- Branche de travail `feature/gomme-piste`, créée depuis `main` une fois la branche courante fusionnée.
- Les lots d'une même vague tournent en parallèle, chacun dans son worktree (`isolation: "worktree"`), et committent sur leur propre branche. L'orchestrateur fusionne les branches dans `feature/gomme-piste` entre deux vagues. Seuls conflits attendus : une ligne d'enregistrement de scénario dans `Program.cs` et des sections de doc, à résoudre en gardant les deux.
- Un agent qui échoue deux fois sur le même point s'arrête et rend compte ; l'orchestrateur relance le lot avec sonnet si c'était un lot haiku.
- **Ce chantier est suivi du chantier « surfaces hors piste »** ([surfaces-hors-piste.md](surfaces-hors-piste.md)), qui l'étend : couche `Debris`, type de surface `Curb`. L'orchestrateur l'enchaîne après L8, selon la section « Suite : chantier surfaces hors piste » en fin de plan.

## Règles communes (à inclure dans chaque prompt)

- Lire `CLAUDE.md` et `AGENTS.md` à la racine : ils font foi (périmètre de lecture, économie de tokens, documentation obligatoire, validation).
- Ne pas parcourir le dépôt : partir des fichiers cités dans le lot, chercher avec grep avant d'ouvrir, lire par plages.
- Itérer avec `./tools/verify.ps1 -HeadlessOnly` en filtrant la sortie (`| Select-String 'error|FAIL|PASS'`). Ne pas lancer Godot sauf dans L4, L5 et L8 (script ciblé seulement pour L4/L5, cf. lot).
- Nouveaux scénarios headless : dans un nouveau fichier `*Scenarios.cs` du lot, enregistrés par un appel `Run` avec un libellé `PASS`/`FAIL` explicite et inscrits au catalogue `src/RacingGame.Physics.Headless/README.md` (procédure : `docs/CONTRIBUTING.md`, section « Ajouter un scénario headless »).
- Documentation mise à jour par sections ciblées dans le même lot (paramètres : rôle, unité, valeur par défaut).
- Commit en fin de lot sur la branche du worktree, chemins explicites, message en français.
- Compte rendu final en moins de 15 lignes : fichiers modifiés, scénarios ajoutés, contrôles exécutés et résultats, points ouverts. Pas de code recopié.
- Repères : ISO 8855 dans la physique (+X avant, +Y gauche, +Z haut) ; `CoordinateConverter` pour Godot `(x, y, z) → (-y, z, -x)`.

## Contrats figés

Ces signatures permettent aux lots parallèles de compiler indépendamment. Un lot peut ajouter des membres, pas renommer ni changer ceux-ci.

### Physique (`src/RacingGame.Physics/Track/`, créés par L0)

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
    public static RubberGrid Read(Stream stream);  // format "RRB1", cf. L0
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

`SimulationSetup` reçoit un paramètre optionnel nommé `TrackRubberState? Rubber = null` (L0). `StageSetup` expose `RubberGrid? RubberBaseline` et `RubberSettings RubberSettings` (L0).

Formule d'adhérence (L0) : `facteur = 1 + c.DryGain·rubber − c.MarblesLoss·marbles` sur le sec, `1 − c.WetLoss·rubber − c.MarblesLoss·marbles` sous la pluie, borné à [0,5 ; 1,2]. `c` = coefficients du matériau (`Curb` pour les vibreurs, `Asphalt` sinon ; aucun effet sur herbe, gravier, etc.). Pluie = `Surface == TarmacWet` ou `WaterDepthMeters > 0`.

### Session (`src/RacingGame.Session/`, créés par L3)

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

Puissance de glissement d'une roue (utilisée par L1 et L3, à factoriser dans `RacingGame.Physics` par L0 sous `TireSlidingPower.Watts(in WheelTelemetry, float speedMps)` si les données suffisent ; sinon L1 calcule la sienne dans le solveur) : `|Fx|·|κ|·v + |Fy|·|tan α|·v`.

---

## L0 — Modèle de données et adhérence (sonnet)

**But.** Créer la grille, les réglages, l'état de session et leur application à l'adhérence des pneus, sans dépôt (L1).

**Fichiers.** Nouveaux : `src/RacingGame.Physics/Track/RubberGrid.cs`, `RubberSettings.cs`, `TrackRubberState.cs`, `src/RacingGame.Physics.Headless/RubberScenarios.cs`. Modifiés : `src/RacingGame.Physics/Contracts/IVehicleSimulation.cs` (`SimulationSetup`), `src/RacingGame.Physics/VehicleSimulator.Tires.cs` (application du facteur), `src/RacingGame.Session/StagePackage.cs`, `src/RacingGame.Session/StageSetup.cs`, `src/RacingGame.Physics.Headless/Program.cs` (enregistrement).

**Travail.**
1. `RubberGrid` selon le contrat. Largeur couverte : `halfWidthMeters` = demi-largeur de route + vibreurs + 3 m de dégagement (valeur fournie par l'appelant). Format `RRB1` petit-boutiste : signature, version u16 = 1, longueur f32, demi-largeur f32, StationCells i32, LateralCells i32, puis `Rubber` et `Marbles` quantifiés en u16 (0..65535), compressés Brotli. Lecture stricte (`InvalidDataException`, messages en français), comme `ReplayFile.Read`.
2. `TrackRubberState` : copie la grille initiale (jamais modifier la référence de `StageSetup`, partagée en lecture par `OptimalLapSearch`). `GripFactor` selon la formule des contrats. `PublishIfDue` produit un `RubberSnapshot` RG8 par échange de référence `volatile`, sans verrou dans le pas, au plus toutes les `PublishIntervalSeconds`.
3. Application dans `VehicleSimulator.Tires.cs` : une seule projection `Road.Project` par roue et par pas, au centre du contact (pas une par échantillon de l'aire de contact). Multiplier `GripScale` de chaque échantillon par `GripFactor(sample.MaterialId, wet, station, offset)` avant `AddSurfaceSample`. Si `Rubber` est null : aucun calcul, comportement identique au bit près. Appeler `PublishIfDue` en fin de pas.
4. `stage.json` : bloc optionnel `rubber` → `{ "map": "rubber.bin", "halfWidthMeters": 12, "asphalt": {...}, "curb": {...}, "depositPerJoule": 0, "marblesPerJoule": 0 }`. Absent = pas de carte. Valider le chemin comme les autres (`ValidateDataPath(..., ".bin")`). Fichier `map` absent mais bloc présent = grille vide aux dimensions du circuit. `StageSetup` expose `RubberBaseline` et `RubberSettings`.

**Scénarios (`RubberScenarios.cs`).**
- Écriture/lecture `RRB1` identiques au quantum près ; fichier tronqué ou signature fausse → `InvalidDataException`.
- `Sample` bilinéaire correct, bouclage en station autour de 0 / longueur, 0 hors bande.
- Sur une piste plate synthétique (réutiliser un `ITrackQuery` de test existant, ex. `DynamicsScenarios`) avec route droite : facteur 1 exact sans état ; avec `rubber = 1` sur le sec, l'accélération latérale maximale en virage stabilisé augmente de 3 à 5 % ; `marbles = 1` la réduit d'au moins 25 % ; `rubber = 1` sous la pluie la réduit de 7 à 13 %.
- Vibreur : sous la pluie, `rubber = 1` donne un facteur plus faible sur `Curb` que sur `Asphalt`.
- Déterminisme : deux simulations identiques avec état non vide → états bit à bit égaux.

**Doc.** `src/RacingGame.Physics/README.md` (nouvelle section « Gomme sur la piste » : grille, formule, réglages), `src/RacingGame.Client/stages/README.md` (bloc `rubber` de `stage.json`), `docs/PHYSICS.md` (ligne dans « Sous-systèmes »).

**Hors périmètre.** Dépôt, client Godot, outil de référence.

---

## L1 — Dépôt dans le solveur et rejeu (sonnet, après L0)

**But.** Faire évoluer la carte pendant la conduite et garder le rejeu déterministe.

**Fichiers.** `src/RacingGame.Physics/TrackRubberState.cs` (ajout `Deposit…`), `src/RacingGame.Physics/VehicleSimulator.Tires.cs` (appel), fichiers du rejeu (`ReplayFile`, chercher par grep), `src/RacingGame.Client/RacingGameRoot.cs` (construction de l'état, ligne ~124), nouveau `src/RacingGame.Physics.Headless/RubberDepositScenarios.cs`.

**Travail.**
1. `TrackRubberState.DepositFromWheel(station, offset, lateralSlipSign, slidingPowerW, normalLoadN, distanceRolledM, dt)` :
   - gomme fine : `rubber += DepositPerJoule · P · dt` étalée sur la largeur de l'aire de contact ;
   - billes : `marbles += MarblesPerJoule · max(0, P − MarblesThresholdWatts) · dt`, déposées à `offset + lateralSlipSign · MarblesThrowMeters` (étalement ±0,4 m) ;
   - balayage : sous la roue, `marbles *= 1 − MarblesSweepPerMeter · distanceRolledM` si la charge > 500 N ;
   - pluie (`wet`) : `marbles *= 1 − 0,02 · dt` sur les cellules touchées ;
   - bornes 0..1, aucun dépôt hors bande.
2. Calcul de `P` (puissance de glissement) dans le solveur à partir des forces et vitesses de glissement déjà calculées pour la roue (`VehicleSimulator.Tires.cs`, autour de `_tireSpatial.Step`).
3. Sessions : la carte **persiste entre les essais** d'une même session (la piste évolue). Au début de chaque essai, mémoriser l'empreinte de la grille de départ.
4. Rejeu : enregistrer les paramètres triés `rubber.level` (niveau de l'état de piste) et `rubber.sha256` (empreinte de la grille au départ de l'essai) dans la liste existante (clé, valeur) de l'en-tête — pas de changement de format. Écrire la grille de départ à côté du rejeu (`<fichier>.rubber.bin`, format `RRB1`). Au rejeu : charger ce fichier, vérifier l'empreinte, sinon refuser avec un message en français.
5. `RacingGameRoot` : construire `TrackRubberState` si `stage.RubberBaseline` existe, avec `initial = baseline.Clone()` mis à l'échelle par le niveau d'état de piste (paramètre `RubberLevel` lu dans les réglages ; par défaut 0 = « neuve »). L7 ajoutera le choix dans le menu.

**Scénarios.**
- Roue bloquée en ligne droite : la gomme augmente seulement sous la trajectoire des roues ; aucune bille sous le seuil.
- Dérive : billes déposées du côté extérieur, à `MarblesThrowMeters ± 0,4` m.
- Passages répétés sur des billes : elles diminuent.
- Énergie nulle → grille inchangée au bit près.
- Rejeu : un tour avec carte non vide enregistré, relu et re-simulé → états identiques au bit près (s'inspirer du scénario « Replay : un tour de l'ovale… ») ; grille annexée altérée → refus.

**Doc.** `docs/replay.md` (paramètres `rubber.*`, fichier annexe, refus), section « Gomme sur la piste » du README physique (dépôt, billes, balayage, pluie).

---

## L2 — Outil de carte de référence et carte d'Imola (haiku, après L1)

**But.** Produire pour chaque circuit une carte « fin de week-end de course » et calibrer `depositPerJoule` / `marblesPerJoule`.

**Fichiers.** `src/RacingGame.Physics.Headless/` (option de ligne de commande, cf. `HeadlessOptions.cs`), nouveau `RubberBaselineTool.cs`, `src/RacingGame.Client/stages/imola_2024/stage.json` et `rubber.bin`, `tools/README.md`, `docs/integration-circuit-toolkit.md`.

**Travail.**
1. Option `--build-rubber-map --stages <dossier> --stage <id> [--car-laps 600] [--spread 0.35] [--seed 1]`.
2. Simuler un tour du pilote IA (réutiliser `LapSimulation` comme `OptimalLapScenarios`) avec une `TrackRubberState` vide et `DepositPerJoule = MarblesPerJoule = 1` → grille brute `G` (unités : joules).
3. Construire la référence : somme de `car-laps` copies de `G` décalées latéralement par une marche aléatoire lissée (écart-type `spread`, corrélée sur 50 m, graine fixe). Normaliser : gomme au 95e centile des cellules roulées = 1 ; billes au 95e centile = 0,6.
4. En déduire `depositPerJoule = 1 / (car-laps · p95(G.Rubber))` et `marblesPerJoule` de même, puis les écrire dans le bloc `rubber` de `stage.json` avec `"map": "rubber.bin"`.
5. Générer `imola_2024/rubber.bin` et afficher seulement : taille de la grille, p50/p95 de la gomme et des billes, valeurs écrites.

**Scénario.** La carte d'Imola se charge ; sur la trajectoire de l'IA, gomme moyenne > 0,6 ; à 4 m de la trajectoire, < 0,2 ; billes surtout à l'extérieur des virages (rapport extérieur/intérieur > 2 sur les 5 virages les plus serrés).

**Doc.** `tools/README.md` (index), `docs/integration-circuit-toolkit.md` (nouvelle étape « Carte de gomme de référence » entre 5 et 6 ; ajout à la fiche courte pour un agent).

---

## L3 — Émission des traces de glisse (sonnet, vague 1)

**But.** Produire, côté session, des échantillons de traces espacés régulièrement, sans dépendre de la cadence d'affichage.

**Fichiers.** Nouveaux : `src/RacingGame.Session/SkidMarks.cs` (`SkidMarkSample`, `SkidMarkQueue`, `SkidMarkSettings`, émetteur), `src/RacingGame.Physics.Headless/SkidMarkScenarios.cs`. Modifiés : `src/RacingGame.Session/PhysicsSession.cs`, `Program.cs`.

**Modèle à suivre.** `CabinVibrationQueue` / `ConfigureCabinVibration` dans `PhysicsSession.cs` (alimentation à chaque pas, sous-pas compris) et `src/RacingGame.Session/CabinVibration.cs`.

**Travail.**
1. À chaque pas, pour chaque roue en contact : puissance de glissement à partir de `WheelTelemetry` (forces, `LongitudinalSlipRatio`, `SlipAngleRadians`, vitesse du véhicule). Intensité = `clamp((P − StartWatts) / (FullWatts − StartWatts), 0, 1)`.
2. Émettre un échantillon chaque fois que le contact a parcouru `SpacingMeters` depuis le dernier, en interpolant la position entre deux pas (à 400 Hz, 80 m/s = 20 cm par pas). `StartsStrip = true` au premier échantillon après une interruption (intensité nulle, perte de contact, nouvel essai).
3. `NormalUp` et `OnCurb` : interroger `ITrackQuery` de la session au point de contact (`MaterialId == Curb`).
4. File pleine : ignorer l'échantillon, compter les pertes (propriété `Dropped`).

**Scénarios.**
- Roue bloquée en ligne droite (freinage sans ABS) : ruban continu, espacement 5 cm ± 1 cm, intensité > 0,8.
- Freinage ABS : intensité qui oscille ; nombre de rubans (`StartsStrip`) cohérent avec la période du modulateur à ±1 cycle (réutiliser la configuration d'`AbsModulatorScenarios`).
- Roulage normal à 50 km/h : aucun échantillon.
- File SPSC : producteur et consommateur sur deux threads, aucune perte ni duplication sous la capacité.

**Doc.** `src/RacingGame.Session` : section dans le README le plus proche ou dans `docs/ARCHITECTURE.md` (« Flux d'une commande et de l'état publié » : nouvelle file), réglages `SkidMarkSettings`.

---

## L4 — Rendu des traces de glisse (sonnet, après L3)

**But.** Rubans noirs réalistes par roue, persistants pendant la session.

**Fichiers.** Nouveaux : `src/RacingGame.Client/Track/SkidMarkRenderer.cs`, `SkidMark.gdshader`, `tools/verify_skidmarks.gd`. Modifiés : `src/RacingGame.Client/RacingGameRoot.cs` (création, `ConfigureSkidMarks`, vidage de la file dans `_Process`), `tools/verify.ps1` (ligne `Invoke-GodotTest 'skidmarks-test' 'verify_skidmarks.gd' @('--skidmarks')`).

**Travail.**
1. Vider `SkidMarkQueue` à chaque image ; convertir avec `CoordinateConverter`.
2. Maillage en anneau : 16 morceaux `MeshInstance3D` de 2 048 quads ; seul le morceau courant est reconstruit ; les plus anciens sont recyclés (capacité totale 32 768 segments). Quad entre deux échantillons d'un même ruban, largeur `WidthMeters`, posé à `+0,01 m` le long de la normale (`+0,02 m` sur vibreur).
3. Shader : transparent, `depth_draw_never`, albédo quasi noir, alpha = intensité × motif de sculpture (3 bandes longitudinales légères), extrémités adoucies, rugosité légèrement plus faible que l'asphalte. Atténuation au-delà de 150 m de la caméra.
4. Remise à zéro seulement au changement de circuit (pas au reset d'essai).

**Vérification.** `verify_skidmarks.gd` : charge Imola, injecte une série d'échantillons synthétiques (ruban continu + ruban haché), vérifie le nombre de quads, l'absence d'erreur, et enregistre une capture dans `artifacts/gomme-piste/skidmarks.png`. Lancer uniquement ce script avec Godot (`Godot_exe/Godot_v4.7.2-stable_mono_win64_console.exe`, cf. `CLAUDE.md`), pas toute la validation.

**Doc.** `src/RacingGame.Client` : README du dossier `Track` ou section du README client ; signaler l'essai en jeu restant (freinage bloqué, ABS, dérive, vibreur).

---

## L5 — Rendu de la gomme sur la piste (sonnet, après L0)

**But.** Assombrir la trajectoire et afficher les billes sur tous les circuits, sans toucher aux matériaux importés.

**Principe.** Une surcouche transparente construite au chargement à partir des triangles physiques `Asphalt` et `Curb` de `ImportedTrack.Triangles`, qui sont les mêmes surfaces que la route visible. Chaque sommet reçoit `(station, offset)` via `stage.Course.Road.Project` dans `UV` ; les triangles qui chevauchent la ligne de départ (saut de station) sont dépliés.

**Fichiers.** Nouveaux : `src/RacingGame.Client/Track/RubberOverlay.cs`, `RubberOverlay.gdshader`, `tools/verify_rubber_overlay.gd`. Modifiés : `RacingGameRoot.cs` (création après chargement du circuit), `tools/verify.ps1`.

**Travail.**
1. Construction du maillage sur un thread d'arrière-plan (projection de chaque sommet unique), puis ajout à la scène. Décalage de 0,01 m le long de la normale.
2. Texture `RG8` de `StationCells × LateralCells` mise à jour quand `TrackRubberState.Latest.Version` change (au plus 4 fois par seconde). Si `StationCells > 16384`, replier en plusieurs colonnes et faire le calcul inverse dans le shader.
3. Shader transparent, `depth_draw_never` : gomme → albédo sombre avec alpha `0,55 · rubber`, rugosité réduite ; billes → texture de granulés procédurale (bruit), alpha `0,8 · marbles`, rugosité élevée ; sous la pluie (uniforme `wet`), la gomme devient plus brillante.
4. Sans `TrackRubberState` : pas de surcouche.

**Vérification.** `verify_rubber_overlay.gd` : charge Imola avec une grille synthétique (bande de gomme au centre, billes sur un bord), vérifie le nombre de triangles de la surcouche (> 0, = triangles Asphalt+Curb), l'absence d'erreur, et enregistre deux captures (virage et vibreur) dans `artifacts/gomme-piste/`. Contrôler visuellement l'absence de scintillement (z-fighting) et le décalage éventuel entre route physique et route visible ; le signaler s'il existe.

**Doc.** Section « Gomme visible » dans le README client du dossier `Track` ; `docs/integration-circuit-toolkit.md` : rien à faire par circuit, rendu automatique.

---

## L7 — État de piste dans le menu (haiku, après L1)

**But.** Laisser le joueur choisir l'état de piste avant de rouler.

**Fichiers.** Menu de choix du circuit dans `src/RacingGame.Client` (le trouver par grep sur `StageCatalog` ou `PitLimitKph`), réglages persistants existants (même mécanisme que les autres réglages de session).

**Travail.** Sélecteur « État de piste » : Neuve (0), Essais (0,5), Course (1). Valeur persistante, transmise à `RubberLevel` (L1). Désactivé si le circuit n'a pas de carte de référence. Ajouter le contrôle au script Godot d'interface existant le plus proche s'il couvre déjà ce menu.

**Doc.** `src/RacingGame.Client/controls.md` si le menu y est décrit, sinon README client.

---

## L8 — Validation complète et cohérence (haiku, après tout)

1. Sur `feature/gomme-piste` fusionnée : validation complète selon `CLAUDE.md` (commande `cmd /c ... verify.ps1 -GodotPath ...`, ajouter `-ImportAssets` si de nouvelles ressources sont à importer), puis filtrer le journal sur `FAIL|error`.
2. En cas d'échec : vérifier s'il est préexistant (`git stash` ou branche `main`), sinon rendre compte du scénario et de l'erreur, sans corriger.
3. Vérifier que chaque doc citée dans les lots a bien été modifiée (`git diff --stat main`) et que `tools/README.md` liste l'outil de L2.
4. Compte rendu : résultats, échecs, essais en jeu restants (traces au freinage bloqué, ABS, dérive, sur vibreur ; gomme visible ; sensation d'adhérence sur la trajectoire et sur les billes ; pluie).

## Suite : chantier surfaces hors piste

Directive pour l'orchestrateur, à appliquer **sans attendre de nouvelle instruction** une fois L8 terminé :

1. **Condition** : la validation complète de L8 est verte, ou ses seuls échecs sont préexistants et identifiés comme tels. Sinon, s'arrêter, rendre compte et ne pas enchaîner.
2. Committer l'état final de `feature/gomme-piste`, puis créer `feature/surfaces-hors-piste` **depuis `feature/gomme-piste`**. La fusion dans `main` reste à la décision de l'utilisateur et n'est pas requise pour enchaîner.
3. Exécuter [surfaces-hors-piste.md](surfaces-hors-piste.md) de la même façon :
   - lancer les lots par vagues, avec le modèle indiqué pour chacun ;
   - faire tourner les lots d'une même vague en parallèle, chacun dans son worktree ;
   - donner à chaque agent la section de son lot, plus « Règles communes » et « Contrats figés » ;
   - fusionner entre les vagues ;
   - faire la validation Godot complète une seule fois, à son lot L6.
4. Rendre deux comptes rendus brefs, un par chantier. Celui de gomme-piste est donné avant d'enchaîner.

Points que ce chantier doit déjà respecter pour la suite (sans les implémenter ici) :
- Le format `RRB1` porte un numéro de version (u16) et la lecture refuse proprement une version inconnue. La suite ajoute une couche `Debris` en version 2.
- `GripFactor` décide du choix des coefficients à partir de `SurfaceMaterialId`, et non de `SurfaceType`. Pour l'état mouillé, l'appelant calcule `wet` à partir de `WaterDepthMeters > 0` ou `Surface == TarmacWet`, sans supposer qu'un vibreur a le type `TarmacDry`. La suite ajoute `SurfaceType.Curb`.
- `RubberSnapshot` et le shader de la surcouche restent extensibles à un troisième canal (débris) : pas de format figé sur deux octets sans version.

## Décision ouverte

La calibration actuelle de la Porsche (télémétrie MoTeC d'un week-end de course) correspond plutôt à une piste gommée. Par défaut, l'état « neuve » garde le comportement actuel ; recaler ensuite si l'état « course » doit devenir la référence de calibration.
