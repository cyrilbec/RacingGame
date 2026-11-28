# Chantier « gomme sur la piste et traces de glisse » — index

Orchestrateur : aucun (une session par prompt)

Objectif : carte de gomme (gomme fine et billes) en coordonnées route, déposée par le solveur et qui module l'adhérence ; carte de référence par circuit, état de piste par session, rendu de la gomme et des traces de glisse, rejeu déterministe. Sans bloc `rubber` ou avec la piste « neuve », adhérence identique à aujourd'hui (détail dans [contexte.md](contexte.md)).

## Prompt de lancement (à coller dans une nouvelle session)

> Exécute le premier prompt « À faire » de `docs/plans/02-gomme-piste/index.md`, sur la branche `feature/gomme-piste`. Lis seulement cet index, le fichier du prompt et les contrats qu'il cite ; `AGENTS.md` fait foi.

## Règles communes

- Branche `feature/gomme-piste`.
- Godot seulement aux prompts 05 et 06 (script ciblé) et 09.
- Nouveaux scénarios dans un nouveau `*Scenarios.cs` propre au prompt, inscrits au catalogue de `src/RacingGame.Physics.Headless/README.md` (procédure : `docs/CONTRIBUTING.md`, « Ajouter un scénario headless »).
- Repères : ISO 8855 dans la physique (+X avant, +Y gauche, +Z haut) ; `CoordinateConverter` pour Godot `(x, y, z) → (-y, z, -x)`.
- Compte rendu : lister les scénarios ajoutés.

## Contrats figés

Signatures figées ; chaque prompt lit ceux qu'il cite.

- [contrat-physique.md](contrat-physique.md) : `RubberGrid`, `RubberSettings`, `TrackRubberState`, formule d'adhérence.
- [contrat-session.md](contrat-session.md) : `SkidMarkSample`, `SkidMarkQueue`, `SkidMarkSettings`, puissance de glissement.

## Acquis

- Prompt 01 : grille RRB1, état de session, adhérence et scénarios ajoutés ; vérifications finales ignorées sur demande.

## Prompts

- [Prompt 01 — Modèle de données et adhérence](prompt-01.md) — Fait
- [Prompt 04 — Émission des traces de glisse](prompt-04.md) — À faire
- [Prompt 02 — Dépôt dans le solveur et rejeu](prompt-02.md) — À faire — après prompt 01
- [Prompt 05 — Rendu des traces de glisse](prompt-05.md) — À faire — après prompt 04
- [Prompt 06 — Rendu de la gomme sur la piste](prompt-06.md) — À faire — après prompt 01
- [Prompt 03 — Outil de carte de référence et carte d'Imola](prompt-03.md) — À faire — après prompt 02
- [Prompt 08 — État de piste dans le menu](prompt-08.md) — À faire — après prompt 02
- [Prompt 09 — Validation complète et cohérence](prompt-09.md) — À faire — après tous les autres
