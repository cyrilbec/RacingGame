# Chantier « physique des surfaces hors piste » — index

Orchestrateur : aucun (une session par prompt)

Objectif : catalogue global des surfaces hors piste (herbe, gravier, sable, terre, vibreurs), forces du sol séparées du frottement du pneu, enfoncement par roue, facteur d'adhérence par pneu, débris ramenés sur la piste ; retour de force, audio et rendu cohérents. Sur l'asphalte, forces identiques à aujourd'hui (détail dans [contexte.md](contexte.md)).

## Prompt de lancement (à coller dans une nouvelle session)

> Exécute le premier prompt « À faire » de `docs/plans/03-surfaces-hors-piste/index.md`, sur la branche `feature/surfaces-hors-piste`. Lis seulement cet index, le fichier du prompt et les contrats qu'il cite ; `AGENTS.md` fait foi.

## Règles communes

- Branche `feature/surfaces-hors-piste` (voir « Prérequis bloquant ») . Les prompts d'une même vague sont indépendants (voir la liste).
- Godot seulement aux prompts 05, 09 (script ciblé) et 07.
- Valeurs physiques : estimations documentées (source ou raisonnement en commentaire ou dans la doc), unités SI ; aucune allocation par pas, rejeu déterministe.
- Nouveaux scénarios dans un nouveau `*Scenarios.cs` propre au prompt, inscrits au catalogue headless. Aucune assertion sur l'asphalte affaiblie ; une assertion liée à l'ancien repli hors piste se réécrit, raison au compte rendu.
- Compte rendu : valeurs estimées ajoutées.

## Prérequis bloquant

Le plan [02-gomme-piste](../02-gomme-piste/index.md) doit être entièrement fait et validé avant le prompt 01 ; la branche part de `feature/gomme-piste`, ou de `main` si gomme-piste y est fusionné. Avant le prompt 01, vérifier que `src/RacingGame.Physics/Track/RubberGrid.cs` et `TrackRubberState.cs` existent ; sinon s'arrêter et le signaler.

## Contrats figés

- [contrat-types.md](contrat-types.md) : `SurfaceType`, correspondance des matériaux, règle « mouillé », télémétrie.
- [contrat-catalogue.md](contrat-catalogue.md) : `OffTrackSurfaceSpec`, `SurfaceCatalog`, vibreur, contamination, facteurs de pneu, valeurs initiales.
- Contrats de gomme-piste utilisés par le prompt 08 : [contrat-physique.md](../02-gomme-piste/contrat-physique.md).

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
