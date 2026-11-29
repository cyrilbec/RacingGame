# Prompt 04 — Shader : glissement, traînées, balais

Modèle : Sonnet, thinking medium

Contrats à lire : [contrat-shader.md](contrat-shader.md), sections « Uniformes » et « Rendu » seulement.

- Objectif : faire le rendu décrit dans le contrat dans `WindscreenRain.gdshader` : gouttes qui défilent, traînées, cycle de vie lié aux impacts, bord net, bourrelet, dépôt en fin de course, traces, coupe des gouttes. Aucun fichier C# n'est modifié.
- Fichier de départ : `src/RacingGame.Client/Vehicle/WindscreenRain.gdshader` (≈ 100 lignes, à lire en entier). Les uniformes sont déjà déclarés (prompt 03).
- Contraintes :
  - une seule boucle sur les balais (dans `local_coverage`, qui rend en plus l'indice du balai, le secteur, `theta` et `r` par paramètres `out`) ;
  - deux lectures de `screen_tex` au plus, comme aujourd'hui ;
  - pas de `discard` supplémentaire ; le `discard` actuel tient compte du bourrelet et du dépôt (eau > 0,003).
- Contrôle : `./tools/verify-quick.ps1` complet (exception du plan : seul Godot compile le shader). `tools/verify_rain_render.gd` doit passer et ses captures sont dans `artifacts/pluie/` ; aucune erreur de shader dans la sortie.
- Critère de sortie : `verify-quick` complet vert. Le compte rendu liste les essais en jeu restants :
  - traînées à l'arrêt, à 80 et à 200 km/h ;
  - freinage, virage ;
  - bourrelet et bord net synchronisés avec la lame ;
  - lisibilité de la piste.
- Acquis à proposer : coût du shader (lectures de texture, boucles), et résultat de `verify_rain_render`.
