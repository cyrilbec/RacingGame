# Chantier « FFB : allègement et texture de gomme » — index

Orchestrateur : Haiku, thinking low

Objectif : sur les quatre voitures, un couple de volant qui s'allège à l'approche de la limite et qui vibre quand l'avant ripe, par la seule physique : paramètres de direction et de chasse sourcés (A), puis masse de bande sur la carcasse du pneu (C′).

## Prompt de lancement (à coller dans une nouvelle session)

> /launch-plan 119-ffb-indycar-gomme

## Règles communes

- Physique pure (`docs/force-feedback.md`, « Principe ») : aucun signal ajouté au couple ; toute vibration vient d'un effort de contact.
- Voitures : `2024_porsche_992_gt3_r`, `porsche_992_gt3_cup`, `mercedes_amg_gt3`, `indycar_2026_road`. Chaque valeur de manifeste changée a une source ou la mention « estimation » dans `SPECIFICATIONS.md`.
- `--update-fingerprints` seulement aux prompts 02 (si la chasse change) et 05, en le signalant.
- Validation : exception au règlement de `AGENTS.md` ; ce plan : `RG_ONLY` du prompt puis headless complet à chaque prompt de code, Godot au dernier.

## Contrats figés

- [contrat-mesure-texture.md](contrat-mesure-texture.md) : rapport `texture FFB` par voiture (allègement, ripage, volant lâché) et critères A, porte C′ et critères C′.
- [contrat-masse-bande.md](contrat-masse-bande.md) : types, pas exact du second ordre, câblage, clé `beltMassKg`, cas de référence B1 à B6.

## Acquis

- Prompt 08 : rapport « texture FFB » et docs de référence (`docs/force-feedback.md`) ; contrôles ciblés ; plan archivé.
- Plan : partie C′ (masse de bande) abandonnée, option A seule livrée.
- Prompt 02 : decayExponent 3 → 2 sur les 4 voitures (calé, provisoire) ; frottement de direction IndyCar 0,5 → 0,3 N·m (estimation) ; PhysicsModelRevision 5 → 6 (empreintes solver-m1 régénérées). R98 82,9-90,9 %, MzRatio 0,458-0,526, H IndyCar 64 (porte C′ toujours dépassée). Lache50 hors cible (0,073-0,185 rad) : écart accepté par l'utilisateur (zone morte du frottement 0,5 N·m, documentée). Chasse mécanique et direction : sans valeur publiée, restent « estimation » ; aucun changement. Échecs préexistants : physique : H2 ; parc : grille mixte Reset et LoadState ; natif : empreinte du solveur (non lancé).
- Prompt 01 : contrôles « texture FFB » pour les 4 voitures à 1 000 Hz ; H IndyCar = 98 (porte C′ dépassée d'emblée) ; Lache50 hors cible sur les 4 ; MzRatio hors bande 0,38-0,55 pour les 3 autres voitures. Régression Porsche/Empreinte : 5 échecs préexistants (git stash), non corrigés. Headless non relancé après le prompt (consigne utilisateur).

## Prompts

- [Prompt 01 — Rapport « texture FFB » sur les quatre voitures](prompt-01.md) — Fait
- [Prompt 02 — Option A : paramètres de direction et de chasse sourcés](prompt-02.md) — Fait — dépend de 01 — essai en jeu
- [Prompt 03 — Porte C′ et scénarios de la masse de bande](prompt-03.md) — Abandonné — décision utilisateur : option A seule — dépend de 02
- [Prompt 04 — Masse de bande dans le solveur](prompt-04.md) — Abandonné — décision utilisateur : option A seule — dépend de 03
- [Prompt 05 — Clé `beltMassKg` et données des quatre voitures](prompt-05.md) — Abandonné — décision utilisateur : option A seule — dépend de 04 — essai en jeu
- [Prompt 06 — Mesure finale et banc temps réel](prompt-06.md) — Abandonné — décision utilisateur : option A seule — dépend de 05
- [Prompt 07 — Revue](prompt-07.md) — Abandonné — décision utilisateur : option A seule — dépend de 06
- [Prompt 08 — Finalisation](prompt-08.md) — Fait — dépend de 07 — essai en jeu
