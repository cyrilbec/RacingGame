# Chantier « unreal-route-mouillee » — index

Orchestrateur : Haiku, thinking low

Objectif : publier par l'API C (version 3) l'état de route calculé par l'hôte, puis le rendre dans Unreal par des décalques maillés : gomme, film d'eau, flaques en miroir, pluie vivante (anneaux, impacts, ruissellement) et traces de pneus.

## Prompt de lancement (à coller dans une nouvelle session)

> /launch-plan 49-unreal-route-mouillee

## Règles communes

- Une seule instance d'Unreal à la fois : aucun prompt en parallèle, pas de lancement pendant un build.
- Validation : exception au règlement de `AGENTS.md` ; ce plan : `RG_ONLY="natif :"` au prompt 01 ; `build.ps1`, `test.ps1` et les planches du prompt ensuite ; suite headless complète et `verify-quick.ps1 -Client all` au prompt 10.
- Rien sous `Content/` n'est commité : matériaux générés par `build_materials.py`, le reste en C++.
- Après chaque prompt qui touche l'hôte natif : `tools/native/publish-host.ps1` avant tout lancement d'Unreal.
- Un PNG ne s'ouvre que si le prompt demande un « contrôle à l'œil ». Planches en résolution réduite acceptées (bureau à distance), sauf au prompt 10.

## Contrats figés

- [contrat-api.md](contrat-api.md) : API C version 3, trois exports, scénario « natif : état de route », liaison Unreal.
- [contrat-capture-route.md](contrat-capture-route.md) : états `gomme`, `humide`, `mouille`, `-RoadDebug`, journal `RG_ROAD`.
- [contrat-calque.md](contrat-calque.md) : blocs de 64 m, `ARacingRoadSurface`, décalques, expérience décisive et replis.
- [contrat-route.md](contrat-route.md) : textures, paramètres, portage de `RoadState.gdshaderinc`, composition exacte en trois décalques.
- [contrat-pluie.md](contrat-pluie.md) : anneaux, impacts, ruissellement, qualité, reflets.
- [contrat-traces.md](contrat-traces.md) : rubans, `ARacingSkidMarks`, `M_RgSkid`.

## Acquis

- Prompt 01 : API C 3 publiée (21 exports) ; sur Imola (992 Cup) maillage de 367 619 sommets et 367 755 indices, gomme 9881×192 RGB8, eau 9881×96 R8.
- Prompt 01 : voiture à l'arrêt, le scénario n'a pas de trace réelle : copie au bit près vérifiée avec 3 points écrits dans `HostBuffers` ; traces issues de la conduite à voir au prompt 08.
- Prompt 02 : liaison Unreal de l'API 3 (GetRoadOverlay, CopyRoadTexture, TakeSkidPoints, file de traces plafonnée à 65 536) ; build et tests RacingGame.* verts (8/8), capture Imola sans erreur de version.
- Prompt 02 : Content/Imported absent d'un worktree neuf : lancer Import-content.ps1 avant le test Host.Alignment.
- Prompt 03 : états gomme, humide, mouille et -State route ; ligne ajoutée « Requete de session : <JSON> » (LogRacingHost) pour prouver initialWater 3 et rubberLevel 1 ; planche p03 Moyen verte.
- Prompt 03 : dans un worktree neuf, lancer build-materials.ps1 avant toute planche (sinon erreurs « materiau absent »).
- Prompt 04 : forme retenue sans repli : UProceduralMeshComponent + décalque DBuffer sous Substrate (MD_DeferredDecal, BLEND_Translucent, TwoSided) ; en 5.8 DecalBlendMode obsolète, canaux DBuffer déduits des broches connectées.
- Prompt 04 : Imola : 78 blocs, 367 619 sommets, 122 585 triangles, station_max 4989,5 m ; M_RgRoadDebug connecte couleur, opacité, rugosité ; triangles ignorés journalisés par l'acteur (RG_ROAD triangles ignores=).
- Prompt 04 : planche p04 en 1536×864 (bureau à distance) ; des marques au sol du modèle importé (flèches de grille) restent visibles par-dessus le calque.
- Prompt 05 : textures gomme (BGRA) et eau (G8) envoyées par révision (≥ 0,25 s) par RacingRoadTextures ; RacingRoadSurface garde le Tick actif ; RippleQuality laissé à 0 (prompt 07).
- Prompt 05 : planche p05 en 1536×864 ; gomme 9881×192 rev 39→47, eau 9881×96 rev 39→53 (humide, mouillé) ; test.ps1 10/10.
- Prompt 06 : arrêté après deux essais (Sonnet medium puis high), critère visuel `gomme` et `humide` non atteint ; travail non validé conservé sur la branche locale `wip/plan49-prompt06` (aussi en stash) ; décision utilisateur attendue (spéculaire de base, vues et seuil du critère).
- Prompt 06 : sous Substrate, F0 = F0route·(1−Oc) + 0,08·spéc·Os ; route Imola importée : spéculaire 0,1 (0,3 sur asph_old) au lieu de 0,5 supposé par le contrat, rugosité 0,88-0,9, albédo ≈ 0,078.
- Prompt 06 : même avec spéculaire 0,1 et rugosités 0,88, `depart` ensoleillé ne perd que 1/255 ; juger la gomme sur `ligne`, contre un témoin sans décalques ; `humide` : -20 % d'albédo demanderait un film w ≈ 0,72 (≈ 0,36 mm contre ≈ 0,05 mm).
- Prompt 08 : ARacingSkidMarks (16 sections de 2 048 quads, TranslucencySortPriority 10) et M_RgSkid ; test RacingGame.Road.Skid vert (11/11) ; rendu, tri et traces issues de la conduite (reliquat du prompt 01) non vus, essai en jeu ; au journal, points et quads sont des cumuls.
- Prompt 06 : troisième analyse (Opus) : textures gomme et eau correctes (planche p06-g-diag) ; route importée à specularFactor 0,2 contre 0,5 forcé par Godot `RoadSurface` ; avec 0,5, contre témoin : `gomme` −0,5 à +2/255, `humide` +2 à +10/255 ; la spéculaire domine aux vues de capture et la référence Godot ne montre pas de bande sur `depart`.
- Prompt 06 : travail à jour (dont la spéculaire de route proposée dans rg_ground_import.py) sur la branche locale `wip/plan49-prompt06-opus` ; décisions attendues : spéculaire de route 0,5 ; juger la gomme sur `ligne` contre témoin ou adoucir sa rugosité ; `humide` en initialWater 2 ou film à peine visible accepté.
- Décision utilisateur (2026-12-05), prompt 06 : fidèle à Godot : spéculaire de route 0,5 ; `gomme` jugée sur `ligne` contre témoin sans décalques (`depart`, `vibreur` non exigés) ; `humide` : film discret accepté, aspect jugé en jeu ; `mouille` inchangé.
- Décision utilisateur (2026-12-05) : plus de suite headless complète ni de verify-quick, finalisation comprise ; contrôles ciblés seulement.
- Prompt 06 : fait (3335b37) : spéculaire de route importée 0,5 (réimporter le contenu), spéculaire du décalque corrigée pour Substrate (SubstrateSpecular, absent du contrat) ; test.ps1 13/13 ; planche p06 960×540, critères de la décision atteints, aspect humide et gomme à juger en jeu.
- Prompt 06 : showflag.decals 0 ne fait pas un témoin : renommer M_RgRoadColor.uasset le temps de la planche (erreur « materiau absent » attendue).
- Prompt 07 : fait (f7394dc) : RgRipples, RgImpacts, RgRunoff, M_RgRoadNormal ; test.ps1 14/14 ; gpu_ms mouille 1536×864 : Moyen 5,24, Haut 6,12 (témoin sans effets 6,30), Ultra 14,18 (médiane 13,28).
- Prompt 07 : en bureau à distance, passer -Resolution 1536x864 (sinon echecs=9 au journal malgré code 0) ; à juger en jeu : stries sur vibreurs, arête et hachures au loin sur depart, animation.
- Prompt 09 : fait (a933093) : MaxRoughnessToTrace lu à -1, aucun forçage ; Bas exige SSR.Quality 2 et ReflectionMethod ScreenSpace (écart au contrat).
- Prompt 09 : gpu_ms mouille 1536×864, moyenne des 9 vues : Bas 3,60, Haut 6,45, Ultra 14,45 (billes 23,9) ; test.ps1 non relancé à ce prompt.

## Prompts

- [Prompt 01 — API C version 3 : exports de l'état de route](prompt-01.md) — Fait
- [Prompt 02 — Liaison Unreal de l'API version 3](prompt-02.md) — Fait — dépend de 01
- [Prompt 03 — États de capture de la route](prompt-03.md) — Fait — dépend de 02
- [Prompt 04 — Calque de route : blocs et décalque de diagnostic](prompt-04.md) — Fait — dépend de 03
- [Prompt 05 — Textures de gomme et d'eau](prompt-05.md) — Fait — dépend de 04
- [Prompt 06 — Gomme et eau : portage des formules et décalques](prompt-06.md) — Fait — dépend de 05
- [Prompt 07 — Pluie vivante : anneaux, impacts, ruissellement](prompt-07.md) — Fait — dépend de 06 — essai en jeu
- [Prompt 08 — Traces de pneus](prompt-08.md) — Fait — dépend de 04 — essai en jeu
- [Prompt 09 — Reflets de l'eau stagnante](prompt-09.md) — Fait — dépend de 07
- [Prompt 10 — Finalisation](prompt-10.md) — À faire — dépend de 08, 09
