# Chantier « perf-retro-reflet » — contexte

Conception du plan 130 (campagne `perf-affichage`). Jamais lu par un prompt. Sources : `artifacts/campagne/perf-affichage/fiche.md` (fait foi), `feuille-de-route.md` (plan 2), `etat.md` (décisions A1 à A7), contrats figés du plan 128 (`contrat-reglages.md`, `contrat-planning.md`, section Acquis de son index). Rédigé sur la base `campagne/perf-affichage` **avant** l'intégration du plan 128 : le prompt 01 fusionne la base et vérifie les symboles du 128 ; absents, il est `Bloqué`.

## Faits établis (2026-12-16, Godot 4.7.2, Sebring, cockpit, 3440x1440, Haut)

- Rétroviseur : 2,0 à 3,4 ms de CPU de rendu par image (distance 1200/600 m : 0,2 à 0,4 ms seulement). Sonde de carrosserie figée : gagne 2,1 ms. Cible de la feuille de route : rétroviseur <= 1 ms en moyenne, sonde <= 0,5 ms.
- `VehicleMirrors.Update` alloue 88 + 43 Ko/s (sonde d'allocation du plan 129, `ALLOC`) : le plan 129 ne le traite pas, c'est le prompt 03. Cause probable : noms de paramètres de shader passés en `string` à `SetShaderParameter` (conversion en `StringName` à chaque appel) ; à confirmer par la trace.
- Les ablations « rétroviseurs » de `perf_ablation.gd` ne retiennent que les `SubViewport` en mode `Always` : en rotation (défaut), la liste est vide. Elles sont à refaire (prompt 02) avant de juger quoi que ce soit.
- Godot : `ReflectionProbe` en `Once` rend le cube à l'image suivante et filtre la carte de rayonnement sur six images ; la sonde se relance en déplaçant sa transformation. `Always` coûte à chaque image. Hypothèse à mesurer (prompt 02) : relancer en `Once` par déplacement évite la pointe de `Always`.
- Calques Godot déjà pris : 0 (défaut), 1 (glaces), 10 (voiture du joueur), 11 (herbe, éclats, arbres **et** adversaires : `OpponentRenderLayer` et `GrassBlades.RenderLayer` valent tous deux `1u << 11`, vérifié sur la base `campagne/perf-affichage` ; `MirrorCameraCullMask` retire ce bit, donc les adversaires sont absents des rétroviseurs Godot), 12 (sol), 20 (habitacle). Calques choisis : 13 pour le petit décor, 14 pour les adversaires.
- Unreal plante au démarrage sur cette machine (D3D12 / Slate, préexistant, reproduit sur la base) : preuves Unreal limitées à la compilation (`prepare.ps1`, `build.ps1`) et aux tests sans fenêtre ; mesure Unreal renvoyée à l'essai final (commande dans `contrat-preuves.md`).
- Le test existant `tests/godot/verify_center_mirror.gd` exige `UPDATE_ALWAYS` quand `godot_mirror_refresh=1` et autre chose sinon : il reste intact (voir décisions).

## Décisions prises seul

- Rangs, préréglages, planning et constante `SmallSceneryMeters` : ceux du 128, sans les rouvrir. Ce plan ne touche ni `RenderSettingTable`, ni `OptionHelp`, ni le contrat, ni les en-têtes C. Une seule exception, prévue par `contrat-reglages.md` du 128 : retirer la ligne `RenderRules` « MirrorShadows sans effet sous Godot » si, et seulement si, la faisabilité est prouvée (prompt 05).
- Un seul miroir redessiné par image due (rotation existante conservée), pas tous à la fois : régularité avant tout, et c'est ce qui divise par deux le coût du rétroviseur (« une image sur deux »). Fréquence de rafraîchissement par miroir, trois miroirs, à 120 i/s : avant (un miroir par image) 40 Hz ; après cadence 1 : 40 Hz (`MirrorCadence` = 1 rend l'état d'avant) ; cadence 2 (Haut) : 20 Hz ; cadence 3 : 13 Hz. Le ressenti à 20 Hz va à l'essai final.
- Adversaires dans les rétroviseurs Godot : corrigé dans ce plan (prompt 05) : `OpponentRenderLayer` passe au bit 14, son propre calque, que `MirrorCameraCullMask` laisse visible. Preuve N5 falsifiable (échoue sur la base, où le bit 11 est retiré du masque).
- Garde-fou de la sonde : compteur des écritures de `UpdateMode` hors images dues, falsifiable sur la base (prompt 04, preuve 15).
- `IsSmallDecor` (Unreal) compare une longueur à la constante publiée `RG_SMALL_SCENERY_METERS` : tolérée comme application d'un seuil, pas comme formule. Le prompt 06 vérifie que « frontière : formules en double » passe ; s'il signale le cas, `Bloqué (échec : …)` : le classement devra passer dans le cœur et le contrat, hors périmètre de ce plan (décision du coordinateur).
- Gain d'ensemble jugé sur la moyenne et sur le p99 (un seuil chacun), jamais sur la médiane ; A est comparé à B (même session) et à la référence `avant.md` prise avant le prompt 03.
- Projection gardée : la caméra et le paramètre `mirror_view_projection` d'un miroir ne sont posés que sur l'image où il est redessiné (comme le client Unreal), sinon l'image périmée glisse. Même geste que la suppression des allocations par image : `Update` n'est plus appelé pour un miroir actif non redessiné.
- `GodotMirrorRefresh` = 1 (« tous à chaque image », référence de `perf-ablation -MirrorReference`) garde son comportement actuel (mode `Always`, `MirrorsDue` ignoré) : l'utilisateur qui le choisit demande explicitement la référence, et `verify_center_mirror.gd` en dépend.
- Sonde : le client rafraîchit à sa création (une fois) puis seulement quand `ProbeDue` est vrai ; plus d'écriture de `UpdateMode` par image. Technique de relance (`T0` = `Always` puis `Once`, `T1` = `Once` + déplacement) choisie par la mesure du prompt 02 selon une règle écrite d'avance ; repli `T0` (aucun changement de comportement). « Étalé » = l'étalement natif de Godot sur six images après relance ; aucun rendu de face à la main.
- Contenu allégé (`MirrorContent` = 1) : calque 13 posé au chargement sur les maillages de moins de `SmallSceneryMeters` hors matériaux de sol (même critère que `ApplyScenery`), et masque de visée des trois caméras de rétroviseur privé de ce calque. Les champs d'instances (arbres, bord de piste, herbe) gardent leurs propres calques, inchangés. Unreal : `HiddenComponents` des captures pour les composants de `AStaticMeshActor` de longueur <= `RG_SMALL_SCENERY_METERS` (classement à l'exécution) ; route, rubans, herbe et bord de piste sont des acteurs du client, jamais des `AStaticMeshActor`.
- Ombres des rétroviseurs sous Godot (A7) : découverte par `ClassDB` d'un réglage par vue ou par caméra ; sinon documenté « sans effet » et la ligne `RenderRules` du 128 reste. Unreal : `ShowFlags.SetDynamicShadows` selon `MirrorShadows`.
- Critères de gain en différences au sein d'une même session (une autre session charge parfois la machine, tolérée par la campagne) : moyenne et p99, pas seulement la médiane. Une alternance rend la médiane flatteuse (les images bon marché dominent) ; la moyenne et le p99 disent la vérité.
- Pas de banc de cadence : aucun code du pas physique, du FFB ni de la boucle temps réel n'est touché.
- Aucune parallélisation (une compilation et une instance Godot à la fois, mesures exclusives) : pas de synchro autre que le prompt 01.
- Modèles : aucun Opus (le seul choix d'architecture, le planning, est figé par le 128). Mesures et finalisation en Haiku, code en Sonnet medium.

## Écarts et manques constatés dans le 128

- Le planning dit quand rafraîchir, pas quel miroir : la rotation reste locale à chaque client (`_turn` côté Godot, `NextMirror` côté Unreal), séquence sans formule numérique, déjà présente avant le plan. Aucun ajout au contrat.
- `RenderSettingsApply` et `RacingRenderSettings.cpp` portent des `case` neutres « lu par … (plan 130 ou 131) » : ce plan n'en change que le commentaire côté Godot.

## Risques

- 20 Hz par miroir à 120 i/s (cadence 2, contre 40 Hz avant) peut se voir ; masque trop agressif (bâtiments proches de moins de 10 m de côté) ; sonde étalée qui « bave » : essai final.
- Si la technique `T1` ne relance pas réellement le rendu, la règle du prompt 02 l'écarte (garde de validité).
