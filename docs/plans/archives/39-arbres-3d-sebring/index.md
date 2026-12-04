# Chantier « arbres 3D de Sebring » — index

Orchestrateur : Haiku, thinking low

Objectif : remplacer les arbres en cartes de Sebring et les palmiers du pont par 5 essences 3D procédurales (3 variantes, 3 niveaux, imposteurs), sans couronne sur la piste, pour ≤ 3 ms GPU en Haut.

## Prompt de lancement (à coller dans une nouvelle session)

> /launch-plan 39-arbres-3d-sebring

## Règles communes

- Lancer après la fusion du plan 37 dans `main`. Le prompt 01 fusionne `main` dans cette branche, ou s'arrête si la fusion n'a pas eu lieu.
- **`rendu`** (prompts 02 à 05) : avant `Fait`, l'orchestrateur donne les planches `artifacts/vegetation/*-planche.png` du prompt à l'utilisateur et attend son accord. Retouches : même prompt relancé avec ses remarques, arbre gardé.
- **`capture`** (prompts 06 à 09) : comme `rendu`, avec `captures/rendu-piste/<tag>-comparaison.png` et `gpu.txt`.
- Une seule instance de Blender ou de Godot à la fois : aucun prompt en parallèle. Le client lit `vegetation.json` dans le dossier du circuit, comme `materials.json`. Aucune modification de `Session`, `Physics`, `Frontend` ni `Host`.
- Validation : `AGENTS.md`, plus `python -m unittest` dans `tools/assetto_corsa` (prompt 01) et la tâche Godot `vegetation` (prompts 06 à 09).

## Contrats figés

- [contrat-vegetation-json.md](contrat-vegetation-json.md) : format, extraction des cartes, essences, dégagement de piste.
- [contrat-especes.md](contrat-especes.md) : lanceur Blender, bibliothèque, tubes, niveaux, essences, planche.
- [contrat-imposteurs.md](contrat-imposteurs.md) : cuisson 8 vues, shader.
- [contrat-affichage.md](contrat-affichage.md) : `VegetationField`, choix du niveau, shaders, table des préréglages, contrôles.

## Acquis

- Prompt 01 : Sebring a 3 099 arbres (live_oak 151, laurel_oak 2 259, slender_oak 19, washingtonia 300, sabal 370, dont 50 palmiers de pont). 0 arbre retiré, 2 feuillus basculés en `slender_oak`. Seuils : `palmU` 0,65, `washingtoniaAspect` 0,60, `liveOakAspect` 1,15, `laurelAspect` 0,85, `bridgeWashingtoniaM` 7,0 ; `roadCheck` = `ac_ml_27`.
- Prompt 01 : vues `arbres` et `arbres-loin` à la `station` 2730 m (66 arbres à 15-60 m dans ±50 m). Référence `gpu_ms` Sebring sec : 5,459 en Haut, 6,905 en Ultra.
- Prompt 02 : variante 0 en triangles LOD0 / LOD1 / LOD2 = 31 140 / 4 693 / 1 186 (budget LOD0 relevé de 25 000 à 32 000 sur demande de l'utilisateur, 10 cartes par touffe). Planche validée par l'utilisateur.
- Prompt 02 : émission du feuillage (force 6) ajoutée pour simuler la translucidité ; exportée dans le glTF, à contrôler en jeu côté Godot et Unreal.
- Prompt 02 : budget tenu par des plans de dégradation dans `common.py` (`LOD0_PLANS`, `LOD1_PLANS`, `LOD2_PLANS`) ; textures partagées écrites avec un écrivain PNG maison, GLB sans textures incorporées.
- Prompt 03 : laurel_oak heightM 18,0-18,4, crownRadiusM 8,25-8,57, trunkRadiusM 0,38 ; slender_oak heightM 14,3-14,7, crownRadiusM 4,75-5,12, trunkRadiusM 0,27. Triangles LOD0 v0 : laurier 14 434, élancé 7 380. Planches validées par l'utilisateur.
- Prompt 03 : `common.py` accepte des `PARAMS` optionnels (`leaf`, `moss`, `under`, `clump_radius`, `core_skip`, `gap`) ; `live_oak` garde ses valeurs par défaut.
- Prompt 04 : washingtonia heightM 16,86-17,28, crownRadiusM 3,38-3,46, trunkRadiusM 0,25 (≈ 17 m, contrat annonçait 18) ; sabal heightM 8,54-8,86, crownRadiusM 3,56-4,00, trunkRadiusM 0,21-0,22 (≈ 8,7 m, contrat 9). Triangles LOD0 : washingtonia 16 376-16 400, sabal 10 596-10 620. Planches validées par l'utilisateur.
- Prompt 04 : palmiers par `palm.py` (`PARAMS`, `build_parts`, `PREVIEW` optionnel) ; palmes dans `fronds.png` (2048x1024), sans mousse, matériau nommé `Leaves`.
- Prompt 05 : écart de teinte imposteur / LOD0 (chromaticité) live_oak 1,0 %, laurel_oak 0,1 %, slender_oak 0,9 %, washingtonia 0,4 %, sabal 0,4 % ; cuisson totale 1 min 31 s. Validation visuelle reportée à la fin, sur décision de l'utilisateur.
- Prompt 05 : `impostor.py` cuit en émission seule ; `impostorSizeM` écrit sur LOD0 (extras glTF). Limite : albédos plus sombres que le rendu éclairé ; fondu LOD0/imposteur à contrôler aux prompts 06 et 07.
- Prompt 06 : 45 MultiMeshInstance3D (15 variantes × 3 niveaux, pas d'imposteur), 3 099 arbres ; vue `depart` lod0=0, lod1=0, lod2=3, caches=3096. `gpu_ms` Haut 5,330 (référence 5,459). Dégagement minimal du couloir 1,50 m.
- Prompt 06 : `VegetationField` en C#, `Vegetation.gdshader` ; fondu CPU et imposteurs reportés au prompt 07. Revers des cartes : à contrôler à l'œil en validation finale.
- Prompt 07 : 4e niveau `IMP` (quad `impostorSizeM`, `VegetationImpostor.gdshader`, 8 vues, verrou vertical) ; fondu CPU de 0,3 s ; pas d'imposteur dans les ombres.
- Prompt 07 : `gpu_ms` Haut 5,670 (+0,21 vs 5,459), Ultra 7,331 (+0,43 vs 6,905) ; à ramener sous budget au prompt 08. Vue `depart` Ultra : imp=3036, lod2=58, lod1=3.
- Prompt 08 : clôturé sur décision de l'utilisateur, sans mesure GPU finale. Budget GPU et réglage des distances non atteints : le prompt 07 reste à Haut +0,21 ms et Ultra +0,43 ms par rapport à la référence. Budgets CPU abandonnés. Essais non commités, mis de côté dans le stash (`prompt 08 : essais GPU abandonnés`).
- Prompt 09 : clôture avec réserves. `verify-quick` complet rouge sur 2 erreurs du client Unreal (`src/RacingGame.Unreal/README.md` l. 9 et 12, `Content/Imported/import-report.json` absent). Cause : module C++ Unreal non compilé (`Binaries` absent) ; compilation non lancée. Accepté comme dépendant de l'environnement, sur décision de l'utilisateur. Suite headless complète : 0 échec. Mesure GPU finale et essai en jeu non faits.
- Prompt 01 : atlas 4096², v négatif replié (+1). Certains rectangles UV regroupent plusieurs arbres (classés par aspect, approximatif).

## Prompts

- [Prompt 01 — Extraction des arbres de Sebring](prompt-01.md) — Fait
- [Prompt 02 — Bibliothèque Blender et chêne de Virginie](prompt-02.md) — Fait — rendu
- [Prompt 03 — Chêne laurier et chêne élancé](prompt-03.md) — Fait — dépend de 02 — rendu
- [Prompt 04 — Palmiers Washingtonia et Sabal](prompt-04.md) — Fait — dépend de 02 — rendu
- [Prompt 05 — Cuisson des imposteurs](prompt-05.md) — Fait — dépend de 03, 04 — rendu
- [Prompt 06 — Arbres 3D dans Godot](prompt-06.md) — Fait — dépend de 01, 05 — capture
- [Prompt 07 — Imposteurs, fondus et préréglages](prompt-07.md) — Fait — dépend de 06 — capture
- [Prompt 08 — Budget GPU et réglage des distances](prompt-08.md) — Fait — dépend de 07 — capture
- [Prompt 09 — Finalisation](prompt-09.md) — Fait — dépend de 08 — capture, essai en jeu
