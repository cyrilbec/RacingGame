# Chantier « FrameView unique » — index

Orchestrateur : Haiku, thinking low

Objectif : le client ne dépend plus de `Physics`, `Session`, `Frontend` : données par image par `FrameView` et `HostBuffers`, chargement par `SessionInfo`, entrées par `HostCommands`, `HostEvents`, `HostSettings`. Verrou à cliquet, strict pour ces trois projets au prompt 15, puis client factice headless. Commandes, FFB et plateforme : plan 23.

## Prompt de lancement (à coller dans une nouvelle session)

> /launch-plan 22-frameview-unique

## Règles communes

- Démarrer après le merge du plan 21 (pluie simulée) dans `main`, puis `git rebase main` sur `feature/frameview-unique`.
- Solveur `RacingGame.Physics` (code, empreinte) intouché ; `fingerprints/solver.json` jamais régénéré. Déplacement = transcription fidèle ; un écart se signale.
- Un domaine migre dans l'ordre : scénario « frontière : équivalence … » (valeurs de référence relevées puis figées en constantes), publication par l'hôte, client migré, ligne retirée de `frontiere-acces.txt`, accès de `GameHost` passé `internal`.
- Scénarios préfixés « frontière : ». Le cliquet ne fait que décroître.
- Validation : `RG_ONLY` puis headless complet à chaque prompt ; essais en jeu aux prompts 06 et 12 ; Godot complet au dernier.

## Contrats figés

- [contrat-frontiere.md](contrat-frontiere.md) : règle, trois surfaces, cliquet, scénarios.
- [contrat-frameview.md](contrat-frameview.md) : disposition de `FrameView` v2 et `HostBuffers`.
- [contrat-chargement.md](contrat-chargement.md) : `SessionInfo`, `HostContent`.
- [contrat-entrees.md](contrat-entrees.md) : `HostCommands`, `HostEvents`, `HostSettings`.

## Acquis

- Prompt 05 : `SessionInfo.Stage`/`Conditions`, `HostContent` ; client sans `IContentStore` ; cliquet 83.
- Prompt 08 : `Dashboard`, `Stage`, `Inputs` publiés ; cliquet 74 ; 27 signaux égaux au bit.
- Prompt 07 : `Tyres` publié par l'hôte ; FrameView 3388 o ; cliquet 80.
- Prompt 06 : roues, mouvement, hub publiés ; cliquet 82 ; essai en jeu reporté à la fin.
- Prompt 04 : `SessionInfo.Vehicle` migré.
- Prompt 03 : `FrameView` v2.
- Prompt 02 : cliquet « frontière » (88 lignes) ; 9 références client à réduire au 15.
- Prompt 01 : contrats v2 figés ; `HostCommands` +4 entrées.

## Prompts

- [Prompt 01 — Contrat v2 : relever et figer](prompt-01.md) — Fait
- [Prompt 02 — Verrou à cliquet « frontière »](prompt-02.md) — Fait — dépend de 01
- [Prompt 03 — FrameView v2 : disposition](prompt-03.md) — Fait — dépend de 02
- [Prompt 04 — Chargement : véhicule](prompt-04.md) — Fait — dépend de 03
- [Prompt 05 — Chargement : piste, contenu, assemblage](prompt-05.md) — Fait — dépend de 04
- [Prompt 06 — Caisse, roues et mouvement](prompt-06.md) — Fait — dépend de 05 — essai en jeu
- [Prompt 07 — Pneus : HUD, déformation, émissions](prompt-07.md) — Fait — dépend de 06
- [Prompt 08 — Tableau de bord, chrono, HUD de conduite](prompt-08.md) — Fait — dépend de 07
- [Prompt 09 — Dégâts, essuie-glaces, feux](prompt-09.md) — À faire — dépend de 08
- [Prompt 10 — Météo : aspect, pluie, état de piste](prompt-10.md) — À faire — dépend de 09
- [Prompt 11 — Gomme, eau et traces : textures prêtes](prompt-11.md) — À faire — dépend de 10
- [Prompt 12 — Caméra et rejeu : état publié](prompt-12.md) — À faire — dépend de 11 — essai en jeu
- [Prompt 13 — Entrées : actions, événements, fenêtre](prompt-13.md) — À faire — dépend de 12
- [Prompt 14 — Réglages, menus, rejeu au démarrage](prompt-14.md) — À faire — dépend de 13
- [Prompt 15 — Client factice et verrou strict](prompt-15.md) — À faire — dépend de 14
- [Prompt 16 — Règles et documentation](prompt-16.md) — À faire — dépend de 15
- [Prompt 17 — Revue du diff](prompt-17.md) — À faire — dépend de 16
- [Prompt 18 — Finalisation](prompt-18.md) — À faire — dépend de 17 — essai en jeu
