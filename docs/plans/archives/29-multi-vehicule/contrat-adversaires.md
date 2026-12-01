# Contrat — adversaires et collisions

Lu par les prompts 05, 06 et 07.

## Session (prompt 05)

- **`SimulationSetup.AdvancesTrackState`** (bool, vrai par défaut) : `VehicleSimulator.StepCore` n'exécute l.187 (`_water.Step`, `PublishIfDue`) que s'il est vrai.
- **`SessionCompositionRequest.Opponents`** : `IReadOnlyList<OpponentRequest>`, vide par défaut.
  - `public sealed record OpponentRequest(VehicleConfiguration Configuration, VehicleSpecs Specs, VehicleSpawn Spawn, IDriverCommandSource? Driver)`.
  - `Driver` nul : `AiDriver` (prompt 07).
- **Composition** : chaque adversaire reçoit un solveur dont le setup partage `Rubber`, `Water`, terrain et barrières, avec `AdvancesTrackState = false`.
- **`PhysicsSession.MaxOpponents = 31`**. Tableaux préalloués : solveurs, sources, `VehicleFrame` courants.
- **`AdvanceCore`** : pas du joueur (inchangé), puis adversaires par indice croissant, avec la même `DriverObservation.FromState` que le joueur (l.199).
- **Publication** : `PublishedStep.Opponents` (`OpponentStates`, `[InlineArray(31)]` de `OpponentState`) et `OpponentCount` (byte).
  - `public readonly record struct OpponentState(Vector3 PositionMeters, Quaternion Orientation, Vector3 LinearVelocityMps, Vector4 WheelSpeedsRadPerSec, Vector4 WheelSteerRad, Vector4 SuspensionMeters)`.
  - Lu depuis `VehicleFrame` : `State`, `Presentation`.
- **Scénarios** :
  - `adversaires : solo identique` : 0 adversaire, empreintes inchangées ;
  - `adversaires : voitures indépendantes` : 2 voitures identiques à 200 m l'une de l'autre, même manœuvre scriptée, empreinte de chacune égale à celle de la voiture seule à la même pose ;
  - `adversaires : coût par voiture` : µs par pas avec 0, 1, 5 et 15 adversaires, imprimés, sans seuil.

## Collisions (prompt 06)

- **`IExternalContactTarget`** (facultative, dans `Contracts`) : `void ApplyContactImpulse(Vector3 worldPointMeters, Vector3 impulseNs)`.
  - Les impulsions sont cumulées dans un tampon de 8 au plus, et appliquées au début du pas suivant : vitesse et vitesse angulaire, par la masse et l'inertie de la caisse existantes.
- **Résolution** : dans `PhysicsSession`, après le pas de toutes les voitures, paires (i < j) en ordre croissant.
  - Phase large : sphère englobante (centre et rayon maximum des `ChassisCollisionSphere`).
  - Phase fine : sphère contre sphère.
- **Impulsion normale** `J = −(1 + e)·v_rel·n / (1/m_a + 1/m_b + termes de rotation)` :
  - `e` et le frottement `μ` sont ceux du contact caisse-barrière de `VehicleSimulator.Chassis.cs`, réutilisés et pas recopiés ;
  - impulsion tangentielle bornée par `μ·|J|`.
- **Correction de position** : aucune. Seules les vitesses changent.
- **Scénarios** :
  - `collisions : choc frontal` : deux voitures à 10 m/s face à face. Quantité de mouvement conservée à 1e-3 près (relatif) ; vitesse de séparation = `e` × vitesse d'approche à ±5 % ; interpénétration maximale < 0,05 m.
  - `collisions : sans contact` : à 200 m, résultat identique au bit à « voitures indépendantes ».
  - `collisions : zéro allocation` : 0 octet par pas avec 5 voitures en contact.

## IA (prompt 07)

- `SessionComposer` crée un `AiDriver` par adversaire sans `Driver`, comme le fait déjà le chemin IA (`src/RacingGame.AI/AiDriver.cs` l.12, l.31).
- **Grille** : poses derrière le joueur le long du parcours, 8 m entre rangées, 2 colonnes à ±2 m latéralement. Calcul `GridSpawns.Behind(StageSetup, VehicleSpawn player, int count)` dans `Session/Hosting`.
- **Scénario** `adversaires : grille IA` : 5 adversaires sur Imola, 60 s. Aucun état non fini ; au moins 4 voitures à plus de 500 m de leur départ.
