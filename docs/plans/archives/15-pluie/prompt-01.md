# Prompt 01 — Météo : chronologie, intensité, préréglages

Modèle : Sonnet, thinking medium

Contrats à lire : [contrat-meteo.md](contrat-meteo.md).

**But.** Modèle météo pur et déterministe, sans encore aucun effet sur la piste ni le véhicule.

**Fichiers.** Nouveaux : `src/RacingGame.Physics/Weather/WeatherTimeline.cs`, `RainIntensity.cs`, `WeatherPresets.cs`, `src/RacingGame.Physics.Headless/WeatherScenarios.cs`. Modifié : `src/RacingGame.Physics.Headless/Program.cs` (enregistrement).

**Travail.**
1. Types du contrat. `Evaluate` sans allocation (recherche dichotomique de l'intervalle), smoothstep entre clés.
2. `WeatherPresets.Create` selon la table du contrat. `Random` : générateur xorshift32 interne, même graine → mêmes clés sur toute plateforme.
3. Validation des clés : intensité dans [0, 100], nuages dans [0, 1], temps croissants, `timeScale` > 0.

**Scénarios (`WeatherScenarios.cs`).**
- `RainIntensity` : 0 → 0 ; 1 → 0,2 à 1 % ; 50 → 20,15 ; 100 → 80 ; strictement croissante.
- Interpolation : milieu entre deux clés = moyenne ; constante hors bornes ; `TimeScale` 20 atteint la même valeur 20 fois plus tôt.
- `Random` : deux appels de même graine identiques ; graines différentes → chronologies différentes ; sur 100 graines, part de temps pluvieux entre 25 % et 55 %.
- `PassingShower` : pic à 60 entre 8 et 16 min, 0 après 20 min.
- 0 octet alloué par `Evaluate` (mesure comme `SolverFingerprintScenarios`).

**Sortie.** scénarios ciblés verts (`RG_ONLY`). Doc : nouvelle section « Météo » dans `src/RacingGame.Physics/README.md` (échelle d'intensité, préréglages) ; ligne dans `docs/PHYSICS.md` (« Sous-systèmes »).

**Hors périmètre.** Eau, menu, rejeu, rendu.
