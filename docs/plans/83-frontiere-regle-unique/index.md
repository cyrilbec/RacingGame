# Chantier « frontiere-regle-unique » — index

Orchestrateur : Haiku, thinking low

Objectif : chaque règle de présentation codée une fois, dans le cœur : grille d'altitude des murs publiée par la description (plus de calcul dans Godot ni dans l'import Unreal), constantes de règle des deux clients au contrat, Godot soumis au contrôle « aucun fichier de contenu », `contrat-client.md` corrigé.

## Prompt de lancement (à coller dans une nouvelle session)

> /launch-plan 83-frontiere-regle-unique

## Règles communes

- Aucun changement visible voulu sous Godot ; sous Unreal, seule la source de la grille des murs change (axe de route au lieu des sommets du GLB).
- Couleurs, marges, tailles en pixels et shaders restent propres à chaque moteur ; particules exclues (plan 81).
- Validation : règle de `AGENTS.md` ; ce plan : `RG_ONLY` du prompt puis headless complet à chaque prompt, Godot et Unreal (`-Client all`) au dernier.

## Contrats figés

- [contrat-grille-murs.md](contrat-grille-murs.md) : algorithme, donnée publiée (contrat et JSON), cas de référence de la grille des murs.
- [contrat-constantes.md](contrat-constantes.md) : règle de tri, destination et table des constantes de présentation (table remplie au prompt 05).

## Acquis

- Aucun prompt fait pour l'instant.

## Prompts

- [Prompt 01 — Grille des murs calculée par le cœur et publiée](prompt-01.md) — À faire
- [Prompt 02 — Godot applique la grille publiée](prompt-02.md) — À faire — dépend de 01 — essai en jeu
- [Prompt 03 — L'import Unreal lit la grille de la description](prompt-03.md) — À faire — dépend de 01 — essai en jeu
- [Prompt 04 — Godot sous le contrôle « aucun fichier de contenu »](prompt-04.md) — À faire — dépend de 02
- [Prompt 05 — Inventaire des constantes de règle recopiées](prompt-05.md) — À faire
- [Prompt 06 — Constantes de présentation au contrat et contrôle](prompt-06.md) — À faire — dépend de 05
- [Prompt 07 — Les deux clients lisent les constantes du contrat](prompt-07.md) — À faire — dépend de 06
- [Prompt 08 — Finalisation](prompt-08.md) — À faire — dépend de 03, 04, 07
