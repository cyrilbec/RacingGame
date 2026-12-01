# Contrat — loi d'aquaplanage

Lu par les prompts 01 à 04. Signature figée : `Aquaplaning.Lift(float depthMeters, float pressureKilopascals, float speedMps, float evacuationMeters, float treadLeft01)` (inchangée).

## Loi

- `effective = max(0, depth − evacuation × treadLeft01)` (inchangé).
- `onset(effective, p) = HorneCoefficient × √p × clamp((ReferenceDepthMeters / effective)^ThinFilmExponent, 1, MaxThinFilmFactor)` (inchangé).
- Nouveau : la saturation `clamp(effective / FullLiftDepthMeters, 0, 1)` est remplacée par une fonction continue de l'épaisseur, strictement croissante sur [0,1 mm ; 2,5 mm] : `f(h) = 1 − exp(−h / FullLiftDepthMeters)` avec `FullLiftDepthMeters` calé (valeur initiale 1,0 mm), ou une forme équivalente documentée.
- `λ = t² (3 − 2t) × f(effective)`, `t = clamp((v − OnsetLow × onset) / ((OnsetHigh − OnsetLow) × onset), 0, 1)` (inchangé).

## Invariants

- Hauteur nulle : λ = 0 (sec bit à bit).
- À vitesse fixe, λ croît avec la hauteur effective jusqu'à 2,5 mm (sauf plafond `MaxThinFilmFactor` atteint).
- À hauteur fixe, λ croît avec la vitesse au-delà de `OnsetLow × onset`.

## Cas de référence (scénario à écrire au prompt 01)

- Pneu neuf (`treadLeft01 = 1`), p = 200 kPa, v = 150 km/h, `evacuation = 0,4 mm` : λ(0,5 mm) < λ(1,0 mm) < λ(2,5 mm), chacun strictement inférieur à 1.
- Les trois valeurs sont distinctes d'au moins 0,03 pour W8, W9, W10 : l'écart est mesuré, pas imposé.

## Interdits

- Pas de seuil de scénario modifié sans commit séparé citant la bande (règle de `contrat-calage.md`).
- Pas de nouvelle constante hors `Aquaplaning.cs` et `TrackWaterSettings` ; `CalibrationScenarios.cs` ne grossit pas.
