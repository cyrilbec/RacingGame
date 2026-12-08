# Chantier « pied de mur » — index

Orchestrateur : Haiku, thinking low

Objectif : supprimer la jonction nette entre murs et sol (bande de saleté au sol, bas du mur sali, petits débris), sur les cinq circuits, dans Godot et Unreal.

## Prompt de lancement (à coller dans une nouvelle session)

> /launch-plan 94-pied-de-mur

## Règles communes

- Ne modifier ni la physique, ni les GLB des circuits, ni les matériaux de mur existants.
- Aucune prise d'écran ni mesure GPU : l'utilisateur juge le rendu en jeu.
- Les clients appliquent la description de l'hôte ; aucun calcul de placement chez eux.
- Validation : exception au règlement de `AGENTS.md` ; ce plan : contrôles ciblés à chaque prompt, suite headless complète et `verify-quick` au prompt 10.

## Contrats figés

- [contrat-geometrie.md](contrat-geometrie.md) : calcul de la ligne mur/sol et cas de référence.
- [contrat-format.md](contrat-format.md) : `wallfoot.json`, description de scène, maillage commun.
- [contrat-aspect.md](contrat-aspect.md) : formules des shaders.
- [contrat-objets.md](contrat-objets.md) : modèles, semis et portée des petits objets.

## Acquis

- Prompt 09 : couvertures Imola 98,4 %, Road Atlanta 99,8 %, Daytona 93,6 % (réglages `ground` et `lowTolerance` 0,30 m sur Daytona ; défaut inchangé ailleurs). Reste 96 stations sans bande sur Daytona, dont 38 sans sol sous la sonde (grandstand des stands). Essai en jeu requis.
- Prompt 08 : les `wf_*` sont semés par `build_wall_foot.py` (clé `objects`, 8 000 au plus : Sebring 6 484, Long Beach 7 174). Godot : sans LOD2 ni ombre, masqués si WallFoot = 0. Unreal : cull 60 m, sans ombre, ignorés si WallFoot = 0. Compte de bord de piste exclut les `wf_*`. Essai en jeu requis.
- Prompt 06 : réglage WallFoot (rang 45, Coupé / Activé, Auto = activé) lu par `RoadRibbons` (Godot) et `AddRibbonRows` (Unreal) ; garde-fou « rendu » vert, deux builds passés. Rendu Coupé non vérifié en jeu.
- Prompt 05 : `AddRibbonRows` pour les types 6 et 7 (UV2 = graine, teinte ; rouge = opacité), `M_RgRibbon` gère 6 et 7. Import Sebring : wallfoot=463, wallbase=428 ; test `RacingGame.Road.Ribbons` passe. Rendu non contrôlé à l'œil ; le sens de q.x du shader mur est à confirmer en jeu.
- Prompt 01 : `build_wall_foot.py --stage` écrit `wallfoot.json` (`ribbons` seulement, repère Godot, `instances` d'un fichier existant conservées) d'après `dressing/<id>_wallfoot.json` (`walls`, `reachMeters`, `widthMeters`, `opacity`, `tone`, `seed`). Fonction testable `compute(walls, ground, axis, config)`.
- Prompt 01 : le `widthMeters` d'un `wallbase` vaut la hauteur de sa dernière ligne ; la hauteur de sol est choisie au plus près du point le plus bas du profil (à 1 m près). Le prompt 03 doit créer les réglages `dressing/<id>_wallfoot.json`.
- Prompt 02 : `wallfoot.json` lu par Godot (`Placement`) et Unreal (`ForbiddenFiles`) ; types `WallFoot`/`WallBase`, `RowsMeters`/`Tone` jusqu'au JSON natif. Aucun `wallfoot.json` en contenu pour l'instant : la vérification des bandes est vide.
- Prompt 07 : 4 modèles `wf_*` (gravier, caoutchouc, détritus, touffe) générés par `tools/content/blender/trackside/wallfoot.py` ; LOD0 260/110/20/52 triangles, budgets tenus ; ids et `lodMeters` [25, 60] dans `assets.json`.
- Prompt 04 : `WallFoot.gdshader` (fondu et rapprochement des rubans, ombres reçues) ; types 6 et 7 de `RoadRibbons.cs`. `verify_ribbons.gd` compte wallfoot=463 et wallbase=428 à Sebring, 431 et 418 à Long Beach. Aucun rendu contrôlé à l'œil.
- Prompt 03 : réglages `sebring_wallfoot.json` et `long_beach_wallfoot.json` ; bandes générées : Sebring 98,6 % de couverture (463 bandes), Long Beach 99,0 % (431). Génération reproductible (empreintes identiques).
- Prompt 03 : `build_wall_foot.py` compte les lignes `wallbase` depuis le point bas du mur quand il est au plus 15 cm au-dessus du sol (`zb = max(z0, low)`) ; sans cela Sebring tombait à 64 %. `contrat-geometrie.md` décrit encore `z0 + h` : à mettre à jour.

## Prompts

- [Prompt 01 — Outil de calcul de la ligne mur/sol](prompt-01.md) — Fait — parallélisable
- [Prompt 02 — Bandes dans la description de scène](prompt-02.md) — Fait — parallélisable
- [Prompt 03 — Bandes de Sebring et Long Beach](prompt-03.md) — Fait — dépend de 01, 02
- [Prompt 04 — Godot : afficher les bandes](prompt-04.md) — Fait — dépend de 03 — parallélisable — essai en jeu
- [Prompt 05 — Unreal : afficher les bandes](prompt-05.md) — Fait — dépend de 03 — parallélisable — essai en jeu
- [Prompt 06 — Réglage « Pied de mur »](prompt-06.md) — Fait — dépend de 04, 05
- [Prompt 07 — Modèles des petits objets](prompt-07.md) — Fait — dépend de 02
- [Prompt 08 — Semer et afficher les objets](prompt-08.md) — Fait — dépend de 06, 07 — essai en jeu
- [Prompt 09 — Imola, Daytona et Road Atlanta](prompt-09.md) — Fait — dépend de 08 — essai en jeu
- [Prompt 10 — Finalisation](prompt-10.md) — À faire — dépend de 09
