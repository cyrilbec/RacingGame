# Chantier « rendu-contenu » — index

Orchestrateur : Haiku, thinking low

Objectif : circuits plus crédibles sous Unreal (matériaux scannés Poly Haven, relief Nanite borné, cailloux en bord de piste, feuilles translucides) et herbe variée dans les deux moteurs, chaque effet réglable dans la page « Graphismes » (plan 82).

## Prompt de lancement (à coller dans une nouvelle session)

> /launch-plan 86-rendu-contenu

## Règles communes

- Démarre après l'intégration du plan 82 à `main` (vérifié au prompt 01). Parallèle au plan 85 (`rendu-image`) : rangs `F` à `F+11` de `HostRenderSetting` à lui ; ce plan n'utilise que `F+12` à `F+17`.
- Ne modifier ni `content/` ni la physique : tout passe par `tools/unreal/`, le client Unreal et le shader d'herbe Godot. Relief de la piste ≤ 3 mm (le contact des roues reste celui de l'hôte).
- Chaque réglage : logique dans le fichier propre au prompt, un `case` d'une ligne dans les `switch` du plan 82. Garde-fou « deux clients » rouge du prompt 02 à la synchro (09) pour ces seuls réglages ; ne jamais le modifier.
- Unreal absent : validation Unreal partielle signalée (`AVERT`) ; aucun essai en jeu par les agents.
- Validation : règle de `AGENTS.md` ; contrôles ciblés par prompt ; suite complète et `verify-quick -Client all` au prompt 11.

## Contrats figés

- [contrat-sondes.md](contrat-sondes.md) : sondes tessellation Nanite et API Poly Haven, remplies au prompt 01.
- [contrat-reglages.md](contrat-reglages.md) : rangs, noms, choix et préréglages des 6 réglages.
- [contrat-polyhaven.md](contrat-polyhaven.md) : manifeste, rôles, sélection, magasin, import.
- [contrat-sol.md](contrat-sol.md) : classes de surface, jumeaux scannés, anti-répétition, relief borné.

## Acquis

- Prompt 01 : S6 positive, API Poly Haven utilisable sans identifiant (cartes et résolutions dans `contrat-sondes.md`) ; S5 négative : noms `r.Nanite.Tessellation`, `r.Nanite.DicingRate`, `Material.displacement_scaling`, mais aucun déplacement visible en capture (cause non établie, à rejouer au prompt 05).
- Prompt 02 : F=24 ; réglages 36 UnrealScannedSurfaces, 39 UnrealTracksideScatter, 40 UnrealLeafTransmission, 41 GrassVariation déclarés ; 37 et 38 réservés (S5 négative) ; rangs 24 à 35 non contigus, `RenderSettingTable` passé en dictionnaire ; Unreal itère 0..PARTICLE_SOFT_FADE et ne voit pas les nouveaux rangs (à traiter dans les prompts Unreal) ; `RG_API_VERSION` inchangé.
- Prompt 03 : Poly Haven, 8 ressources (5 textures, 3 modèles) téléchargées par `fetch-polyhaven.ps1` (`-Select`, `-Check`) ; manifeste `polyhaven.json` et crédits versionnés ; import UE par `rg_polyhaven_import.py` appelé depuis `import_content.py`, enchaîné par `prepare.ps1`. Import headless : un échec transitoire sur fichier temporaire verrouillé au 1er essai, réussi au 2e (`RG_IMPORT polyhaven ressources=8 … erreurs=aucune`) ; cause non diagnostiquée.
- Prompt 04 : `UnrealScannedSurfaces` appliqué (`RacingGroundLook`, `ChooseGroundMaterial` dans `BindGround`) ; jumeaux `<MI>_Scan` créés à l'import par `rg_ground_scan.py` (Imola : 17, rapport dans `stageRender.scan`) ; `M_RgGroundSimple` porte `ScanBlend`/`ScanTile`/`ScanKeepColor`/`ScanColorRatio`/`ScanMeanLuma` ; rangs 36/39/40/41 désormais lus par `RacingHostSubsystem` ; écart : jumeaux route/vibreur en `M_RgGroundSimple`, terre absente sur Imola.
- Prompt 05 : S5 négative, relief non déclaré (`UnrealNaniteDisplacement` et `UnrealDisplacementDetail` réservés dans `HostRenderData.cs`) ; aucun fichier modifié. Cause non établie (déplacement non appliqué via Material Attributes, ou capture sans tessellation) : à rejouer avec un matériau Substrate natif si le relief est voulu plus tard.
- Prompt 06 : `UnrealTracksideScatter`, `rg_scatter_import.py` (grille route 0,5 m / 2 m, tirage seedé par crc32 de l'identifiant du circuit), acteur `ARacingTracksideScatter` (9 HISM, étiquettes `RgScatterTier1..3`, `ApplyScatter`, Auto = qualité 0..3) ; `stageRender.scatter` : Imola 26819/26711/26737 instances par palier.
- Prompt 09 : case Unreal `UnrealLeafTransmission` ajouté (`ApplyVegetationLook` appelé après la boucle) ; garde-fou « rendu : réglages traités par les deux clients » vert. Builds Unreal et Godot, import d'Imola et `verify_render_look.gd` non relancés (dérogation de l'utilisateur).
- Prompt 07 : `UnrealLeafTransmission` appliqué (`ApplyVegetationLook`) ; collection `MPC_RgVegetation` créée avec `LeafTransmission` et `GrassVariation` (le prompt 08 la réutilise) ; transmission portée par la sous-surface de `M_RgFoliage` (matériau reste `MSM_TWO_SIDED_FOLIAGE`, pas un slab Substrate ; épaisseur 0,5 mm non posée — écart au contrat).
- Prompt 08 : `GrassVariation` Godot (uniforme `grass_varied`, `Look/GrassVariation.cs`, bruit `gv_noise`) et Unreal (`M_RgGrassBlade`, scalaire dans `MPC_RgWind`, `RacingRender::ApplyGrassVariation`, test `RacingGame.Render.Grass`) ; `verify_render_look.gd` branché dans `tools/verify.ps1`. Écart : `ApplyVegetationLook` (prompt 07) sans `case` dans `RacingRenderSettings.cpp` pour `LeafTransmission`.

## Prompts

- [Prompt 01 — Sondes : tessellation et Poly Haven](prompt-01.md) — Fait — exclusif fenêtre
- [Prompt 02 — Socle : déclaration des réglages](prompt-02.md) — Fait — dépend de 01
- [Prompt 03 — Ressources Poly Haven](prompt-03.md) — Fait — dépend de 01 — parallélisable
- [Prompt 04 — Unreal : matériaux scannés du sol](prompt-04.md) — Fait — dépend de 02, 03 — essai en jeu
- [Prompt 05 — Unreal : relief Nanite](prompt-05.md) — Fait — dépend de 04 — essai en jeu
- [Prompt 06 — Unreal : cailloux et débris en bord de piste](prompt-06.md) — Fait — dépend de 02, 03 — parallélisable — essai en jeu
- [Prompt 07 — Unreal : lumière à travers les feuilles](prompt-07.md) — Fait — dépend de 02 — parallélisable — essai en jeu
- [Prompt 08 — Herbe variée (Godot et Unreal)](prompt-08.md) — Fait — dépend de 02 — parallélisable — essai en jeu
- [Prompt 09 — Synchro](prompt-09.md) — Fait — dépend de 05, 06, 07, 08 — synchro
- [Prompt 10 — Mesure des coûts](prompt-10.md) — À faire — dépend de 09 — exclusif machine
- [Prompt 11 — Finalisation](prompt-11.md) — À faire — dépend de 10
