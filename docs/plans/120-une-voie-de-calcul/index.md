# Chantier « Une seule voie de calcul » — index

Orchestrateur : Haiku, thinking low

Objectif : retirer l'ancien mode de calcul et `ITireForceModel` sans changer un bit du mode `physicsModel`, unifier la source du radial, retirer les clés sans effet, puis activer le carrossage (seul changement de comportement).

## Prompt de lancement (à coller dans une nouvelle session)

> /launch-plan 120-une-voie-de-calcul

## Règles communes

- Prompts 02 à 07 : `fingerprints/solver-m1.json` inchangée au bit près (`RG_ONLY="Empreinte du mode nouveau"`) ; `--update-fingerprints` au prompt 08 seulement.
- Voitures : `2024_porsche_992_gt3_r`, `porsche_992_gt3_cup`, `mercedes_amg_gt3`, `indycar_2026_road`. Toute valeur de manifeste changée a une source ou la mention « estimation » dans `SPECIFICATIONS.md`.
- Prompts 07 et 08 : pas pendant la phase 2 du plan 117 (`content/**/*.json`).
- Validation : `RG_ONLY` du prompt à chaque prompt ; prompt 01 : scénarios ciblés sur l'ancien mode et `ITireForceModel` (décision de l'utilisateur, la suite complète n'est pas lancée à ce prompt) ; suite headless complète aux prompts 06 et 10 seulement, sur demande explicite de l'utilisateur (`AGENTS.md`) ; banc aux prompts 01 et 09.

## Contrats figés

- [contrat-voie-unique.md](contrat-voie-unique.md) : invariant d'empreinte, remplacements exacts de `ITireForceModel`, règle de retrait des branches, modèle obligatoire.
- [contrat-donnees.md](contrat-donnees.md) : radial à source unique, épreuve des clés sans effet, migration du carrossage et scénario attendu.
- [contrat-inventaire.md](contrat-inventaire.md) : mesures de référence et liste des contrôles de l'ancien mode, remplis par le prompt 01.

## Acquis

- Prompt 01 : banc StepCostPerCar (8 mesures) ; inventaire de l'ancien mode : 3 990 lignes, 28 fichiers VehicleSimulator*.cs, 33 occurrences de _modelState.
- Prompt 01 : « angle de saturation selon la charge » échoue (98 352 octets alloués dans ScaleForLoad) ; préexistant à confirmer (binaire compilé avec l'exception temporaire).
- Prompt 02 : 2 contrôles « défaut de simulation » convertis au mode physicsModel (NaN injecté en sortie de solveur via NanFrameSolver), aucun seuil réajusté.
- Prompt 03 : ITireForceModel, BrushTireForceModel et SimulationSetup.TireForceModel retirés ; empreinte solver-m1 inchangée (4 voitures) ; contrôle « frontière du modèle de pneu » supprimé, faute NaN couverte par NanFrameSolver.
- Prompt 06 : physicsModel obligatoire (loader et solveur) ; solver.json, variantes historiques et HistoricalManifest retirés ; 59 contrôles supprimés (inventaire) ; empreinte solver-m1 inchangée ; échecs de groupe préexistants, vérifiés contre la base (dont « banc réel : mercedes_amg_gt3 »).
- Prompt 04 : _modelState retiré de TireForces, TireLayers et TireMath (-146 lignes nettes, UpdateTreadTwist et ImplicitStaticSlip supprimés) ; empreinte solver-m1 inchangée (4 voitures) ; échec « host : frameview » préexistant, vérifié contre la base.
- Prompt 05 : branches de l'ancien mode retirées de Suspension, Kinematics, SteeringCues, MountCompliance, State et VehicleSimulator (-25 lignes nettes) ; _modelState non nul par construction ; empreinte solver-m1 inchangée (4 voitures) ; échecs « host : frameview » et « instantané : session avec deux adversaires » préexistants, vérifiés contre la base.
- Prompt 07 : radial lu seulement dans unsprungWheel (3 clés d'essieu retirées et refusées) ; 2 clés de composé mortes retirées sur 6 prévues (les 4 autres sont vivantes) ; échecs préexistants : constantes physiques des pneus, FFB Mz alignement, IA continuité du braquage Sebring ; 	ools/content/tire_sheet.py écrit encore les clés retirées (à traiter).
- Prompt 08 : carrossage actif en physicsModel sur 4 voitures (ΔFy −63 / −112 / −46 / −1,2 N : GT3 R / Cup / IndyCar / AMG) ; PhysicsModelRevision 7, solver-m1.json régénérée ; texture FFB R98 +0,2 à +4,0 points ; échec préexistant « direction IndyCar : rapport réel ».
- Prompt 09 : revue sans erreur de signe ni d'unité ; coût du pas dépassé (accepté par décision de l'utilisateur, à relire en finalisation) : Cup 1 000 Hz 18,2 → 16,9 µs (base du jour 14,6 → 16,7, +14 %), IndyCar 2 000 Hz 8,2 → 8,5 µs (base du jour +10 %) ; bruit de machine ±10 % (MOZA Pit House et SimHub actifs) ; peloton identique à la base ; AVERT p99 du peloton préexistant.

## Prompts

- [Prompt 01 — Mesure de référence et inventaire de l'ancien mode](prompt-01.md) — Fait
- [Prompt 02 — Conversion des scénarios de l'ancien mode](prompt-02.md) — Fait
- [Prompt 03 — Retrait de `ITireForceModel`](prompt-03.md) — Fait
- [Prompt 06 — Modèle obligatoire, retrait de l'empreinte historique](prompt-06.md) — Fait
- [Prompt 04 — Retrait de l'ancien mode : pneu](prompt-04.md) — Fait
- [Prompt 05 — Retrait de l'ancien mode : châssis, direction, état](prompt-05.md) — Fait
- [Prompt 07 — Données : radial à source unique, clés sans effet](prompt-07.md) — Fait
- [Prompt 08 — Carrossage : migration et activation](prompt-08.md) — Fait — essai en jeu
- [Prompt 09 — Revue et bancs](prompt-09.md) — Fait
- [Prompt 10 — Finalisation](prompt-10.md) — À faire — dépend de 09 — essai en jeu
