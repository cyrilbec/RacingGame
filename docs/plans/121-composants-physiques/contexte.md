# Chantier « Composants physiques » — contexte

Conception du plan : faits établis, constats, décisions. Jamais lu par un prompt.

Cadrage : [cadrage-refactorisation-composants-physiques.md](../etudes/cadrage-refactorisation-composants-physiques.md) (décidé, option B). Second des deux plans ; le premier (120, « Une seule voie de calcul ») est fusionné dans `main`. Source du constat : [audit-physique-modulaire.md](../etudes/audit-physique-modulaire.md).

## Faits établis (2026-12-14)

- `origin/main` à `d461456`, plan 120 archivé, aucun plan actif (`check_plans.py` : 0 plan). Plan numéro 121.
- `src/RacingGame.Physics/Simulation/` mélange trois espaces de noms : `RacingGame.Physics` (Powertrain, Gearbox, DriverAids, Aerodynamics, VehicleSystems, BrakeThermal, etc.), `RacingGame.Physics.Simulation` (Damage, TireContamination, TireEmission, TangentDynamics, PhysicsModelState, etc.). RG2005 ne compte que le premier : 5 composants aujourd'hui (le minimum), `DamageModel` et les deux composants de pneu ne sont pas vérifiés.
- RG2003 ne classe dans « solveur » que `RacingGame.Physics`, `.Contracts`, `.Track`, `.Threading` : `RacingGame.Physics.Simulation` n'est pas couvert.
- RG2008 (conversion de repère) ne lit que `RacingGame.Client.Godot` et `RacingGame.Frontend`, jamais `RacingGame.Physics` : la fiche (« RG2007 et RG2008 couvrent `Components/` ») est corrigée, seul RG2007 est à adapter.
- Les quatre voitures sont `rwd` : l'empreinte `solver-m1.json` ne couvre ni le différentiel central (autobloquant, visqueux), ni `Fwd`/`Awd`, ni le frein à main avec différentiel central, ni le repli de frein sans bloc thermique. D'où l'empreinte de caractérisation du prompt 01 (variantes de `VehicleSpecs` en mémoire), enregistrée sur le code d'avant extraction.
- Ajouter un champ de configuration (`kind` du différentiel, `handbrakeTorqueNm`) change l'empreinte de description de `JsonContextScenarios` (clés `vehicle:*`) sans changer un bit du solveur : recalage autorisé, signalé (contrat-extraction).
- 47 fichiers `using RacingGame.Physics.Simulation` (surtout le projet headless) ; `tools/rg-only-map.txt` mappe `src/RacingGame.Physics/Simulation/**` vers la suite complète.
- Coût du pas : le plan 120 a laissé le pas 10 à 14 % plus cher que sa base (accepté) ; la référence de ce plan est celle du prompt 01, pas celle du plan 120.

## Décisions

- 2026-12-14 — 10 prompts. Mesure et caractérisation réunies au prompt 01 ; analyseurs (02) avant le déplacement (03) ; une extraction par domaine (04 à 07) ; le pont bloqué (08) ; revue (09) ; finalisation (10).
- 2026-12-14 — Analyseurs : accepter `Components.*` en plus des espaces actuels au prompt 02, retirer `Simulation/` au prompt 03 quand le dossier est vide (aucune étape où un composant échappe au contrôle).
- 2026-12-14 — Domaines : `Drivetrain`, `Brakes`, `Tires`, `Chassis` (et non `Suspension`, nom déjà pris par `RacingGame.Physics.Suspension`), `Steering`, `Aero`, `Aids`, `Systems`.
- 2026-12-14 — État : `PhysicsModelState` reste le bloc unique sauvegardé, octets inchangés ; les composants reçoivent les tableaux par leur constructeur. Les états propres à un composant (disques de frein) gardent leur place dans le flux, `Save`/`Load` appelés au même endroit. Aucun changement de `StateSizeBytes`.
- 2026-12-14 — Inertie de roue : le différentiel reçoit l'inertie en entrée nommée ; les deux valeurs (`_wheelInertiaKgM2` 1,35 et `TireModelSettings.InertiaKgM2`) restent, les unifier changerait des bits (hors périmètre, à signaler à l'utilisateur en finalisation).
- 2026-12-14 — Pont bloqué : le témoin passe par une valeur de `DifferentialKind` lue du manifeste (`differentials.<essieu>.kind`) ; il ajoute un fichier, une valeur d'énumération, une branche du `switch` de `DifferentialModel`, une entrée de schéma et ses scénarios ; diff vide sur `VehicleSimulator*.cs`. Pont central hors périmètre.
- 2026-12-14 — Scénario de simulation du pont bloqué en rapport (≤ 25 % de l'écart du différentiel ouvert) plutôt qu'en seuil absolu : l'écart résiduel d'un pas dépend des efforts au sol (`ΔR·dt/I`), non mesurable ici sans exécuter le solveur.

## Pré-mortem de la fiche, repris

| Cause | Où elle est traitée |
|---|---|
| Dérive de bits | `solver-m1.json` et `composants-m1.json` à chaque extraction (04 à 08) ; jamais `--update-fingerprints` |
| Coût du pas | Banc avant et après chaque extraction, seuil +3 % (contrat-extraction), bilan au 09 et 10 |
| Analyseurs permissifs | Cas fautifs volontaires au 02 (composant lit `VehicleSimulator`, composant d'un domaine lit un autre) ; minimum relevé à chaque prompt |
| Couverture perdue | Aucun scénario supprimé ; empreinte de caractérisation (01) ; compte des contrôles avant/après au 10 |
| État déplacé | Octets du flux inchangés, `SnapshotScenarios` à chaque extraction |
| Composants couplés | Diff vide sur `VehicleSimulator*.cs` au 08 ; RG2005 inter-domaines (02) |
| Ressenti | Essai en jeu en finalisation : Porsche 992 GT3 R à Imola, IndyCar |
