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

- Prompt 01 : `WallGroundGrid` (Frontend/Scene) calcule la grille (long_beach 249 x 633, JSON de la description 5 717 174 octets) ; publiée via `StageSceneInfo.WallGround` (`WallGroundInfo`) et la clé `wallGround` du JSON (altitudes en base64 float32 petit-boutiste, `frame` = "sol-tampons"). Clients non modifiés.
- Prompt 01 : le contrôle « murs : grille » (`WallGroundScenarios.cs`) contient la copie de test de l'ancien calcul Godot ; à supprimer ou garder après le prompt 02.
- Prompt 02 : Godot ne lit plus `route.json` ni ne calcule la grille ; `StageMaterials` reçoit la grille publiée (`StageSceneInfo.WallGround`, null = pas de traces) et `ApplyFamilies` prend le paramètre `wallGround`. Essai en jeu à faire (dernier Godot seulement).
- Prompt 02 : `WallGroundScenarios` (copie de l'ancien calcul) reste dans Physics.Headless ; à retirer ou garder au prompt 08.
- Prompt 03 : l'import Unreal lit `wallGround` de la description (`rg_wall_ground.build`) ; le rectangle vient de l'origine du JSON. Réimport Unreal à faire au dernier prompt (`prepare.ps1`). Les paramètres `glb`, `world_matrices`, `apply` de `StageLook` ne servent plus à la grille, non retirés.
- Prompt 04 : le client Godot ne code plus de nom de fichier de contenu ; la scène du modèle vient de `VehicleSceneInfo.ModelScene` (valeur vide = erreur explicite). Le contrôle « client Godot sans fichier de contenu » vérifie 97 fichiers C#, 19 noms interdits, 2 entrées admises.
- Prompt 05 : `contrat-constantes.md` rempli : 6 constantes « règle », 1 « déjà au contrat » (capacité FFB 1200, `RG_*` à créer dans `rg_host.h`), 2 écarts non tranchés (notice HUD : Godot 1,5 s / Unreal 2,0 s ; gouttes du pare-brise : Godot 4096 / préréglage Unreal).
- Prompt 06 : `PresentationConstants` (6 `double`) au contrat ; `rg_host.h` porte les 6 `RG_*` et `RG_FFB_TELEMETRY_CAPACITY` (1200). « frontière : constantes de présentation » reste rouge jusqu'au prompt 07 (24 écarts attendus). Les deux littéraux 0,3 s (fondu de notice) restent à remplacer au prompt 07.
- Prompt 07 : Godot lit `PresentationConstants` (5 règles, littéraux 0,3 s remplacés) ; Unreal lit les `RG_*` de `rg_host.h` ; capacité FFB 1200 via `RG_FFB_TELEMETRY_CAPACITY`. Valeurs inchangées ; écarts non touchés. « constantes de présentation » vert (6 lues par les deux clients, 11 anciens noms absents).

## Prompts

- [Prompt 01 — Grille des murs calculée par le cœur et publiée](prompt-01.md) — Fait
- [Prompt 02 — Godot applique la grille publiée](prompt-02.md) — Fait — dépend de 01 — essai en jeu
- [Prompt 03 — L'import Unreal lit la grille de la description](prompt-03.md) — Fait — dépend de 01 — essai en jeu
- [Prompt 04 — Godot sous le contrôle « aucun fichier de contenu »](prompt-04.md) — Fait — dépend de 02
- [Prompt 05 — Inventaire des constantes de règle recopiées](prompt-05.md) — Fait
- [Prompt 06 — Constantes de présentation au contrat et contrôle](prompt-06.md) — Fait — dépend de 05
- [Prompt 07 — Les deux clients lisent les constantes du contrat](prompt-07.md) — Fait — dépend de 06
- [Prompt 08 — Finalisation](prompt-08.md) — À faire — dépend de 03, 04, 07
