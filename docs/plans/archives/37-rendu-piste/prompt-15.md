# Prompt 15 — Billes et débris instanciés

Modèle : Sonnet, thinking medium

Contrats à lire : [contrat-qualite.md](contrat-qualite.md).

- Objectif : `Track/RoadScatter.cs`, qui pose de vrais grains là où la simulation publie des billes (canal G de la gomme) et des débris (canal B), autour de la caméra. Ligne « 15 » de la table (rayon par préréglage).
- Fichiers de départ, dans `src/RacingGame.Client/Track/` :
  - `GrassBlades.cs` en entier : pavés recyclés, `MultiMeshInstance3D`, calque exclu des rétroviseurs ;
  - `RoadStateTextures.cs` (prompt 06) : copie CPU des octets de gomme, révision ;
  - `SoilPalette.cs` : teinte des débris.
  - Positions : `StageInfo.OverlayMesh` (positions moteur, UV = station et décalage).
- Algorithme :
  - Index CPU des triangles de `OverlayMesh` dans l'espace (station, décalage), en cases de 2 m × 1 m, construit une fois en tâche de fond. Position d'un point (s, o) : barycentre dans le triangle qui le contient, relevé de 3 mm le long de la normale.
  - Cellules de gomme de 0,5 m × 0,125 m dans le rayon. Nombre de grains = `floor(G/255 × 5 + h)` pour les billes et `floor(B/255 × 4 + h')` pour les débris, avec `h` et `h'` des hachages de la cellule dans [0, 1) ; positions dans la cellule par hachage.
  - Billes : ellipsoïde de 12 à 24 mm (lisibles en gros plan), albedo 0,05, rugosité 0,75.
  - Débris : galet de 4 à 10 mm, teinte `SoilPalette` (gravier ou sable, la plus proche du hachage), rugosité 0,9.
  - Pavés de 8 m le long de la route. Reconstruction quand la révision de gomme change ou quand la caméra a bougé de plus de 2 m. Au plus 0,3 ms de CPU par reconstruction ; aucune allocation par image (tampons préalloués).
- Scénarios d'itération : aucun. Fin de prompt : validation de `AGENTS.md`.
- Planche (`capture`) : `-Tag 15-billes -Compare 14-mirage`, puis `-Tag 15-billes-ultra -Quality Ultra -Compare 14-mirage-ultra`. Vues `rasant` et `vibreur` : grains hors trajectoire, aucun en suspension ni enfoncé.
- Critère de sortie : `gpu_ms` en Haut ≤ 7,0 ; durée de reconstruction mesurée (journal) ≤ 0,3 ms.
- Acquis à proposer : nombre d'instances en Haut sur Imola ; durées mesurées.
