# Chantier « rendu-contenu » — contexte

Conception du plan : faits établis, constats, décisions. Jamais lu par un prompt.

## Demande (2026-12-07)

Second volet de « améliorer fortement le rendu Unreal » (voir `archives/85-rendu-image/contexte.md`) : contenu des circuits. Relief Nanite, matériaux scannés (Poly Haven, CC0, choix de l'utilisateur), bords de piste garnis, végétation, variation de l'herbe portée dans Godot. Exécution parallèle au plan 85.

## Fiche de cadrage

- **Symptôme** : les circuits viennent de glTF conçus pour des moteurs plus anciens : asphalte et bas-côtés plats (relief simulé par les normales seulement, aucune tessellation dans `tools/unreal`), textures d'origine répétitives, abords vides, feuilles opaques au contre-jour, herbe uniforme.
- **Réussi si** : (mesurable) chaque réglage déclaré, traité par chaque moteur concerné (garde-fou « deux clients » du plan 82) ; relief borné par classe de surface (contrat) et vérifié par l'import ; instances de bord de piste comptées par palier dans `import-report.json` ; coût GPU mesuré (prompt 10). (Essai en jeu) Imola, Haut puis Ultra : asphalte et vibreurs en relief fin, herbe et gravier en relief marqué sans roue qui flotte ni s'enfonce visiblement sur la piste, abords garnis de cailloux, feuilles lumineuses au contre-jour, herbe variée (aussi dans Godot).
- **Priorité** : qualité d'image ; tout réglable ; Ultra sans plafond ; Haut : effets actifs par défaut, coût mesuré.
- **Hors périmètre** : physique du contact (la surface de l'hôte ne change pas) ; modification ou remplacement des fichiers de `content/` existants (glTF, textures) ; Nanite Foliage 5.8 (arbres déjà en Nanite LOD0, `rg_vegetation_import.py` ~106 ; gain incertain : chantier ultérieur) ; PCG d'Unreal (remplacé par une dispersion déterministe à l'import, même résultat, dans le pipeline existant) ; Godot hors variation de l'herbe (la densité de l'herbe est déjà un réglage commun du plan 82).

## Faits établis (2026-12-07, base `main` 754e0735)

- Import : `tools/unreal/prepare.ps1` → `import-content.ps1` → `import_content.py` `main()` ~753-800 (glb du circuit ~110, `reparent_stage_materials` `rg_ground_import.py` ~222, `StageLook`, `grass.prepare` `rg_grass.py` ~473, `build_map` ~142, rapport `Content/Imported/import-report.json`).
- Nanite : `configure_stage_mesh` (`import_content.py` ~210) si tous les matériaux sont opaques ; retiré par `rg_look_import.py` `finish_mesh` ~562 pour le vent. Rapport : `stageRender.nanite` / `nonNanite`.
- Sol : couleur et rugosité du glTF (`rg_ground_import.py` `texture_gltf` ~83, `fill_imported` ~190) ; couches de `content/stages/<id>` (`SolTextures`) ; route : matériau glTF `M_GLTF`. Maîtres : `rg_ground_materials.py` (`build_ground_simple` ~400, `build_multilayer` ~191, `MF_RgSoilDetail` `rg_layer_materials.py` ~177, teinte macro `GROUND_TINT_HLSL` ~364).
- Client : `RacingRoadSurface.cpp` lie des MID sur les matériaux de sol (~83-107, carte `Bound`).
- Herbe Unreal : touffes générées (`rg_grass.py` ~25-58), densité et rayon de la description de l'hôte (`place` ~492), WPO de vent ~214 ; Godot : `GrassBlades`.
- Végétation : `rg_vegetation_import.py` (`place` ~220, `configure_mesh` ~106) ; vent des feuilles `wind_offset` (`rg_ground_materials.py` ~623).
- Ressources lourdes hors git : `<dépôt>-ressources` (`tools/content/AssetStore.psm1`, `Get-AssetContext`).

## Décisions de conception

- Rangs `F+12` à `F+17` de `HostRenderSetting` (réservés par le plan 85, même `F`).
- Matériaux scannés : jumeaux `_Scan` des instances de sol générés à l'import ; le client choisit le parent au démarrage (le réglage s'applique au prochain lancement, comme tout le plan 82).
- Relief : tessellation Nanite par matériau, amplitude par classe de surface (paramètre de MID), bornée pour la piste ; la carte de hauteur vient du matériau scanné de la classe, même si le réglage des matériaux scannés est à 0.
- Bords de piste : dispersion à l'import en trois composants d'instances (paliers), le client en affiche 0 à 3 ; aucune collision.
- Feuilles et herbe : collection de paramètres `MPC_RgVegetation` (Unreal), uniformes de shader (Godot).
- Poly Haven : sélection déterministe par l'API (catégorie, tri par téléchargements), figée dans un manifeste versionné avec empreintes ; fichiers dans le magasin de ressources.

## Pré-mortem (étape E)

- Tessellation non scriptable ou indisponible en 5.8 → sonde S5 ; réglages de relief non déclarés si négative.
- Roues qui s'enfoncent → amplitudes piste ≤ 3 mm, vérifiées par l'import (rapport) ; hors piste ≤ 3 cm.
- API Poly Haven changée ou injoignable → sonde S6 ; manifeste figé : une fois téléchargé, l'import ne dépend plus du réseau.
- Textures scannées répétitives à grande échelle → variation macro conservée (`GROUND_TINT_HLSL`) et mélange à deux échelles (contrat).
- Conflit avec le plan 85 dans les `switch` → `case` d'une ligne, logique dans les fichiers propres.
