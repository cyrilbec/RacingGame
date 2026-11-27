# Chantier « physique des surfaces hors piste » — index

Orchestrateur : Sonnet, thinking medium

Objectif : catalogue global des surfaces hors piste (herbe, gravier, sable, terre, vibreurs), forces du sol séparées du frottement du pneu, enfoncement par roue, facteur d'adhérence par pneu, débris ramenés sur la piste ; retour de force, audio et rendu cohérents. Sur l'asphalte, forces identiques à aujourd'hui (détail dans [contexte.md](contexte.md)).

## Prompt de lancement (à coller dans une nouvelle session)

> Exécute le premier prompt « À faire » de `docs/plans/03-surfaces-hors-piste/index.md`, sur la branche `feature/surfaces-hors-piste`. Lis seulement cet index et le fichier du prompt ; `AGENTS.md` fait foi.

## Règles communes

- Branche `feature/surfaces-hors-piste` (voir « Prérequis bloquant ») ; les prompts d'une même vague tournent en parallèle, chacun dans son worktree.
- Godot seulement aux prompts 05, 09 (script ciblé) et 07.
- Valeurs physiques : estimations documentées (source ou raisonnement en commentaire ou dans la doc), unités SI ; aucune allocation par pas, rejeu déterministe.
- Nouveaux scénarios dans un nouveau `*Scenarios.cs` propre au prompt, inscrits au catalogue headless. Aucune assertion sur l'asphalte affaiblie ; une assertion liée à l'ancien repli hors piste se réécrit, raison au compte rendu.
- Compte rendu : valeurs estimées ajoutées.

## Prérequis bloquant

Le chantier **« gomme sur la piste »** ([gomme-piste.md](../02-gomme-piste/index.md)) doit être **entièrement réalisé et validé** avant le lancement du prompt 01. Il enchaîne lui-même sur ce plan (section « Suite : chantier surfaces hors piste » de gomme-piste.md). La branche `feature/surfaces-hors-piste` part alors de `feature/gomme-piste`, ou de `main` si gomme-piste y a déjà été fusionné. Le prompt prompt 08 étend sa grille (`RubberGrid`), son état de session (`TrackRubberState`), sa formule d'adhérence et son rendu. prompt 01 doit aussi préserver le calcul de la pluie utilisé par `GripFactor` après l'ajout de `SurfaceType.Curb`.

Avant de commencer, l'orchestrateur vérifie que `src/RacingGame.Physics/Track/RubberGrid.cs` et `TrackRubberState.cs` existent sur la branche de départ. Sinon, il s'arrête et le signale.

## Contrats figés

### Énumérations (`src/RacingGame.Physics/Track/ITrackQuery.cs`)

- `SurfaceMaterialId` est **inchangé** : c'est le format binaire des terrains importés, donc aucun réimport n'est nécessaire.
- `SurfaceType` devient `{ TarmacDry = 0, TarmacWet = 1, Grass = 2, Gravel = 3, Sand = 4, Dirt = 5, Curb = 6 }`. `Mud` disparaît (la boue devient l'état mouillé de `Dirt`). `Snow` et `Ice` sont supprimés, car le rallye est abandonné.
- Correspondance des matériaux : `Asphalt → TarmacDry` ; `Curb → Curb` ; `Grass → Grass` ; `Gravel → Gravel` ; `Sand → Sand` ; `Dirt, Snow, Ice → Dirt`. L'importeur AC (`tools/assetto_corsa/import_ac_track.py`) n'émet plus `SNOW`/`ICE`, les remplace par `DIRT` et affiche un avertissement.
- **Mouillé** : un échantillon est mouillé si `WaterDepthMeters > 0` ou si sa surface est `TarmacWet`. C'est la règle de `gomme-piste`. Un vibreur mouillé reste `Curb` et non `TarmacWet` : prompt 01 vérifie que l'appel `GripFactor(material, wet, …)` de gomme-piste reçoit toujours le bon `wet` sur les vibreurs.
- Télémétrie (`PhysicsTelemetry`, `AudioWheelState`) : les noms ne changent pas. `SurfaceWeights0To3` (`Vector4`) contient sec, mouillé, herbe, gravier ; `SurfaceWeights4To6` (`Vector3`) contient sable, terre, vibreur. Seul l'ordre documenté change.

### Catalogue (`src/RacingGame.Physics/Surfaces/`, créé par le prompt 01)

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

### Valeurs initiales (estimations à documenter, à affiner par le prompt 06)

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

## Acquis

- Aucun prompt fait pour l'instant.

## Prompts

- [Prompt 01 — Contrats, catalogue, nettoyage](prompt-01.md) — À faire — vague 1, après gomme-piste
- [Prompt 02 — Sol meuble : enfoncement, compactage, bulldozing, fond plat](prompt-02.md) — À faire — vague 2, après prompt 01, en parallèle avec prompt 03, prompt 05
- [Prompt 03 — Frottement par surface, facteur pneu, vibreurs, herbe mouillée, pneus sales](prompt-03.md) — À faire — vague 2, après prompt 01, en parallèle avec prompt 02, prompt 05
- [Prompt 05 — Rendu : projections et poussière par surface](prompt-05.md) — À faire — vague 2, après prompt 01, en parallèle avec prompt 02, prompt 03
- [Prompt 04 — Retour de force et audio par surface](prompt-04.md) — À faire — vague 3, après prompt 02, prompt 03, en parallèle avec prompt 06, prompt 08
- [Prompt 06 — Calibrage : scénarios de référence et table des cibles](prompt-06.md) — À faire — vague 3, après prompt 02, prompt 03, en parallèle avec prompt 04, prompt 08
- [Prompt 08 — Débris sur la piste : couche, dépôt, balayage, adhérence](prompt-08.md) — À faire — vague 3, après prompt 03, en parallèle avec prompt 04, prompt 06
- [Prompt 09 — Rendu des débris sur la piste](prompt-09.md) — À faire — vague 4, après prompt 08
- [Prompt 07 — Validation complète et cohérence de la doc](prompt-07.md) — À faire — vague 5, après tous les autres

## Orchestration

- Branche de travail `feature/surfaces-hors-piste`, créée depuis `feature/gomme-piste` validée, ou depuis `main` si gomme-piste y est déjà fusionné.
- prompt 01 est seul dans sa vague, car il change un enum utilisé par la télémétrie, l'audio et la session. Il doit compiler tout le dépôt.
- Les prompts d'une même vague tournent en parallèle, chacun dans son worktree (`isolation: "worktree"`), et committent sur leur propre branche. L'orchestrateur fusionne entre deux vagues. prompt 02 et prompt 03 touchent tous deux `ComputeTireForces`. prompt 02 écrit dans un nouveau fichier `VehicleSimulator.Soil.cs`, prompt 03 dans `VehicleSimulator.TireContamination.cs`, et chacun ne modifie `VehicleSimulator.Tires.cs` qu'à un point d'appel. Un conflit sur ces points d'appel se résout en gardant les deux.
- Un agent qui échoue deux fois sur le même point s'arrête et rend compte. L'orchestrateur relance alors le prompt avec sonnet si c'était un prompt haiku.
