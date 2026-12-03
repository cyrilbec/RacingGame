# Prompt 07 — Projet Unreal et import du contenu

Modèle : Sonnet, thinking medium

Contrats à lire : [contrat-unreal.md](contrat-unreal.md).

- Objectif : projet `src/RacingGame.Unreal/` qui se construit, avec les scripts `find-unreal.ps1`, `build.ps1`, `import-content.ps1` et `import_content.py`. Import d'Imola et de la Porsche 992 Cup, carte `/Game/Maps/Imola`, `nodes.json`. Pas encore de code de jeu : un module vide qui compile.
- **D'abord** `./tools/unreal/find-unreal.ps1` (à écrire en premier). Échec : écrire tout de même les fichiers texte du projet et les scripts, ne rien commiter et rendre `Bloqué (outillage : installer Unreal Engine 5.5 ou plus récent par l'Epic Games Launcher, ou définir RACINGGAME_UNREAL, puis relancer le prompt 07)`. L'utilisateur l'installe à ce moment-là.
- Fichiers de départ :
  - `src/RacingGame.Client/stages/imola_2024/stage.json` (champ `visual`) ;
  - `src/RacingGame.Client/vehicles/porsche_992_gt3_cup/vehicle.json` (`visual.scene` = `model.tscn`) et `model.tscn` (`ext_resource` du `.glb`) ;
  - `tools/native/find-msvc.ps1` (prompt 05) : Unreal exige aussi Visual Studio 2022 avec C++ (charge « Développement de jeux en C++ ») ; un manque se signale de la même façon.
- Le `.gitignore` racine ne doit pas masquer les fichiers texte du projet. Vérifier avec `git status --ignored src/RacingGame.Unreal`.
- Repère :
  - après l'import, relever trois points connus et les comparer à la formule du contrat : le premier sommet du premier maillage de la piste lu dans le GLB par `tools/glb_geometry.py`, et la position du nœud de chaque roue avant de la voiture ;
  - écart > 1 cm : corriger la transformation racine et l'écrire dans `import-report.json` ;
  - noter les trois écarts finals au compte rendu.
- Durée : l'import complet d'Imola peut prendre plusieurs minutes. Lancer les commandes Unreal avec un délai de 600 000 ms et filtrer le journal (`Select-String "Error|Warning: .*RacingGame|LogPython"`).
- Scénarios d'itération : aucun ; fin de prompt : headless complet (`AGENTS.md`), qui ne doit pas être touché.
- Critère de sortie :
  - `build.ps1` et `import-content.ps1` rendent 0 ;
  - la carte et `nodes.json` existent ;
  - `git status` ne montre que des fichiers texte ;
  - `src/RacingGame.Unreal/README.md` (20 lignes au plus) : prérequis, construction, import, lancement `-game`.
- Acquis à proposer : version d'Unreal ; transformations racines retenues ; nombre de nœuds de la voiture ; durée de l'import.
