# Mesures de départ et faisabilité mouillée (prompt 04)

Commande de départ : `dotnet run --project src/RacingGame.Physics.Headless -c Release -- --calibrate-real <véhicule>` (lignes `REF`, `DUREE`).
Balayage : même commande avec `--group wet --wetness-ref-mm <x>` (GT3 R seulement). Rien modifié dans `src/`.

## Porsche 992 GT3 R (`2024_porsche_992_gt3_r`)

| Id | Valeur | Bande | État |
|---|---|---|---|
| D1 | 1.72 g | [1.45 ; 1.75] | OK |
| D2 | 1.79 g | [1.65 ; 2.05] | OK |
| D6 | 0.194 °/g | [0.3 ; 1.5] | HORS |
| D7 | 0.283 °/g | [0.2 ; 1.5] | OK |
| D8 | 0.097 s | [0.1 ; 0.25] | HORS |
| D9 | 1.41 % | [0 ; 20] | OK |
| D10 | 0.074 s | [0 ; 0.15] | OK |
| D3 | 1.95 g | [1.7 ; 2.1] | OK |
| D4 | 1.68 g | [1.35 ; 1.7] | OK |
| D5 | 89.4 m | [82 ; 95] | OK |
| P2 | 269 km/h | [260 ; 275] | OK |
| W1 lat | 0.78 | [0.7 ; 0.88] | OK |
| W1 frein | 0.728 | [0.7 ; 0.88] | OK |
| W2 lat | 0.729 | [0.65 ; 0.82] | OK |
| W2 frein | 0.713 | [0.65 ; 0.82] | OK |
| W3 lat | 0.416 | [0.4 ; 0.6] | OK |
| W3 frein | 0.428 | [0.4 ; 0.6] | OK |
| W4 lat | 0.549 | [0.6 ; 0.78] | HORS(est) |
| W4 frein | 0.57 | [0.6 ; 0.78] | HORS(est) |
| W5 lat | 0.382 | [0.3 ; 0.5] | OK |
| W5 frein | 0.401 | [0.3 ; 0.5] | OK |
| W6 lat | 0.536 | [0.55 ; 0.72] | HORS(est) |
| W6 frein | 0.559 | [0.55 ; 0.72] | OK |
| W7 lat | 0.535 | [0.45 ; 0.65] | OK |
| W7 frein | 0.555 | [0.45 ; 0.65] | OK |
| W8 | 1.15 | [0.8 ; 0.95] | HORS |
| W9 | 1.16 | [0.7 ; 0.9] | HORS |
| W10 | 0.331 | [0.4 ; 0.75] | HORS |
| W11 | 0.269 | [0 ; 0.7] | OK |
| W14 | 0.462 °/g | [0 ; 2.5] | OK |
| W15 | 0.865 | [0.75 ; 0.9] | OK |
| W16 | 0.975 | [0.7 ; 0.92] | HORS |
| P1 | 101 s | [99 ; 103] | OK |
| W12 | 0.252 | [0.08 ; 0.18] | HORS(est) |
| W13 | 0.502 | [0.15 ; 0.3] | HORS(est) |

Id HORS (bloquants) : D6 (−35.3 %), D8 (−3.0 %), W8 (+21.1 %), W9 (+28.9 %), W10 (−17.3 %), W16 (+6.0 %).
Id HORS(est) : W4 lat (−8.5 %), W4 frein (−5.0 %), W6 lat (−2.5 %), W12 (+40.0 %), W13 (+67.3 %).

Durée (DUREE) : dry 7.4 s, wet 13.0 s, qss 3.9 s.

## Mercedes-AMG GT3 (`mercedes_amg_gt3`)

| Id | Valeur | Bande | État |
|---|---|---|---|
| D1 | 1.85 g | [1.45 ; 1.75] | HORS(est) |
| D2 | 1.92 g | [1.65 ; 2.05] | OK |
| D6 | 0.254 °/g | [0.3 ; 1.5] | HORS |
| D7 | 0.319 °/g | [0.2 ; 1.5] | OK |
| D8 | 0.093 s | [0.1 ; 0.25] | HORS |
| D9 | 1.27 % | [0 ; 20] | OK |
| D10 | 0.062 s | [0 ; 0.15] | OK |
| D3 | 1.93 g | [1.7 ; 2.1] | OK |
| D4 | 1.69 g | [1.35 ; 1.7] | OK |
| D5 | 88.8 m | [82 ; 95] | OK |
| W1 lat | 0.769 | [0.7 ; 0.88] | OK |
| W1 frein | 0.728 | [0.7 ; 0.88] | OK |
| W2 lat | 0.705 | [0.65 ; 0.82] | OK |
| W2 frein | 0.711 | [0.65 ; 0.82] | OK |
| W3 lat | 0.377 | [0.4 ; 0.6] | HORS(est) |
| W3 frein | 0.404 | [0.4 ; 0.6] | OK |
| W4 lat | 0.502 | [0.6 ; 0.78] | HORS(est) |
| W4 frein | 0.575 | [0.6 ; 0.78] | HORS(est) |
| W5 lat | 0.349 | [0.3 ; 0.5] | OK |
| W5 frein | 0.385 | [0.3 ; 0.5] | OK |
| W6 lat | 0.488 | [0.55 ; 0.72] | HORS(est) |
| W6 frein | 0.56 | [0.55 ; 0.72] | OK |
| W7 lat | 0.487 | [0.45 ; 0.65] | OK |
| W7 frein | 0.554 | [0.45 ; 0.65] | OK |
| W8 | 1.13 | [0.8 ; 0.95] | HORS |
| W9 | 1.13 | [0.7 ; 0.9] | HORS |
| W10 | 0.33 | [0.4 ; 0.75] | HORS |
| W11 | 0.275 | [0 ; 0.7] | OK |
| W14 | 0.475 °/g | [0 ; 2.5] | OK |
| W15 | 0.839 | [0.75 ; 0.9] | OK |
| W16 | 0.971 | [0.7 ; 0.92] | HORS |
| M1 | 97.3 s | [99 ; 103.5] | HORS(est) |
| W12 | 0.295 | [0.08 ; 0.18] | HORS(est) |
| W13 | 0.568 | [0.15 ; 0.3] | HORS(est) |

Id HORS (bloquants) : D6 (−15.3 %), D8 (−7.0 %), W8 (+18.9 %), W9 (+25.6 %), W10 (−17.5 %), W16 (+5.5 %).
Id HORS(est) : D1 (+5.7 %), M1 (−1.7 %), W3 lat (−5.8 %), W4 lat (−16.3 %), W4 frein (−4.2 %), W6 lat (−11.3 %), W12 (+63.9 %), W13 (+89.3 %).

Durée (DUREE) : dry 6.5 s, wet 11.5 s, qss 3.5 s.

## Porsche 992 GT3 Cup (`porsche_992_gt3_cup`)

| Id | Valeur | Bande | État |
|---|---|---|---|
| D1 | 1.58 g | [1.25 ; 1.55] | HORS(est) |
| D2 | 1.61 g | [1.4 ; 1.8] | OK |
| D6 | 0.217 °/g | [0.3 ; 1.5] | HORS |
| D7 | 0.554 °/g | [0.2 ; 1.5] | OK |
| D8 | 0.136 s | [0.1 ; 0.25] | OK |
| D9 | 1.37 % | [0 ; 20] | OK |
| D10 | 0.096 s | [0 ; 0.15] | OK |
| D3 | 1.53 g | [1.4 ; 1.85] | OK |
| D4 | 1.31 g | [1.15 ; 1.5] | OK |
| D5 | 113 m | [95 ; 115] | OK |
| C2 | 268 km/h | [270 ; 295] | HORS(est) |
| W1 lat | 0.941 | [0.7 ; 0.88] | HORS(est) |
| W1 frein | 0.656 | [0.7 ; 0.88] | HORS(est) |
| W2 lat | 0.747 | [0.65 ; 0.82] | OK |
| W2 frein | 0.624 | [0.65 ; 0.82] | HORS(est) |
| W3 lat | 0.359 | [0.4 ; 0.6] | HORS(est) |
| W3 frein | 0.35 | [0.4 ; 0.6] | HORS(est) |
| W4 lat | 0.48 | [0.6 ; 0.78] | HORS(est) |
| W4 frein | 0.49 | [0.6 ; 0.78] | HORS(est) |
| W5 lat | 0.33 | [0.3 ; 0.5] | OK |
| W5 frein | 0.302 | [0.3 ; 0.5] | OK |
| W6 lat | 0.465 | [0.55 ; 0.72] | HORS(est) |
| W6 frein | 0.479 | [0.55 ; 0.72] | HORS(est) |
| W7 lat | 0.465 | [0.45 ; 0.65] | OK |
| W7 frein | 0.431 | [0.45 ; 0.65] | HORS(est) |
| W8 | 1.15 | [0.8 ; 0.95] | HORS |
| W9 | 1.12 | [0.7 ; 0.9] | HORS |
| W10 | NaN | [0.4 ; 0.75] | HORS (non calculable) |
| W11 | NaN | [0 ; 0.7] | HORS (non calculable) |
| W14 | 0.97 °/g | [0 ; 2.5] | OK |
| W15 | 0.834 | [0.75 ; 0.9] | OK |
| W16 | 0.967 | [0.7 ; 0.92] | HORS |
| C1 | 1.03 | [1.02 ; 1.05] | OK |
| W12 | 1.21 | [0.08 ; 0.18] | HORS(est) |
| W13 | 1.21 | [0.15 ; 0.3] | HORS(est) |

Note de lecture : W12 et W13 valent 1.21, soit un QSS mouillé d'environ 231 s (QSS sec 104.47 s), comme relevé au prompt 03. W10 et W11 ne sont pas calculables (NaN) et restent comptés HORS.

Id HORS (bloquants) : D6 (−27.7 %), W8 (+21.1 %), W9 (+24.4 %), W10 (non calculable), W11 (non calculable), W16 (+5.1 %).
Id HORS(est) : D1 (+1.9 %), C2 (−0.7 %), W1 lat (+6.9 %), W1 frein (−6.3 %), W2 frein (−4.0 %), W3 lat (−10.3 %), W3 frein (−12.5 %), W4 lat (−20.0 %), W4 frein (−18.3 %), W6 lat (−15.5 %), W6 frein (−12.9 %), W7 frein (−4.2 %), W12 (+572 %), W13 (+303 %).

Durée (DUREE) : dry 10.5 s, wet 44.6 s, qss 3.9 s.

## Balayage de faisabilité (GT3 R, groupe wet)

Chaque cellule : lat valeur état / frein valeur état (W8, W9, W10, W16 : valeur seule).

| x (mm) | W2 | W4 | W6 | W7 | W8 | W9 | W10 | W16 |
|---|---|---|---|---|---|---|---|---|
| 0.15 | lat 0.729 OK / frein 0.713 OK | lat 0.549 HORS(est) / frein 0.57 HORS(est) | lat 0.536 HORS(est) / frein 0.559 OK | lat 0.535 OK / frein 0.555 OK | 1.15 HORS | 1.16 HORS | 0.331 HORS | 0.975 HORS |
| 0.5 | lat 0.817 OK / frein 0.779 OK | lat 0.659 OK / frein 0.681 OK | lat 0.581 OK / frein 0.62 OK | lat 0.542 OK / frein 0.559 OK | 1.09 HORS | 1.1 HORS | 0.329 HORS | 0.824 OK |
| 1 | lat 0.84 HORS(est) / frein 0.797 OK | lat 0.733 OK / frein 0.73 OK | lat 0.656 OK / frein 0.68 OK | lat 0.58 OK / frein 0.59 OK | 1.1 HORS | 1.1 HORS | 0.32 HORS | 0.792 OK |
| 2 | lat 0.852 HORS(est) / frein 0.809 OK | lat 0.79 HORS(est) / frein 0.773 OK | lat 0.73 HORS(est) / frein 0.73 HORS(est) | lat 0.655 HORS(est) / frein 0.663 HORS(est) | 1.08 HORS | 1.1 HORS | 0.301 HORS | 0.829 OK |

Faisabilité W16 : oui, x = 0.5 (plus petit x du balayage dont W16 est OK ; W16 vaut 0.975 à x = 0.15 et 0.824 à x = 0.5).

Durée (DUREE) : 24.3 s en somme pour la GT3 R (mesure de départ seulement).
