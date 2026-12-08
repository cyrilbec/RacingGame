# Prompt 06 — Unreal : cailloux et débris en bord de piste

Modèle : Sonnet, thinking medium

Contrats à lire : [contrat-polyhaven.md](contrat-polyhaven.md), [contrat-reglages.md](contrat-reglages.md).

- Objectif : `UnrealTracksideScatter` : dispersion déterministe, à l'import, des trois modèles `rocks` sur les abords, en trois paliers ; le client en affiche 0, 1, 2 ou 3 selon 0, 50, 100, 150 %.
- Règles de placement (`tools/unreal/rg_scatter_import.py`, nouveau, appelé par `import_content.py` `main()` après `grass.prepare`) :
  - surfaces : triangles de sol des classes gravier, terre, herbe (classification de `rg_ground_import.py`), normale |n.z| ≥ 0.7 ;
  - distance au bord de la route (triangles de la classe route, grille spatiale de 2 m) : gravier et terre 0.5 à 12 m, herbe 0.5 à 3 m ;
  - densité pour 100 % (deux paliers) : gravier 1.6 /m², terre 1.0 /m², herbe 0.2 /m² ; chaque palier = la moitié ;
  - taille uniforme 0.04 à 0.18 m (plus grande dimension), lacet aléatoire, inclinaison selon la normale ± 10°, enfoncement de 30 % de la hauteur ;
  - tirage : générateur pseudo-aléatoire initialisé par l'empreinte de l'identifiant du circuit ; même import = mêmes instances.
- Rendu : un `HierarchicalInstancedStaticMeshComponent` par palier et par modèle, Nanite, ombres portées, aucune collision ; rapport `stageRender.scatter` : instances par palier.
- Client : nouveau `RacingTracksideScatter.h`/`.cpp` (`ApplyScatter(int32 Setting, int32 Value, UWorld*)` : visibilité des composants par palier, retrouvés par étiquette de composant `RgScatterTier<N>`) ; `RacingRenderSettings.cpp` (`case` d'une ligne) ; `Tests/RenderScatterTest.cpp` (`RacingGame.Render.Scatter` : paliers visibles pour chaque choix, sur des composants de test étiquetés).
- Scénarios d'itération : `RG_ONLY=rendu :|frontière : client Unreal` ; `import-content.ps1 -Stage imola_2024 -Vehicle porsche_992_gt3_cup` (deux imports successifs : mêmes comptes) ; `build.ps1`, `test.ps1`.
- Critère de sortie : contrôles verts ; instances > 0 à chaque palier ; aucune instance sur la classe route ; réglage absent des manques du garde-fou.
