# Contrat — rollback de la voiture du joueur

Unités SI, ISO 8855. Pas `long`. Aucune allocation après la composition, aucun verrou dans le pas ; le thread de simulation ne bloque jamais sur le thread du rollback. `PhysicsSession.cs` est à 500 lignes (RG0008) : le code va dans des fichiers partiels (`PhysicsSession.Rollback.cs`) et des classes de `src/RacingGame.Session/Race/` ou `src/RacingGame.Session/Rollback/`.

## 1. Conditions d'emploi

- Le rollback n'existe que si `RaceCompositionContext.Network` n'est pas `None` **et** si le solveur du joueur est un `VehicleSimulator` (il faut `SaveState`, `LoadState`, `StateSizeBytes`, `ReadPendingContact`, `WritePendingContact`). Sinon : aucune structure créée, une correction tardive s'applique au présent (§ 5).
- En solo sans conditions réseau, rien n'est composé : bits inchangés.

## 2. Historique du joueur (`PlayerHistory`)

- Anneau préalloué de `Capacity = ceil(0,5 · Hz)` entrées (500 à 1 000 Hz, 1 000 à 2 000 Hz). Entrée du pas s, écrite **au début du pas s, avant `Step`** :
  - `State` : `byte[StateSizeBytes]` du solveur (le contact en attente, appliqué au début de s, en fait partie) ;
  - `Inputs` : la `DriverInputs` passée à `Step` pour s ;
  - `Pending` : `ReadPendingContact()` à cet instant.
- `RecordedStep` (`long`, écrit par `Volatile.Write` après l'entrée) = dernier pas enregistré.
- Une entrée s est lisible tant que `RecordedStep − s < Capacity − 1`.

## 3. Corrections

```
public readonly record struct ContactCorrection(long ContactStep, Vector3 LinearDeltaV, Vector3 AngularDeltaW, Vector3 PositionShift);
```

Une correction d'un contact résolu au pas `c` modifie le contact en attente **au début du pas `c + 1`** : `Pending(c+1) += correction`. Une impulsion provisoire à retirer est une correction de signe opposé (prompt 08). `D = présent − (c + 1)`, en pas.

Bornes (constantes de `RollbackBudget`, d'après la mesure 4 de la fiche) :
- `ImmediateMaxSteps` = 4 si `Hz ≤ 1 000`, 3 sinon ;
- `MaxDepthSteps` (`Dmax`) = `ceil(0,35 · Hz)` ;
- rollback étalé : au plus 3 relances par travail.

Choix : `D ≤ ImmediateMaxSteps` → immédiat ; `ImmediateMaxSteps < D ≤ Dmax` et entrée `c + 1` lisible → étalé ; sinon → au présent (§ 5).

## 4. Copie fantôme et re-simulation (un seul code pour l'immédiat et l'étalé)

- `Shadow` : un second `VehicleSimulator` construit à la composition avec le même `SimulationSetup` que le joueur, sauf `AdvancesTrackState = false` ; pendant la re-simulation, `TrackRubberState.JournalOnThisThread` et `TrackWaterState.JournalOnThisThread` du thread qui le fait avancer pointent vers des journaux jetables (vidés à chaque travail) : la copie lit la piste courante et n'y écrit rien.
- **Re-simulation d'un travail** de départ `c + 1` jusqu'à `p − 1` (p = pas de bascule) :
  ```
  shadow.LoadState(entry(c+1).State)
  for s = c+1 .. p−1:
      pending = entry(s).Pending + Σ corrections dont ContactStep + 1 == s
      shadow.WritePendingContact(pending)
      shadow.Step(dt, entry(s).Inputs)
  ```
  Après le dernier pas, l'état de la copie est celui du début du pas p.
- **Bascule au début du pas p** (thread de simulation, après l'écriture de l'entrée p) : état de la copie → `byte[]` de travail → `player.LoadState` ; puis `player.WritePendingContact(entry(p).Pending + Σ corrections dont ContactStep + 1 == p)` (cas D = 0 compris) ; décalage de pose et rampe du couple (§ 6) ; correction enregistrée dans le replay (§ 7).
- **Immédiat** : la boucle tourne dans le thread de simulation, au début du pas où la correction arrive (p = ce pas).
- **Étalé** : un thread de travail dédié (créé à la composition, `IsBackground`, nom « Rollback shadow »), réveillé comme les workers de `CarWorld.Workers` (même mécanisme). Il fait le pas s seulement si `s ≤ Volatile.Read(RecordedStep) − 1`, publie `CompletedStep = s` par `Volatile.Write` après chaque pas, puis attend. Au début de chaque pas p, après l'entrée p, le thread de simulation bascule si `Volatile.Read(CompletedStep) == p − 1`. Le travail ne bloque jamais la simulation : sinon, elle continue sans correction.
- **Correction arrivée pendant un travail étalé** : si son `c + 1` ≥ départ du travail, elle s'ajoute à la liste (lue par le travail quand il atteint ce pas, sinon relance) ; sinon, le travail est relancé depuis `c + 1`. Au-delà de 3 relances ou si l'entrée de départ n'est plus lisible : au présent (§ 5). Liste de 8 corrections au plus par travail, préallouée.
- Condition de rattrapage attendue : `k ≥ c_pas · D / (période − c_pas)` lots (mesure 4 : `c_pas` ≈ 78 µs à 1 000 Hz, solveur seul).

## 5. Correction au présent

Hors budget ou sans historique : la correction est étalée sur 10 pas à partir du présent, `Pending += correction / 10` à chacun des 10 pas suivants. Aucune bascule, aucun décalage de pose.

## 6. Décalage de pose et rampe du couple

- **Pose** (visuel seulement) : à la bascule, `Δp = p_avant − p_après`, `Δq = q_avant · conj(q_après)`. La pose du joueur **publiée pour la présentation** (`PublishedStep`, caméra, carrosserie) = pose physique + décalage ; à chaque pas `Δp ← λ·Δp`, `Δq ← slerp(identité, Δq, λ)`, `λ = e^{−dt/0,1 s}` ; `|Δp| > 2 m` : pas de décalage. Jamais appliqué à la physique, à la télémétrie, ni au replay.
- **Couple de volant** : `T_pub = T_phys + T_off` pour l'échantillon instantané et la moyenne de lot (`SteeringTorqueSample`). À la bascule : `T_off += T_pub(dernier publié) − T_phys(premier pas après bascule)`. À chaque pas : `T_off` va vers 0 d'au plus `R·dt`, `R = 10 · TorqueReferenceNm` par seconde, `TorqueReferenceNm` = 12 N·m (défaut de `ForceFeedbackSettings.ReferenceTorqueNm`, passé par la composition ; constante si non transmis). Critère : `|ΔT_pub − ΔT_phys| ≤ 0,1 · TorqueReferenceNm` sur toute fenêtre de 10 ms.

## 7. Replay hybride, format 8

- `ReplayFile.CurrentFormatVersion` = 8 ; formats 3 à 8 lisibles.
- Nouvelle section **Corrections** après les sections existantes : nombre d'entrées, puis par entrée `long Step`, `int Length`, `Length` octets = état du solveur du joueur **après** la bascule (chargé et contact en attente réécrit).
- Lecture : au début du pas `Step`, avant `Step`, `LoadState(octets)`. Les corrections au présent passent déjà par les contacts enregistrés (`RecordHybridStep`).
- Les listes de versions refusées des scénarios de format (`PhysiqueModeleScenarios.Chargement`, `ReplayScenarios`) passent de 8 à 9 ; la conversion vers le format 3 retire une section vide de plus.

## 8. Accès de test

`PhysicsSession` interne (visible du Harness, du Bench et des tests) : `InjectLateCorrection(in ContactCorrection correction)`, traité comme une correction reçue au début du pas suivant ; compteurs `RollbackImmediate`, `RollbackSpread`, `RollbackRestarts`, `RollbackAtPresent`, `RollbackSwitches`.

## 9. Scénarios et banc

`src/RacingGame.Harness/RollbackScenarios.cs`, tests `tests/RacingGame.Reference.Tests/Multijoueur/RollbackTests.cs` :
- **Égalité** : ovale synthétique, `2024_porsche_992_gt3_r`, 1 000 Hz, sec, sans gomme, sans adversaire, conditions `Reference` (pour composer l'historique), pilote **scripté en boucle ouverte** (`ManeuverDriver` ou `ConstantDriver` de `AdversairesScenarios` : des commandes qui ne dépendent pas de l'état, sinon A et B divergent par le pilote). Course A : correction `(ContactStep = 5 000, ΔV = (0, 1,5, 0) m/s, Δω = (0, 0, 0,3) rad/s, décalage nul)` injectée au pas 5 000 (à l'heure). Course B : même correction injectée au pas `5 000 + D`. Pour D = 3 (immédiat) et D = 200 (étalé) : à la bascule puis 2 000 pas plus tard, état du solveur de B identique au bit près à celui de A. Même cas à 2 000 Hz (pas doublés).
- **Au présent** : D = 400 > Dmax : `RollbackAtPresent` = 1, aucune bascule, aucune exception.
- **Replay** : course B (D = 200) enregistrée puis re-simulée : solveur du joueur identique au bit près à chaque pas.
- **Allocations** : 0 octet par pas pendant 20 rollbacks étalés, thread de simulation.

Banc `tests/RacingGame.Bench/Mesures/RollbackBench.cs` (test dans `Ports/`, à côté de `RealtimeAdversaireTests`) : Sebring, `2024_porsche_992_gt3_r`, 8 IA, conditions `Reference`, boucle temps réel 30 s à 1 000 puis 2 000 Hz ; une correction étalée (D = 0,2 s) toutes les 0,5 s et une immédiate toutes les 2 s :
- cadence : même seuils et même `AVERT` que `RealtimeBench` ;
- couple : critère du § 6 tenu à chaque bascule, sinon `FAIL` ;
- rapport : nombre de bascules, `k` moyen et maximal, relances, corrections au présent.
