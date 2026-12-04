# Prompt 10 — Météo : couverture, pluie et brouillard

Modèle : Sonnet, thinking low (formules d'un contrat à poser dans un acteur existant, test de calcul).

Contrats à lire : [contrat-outils.md](contrat-outils.md), [contrat-environnement.md](contrat-environnement.md).

- Objectif : sections « Météo » et « Forçages » du contrat d'environnement : `Cover` lissé, `Excess`, densité du brouillard, saturation, `Heat`, et `Describe` avec les valeurs réelles. `Heat` est calculé et publié ; le mirage qui le lit est le prompt 12.
- Résultat attendu : le ciel se couvre et se dégage en 10 s environ quand la météo de l'hôte change ; sous la pluie, la visibilité tombe vers 300 m.
- Fichiers de départ, dans `src/clients/RacingGame.Client.Unreal/Source/RacingGame/` : `RacingEnvironment.h` et `.cpp` (`Tick`, `SetOverrides`, `Describe`) ; `rg_weather_view` dans `src/RacingGame.Host.Native/include/rg_frame_view.h` (l.~201-230).
- Les calculs vont dans une structure pure, testable sans rendu :

  ```cpp
  struct FRacingWeatherState { float Cover = 0.3f; float Excess = 0; float FogDensity = 0.0053f; float Saturation = 1.04f; float Heat = 0; bool bInitialized = false; };
  namespace RacingWeather { void Step(FRacingWeatherState& State, const rg_weather_view& Weather, float CloudOverride, float RainOverride, float HeatOverride, float Dt); }
  ```

- Test à écrire d'abord : `RacingGame.Environment.Weather` (`Tests/EnvironmentTest.cpp`), cas de référence :
  - première image, `cloud_cover01` 0,6 : `Cover` = 0,6, `Excess` = 0,5 ;
  - `Cover` 0, cible 1, `Dt` 10 s : `Cover` = 0,632 à 0,001 près ;
  - `look.fog_density` 0 : densité 0,0053 ; 0,00353 : densité 0,0353 ; pluie forcée 1 : densité 0,0353 à 0,0005 près ;
  - `air_temperature_c` 35, tout le reste à 0 : `Heat` = 1 ; avec `Cover` 1 : `Heat` = 0,2 ; forçage 0,7 : `Heat` = 0,7.
- Planches : `-Tag p10 -Stage imola_2024 -State tous -Quality Haut`.
- Scénarios d'itération : aucun. `./tools/unreal/build.ps1`, `./tools/unreal/test.ps1`.
- Critère de sortie : test réussi ; planches valides ; dans les lignes `RG_CAPTURE` : `pluie=0.600` et `brouillard` entre 0,010 et 0,012 en état `pluie`, `chaleur=1.000` en état `sec`.
- Acquis à proposer : lignes `RG_CAPTURE` de `ligne` pour les trois états.
