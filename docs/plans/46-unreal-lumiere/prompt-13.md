# Prompt 13 — Substrate

Modèle : Haiku, thinking medium (une ligne de configuration, deux planches à comparer sur des critères chiffrés).

Contrats à lire : [contrat-outils.md](contrat-outils.md), [contrat-projet.md](contrat-projet.md).

- Objectif : activer Substrate dans le projet, socle des matériaux des plans suivants (peinture, route mouillée, verre), et mesurer ce que cela coûte. Aucun matériau Substrate n'est écrit ici.
- Comportement existant touché : tous les shaders sont recompilés au lancement suivant (jusqu'à 30 min) ; les matériaux importés sont convertis par le moteur.
- Fichier de départ : `src/clients/RacingGame.Client.Unreal/Config/DefaultEngine.ini`, section `[/Script/Engine.RendererSettings]` (ligne du contrat).
- Étapes :
  1. Planche de référence avant le changement : `-Tag p13-avant -Stage imola_2024 -State sec -Quality Haut`.
  2. Ajouter la ligne, relancer `./tools/unreal/build-materials.ps1`.
  3. Planche après : `-Tag p13 -Stage imola_2024 -State tous -Quality Haut`.
- Scénarios d'itération : aucun. `./tools/unreal/test.ps1`.
- Critère de sortie :
  - ligne `RG_RENDER etat` avec `substrate=1` ;
  - planches valides (contrat-outils.md) ;
  - pour chaque vue en état `sec` : écart de `luma` entre `p13` et `p13-avant` ≤ 0,03 ;
  - `gpu_ms` de `depart`, `aerien` et `ligne` : hausse ≤ 10 % par rapport à `p13-avant`.
- Un critère manqué : retirer la ligne, vérifier que `p13-avant` se reproduit, et rendre `Bloqué (échec : <vue>, <mesure>)`. Ne pas élargir les seuils.
- Acquis à proposer : `gpu_ms` avant et après sur les trois vues, écart de luma maximal, durée de la recompilation.
