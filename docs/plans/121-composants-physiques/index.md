# Chantier « Composants physiques » — index

Orchestrateur : Haiku, thinking low

Objectif : ranger les composants de `RacingGame.Physics` par domaine (`Components/<Domaine>/`) et en extraire le différentiel, le frein, le pneu, la suspension et la direction sans changer un bit ; prouver l'extensibilité par un pont bloqué ajouté sans toucher `VehicleSimulator*.cs`.

## Prompt de lancement (à coller dans une nouvelle session)

> /launch-plan 121-composants-physiques

## Règles communes

- Prompts 04 à 08 : `solver-m1.json` et `composants-m1.json` inchangées au bit près ; jamais `--update-fingerprints` ni `--update-characterization` après le prompt 01.
- Prompts 04 à 07 : banc de coût avant et après, seuil +3 % (contrat-extraction). Aucun autre plan physique ne tourne pendant celui-ci.
- Voitures : `2024_porsche_992_gt3_r`, `porsche_992_gt3_cup`, `mercedes_amg_gt3`, `indycar_2026_road`.
- Validation : exception au règlement de `AGENTS.md` ; ce plan : `RG_ONLY` du prompt à chaque prompt, jamais la suite complète sans demande explicite de l'utilisateur.

## Contrats figés

- [contrat-composants.md](contrat-composants.md) : arborescence `Components/<Domaine>/`, espaces de noms, règles des analyseurs RG2003 à RG2007.
- [contrat-extraction.md](contrat-extraction.md) : invariants d'égalité au bit, forme d'un composant, état, coût du pas, liste des nouveaux composants.
- [contrat-caracterisation.md](contrat-caracterisation.md) : variantes de l'empreinte `composants-m1.json`, mesures et couverture remplies par le prompt 01.
- [contrat-differentiel.md](contrat-differentiel.md) : API de `DifferentialModel`, constantes nommées, `DifferentialKind` et clé `kind`.
- [contrat-suspension-direction.md](contrat-suspension-direction.md) : signatures de `SuspensionForceModel` et `SteeringModel`.
- [contrat-pont-bloque.md](contrat-pont-bloque.md) : formule, cas numériques et scénarios du pont bloqué.

## Acquis

- Prompt 10 : finalisation. Contrôles ciblés passés (46 scénarios, échecs préexistants seulement : `json : configuration`, direction IndyCar, `host : frameview`, `freins : thermique manifeste`). Documentation mise à jour (architecture, aérodynamique, dégâts, README Physics et Headless). Essai en jeu non fait à ce stade.
- Prompt 01 : coût moyen de la GT3 R à 1 000 Hz 14,5 à 14,7 µs ; 7 variantes, 73 empreintes ; flag `--update-characterization` avec `RG_JOBS=1`.
- Prompt 01 : les quatre voitures ont cinématique et crémaillère sans `Linked` ; branche classique de suspension, anti-roulis classique, `_hasKinematics` faux, `_rackSteering` faux et `RigidAxleOf` non nul couverts seulement par les deux variantes ajoutées ; seul « non couvert » : essieu semi-rigide (`SemiRigid`).
- Prompt 09 : revue sans écart de calcul ni de forme ; empreintes et caractérisation inchangées ; garde-fous RG2003 à RG2007 réussis. Banc 1 000 Hz contre la base (3 passes) : GT3 R +6 % (+2,8 % sur 9 passes, dans le bruit, à signaler), IndyCar −8,5 %, Mercedes −5 %, Cup −2,5 % ; 2 000 Hz de −6 % à +2 %. Temps réel sans `AVERT`. Seul échec : `host : frameview` (préexistant).
- Prompt 08 (révision) : pont bloqué qui impose Δω' = 0 couple des pneus compris (formule ½·(T+ΔR) − Δω·I/(2·dt), ΔR fourni par `PowertrainModel`) ; virage à rayon constant 0,000 rad/s contre 1,909 rad/s pour le différentiel ouvert à 1 000 Hz ; empreintes inchangées. La répartition du pont passe par `PowertrainModel.Drivetrain.cs` (struct `SpoolAxles`), pas par `WheelDrive.cs`. Échecs préexistants non corrigés : `host : frameview`, `json : configuration` (non comparé à la base).
- Prompt 07 : `SuspensionForceModel.ClassicForce` et `GuidedForce` ; `SteeringModel.FrontWheel` et `ColumnOutput` ; `FrontPivot` et `WheelSteering` internes à `Components/Steering` ; `MinimumComponents` = 13. Échecs préexistants inchangés, non corrigés : direction IndyCar (10,95:1 pour 11,2:1), host : frameview. Coût dans le bruit : GT3 R 1 000 Hz 14,4 à 14,6 µs avant, 13,3 à 15,1 µs après ; IndyCar 2 000 Hz 7,3 à 8,3 µs avant, 8,1 à 8,3 µs après.
- Prompt 06 : `TireTangentModel.Step(wheel, in TireTangentInput, PhysicsModelAxleSpecs)` ; `TireTangentInput` (`readonly ref struct`) porte `ReadOnlySpan<TireSurfaceContact>` et les grandeurs du pas ; `TireGripMath` (`SmoothUnit`, `GripUsage`, `ClampGrip`) ; `MinimumComponents` = 11. Tampon préalloué du solveur hors bloc d'état : exclusion dans `SnapshotScenarios.Exclusions`. Échecs préexistants (non corrigés) en plus : hôte : vue rejouée identique, constantes physiques des pneus (`staticStiffness`). Coût : GT3 R 1 000 Hz 15,19 → 15,23 µs, IndyCar 2 000 Hz 8,52 → 8,72 µs (bruit).
- Prompt 05 : `BrakeModel` (`DiscTempC`, `MaxTorque`, `WheelTorque`, `StepDisc`) ; frein à main via `brakes.handbrakeTorqueNm` (défaut 2 400) ; bloc `brakes.thermal` optionnel ; `MinimumComponents` = 10. Échecs préexistants à la base, non corrigés : ABS Mercedes cycles, émissions blocage Porsche 992, frontière constantes de présentation (38 au lieu de 31), en plus de `json : configuration` et `freins : thermique manifeste`. Coût GT3 R 1 000 Hz : 12,97 à 13,14 µs avant, 13,0 à 15,6 µs après (bruit).
- Prompt 04 : `DifferentialModel` (constantes nommées, `CenterDriverInputs`), `DifferentialKind.Clutch`, clé `differentials.<essieu>.kind` (défaut `clutch`) ; `MinimumComponents` = 9. Banc de coût très bruité (GT3 R 1 000 Hz de 13 à 20 µs) : comparer sur au moins deux passes ; écart non mesurable au-delà de la variance. `json : configuration` échoue déjà à la base sur les clés `vehicle:*` (non recalées).
- Prompt 03 : 25 fichiers déplacés sous `Components/<Domaine>/` ; `MinimumComponents` = 8 composants `*Model` non publics. Dépendance inter-domaines admise : `MountComplianceDynamics` (Chassis) lit `CarcassState` (Tires). Docs de `RacingGame.Physics` encore citant `Simulation/` (hors périmètre, non modifiées).
- Prompt 02 : les cinq cas fautifs des garde-fous sont préfixés « composants : » ; le contrôle « garde-fous » (environ 190 s, 55 cas) ne se réduit pas par RG_ONLY. Un type de l'espace `Components` lui-même n'a pas de domaine et n'est pas soumis à RG2005.
- Prompt 01 : échecs préexistants sur la base (non corrigés) : direction IndyCar (rapport 10,95:1 contre 11,2:1), json : configuration, freins : thermique manifeste, host : frameview (cas Unreal).

## Prompts

- [Prompt 01 — Mesure de référence et empreinte de caractérisation](prompt-01.md) — Fait
- [Prompt 02 — Analyseurs : composants par domaine](prompt-02.md) — Fait — dépend de 01
- [Prompt 03 — Déplacement des composants existants](prompt-03.md) — Fait — dépend de 02
- [Prompt 04 — Différentiels : `DifferentialModel`](prompt-04.md) — Fait — dépend de 03
- [Prompt 05 — Freins : `BrakeModel`](prompt-05.md) — Fait — dépend de 04
- [Prompt 06 — Pneu : `TireTangentModel`](prompt-06.md) — Fait — dépend de 05
- [Prompt 07 — Suspension et direction : `SuspensionForceModel`, `SteeringModel`](prompt-07.md) — Fait — dépend de 06
- [Prompt 08 — Pont bloqué témoin](prompt-08.md) — Fait — dépend de 07
- [Prompt 09 — Revue et bancs](prompt-09.md) — Fait — dépend de 08
- [Prompt 10 — Finalisation](prompt-10.md) — Fait — dépend de 09 — essai en jeu
