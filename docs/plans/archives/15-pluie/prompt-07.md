# Prompt 07 — Rendu de la piste mouillée et du ciel

Modèle : Sonnet, thinking medium

Contrats à lire : [contrat-eau.md](contrat-eau.md), [contrat-meteo.md](contrat-meteo.md).

**But.** Voir l'eau : chaussée sombre et brillante, flaques réfléchissantes, trajectoire qui sèche, ciel et lumière qui suivent la météo.

**Fichiers.** `src/RacingGame.Client/Track/RubberOverlay.cs` et son shader (plan 02, ajout d'une texture d'eau), `AcMultilayer.gdshader`, `TerrainSurface.gdshader`, environnement de la scène (grep `WorldEnvironment`), `RacingGameRoot.cs`. Nouveau : `tools/verify_wet_track.gd`, inscrit dans `tools/verify.ps1`.

**Travail.**
1. Texture R8 de l'eau mise à jour quand `WaterSnapshot.Version` change (même repliage que la gomme au-delà de 16 384 stations). Le shader décode `h = 5 mm · (v/255)²`, calcule `w` comme le contrat.
2. Surcouche : albédo × `(1 − 0,35 · w)`, rugosité → 0,05 avec `w` ; au-delà de 1 mm, eau stagnante : rugosité 0,02, normale d'ondulations animées dont la densité suit l'intensité (SSR déjà actif). Gomme plus brillante avec `w` (uniforme du plan 02).
3. Hors bande (herbe, terrain, `AcMultilayer`) : uniforme global d'humidité depuis `OffRoadDepthMeters` (assombrissement, brillance).
4. Ciel et lumière : énergie du soleil × `(1 − 0,8 · nuages)`, ciel gris, lumière ambiante plus froide, brouillard dont la visibilité passe de 2 km (sec) à 300 m (I 100). Transitions lissées sur 2 s.
5. Carrosserie : uniforme d'humidité sur les matériaux de peinture du véhicule si un paramètre de vernis existe, sinon rien (le signaler).

**Vérification.** `verify_wet_track.gd` : Imola avec trois états imposés (sec, I 30 à l'équilibre, I 100 avec cuvettes pleines), aucune erreur, captures (virage, ligne droite, flaque la plus profonde de la carte) dans `artifacts/pluie/`. Contrôler visuellement le scintillement et l'alignement des flaques sur les creux de la route.

**Sortie.** Script Godot ciblé, scénarios ciblés verts (`RG_ONLY`). Doc : README client du dossier `Track` (« Piste mouillée »), `docs/ARCHITECTURE.md` (chemin de présentation de l'eau).

**Hors périmètre.** Gouttes, pare-brise (prompt 09).
