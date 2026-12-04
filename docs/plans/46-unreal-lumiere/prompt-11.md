# Prompt 11 — Post-traitement

Modèle : Haiku, thinking medium (valeurs d'un contrat à poser, calage par planches sur un critère chiffré).

Contrats à lire : [contrat-outils.md](contrat-outils.md), [contrat-post.md](contrat-post.md), [contrat-qualite.md](contrat-qualite.md).

- Objectif : section « Réglages fixes » du contrat de post-traitement, et les trois lignes de la table de qualité marquées « prompt 11 » (`MotionBlurAmount`, `VignetteIntensity`, `FilmGrainIntensity`).
- Fichiers de départ, dans `src/clients/RacingGame.Client.Unreal/Source/RacingGame/` :
  - `RacingEnvironment.cpp` : création de `Post` et, depuis le prompt 10, pose de la saturation à chaque image.
  - `RacingRenderQuality.cpp` : `ApplyQuality`.
  - Noms et types des propriétés : `Engine/Source/Runtime/Engine/Classes/Engine/Scene.h` du moteur (`FPostProcessSettings`). Une propriété du contrat absente de cet en-tête : la signaler dans le compte rendu et la laisser de côté, sans en inventer une autre.
- Calage de `AutoExposureBias` : suivre le critère du contrat, planche `-Tag p11-<n> -Stage imola_2024 -State sec -Quality Haut`.
- Planche finale : `-Tag p11 -Stage imola_2024 -State tous -Quality Haut`.
- Scénarios d'itération : aucun. `./tools/unreal/build.ps1`, `./tools/unreal/test.ps1`.
- Critère de sortie : planches valides (contrat-outils.md) ; luma de `depart` entre 0,36 et 0,50 et `brule` ≤ 0,02 sur toutes les vues en état `sec`.
- Critère hors d'atteinte après 4 planches : `Bloqué (échec : luma=<valeur>, brule=<valeur>)`.
- Acquis à proposer : `AutoExposureBias` retenu, lignes de `stats.txt` de `depart` et `ciel`, propriétés absentes.
