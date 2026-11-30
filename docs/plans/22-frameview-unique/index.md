# Chantier « FrameView unique » — index

Orchestrateur : Haiku, thinking low

Objectif : le client ne dépend plus de `Physics`, `Session`, `Frontend` : données par `FrameView`, `HostBuffers`, `SessionInfo`, `HostCommands`, `HostEvents`, `HostSettings`. Cliquet, strict au prompt 18, puis client factice. Commandes, FFB : plan 23.

## Prompt de lancement (à coller dans une nouvelle session)

> /launch-plan 22-frameview-unique

## Règles communes

- Démarrer après le merge du plan 21 dans `main`, puis `git rebase main` sur `feature/frameview-unique`.
- Solveur `RacingGame.Physics` (code, empreinte) intouché ; `fingerprints/solver.json` jamais régénéré. Déplacement = transcription fidèle ; un écart se signale.
- Par domaine : scénario « frontière : équivalence », publication hôte, client migré, ligne retirée de `frontiere-acces.txt`.
- Scénarios préfixés « frontière : ». Le cliquet ne fait que décroître.
- Validation : `RG_ONLY` puis headless complet à chaque prompt ; essais en jeu aux prompts 06 et 12 ; Godot complet au dernier.

## Contrats figés

- [contrat-frontiere.md](contrat-frontiere.md) : règle, trois surfaces, cliquet, scénarios.
- [contrat-frameview.md](contrat-frameview.md) : disposition de `FrameView` v2 et `HostBuffers`.
- [contrat-chargement.md](contrat-chargement.md) : `SessionInfo`, `HostContent`.
- [contrat-entrees.md](contrat-entrees.md) : `HostCommands`, `HostEvents`, `HostSettings`.

## Acquis

- Prompt 20 : revue du diff, aucune erreur.
- Prompt 19 : règles et documentation.
- Prompt 18 : verrou strict, client factice ; cliquet 16.
- Prompt 17 : configuration ; cliquet 25.
- Prompt 16 : simulations ; cliquet 34.
- Prompt 15 : rejeu, catalogues ; cliquet 47.
- Prompt 14 : `HostSettings` ; cliquet 57.
- Prompt 13 : commandes, événements.
- Prompt 12 : caméra, rejeu.
- Prompt 11 : gomme et eau.
- Prompt 10 : `Weather`.
- Prompt 09 : `Damage`, `Wipers`.
- Prompt 08 : `Dashboard`, `Stage`.
- Prompt 07 : `Tyres`.
- Prompt 06 : roues, mouvement.
- Prompt 05 : `Stage`.
- Prompt 04 : `Vehicle`.
- Prompt 03 : `FrameView` v2.
- Prompt 02 : cliquet.
- Prompt 01 : contrats figés.

## Prompts

- [Prompt 01 — Contrat v2 : relever et figer](prompt-01.md) — Fait
- [Prompt 02 — Verrou à cliquet « frontière »](prompt-02.md) — Fait — dépend de 01
- [Prompt 03 — FrameView v2 : disposition](prompt-03.md) — Fait — dépend de 02
- [Prompt 04 — Chargement : véhicule](prompt-04.md) — Fait — dépend de 03
- [Prompt 05 — Chargement : piste, contenu, assemblage](prompt-05.md) — Fait — dépend de 04
- [Prompt 06 — Caisse, roues et mouvement](prompt-06.md) — Fait — dépend de 05 — essai en jeu
- [Prompt 07 — Pneus : HUD, déformation, émissions](prompt-07.md) — Fait — dépend de 06
- [Prompt 08 — Tableau de bord, chrono, HUD de conduite](prompt-08.md) — Fait — dépend de 07
- [Prompt 09 — Dégâts, essuie-glaces, feux](prompt-09.md) — Fait — dépend de 08
- [Prompt 10 — Météo : aspect, pluie, état de piste](prompt-10.md) — Fait — dépend de 09
- [Prompt 11 — Gomme, eau et traces : textures prêtes](prompt-11.md) — Fait — dépend de 10
- [Prompt 12 — Caméra et rejeu : état publié](prompt-12.md) — Fait — dépend de 11 — essai en jeu
- [Prompt 13 — Entrées : actions, événements, fenêtre](prompt-13.md) — Fait — dépend de 12
- [Prompt 14 — Réglages et menus](prompt-14.md) — Fait — dépend de 13
- [Prompt 15 — Rejeu et catalogues](prompt-15.md) — Fait — dépend de 14
- [Prompt 16 — Simulations de présentation](prompt-16.md) — Fait — dépend de 15
- [Prompt 17 — Types de configuration et tableau de bord](prompt-17.md) — Fait — dépend de 16
- [Prompt 18 — Client factice et verrou strict](prompt-18.md) — Fait — dépend de 17
- [Prompt 19 — Règles et documentation](prompt-19.md) — Fait — dépend de 18
- [Prompt 20 — Revue du diff](prompt-20.md) — Fait — dépend de 19
- [Prompt 21 — Finalisation](prompt-21.md) — À faire — dépend de 20 — essai en jeu
