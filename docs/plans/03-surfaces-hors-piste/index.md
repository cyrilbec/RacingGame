# Chantier « physique des surfaces hors piste » — index

Orchestrateur : aucun (une session par prompt)

Objectif : catalogue global des surfaces hors piste (herbe, gravier, sable, terre, vibreurs), forces du sol séparées du frottement du pneu, enfoncement par roue, facteur d'adhérence par pneu, débris ramenés sur la piste ; retour de force, audio et rendu cohérents. Sur l'asphalte, forces identiques à aujourd'hui (détail dans [contexte.md](contexte.md)).

## Prompt de lancement (à coller dans une nouvelle session)

> Exécute le premier prompt « À faire » de `docs/plans/03-surfaces-hors-piste/index.md`, sur la branche `feature/surfaces-hors-piste`. Lis seulement cet index, le fichier du prompt et les contrats qu'il cite ; `AGENTS.md` fait foi.

## Règles communes

- Branche `feature/surfaces-hors-piste` (voir « Prérequis bloquant »).
- Godot seulement aux prompts 05, 09 (script ciblé) et 07.
- Valeurs physiques : estimations documentées (source ou raisonnement en commentaire ou dans la doc), unités SI ; aucune allocation par pas, rejeu déterministe.
- Nouveaux scénarios dans un nouveau `*Scenarios.cs` propre au prompt, inscrits au catalogue headless. Aucune assertion sur l'asphalte affaiblie ; une assertion liée à l'ancien repli hors piste se réécrit, raison au compte rendu.
- Compte rendu : valeurs estimées ajoutées.

## Prérequis bloquant

Le plan [02-gomme-piste](../archives/02-gomme-piste/index.md) doit être entièrement fait et validé avant le prompt 01 ; la branche part de `feature/gomme-piste`, ou de `main` si gomme-piste y est fusionné. Avant le prompt 01, vérifier que `src/RacingGame.Physics/Track/RubberGrid.cs` et `TrackRubberState.cs` existent ; sinon s'arrêter et le signaler.

## Contrats figés

- [contrat-types.md](contrat-types.md) : `SurfaceType`, correspondance des matériaux, règle « mouillé », télémétrie.
- [contrat-catalogue.md](contrat-catalogue.md) : `OffTrackSurfaceSpec`, `SurfaceCatalog`, vibreur, contamination, facteurs de pneu, valeurs initiales.
- Contrats de gomme-piste utilisés par le prompt 08 : [contrat-physique.md](../archives/02-gomme-piste/contrat-physique.md).

## Acquis

- 01 : `Surfaces/SurfaceCatalog.cs`, `OffTrackSurfaceSpec.cs`, `surfaces/surfaces.json` et son schéma, lus par le client et le headless.
- 02 : `VehicleSimulator.Soil.cs` (Bekker, compactage, poussée, fond plat) ; `SoilScenarios`.
- 03 : frottement par surface, facteurs pneu, vibreurs, pneus sales (`TireContaminationModel`) ; `OffTrackGripScenarios`.
- 04 : retour de force et audio par surface (`SurfaceAudioSynth`) ; `OffTrackFfbScenarios`.
- 06 : `tools/surfaces/calibrate_offtrack.py`, table des cibles dans `docs/PHYSICS.md`.
- 08 : couche de débris dans `RubberGrid` et `TrackRubberState` (RRB1 v2) ; `TrackDebrisScenarios`.
- 09 : canal débris (RGB8) dans `RubberOverlay`.
- 07 : terme inertiel `soilInertiaCoefficient` (ρ·b·z·v²) ; gravier 110 m, sable 84 m depuis 150 km/h. Vibreur à 80 km/h, lacet à cheval vers l'asphalte, shader `cell` en vec3, publication gomme 83 → 25 ms (Debug).

## Prompts

- [Prompt 01 — Contrats, catalogue, nettoyage](prompt-01.md) — Fait — après gomme-piste
- [Prompt 02 — Sol meuble : enfoncement, compactage, bulldozing, fond plat](prompt-02.md) — Fait — après prompt 01
- [Prompt 03 — Frottement par surface, facteur pneu, vibreurs, herbe mouillée, pneus sales](prompt-03.md) — Fait — après prompt 01
- [Prompt 04 — Retour de force et audio par surface](prompt-04.md) — Fait — après prompt 02, prompt 03
- [Prompt 06 — Calibrage : scénarios de référence et table des cibles](prompt-06.md) — Fait — après prompt 02, prompt 03
- [Prompt 08 — Débris sur la piste : couche, dépôt, balayage, adhérence](prompt-08.md) — Fait — après prompt 03
- [Prompt 09 — Rendu des débris sur la piste](prompt-09.md) — Fait — après prompt 08
- [Prompt 07 — Validation complète et cohérence de la doc](prompt-07.md) — Fait — après tous les autres
