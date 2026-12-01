# Mesures finales et décision sur le modèle d'eau (prompt 09)

Commande : `dotnet run --project src/RacingGame.Physics.Headless -c Release -- --calibrate-real <véhicule>` (lignes `REF`, filtrées). Départ : `mesures-depart.md`. Aucune modification de `src/` dans ce prompt.

## Porsche 992 GT3 R (`2024_porsche_992_gt3_r`)

| Id | Départ | Final | Bande | État |
|---|---|---|---|---|
| D1 | 1.72 g | 1.68 g | [1.45 ; 1.75] | OK |
| D2 | 1.79 g | 1.79 g | [1.65 ; 2.05] | OK |
| D3 | 1.95 g | 1.95 g | [1.7 ; 2.1] | OK |
| D4 | 1.68 g | 1.68 g | [1.35 ; 1.7] | OK |
| D5 | 89.4 m | 89.1 m | [82 ; 95] | OK |
| D6 | 0.194 °/g | 0.219 °/g | [0.3 ; 1.5] | HORS |
| D7 | 0.283 °/g | 0.332 °/g | [0.2 ; 1.5] | OK |
| D8 | 0.097 s | 0.106 s | [0.1 ; 0.25] | OK |
| D9 | 1.41 % | 1.32 % | [0 ; 20] | OK |
| D10 | 0.074 s | 0.072 s | [0 ; 0.15] | OK |
| P1 | 101 s | 101 s | [99 ; 103] | OK |
| P2 | 269 km/h | 269 km/h | [260 ; 275] | OK |
| W1 lat | 0.78 | 0.872 | [0.7 ; 0.88] | OK |
| W1 frein | 0.728 | 0.80 | [0.7 ; 0.88] | OK |
| W2 lat | 0.729 | 0.782 | [0.65 ; 0.82] | OK |
| W2 frein | 0.713 | 0.756 | [0.65 ; 0.82] | OK |
| W3 lat | 0.416 | 0.54 | [0.4 ; 0.6] | OK |
| W3 frein | 0.428 | 0.443 | [0.4 ; 0.6] | OK |
| W4 lat | 0.549 | 0.607 | [0.6 ; 0.78] | OK |
| W4 frein | 0.57 | 0.628 | [0.6 ; 0.78] | OK |
| W5 lat | 0.382 | 0.414 | [0.3 ; 0.5] | OK |
| W5 frein | 0.401 | 0.333 | [0.3 ; 0.5] | OK |
| W6 lat | 0.536 | 0.561 | [0.55 ; 0.72] | OK |
| W6 frein | 0.559 | 0.568 | [0.55 ; 0.72] | OK |
| W7 lat | 0.535 | 0.553 | [0.45 ; 0.65] | OK |
| W7 frein | 0.555 | 0.486 | [0.45 ; 0.65] | OK |
| W8 | 1.15 | 0.913 | [0.8 ; 0.95] | OK |
| W9 | 1.16 | 0.326 | [0.7 ; 0.9] | HORS |
| W10 | 0.331 | 0.378 | [0.4 ; 0.75] | HORS |
| W11 | 0.269 | 0.296 | [0 ; 0.7] | OK |
| W12 | 0.252 | 0.376 | [0.08 ; 0.18] | HORS(est) |
| W13 | 0.502 | 0.732 | [0.15 ; 0.3] | HORS(est) |
| W14 | 0.462 °/g | 0.426 °/g | [0 ; 2.5] | OK |
| W15 | 0.865 | 0.853 | [0.75 ; 0.9] | OK |
| W16 | 0.975 | 0.911 | [0.7 ; 0.92] | OK |

## Mercedes-AMG GT3 (`mercedes_amg_gt3`)

| Id | Départ | Final | Bande | État |
|---|---|---|---|---|
| D1 | 1.85 g | 1.68 g | [1.45 ; 1.75] | OK |
| D2 | 1.92 g | 1.75 g | [1.65 ; 2.05] | OK |
| D3 | 1.93 g | 1.94 g | [1.7 ; 2.1] | OK |
| D4 | 1.69 g | 1.7 g | [1.35 ; 1.7] | OK |
| D5 | 88.8 m | 88.4 m | [82 ; 95] | OK |
| D6 | 0.254 °/g | 0.318 °/g | [0.3 ; 1.5] | OK |
| D7 | 0.319 °/g | 0.385 °/g | [0.2 ; 1.5] | OK |
| D8 | 0.093 s | 0.109 s | [0.1 ; 0.25] | OK |
| D9 | 1.27 % | 1.23 % | [0 ; 20] | OK |
| D10 | 0.062 s | 0.075 s | [0 ; 0.15] | OK |
| M1 | 97.3 s | 99.3 s | [99 ; 103.5] | OK |
| W1 lat | 0.769 | 0.869 | [0.7 ; 0.88] | OK |
| W1 frein | 0.728 | 0.805 | [0.7 ; 0.88] | OK |
| W2 lat | 0.705 | 0.762 | [0.65 ; 0.82] | OK |
| W2 frein | 0.711 | 0.749 | [0.65 ; 0.82] | OK |
| W3 lat | 0.377 | 0.476 | [0.4 ; 0.6] | OK |
| W3 frein | 0.404 | 0.418 | [0.4 ; 0.6] | OK |
| W4 lat | 0.502 | 0.559 | [0.6 ; 0.78] | HORS(est) |
| W4 frein | 0.575 | 0.621 | [0.6 ; 0.78] | OK |
| W5 lat | 0.349 | 0.373 | [0.3 ; 0.5] | OK |
| W5 frein | 0.385 | 0.335 | [0.3 ; 0.5] | OK |
| W6 lat | 0.488 | 0.508 | [0.55 ; 0.72] | HORS(est) |
| W6 frein | 0.56 | 0.565 | [0.55 ; 0.72] | OK |
| W7 lat | 0.487 | 0.498 | [0.45 ; 0.65] | OK |
| W7 frein | 0.554 | 0.47 | [0.45 ; 0.65] | OK |
| W8 | 1.13 | 0.873 | [0.8 ; 0.95] | OK |
| W9 | 1.13 | 0.325 | [0.7 ; 0.9] | HORS |
| W10 | 0.33 | 0.388 | [0.4 ; 0.75] | HORS |
| W11 | 0.275 | 0.29 | [0 ; 0.7] | OK |
| W12 | 0.295 | 0.431 | [0.08 ; 0.18] | HORS(est) |
| W13 | 0.568 | 0.797 | [0.15 ; 0.3] | HORS(est) |
| W14 | 0.475 °/g | 0.518 °/g | [0 ; 2.5] | OK |
| W15 | 0.839 | 0.84 | [0.75 ; 0.9] | OK |
| W16 | 0.971 | 0.891 | [0.7 ; 0.92] | OK |

## Porsche 992 GT3 Cup (`porsche_992_gt3_cup`)

| Id | Départ | Final | Bande | État |
|---|---|---|---|---|
| D1 | 1.58 g | 1.55 g | [1.25 ; 1.55] | OK |
| D2 | 1.61 g | 1.57 g | [1.4 ; 1.8] | OK |
| D3 | 1.53 g | 1.56 g | [1.4 ; 1.85] | OK |
| D4 | 1.31 g | 1.35 g | [1.15 ; 1.5] | OK |
| D5 | 113 m | 110 m | [95 ; 115] | OK |
| D6 | 0.217 °/g | 0.353 °/g | [0.3 ; 1.5] | OK |
| D7 | 0.554 °/g | 0.689 °/g | [0.2 ; 1.5] | OK |
| D8 | 0.136 s | 0.131 s | [0.1 ; 0.25] | OK |
| D9 | 1.37 % | 1.33 % | [0 ; 20] | OK |
| D10 | 0.096 s | 0.091 s | [0 ; 0.15] | OK |
| C1 | 1.03 | 1.04 | [1.02 ; 1.05] | OK |
| C2 | 268 km/h | 268 km/h | [270 ; 295] | HORS(est) |
| W1 lat | 0.941 | 0.942 | [0.7 ; 0.88] | HORS(est) |
| W1 frein | 0.656 | 0.807 | [0.7 ; 0.88] | OK |
| W2 lat | 0.747 | 0.773 | [0.65 ; 0.82] | OK |
| W2 frein | 0.624 | 0.713 | [0.65 ; 0.82] | OK |
| W3 lat | 0.359 | 0.447 | [0.4 ; 0.6] | OK |
| W3 frein | 0.35 | 0.479 | [0.4 ; 0.6] | OK |
| W4 lat | 0.48 | 0.605 | [0.6 ; 0.78] | OK |
| W4 frein | 0.49 | 0.619 | [0.6 ; 0.78] | OK |
| W5 lat | 0.33 | 0.326 | [0.3 ; 0.5] | OK |
| W5 frein | 0.302 | 0.355 | [0.3 ; 0.5] | OK |
| W6 lat | 0.465 | 0.562 | [0.55 ; 0.72] | OK |
| W6 frein | 0.479 | 0.604 | [0.55 ; 0.72] | OK |
| W7 lat | 0.465 | 0.553 | [0.45 ; 0.65] | OK |
| W7 frein | 0.431 | NaN | [0.45 ; 0.65] | HORS(est) |
| W8 | 1.15 | 0.838 | [0.8 ; 0.95] | OK |
| W9 | 1.12 | NaN | [0.7 ; 0.9] | HORS (non calculable) |
| W10 | NaN | NaN | [0.4 ; 0.75] | HORS (non calculable) |
| W11 | NaN | NaN | [0 ; 0.7] | HORS (non calculable) |
| W12 | 1.21 | 0.358 | [0.08 ; 0.18] | HORS(est) |
| W13 | 1.21 | 0.717 | [0.15 ; 0.3] | HORS(est) |
| W14 | 0.97 °/g | 0.756 °/g | [0 ; 2.5] | OK |
| W15 | 0.834 | 0.832 | [0.75 ; 0.9] | OK |
| W16 | 0.967 | 0.915 | [0.7 ; 0.92] | OK |

## Bandes encore hors

Bandes `Blocking` hors (bloquantes) :

| Véhicule | Id | Valeur finale | Bande | Levier prévu (contrat-calage) | Levier essayé |
|---|---|---|---|---|---|
| GT3 R | D6 | 0.219 °/g | [0.3 ; 1.5] | répartition de raideur anti-roulis, `nominalLoadNewtons`, `peakSlipAngleDegrees` | non consigné dans les Acquis (prompt 06 : « D6 0,219 hors ») |
| GT3 R | W9 | 0.326 | [0.7 ; 0.9] | `slidingVelocityScaleMps`, `evacuationMm` du pneu pluie | non consigné dans les Acquis |
| GT3 R | W10 | 0.378 | [0.4 ; 0.75] | idem | non consigné dans les Acquis |
| Mercedes | W9 | 0.325 | [0.7 ; 0.9] | idem | non consigné dans les Acquis |
| Mercedes | W10 | 0.388 | [0.4 ; 0.75] | idem | non consigné dans les Acquis |
| Cup | W9 | NaN (non calculable) | [0.7 ; 0.9] | idem | non consigné dans les Acquis |
| Cup | W10 | NaN (non calculable) | [0.4 ; 0.75] | idem | non consigné dans les Acquis |
| Cup | W11 | NaN (non calculable) | [0 ; 0.7] | idem | non consigné dans les Acquis |

Bandes `HORS(est)` (informatives, non bloquantes) : GT3 R W12, W13, W4 et W6 lat ; Mercedes W4 lat, W6 lat, W12, W13 ; Cup C2, W1 lat, W7 frein, W12, W13. Acceptées par décision utilisateur : Mercedes W4/W6, Cup W1/W7.

Acquis cités : prompt 06 (GT3 R, D6 hors), prompt 07 (Mercedes sèche OK), prompt 13 (Cup sèche OK, C2 hors est.), prompt 08 (W4/W6 Mercedes, W1/W7 Cup acceptés ; W9/W10 et aquaplanage 1,5 mm renvoyés au prompt 09). Les leviers effectivement essayés par ces prompts ne figurent pas dans les Acquis de l'index.

## Décision

Règle du prompt 09, étape 1 : une bande `Blocking` W est hors (GT3 R W9, W10 ; Mercedes W9, W10 ; Cup W9, W10, W11 non calculables). Option C (`contexte.md`) : arrêt du plan, sans autre action.

Statut : `Bloqué (décision : option C)`.

Reprendre `/write-plan` en mise à jour du plan 20 avec `mesures-finales.md`. Ne pas relancer le prompt 09 avec un modèle supérieur : la mesure ne changera pas.
