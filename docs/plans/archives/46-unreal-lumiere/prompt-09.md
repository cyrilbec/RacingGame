# Prompt 09 — Nuages : champ de couverture, composant et ombres

Modèle : Sonnet, thinking medium (portage d'un générateur de bruit, test de répartition, réglage sur planche).

Contrats à lire : [contrat-outils.md](contrat-outils.md), [contrat-environnement.md](contrat-environnement.md), [contrat-nuages.md](contrat-nuages.md), [contrat-qualite.md](contrat-qualite.md).

- Objectif : `FRacingCloudField`, le composant `Clouds` de `ARacingEnvironment`, les ombres des nuages sur le soleil et les deux lignes « Nuages » de la table de qualité.
- Ordre : écrire d'abord le test `RacingGame.Clouds.Coverage` (il échoue), puis `Generate`.
- Fichiers de départ :
  - `src/clients/RacingGame.Client.Godot/Gameplay/CloudField.cs` : génération (l.~83-115) et constantes en tête de classe. Lire ce fichier seulement côté Godot.
  - Dans `src/clients/RacingGame.Client.Unreal/Source/RacingGame/` : nouveaux `RacingCloudField.h` et `.cpp`, `Tests/CloudFieldTest.cpp` ; `RacingEnvironment.h` et `.cpp` ; `RacingRenderQuality.cpp`.
  - En-têtes du moteur : `Engine/Source/Runtime/Engine/Classes/Components/VolumetricCloudComponent.h`, `DirectionalLightComponent.h` (propriétés `CloudShadow…`).
- Couverture : avant le prompt 10, `Cover` = `cloud_cover01` brut, ou la valeur forcée par `SetOverrides` si elle n'est pas NaN ; sans hôte, 0,3.
- Réglage de `ExtinctionScale` : l'unité d'Unreal n'est pas celle de Godot. Partir de 0,04 et régler, par facteurs de 2, sur la vue `ciel` en état `couvert`, 4 planches au plus : nuages opaques au cœur, bords doux, pas de voile uniforme.
- Planches : `-Tag p09 -Stage imola_2024 -State sec`, puis `-State couvert`, en Haut.
- Scénarios d'itération : aucun. `./tools/unreal/build.ps1`, `./tools/unreal/test.ps1`.
- Critère de sortie :
  - test `RacingGame.Clouds.Coverage` réussi ;
  - planches valides (contrat-outils.md), sans ligne `RG_CLOUD materiau absent` ;
  - lignes `RG_CAPTURE` avec `couverture=0.900` en état `couvert` ;
  - contrôle à l'œil (ouvrir les PNG) : nuages présents sur `ciel` dans les deux états ; ombres de nuages visibles au sol sur `aerien` en `sec`.
- Acquis à proposer : `ExtinctionScale` retenu, `gpu_ms` de `ciel` et `aerien` avec et sans nuages (comparer à `p07-Haut`).
