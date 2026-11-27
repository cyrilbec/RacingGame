# Chantier « physique des surfaces hors piste » — plan par lots

Orchestrateur : Sonnet, thinking medium

Plan d'exécution destiné à des sous-agents peu coûteux. Chaque lot est un prompt autonome : l'orchestrateur copie la section du lot, avec les sections « Règles communes » et « Contrats figés », dans le prompt de l'agent.

## Prérequis bloquant

Le chantier **« gomme sur la piste »** ([gomme-piste.md](gomme-piste.md)) doit être **entièrement réalisé et validé** avant le lancement de L0. Il enchaîne lui-même sur ce plan (section « Suite : chantier surfaces hors piste » de gomme-piste.md). La branche `feature/surfaces-hors-piste` part alors de `feature/gomme-piste`, ou de `main` si gomme-piste y a déjà été fusionné. Le lot L7 étend sa grille (`RubberGrid`), son état de session (`TrackRubberState`), sa formule d'adhérence et son rendu. L0 doit aussi préserver le calcul de la pluie utilisé par `GripFactor` après l'ajout de `SurfaceType.Curb`.

Avant de commencer, l'orchestrateur vérifie que `src/RacingGame.Physics/Track/RubberGrid.cs` et `TrackRubberState.cs` existent sur la branche de départ. Sinon, il s'arrête et le signale.

## Constat (état au 2026-11-26)

- `FlatBvhTrackQuery.ToSurfaceType` replie les matériaux : `Grass → Mud`, `Sand → Gravel`, `Dirt → Dirt`, `Curb → TarmacDry`. Sable et gravier ont donc le même comportement, et l'herbe utilise le profil de la boue.
- Les profils hors piste (`gravel`, `dirt`, `mud`, `snow`, `ice`) sont définis **par véhicule** dans `vehicle.json`. La Porsche ne définit que `tarmacDry` et `tarmacWet`. Les autres profils sont remplis de zéros, et `VehicleSimulator.ConfigureSurfaceProfiles` (`VehicleSimulator.Tires.cs`) retombe alors sur le **grip du pneu sur asphalte** (`TireLongitudinalGrip`/`TireLateralGrip`), sans creusement ni traînée. Hors piste, la voiture adhère donc presque comme sur la piste : c'est la cause principale du défaut ressenti.
- `RollingResistance` et `LateralPlowDrag` sont additionnés à la force du pneu puis bornés par `ClampGrip`. La résistance du sol ne peut donc jamais dépasser l'adhérence, alors qu'un bac à gravier freine surtout par enfoncement et bulldozing, sans passer par le frottement du pneu.
- La rugosité (`FlatBvhTrackQuery.Roughness`) est codée en dur. Elle n'agit que si le profil a une `RoughnessLoadAmplitude`, qui vaut 0 par défaut.
- Il n'y a ni enfoncement de la roue, ni contact du fond plat avec le sol meuble, ni effet de l'herbe mouillée.

## Objectif

1. **Catalogue global des surfaces hors piste** (`surfaces.json`). Il ne dépend ni du circuit ni du véhicule : une même surface se comporte de la même façon sur tous les circuits. Seuls les profils d'asphalte (`tarmacDry`, `tarmacWet`) restent propres au véhicule, car ils dépendent du pneu.
2. **Physique spécifique par surface**, avec un modèle sol/pneu inspiré de la terramécanique (Bekker pour l'enfoncement, Janosi-Hanamoto pour le cisaillement) :
   - **Herbe** : faible adhérence, qui chute fortement avec la vitesse de glissement (la sève et les brins lubrifient). Elle est très dégradée quand l'herbe est mouillée. Enfoncement faible, sol bosselé. Freiner roues bloquées n'y sert presque à rien.
   - **Gravier** (bac FIA, galets roulés de 5 à 16 mm sur environ 250 mm de profondeur) : adhérence moyenne avec un pic à fort glissement. Enfoncement marqué, qui diminue avec la vitesse (la roue survole la couche). Forte résistance au roulement par compactage et bulldozing. Une roue bloquée pousse un bourrelet de gravier devant elle. Une glisse latérale crée une butée qui peut faire basculer la voiture. Le fond plat touche le gravier et la voiture peut s'échouer.
   - **Sable** : enfoncement plus profond que le gravier. Le patinage fait creuser la roue (enfoncement lié au glissement) : une voiture arrêtée dans le sable ne doit presque pas pouvoir en sortir seule. Freine plus vite que le gravier.
   - **Terre** (bas-côtés compacts) : adhérence assez bonne mais rugueuse, enfoncement faible. Elle devient de la boue quand elle est mouillée.
3. **Forces du sol séparées du frottement du pneu** : le compactage et le bulldozing ne sont plus bornés par `ClampGrip`.
4. **État par roue** : enfoncement dynamique avec constantes de temps, surface vue par roue et mélange déjà existant aux transitions.
5. **Nettoyage** de l'ancienne physique : profils hors piste par véhicule, repli sur le grip d'asphalte, `SurfaceType.Mud`, `Snow` et `Ice`, rugosité codée en dur, champs de creusement et de traînée dans `SurfacePhysicsProfile`.
6. **Retour de force, audio et rendu** cohérents avec les nouvelles surfaces.
7. **Facteur d'adhérence hors piste par pneu** : facultatif, par surface et par modèle de pneu. Un slick tient moins qu'un pneu de route sur l'herbe ou la terre. La surface reste décrite par le catalogue global ; seul le pneu module son μ.
8. **Vibreurs** : un type de surface à part. Leur adhérence dérive du profil d'asphalte du véhicule, multiplié par les facteurs du catalogue. La peinture est un peu moins adhérente au sec et nettement plus glissante sous la pluie.
9. **Débris ramenés sur la piste** : une roue sale dépose sur l'asphalte la terre, le gravier ou le sable qu'elle perd. Ces dépôts forment une couche `Debris` de la grille du chantier gomme-piste : glissante, balayée par les passages et visible au rendu.

Comportement inchangé sur l'asphalte : tant que les roues ne touchent pas une surface hors piste, les forces sont identiques à aujourd'hui (même pas fixe, mêmes entrées, mêmes résultats). Toutes les assertions existantes sur l'asphalte et le mouillé restent vertes sans retouche de seuil.

## Vagues et modèles

| Vague | Lot | Modèle | Dépend de | Parallélisable avec |
|---|---|---|---|---|
| 0 | Chantier gomme-piste terminé et fusionné | — | — | — |
| 1 | L0 Contrats, catalogue, nettoyage | sonnet | gomme-piste | — |
| 2 | L1 Sol meuble : enfoncement, compactage, bulldozing, fond plat | sonnet | L0 | L2, L4 |
| 2 | L2 Frottement par surface, facteur pneu, vibreurs, herbe mouillée, pneus sales | sonnet | L0 | L1, L4 |
| 2 | L4 Rendu : projections et poussière par surface | haiku | L0 | L1, L2 |
| 3 | L3 Retour de force et audio par surface | sonnet | L1, L2 | L5, L7 |
| 3 | L5 Calibrage : scénarios de référence et table des cibles | haiku | L1, L2 | L3, L7 |
| 3 | L7 Débris sur la piste : couche, dépôt, balayage, adhérence | sonnet | L2 | L3, L5 |
| 4 | L8 Rendu des débris sur la piste | haiku | L7 | — |
| 5 | L6 Validation complète et cohérence de la doc | haiku | tous | — |

Orchestration :
- Branche de travail `feature/surfaces-hors-piste`, créée depuis `feature/gomme-piste` validée, ou depuis `main` si gomme-piste y est déjà fusionné.
- L0 est seul dans sa vague, car il change un enum utilisé par la télémétrie, l'audio et la session. Il doit compiler tout le dépôt.
- Les lots d'une même vague tournent en parallèle, chacun dans son worktree (`isolation: "worktree"`), et committent sur leur propre branche. L'orchestrateur fusionne entre deux vagues. L1 et L2 touchent tous deux `ComputeTireForces`. L1 écrit dans un nouveau fichier `VehicleSimulator.Soil.cs`, L2 dans `VehicleSimulator.TireContamination.cs`, et chacun ne modifie `VehicleSimulator.Tires.cs` qu'à un point d'appel. Un conflit sur ces points d'appel se résout en gardant les deux.
- Un agent qui échoue deux fois sur le même point s'arrête et rend compte. L'orchestrateur relance alors le lot avec sonnet si c'était un lot haiku.

## Règles communes (à inclure dans chaque prompt)

- Lire `CLAUDE.md` et `AGENTS.md` à la racine : ils font foi (périmètre de lecture, économie de tokens, documentation obligatoire, validation).
- Ne pas parcourir le dépôt : partir des fichiers cités dans le lot, chercher avec grep avant d'ouvrir et lire par plages.
- Itérer avec `./tools/verify.ps1 -HeadlessOnly` en filtrant la sortie (`| Select-String 'error|FAIL|PASS'`). Ne lancer Godot que dans L4, L8 (script ciblé) et L6.
- Physique : pas fixe, entrées reproductibles, unités SI, aucune allocation dans la boucle de simulation, déterminisme du rejeu conservé. Les valeurs physiques sont des **estimations documentées** (source ou raisonnement indiqué en commentaire ou dans la doc), pas des nombres magiques.
- Nouveaux scénarios headless : dans un nouveau fichier `*Scenarios.cs` du lot, enregistrés par un appel `Run` avec un libellé `PASS`/`FAIL` explicite, et inscrits au catalogue `src/RacingGame.Physics.Headless/README.md` (procédure dans `docs/CONTRIBUTING.md`, section « Ajouter un scénario headless »).
- Ne pas affaiblir une assertion existante sur l'asphalte. Une assertion existante qui dépendait de l'ancien repli hors piste se réécrit pour le nouveau modèle, et le compte rendu explique pourquoi.
- Documentation mise à jour par sections ciblées dans le même lot : rôle, unité et valeur par défaut de chaque paramètre.
- Commit en fin de lot sur la branche du worktree, avec des chemins explicites et un message en français.

## Contrats figés

### Énumérations (`src/RacingGame.Physics/Track/ITrackQuery.cs`)

- `SurfaceMaterialId` est **inchangé** : c'est le format binaire des terrains importés, donc aucun réimport n'est nécessaire.
- `SurfaceType` devient `{ TarmacDry = 0, TarmacWet = 1, Grass = 2, Gravel = 3, Sand = 4, Dirt = 5, Curb = 6 }`. `Mud` disparaît (la boue devient l'état mouillé de `Dirt`). `Snow` et `Ice` sont supprimés, car le rallye est abandonné.
- Correspondance des matériaux : `Asphalt → TarmacDry` ; `Curb → Curb` ; `Grass → Grass` ; `Gravel → Gravel` ; `Sand → Sand` ; `Dirt, Snow, Ice → Dirt`. L'importeur AC (`tools/assetto_corsa/import_ac_track.py`) n'émet plus `SNOW`/`ICE`, les remplace par `DIRT` et affiche un avertissement.
- **Mouillé** : un échantillon est mouillé si `WaterDepthMeters > 0` ou si sa surface est `TarmacWet`. C'est la règle de `gomme-piste`. Un vibreur mouillé reste `Curb` et non `TarmacWet` : L0 vérifie que l'appel `GripFactor(material, wet, …)` de gomme-piste reçoit toujours le bon `wet` sur les vibreurs.
- Télémétrie (`PhysicsTelemetry`, `AudioWheelState`) : les noms ne changent pas. `SurfaceWeights0To3` (`Vector4`) contient sec, mouillé, herbe, gravier ; `SurfaceWeights4To6` (`Vector3`) contient sable, terre, vibreur. Seul l'ordre documenté change.

### Catalogue (`src/RacingGame.Physics/Surfaces/`, créé par L0)

```csharp
/// Propriétés physiques d'un sol hors piste, indépendantes du circuit et du véhicule. Unités SI.
public readonly record struct OffTrackSurfaceSpec(
    // Cisaillement pneu-sol
    float PeakFriction,               // μ de pic (sans dimension)
    float SlidingFrictionFraction,    // part de μ conservée en glisse rapide (0..1)
    float SlidingVelocityScaleMps,    // échelle de la baisse avec la vitesse de glissement (m/s)
    float PeakSlipRatio,              // glissement longitudinal au pic
    float PeakSlipAngleDegrees,       // angle de dérive au pic (°)
    float WetFrictionFactor,          // multiplicateur de μ quand le sol est mouillé (0..1)
    // Enfoncement (Bekker) et résistance du sol
    float LayerDepthMeters,           // épaisseur meuble maximale (m)
    float SinkageExponent,            // n de Bekker
    float CohesiveModulus,            // k_c (N/m^(n+1))
    float FrictionalModulus,          // k_φ (N/m^(n+2))
    float SpeedReliefMps,             // vitesse à laquelle l'enfoncement d'équilibre est divisé par deux
    float SlipSinkageGain,            // enfoncement supplémentaire par unité de glissement
    float SinkTimeConstantSeconds,    // établissement de l'enfoncement
    float BulldozingCoefficient,      // poussée passive du sol devant et à côté de la roue (sans dimension)
    float SoilDensityKgM3,
    float ChassisFriction,            // frottement du fond plat sur ce sol
    // Texture
    float Roughness,                  // 0..1, remplace FlatBvhTrackQuery.Roughness
    float RoughnessLoadAmplitude,     // 0..0.25
    float RoughnessWavelengthMeters);

public sealed class SurfaceCatalog
{
    public static SurfaceCatalog Default { get; }      // chargé depuis surfaces.json, valeurs de repli en code
    public ref readonly OffTrackSurfaceSpec Get(SurfaceType type);  // Tarmac* : spec neutre (aucun enfoncement)
    public static SurfaceCatalog Load(string path);    // valide et lève InvalidDataException si une valeur est hors bornes
}
```

```csharp
/// Vibreur : multiplicateurs du profil d'asphalte du véhicule (sec ou mouillé selon l'échantillon). Rigide, sans enfoncement.
public readonly record struct CurbSurfaceSpec(float DryGripFactor, float WetGripFactor, float SlidingFrictionFraction);

/// Pneus sales : prise sur sol meuble, perte d'adhérence sur l'asphalte, nettoyage en roulant.
public readonly record struct TireContaminationSpec(
    float PickupPerJoule,            // contamination (0..1) gagnée par joule de glissement sur sol meuble
    float PickupPerMeter,            // contamination gagnée par mètre roulé sur sol meuble
    float MaxGripLoss,               // perte de μ sur l'asphalte à contamination 1 (0..1)
    float CleanDistanceMeters,       // distance sur l'asphalte pour passer de 1 à 0,1 sans glisse
    float SlideCleaningGain);        // accélération du nettoyage par la glisse
// SurfaceCatalog expose aussi : ref readonly CurbSurfaceSpec Curb { get; } et ref readonly TireContaminationSpec Contamination { get; }
```

Facteur par pneu (dans `TireModelSettings`, lu depuis `physics.tires.frontModel/rearModel.offTrackGrip`) :

```csharp
/// Multiplicateurs de μ hors piste propres au pneu ; absent = 1 partout. Bornes 0,5..1,5.
public readonly record struct OffTrackGripFactors(float Grass = 1f, float Gravel = 1f, float Sand = 1f, float Dirt = 1f, float Curb = 1f);
```

- Fichier de données : `src/RacingGame.Client/surfaces/surfaces.json`, avec un schéma `surfaces.schema.json` à côté. Le client et le headless lisent le même fichier.
- `VehicleSimulator` reçoit le catalogue par son constructeur (paramètre facultatif, `SurfaceCatalog.Default` par défaut) pour que les scénarios puissent l'injecter.

### Valeurs initiales (estimations à documenter, à affiner par L5)

| Surface | μ pic | glisse | pic κ / α | humide × | couche (m) | n | k_c (kN/m^(n+1)) | k_φ (kN/m^(n+2)) | relief (m/s) | bulldozing | fond plat μ |
|---|---|---|---|---|---|---|---|---|---|---|---|
| Herbe | 0,50 | 0,60 | 0,12 / 9° | 0,50 | 0,03 | 0,7 | 5 | 1500 | 15 | 0,3 | 0,35 |
| Gravier | 0,60 | 0,90 | 0,25 / 18° | 0,95 | 0,25 | 1,0 | 0 | 900 | 25 | 1,2 | 0,60 |
| Sable | 0,53 | 0,95 | 0,30 / 20° | 1,05 | 0,30 | 1,1 | 1 | 1528 | 18 | 1,5 | 0,55 |
| Terre | 0,70 | 0,75 | 0,15 / 12° | 0,55 | 0,04 | 0,8 | 5 | 1515 | 20 | 0,6 | 0,45 |

Sources : sable sec et limon sableux d'après J. Y. Wong, *Theory of Ground Vehicles* (Land Locomotion Lab) ; μ du sable ≈ tan φ avec φ = 28° ; gravier et herbe estimés.

Autres valeurs initiales (estimations) :
- **Vibreur** : `DryGripFactor` 0,90, `WetGripFactor` 0,70 (appliqué au profil `tarmacWet`), `SlidingFrictionFraction` 0,85.
- **Contamination** : `MaxGripLoss` 0,25, `CleanDistanceMeters` 300, `PickupPerMeter` 0,05 sur l'herbe, la terre et le sable, et la moitié sur le gravier (galets roulés, peu collants).
- **Facteurs de la Porsche (slicks)** : herbe 0,85, terre 0,90, gravier 1,0, sable 1,0, vibreur 1,0.

## L0 — Contrats, catalogue, nettoyage (sonnet)

Objectif : poser les contrats et supprimer l'ancienne voie hors piste. La physique reste provisoire (frottement du catalogue via le modèle à brosses existant, sans enfoncement) mais tout compile et toutes les assertions sur l'asphalte passent.

1. Appliquer les énumérations et la correspondance des matériaux des contrats figés (`ITrackQuery.cs`, `FlatBvhTrackQuery.cs`, `ImportedTrack.cs`). `Roughness(...)` lit le catalogue.
2. Créer `Surfaces/OffTrackSurfaceSpec.cs`, `Surfaces/SurfaceCatalog.cs`, `surfaces.json` et son schéma, avec les valeurs initiales.
3. `VehicleSimulator.ConfigureSurfaceProfiles` : les profils hors piste sont construits depuis le catalogue (μ, pics, glisse), plus depuis `vehicle.json`. **Supprimer le repli sur `TireLongitudinalGrip`/`TireLateralGrip`** pour les surfaces hors piste.
4. Nettoyage :
   - `SurfaceType.Mud`, `Snow`, `Ice` et tous leurs usages, y compris les scénarios. L'importeur AC remplace `SNOW`/`ICE` par `DIRT`.
   - `VehicleSpecs` : `GravelProfile`, `DirtProfile`, `MudProfile`, `SnowProfile`, `IceProfile` et leurs cas dans `GetSurfaceProfile` et la validation.
   - `VehicleConfigLoader.SurfaceSetConfiguration` : ne garder que `TarmacDry` et `TarmacWet`. Un manifeste qui contient encore `gravel`, `dirt`, `mud`, `snow` ou `ice` est refusé avec un message qui renvoie vers `surfaces.json`.
   - `vehicle.schema.json` : retirer ces profils.
   - `SurfacePhysicsProfile` : retirer `LongitudinalDiggingStart/Peak`, `LateralPlowDrag`, `SurfaceRoughness` et `RoughnessLoadAmplitude` si plus rien ne les lit après le branchement de L1. Sinon, laisser un `// TODO L1` et les retirer dans L1.
   - Scénarios : `DynamicsScenarios.cs` (l. 150 à 152), `FfbPhysicsScenarios.cs` (l. 281), `SyntheticStage.cs` et les scénarios `Stage*` qui utilisent `Gravel`/`Mud` : les adapter au catalogue (`SurfaceType.Grass` remplace `Mud`).
5. Télémétrie et consommateurs (`PhysicsTelemetry.cs`, `VehicleSimulator.Contract.cs`, `AudioContracts.cs`, `AudioRuntime.cs`, `DriverObservation.cs`, `VehicleView.cs`) : adapter au nouvel ordre des poids par surface sans changer de comportement audio ou visuel (correspondance provisoire : herbe → ancien `Mud`, sable → ancien `Gravel`, vibreur → ancien sec).
6. `Curb` : dans ce lot, le profil d'un vibreur est provisoirement identique à `TarmacDry` (ou `TarmacWet` s'il est mouillé). Les assertions de `KerbScenarios` restent vertes. `VehicleSimulator.Chassis.cs` (l. 182) continue de tester `MaterialId == Curb`. Vérifier que l'appel `GripFactor` de gomme-piste reçoit le bon `wet` sur un vibreur.
7. Scénario `SurfaceCatalogScenarios.cs` : le catalogue se charge, rejette une valeur hors bornes, la correspondance des matériaux est correcte (y compris `Curb → Curb` et `Snow → Dirt`), et un véhicule qui contient encore un profil `gravel` est refusé.
8. Doc : `src/RacingGame.Client/vehicles/README.md` (ligne `surfaces`), `src/RacingGame.Physics/README.md`, `docs/PHYSICS.md` (nouvelle section « Surfaces hors piste »), `docs/tire-model.md` et le README de `tools/assetto_corsa/` (remplacement de `SNOW`/`ICE`).

## L1 — Sol meuble : enfoncement, compactage, bulldozing, fond plat (sonnet, après L0)

Fichier principal : `src/RacingGame.Physics/VehicleSimulator.Soil.cs`. `ComputeTireForces` et le contact de roue n'ont qu'un point d'appel chacun.

1. **Enfoncement par roue** `_sinkageMeters[wheel]`. La pression de contact vaut p = Fz / (b · L) (largeur et longueur d'empreinte tirées du modèle de pneu ; à défaut, p ≈ pression de gonflage). L'enfoncement d'équilibre suit Bekker, z_eq = (p / (k_c/b + k_φ))^(1/n). Il est réduit par la vitesse, z_eq / (1 + v / SpeedReliefMps), augmenté par le glissement, × (1 + SlipSinkageGain · |κ|), et borné par `LayerDepthMeters`. z suit z_eq avec `SinkTimeConstantSeconds`. Hors sol meuble, z revient à 0 en 0,1 s environ. Chaque grandeur est pondérée par les poids du patch (transitions).
2. **Hauteur de contact** : la roue repose z plus bas que la surface interrogée. La caisse descend, et les points de contact du châssis (`VehicleSpecs`, contact caisse-terrain dans `VehicleSimulator.Chassis.cs`) touchent le sol meuble. Le frottement du fond plat vaut alors `ChassisFriction` sur cette surface : c'est l'échouage.
3. **Résistance de compactage** R_c = b · (k_c/b + k_φ) · z^(n+1) / (n+1), opposée à la vitesse de roulement.
4. **Bulldozing** : une force de poussée passive du sol ∝ `BulldozingCoefficient` · ρ · g · b · z² est opposée à la vitesse du point de contact, en longitudinal et en latéral. Elle est appliquée au niveau du sol, ce qui crée un couple de roulis : une glisse latérale dans le gravier peut faire basculer la voiture. Une roue bloquée qui avance pousse un bourrelet ; ce mécanisme remplace l'ancien « digging ».
5. Les forces 3 et 4 sont ajoutées **après** `ClampGrip` : elles ne dépendent pas de l'adhérence du pneu. Retirer `RollingResistance` et `LateralPlowDrag` de la voie hors piste, et supprimer les champs devenus inutiles de `SurfacePhysicsProfile`.
6. Télémétrie par roue : `SinkageMeters`, `SoilResistanceNewtons`. Rejeu : l'enfoncement fait partie de l'état sérialisé si le rejeu sauvegarde l'état des roues (vérifier dans `docs/replay.md`).
7. Scénarios `SoilScenarios.cs` (Porsche, pas fixe) :
   - Gravier, entrée à 150 km/h en ligne droite, sans action : décélération moyenne entre 0,5 et 1,1 g, arrêt entre 50 et 150 m, enfoncement entre 0,04 et 0,12 m.
   - Sable à la même vitesse : arrêt plus court que sur le gravier.
   - Arrêté dans le sable, plein gaz en 1re pendant 5 s : vitesse inférieure à 2 m/s (voiture échouée).
   - Herbe : enfoncement inférieur à 0,02 m.
   - Gravier avec 30° de dérive à 100 km/h : forces finies, déterministes sur deux exécutions, roulis plus fort qu'avec une glisse identique sur l'herbe.
   - Asphalte seul : forces identiques bit à bit avant et après le lot (comparer à une trace de référence enregistrée au début du lot).
8. Doc : `docs/PHYSICS.md` (section « Surfaces hors piste », sous-section « Sol meuble »), `src/RacingGame.Physics/README.md`, `docs/replay.md` si le rejeu change.

## L2 — Frottement par surface, facteur pneu, vibreurs, herbe mouillée, pneus sales (sonnet, après L0)

1. Courbes de frottement : le modèle à brosses lit les pics, la glisse et l'échelle de vitesse du catalogue. Sur sol meuble (gravier, sable), le pic doit être tardif et la chute faible, à la manière de Janosi-Hanamoto : vérifier que le modèle existant le permet, sinon ajouter une forme monotone dans `TireForceModel`. L'herbe chute fortement avec la vitesse de glissement.
2. **Facteur par pneu** : lire `physics.tires.frontModel/rearModel.offTrackGrip` (contrat `OffTrackGripFactors`, bornes 0,5 à 1,5, absent = 1) et multiplier le μ hors piste de chaque essieu par le facteur de la surface. Renseigner les valeurs de la Porsche, mettre à jour `vehicle.schema.json`, et documenter l'ajout pour la Mercedes à venir.
3. **Vibreurs** : profil `Curb` = profil `TarmacDry` × `DryGripFactor`, ou profil `TarmacWet` × `WetGripFactor` si l'échantillon est mouillé, avec la fraction de glisse du catalogue et le facteur pneu `Curb`. Pas d'enfoncement. La géométrie des vibreurs (`KerbScenarios`) n'est pas touchée.
4. **Humidité** : `WetFrictionFactor` s'applique proportionnellement à `WaterDepthMeters` de l'échantillon, ou à l'état de piste mouillée s'il existe. Avec `WetFrictionFactor` 0,55, la terre mouillée devient la boue.
5. **Pneus sales** (fichier `VehicleSimulator.TireContamination.cs`, contrat `TireContaminationSpec`) : chaque roue a une contamination de 0 à 1 qui croît avec la distance et l'énergie de glissement sur herbe, terre, sable ou gravier. Sur l'asphalte et les vibreurs, elle réduit μ de `MaxGripLoss` × contamination, puis décroît avec la distance (`CleanDistanceMeters`, plus vite en glisse). Mémoriser par roue la quantité perdue à chaque pas et la surface d'origine dominante. Exposer pour L7 `internal float TakeShedContamination(int wheel, out SurfaceType origin)`, qui rend la quantité perdue depuis le dernier appel (0 à 1) puis la remet à zéro. Contamination publiée dans la télémétrie.
6. Scénarios `OffTrackGripScenarios.cs` :
   - Freinage de 100 à 0 km/h avec ABS : herbe sèche de 2,5 à 4,5 fois la distance sur l'asphalte ; herbe mouillée au moins 1,6 fois l'herbe sèche ; terre plus courte que l'herbe.
   - Rayon constant à 60 km/h : accélération latérale sur la terre entre 0,55 et 0,8 g.
   - Deux roues droites dans l'herbe, ligne droite et freinage : le lacet part vers l'herbe (signe vérifié).
   - Retour sur l'asphalte après 3 s de patinage dans l'herbe : grip réduit, puis revenu à plus de 95 % après 500 m.
   - Sans contact hors piste, contamination nulle et résultats sur l'asphalte inchangés.
   - Facteur pneu : herbe à 0,85 → distance de freinage sur l'herbe plus longue qu'avec un facteur 1 (rapport entre 1,1 et 1,25) ; sans bloc `offTrackGrip`, résultats identiques au facteur 1.
   - Vibreur : sur un rayon constant à cheval sur un vibreur plat, l'accélération latérale au sec vaut entre 88 % et 98 % de celle sur l'asphalte. Sous la pluie, l'écart entre vibreur et asphalte mouillé est plus grand qu'au sec.
   - `TakeShedContamination` : la somme des quantités rendues sur 500 m d'asphalte est égale, à 1 % près, à la baisse de contamination de la roue.
7. Doc : `docs/tire-model.md`, `docs/PHYSICS.md`, schéma et README de `surfaces.json`, `src/RacingGame.Client/vehicles/README.md` (`offTrackGrip`), `SPECIFICATIONS.md` de la Porsche.

## L3 — Retour de force et audio par surface (sonnet, après L1 et L2)

1. Retour de force (`docs/force-feedback.md`, code FFB) :
   - Texture granuleuse proportionnelle à `Roughness`, à la vitesse et à l'enfoncement, avec une longueur d'onde issue du catalogue.
   - Allègement de la direction sur l'herbe, venant de la faible chasse pneumatique du profil.
   - À-coups latéraux du bulldozing sur le gravier.
   - Pas de nouvel effet « en conserve » : tout dérive des forces physiques ou de la rugosité. Respecter la cible DD (Moza R12 V2, 4 kHz).
   - Supprimer les estimations mouillé, boue, neige et glace devenues sans objet (doc l. 207).
2. Audio (`AudioRuntime.cs`, `AudioContracts.cs`) : roulement de l'herbe, crépitement du gravier, souffle du sable, frottement de la caisse quand le fond plat touche (`ChassisFriction` actif). Réutiliser les bus et événements existants avant d'en créer.
3. Scénarios : étendre `FfbPhysicsScenarios`/`AudioScenarios` ou créer `OffTrackFfbScenarios.cs` (texture nulle sur l'asphalte, croissante avec la vitesse sur le gravier, couple d'auto-alignement plus faible sur l'herbe à angle égal).
4. Essais matériels à signaler dans le compte rendu, sans pouvoir les faire soi-même.

## L4 — Rendu : projections et poussière par surface (haiku, après L0)

`src/RacingGame.Client/Vehicle/VehicleView.cs` (l. 738 et suivantes, `dustWeight`) : remplacer le poids de poussière unique par des émetteurs par surface (touffes et terre pour l'herbe, cailloux pour le gravier, nuage clair pour le sable, poussière brune pour la terre), pondérés par le glissement et la vitesse. Vérification Godot ciblée avec un script `tools/verify_*.gd` existant ou ajouté et indexé dans `tools/README.md`. Doc : section rendu concernée.

## L5 — Calibrage : scénarios de référence et table des cibles (haiku, après L1 et L2)

1. Script `tools/surfaces/calibrate_offtrack.py` (indexé dans `tools/README.md`) : il lance les scénarios headless hors piste et n'affiche qu'un tableau surface × mesure (décélération, distance d'arrêt, g latéral, enfoncement) comparé aux cibles. Les vibreurs (sec et mouillé) et les facteurs pneu de la Porsche en font partie.
2. Ajuster `surfaces.json` dans les bornes des contrats si une cible n'est pas atteinte. Ne pas toucher au code physique : signaler à l'orchestrateur tout écart qui demande une modification de code.
3. Doc : tableau des cibles et des valeurs retenues dans `docs/PHYSICS.md`.

## L7 — Débris sur la piste : couche, dépôt, balayage, adhérence (sonnet, après L2, gomme-piste fusionné)

S'appuie sur les contrats du chantier gomme-piste (`RubberGrid`, `RubberSettings`, `TrackRubberState`, formule de `GripFactor`) et les **étend sans les renommer**.

1. **Couche `Debris`** dans `RubberGrid` : `Span<float> Debris`, valeurs de 0 à 1. `Sample` reçoit une surcharge avec `out float debris`. Le format `RRB1` passe en version 2 : la version 1 se lit toujours, avec `Debris = 0`. `ContentHash` inclut la couche.
2. **Dépôt** (dans le solveur, au même endroit que le dépôt de gomme) : à chaque pas, pour chaque roue en contact avec `Asphalt` ou `Curb`, `TakeShedContamination` donne la quantité perdue. Elle est multipliée par `RubberSettings.DebrisPerContamination`, puis déposée au point de contact avec `Splat` sur un rayon `DebrisSplatRadiusMeters` (0,3 m). Les roues qui patinent ou dérivent hors piste près du bord projettent aussi du gravier sur la piste, proportionnellement à la vitesse de glissement (`DebrisThrowPerJoule`, 0 par défaut si la calibration est incertaine).
3. **Balayage** : comme pour les billes, les débris sous une roue chargée diminuent de `DebrisSweepPerMeter` par mètre roulé (0,08 par défaut). Ils diminuent plus vite sous la pluie : la terre est lessivée.
4. **Adhérence** : la formule de gomme-piste reçoit un terme `− c.DebrisLoss · debris`, au sec comme sous la pluie, avec `DebrisLoss` dans `RubberSurfaceCoefficients` (0,40 sur l'asphalte et 0,45 sur les vibreurs, estimations). La borne de [0,5 ; 1,2] est conservée. Avec `Debris = 0` partout, le facteur est identique au bit près à celui de gomme-piste.
5. **Rejeu et session** : la couche fait partie de l'état sauvegardé, comme `Marbles`. L'état de piste « neuve » remet les débris à zéro.
6. Scénarios `TrackDebrisScenarios.cs` :
   - Sortie de 3 s dans l'herbe puis 300 m d'asphalte : des débris apparaissent le long de la trajectoire de sortie, avec un maximum près du point de retour, et leur somme est cohérente avec la contamination perdue.
   - Rayon constant sur des débris à 1 : accélération latérale réduite de 30 % à 45 %.
   - 20 passages sur la même ligne : les débris baissent d'au moins 80 %.
   - Lecture d'une carte `RRB1` version 1 : débris nuls.
   - Rejeu déterministe avec des débris.
7. Doc : `docs/replay.md`, section « Gomme sur la piste » du README physique (complétée par « Débris »), `docs/plans/gomme-piste.md` (note de renvoi vers ce chantier), `docs/PHYSICS.md`.

## L8 — Rendu des débris sur la piste (haiku, après L7)

Étendre la surcouche de gomme du chantier gomme-piste (son lot L5 : shader transparent sur les triangles `Asphalt` et `Curb`) avec un canal `debris`. Ce canal ajoute une texture granuleuse procédurale, brun-gris pour la terre et le gravier, à alpha `0,7 · debris` et rugosité élevée. L'instantané `RubberSnapshot` passe à trois octets par cellule ou ajoute un tableau parallèle ; garder la compatibilité avec le lecteur existant. Vérification Godot ciblée avec le script de vérification de la surcouche de gomme-piste, complété. Doc : section rendu correspondante. Essai en jeu restant à signaler : sortie dans l'herbe puis retour en piste.

## L6 — Validation complète et cohérence de la doc (haiku, après tout)

Validation Godot complète (commande de `CLAUDE.md`). Grep des reliquats : `MudProfile`, `GravelProfile`, `SnowProfile`, `IceProfile`, `SurfaceType.Mud`, `SurfaceType.Snow`, `SurfaceType.Ice`, `LateralPlowDrag`, `Digging`. Relecture des sections de doc touchées. Compte rendu : contrôles, échecs et essais en jeu restants :
- sortie dans le gravier d'Imola à 150 km/h ;
- roue dans l'herbe ;
- échouage dans le sable ;
- vibreur sous la pluie ;
- débris après une sortie, et leur balayage ;
- retour de force sur le Moza.

## Décisions prises (2026-11-26)

1. **Neige et glace** : supprimées. Les matériaux `Snow`/`Ice` des terrains déjà importés sont lus comme `Dirt`.
2. **Facteur par pneu** : inclus (L2, `offTrackGrip` par modèle de pneu).
3. **Vibreurs** : inclus (type `Curb`, entrée de catalogue, L2).
4. **Débris ramenés sur la piste** : inclus (L7, L8). Le chantier gomme-piste est un prérequis bloquant.
