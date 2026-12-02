# Mesures de départ (prompt 07)

Sorties brutes : `artifacts/calibrage-reel/depart/<id>_<essai>.log` (essai 1 `--calibrate`, 2 `--limit`, 3 `RG_ONLY` banc, 4 `--lap` avec `LAP_QSS_ONLY=1`). Les 12 commandes ont réussi (code 0) lors du passage séquentiel final. Un premier passage a été lancé en parallèle, ses logs ont été écrasés par le second ; aucune valeur ci-dessous n'en provient.

Lecture : `OK` = dans la bande ; `HORS` = hors bande, cible `sourced` ou `derived` (bloquante) ; `HORS(est)` = hors bande, cible `estimate` (non bloquante). Écart = (mesure − borne la plus proche) / borne la plus proche, en %.

Trois limites de la mesure, à lire avant les tableaux :
- Les cibles de groupe `straight` (E1-E6) n'ont pas de contrôle imprimant leur ligne. Leur état est une lecture manuelle des lignes `CAL` du log 1, à recouper avec `CalibrationScenarios.Measure` au prompt 08.
- E6 : la sortie imprime « masse roulante », pas « masse en ordre de course (pilote compris) ». Le libellé diffère : à confirmer au prompt 04 ou 08 avant tout ajustement.
- F2 : valeur lue sur la ligne « couple de colonne max » du banc de limite (pas une mesure « au pic » définie par le prompt 18). F1 et F3 ne sont imprimés nulle part.

## Porsche 911 GT3 R 2024 (`2024_porsche_992_gt3_r`)

| Id | Libellé | Mesure | Bande | Confiance | État | Écart |
|---|---|---|---|---|---|---|
| D1 | a_y max, R 40 m | 1.68 g | 1.45–1.75 | estimate | OK | — |
| D2 | a_y max, 150 km/h | 1.79 g | 1.65–2.05 | estimate | OK | — |
| D3 | décélération 220 km/h | 1.95 g | 1.70–2.10 | estimate | OK | — |
| D4 | décélération 80 km/h | 1.68 g | 1.35–1.70 | estimate | OK | — |
| D5 | distance 200-0 | 89.1 m | 82–95 | estimate | OK | — |
| D6 | gradient K, R 40 m | 0.22 °/g | 0.2–1.5 | estimate | OK | — |
| D7 | K, 150 km/h | 0.333 °/g | 0.2–1.5 | estimate | OK | — |
| D8 | échelon : T90 lacet | 0.106 s | 0.10–0.25 | estimate | OK | — |
| D9 | échelon : dépassement | 1.32 % | 0–20 | estimate | OK | — |
| D10 | échelon : T90 a_y − lacet | 0.072 s | 0–0.15 | estimate | OK | — |
| P1 | QSS Imola, sec, slick | 101.09 s | 99–103 | sourced | OK | — |
| P2 | vitesse de pointe (dry) | 269 km/h | 260–275 | estimate | OK | — |
| W1 | slick H1, lat / frein | 0.872 / 0.802 | 0.70–0.95 | estimate | OK | — |
| W2 | pluie H1, lat / frein | 0.782 / 0.756 | 0.65–0.82 | estimate | OK | — |
| W3 | slick H2, lat / frein | 0.540 / 0.443 | 0.40–0.60 | estimate | OK | — |
| W4 | pluie H2, lat / frein | 0.607 / 0.630 | 0.55–0.78 | estimate | OK | — |
| W5 | slick H3, lat / frein | 0.414 / 0.334 | 0.30–0.50 | estimate | OK | — |
| W6 | pluie H3, lat / frein | 0.561 / 0.569 | 0.50–0.72 | estimate | OK | — |
| W7 | pluie H4, lat / frein | 0.553 / 0.509 | 0.25–0.65 | estimate | OK | — |
| W8 | pluie H2, ratio frein 220/80 | 1.06 | 0.80–1.10 | sourced | OK | — |
| W9 | pluie H3, ratio frein 220/80 | 0.954 | 0.70–0.96 | sourced | OK | — |
| W10 | pluie H4, ratio frein 220/80 | 0.693 | 0.40–1.20 | sourced | OK | — |
| W11 | slick H3, ratio frein 150/80 | 0.818 | 0–0.82 | sourced | OK | — |
| W12 | pluie H3, QSS mouillé/sec − 1 | 0.257 | 0.08–0.30 | estimate | OK | — |
| W13 | pluie H4, QSS mouillé/sec − 1 | 0.406 | 0.15–0.65 | estimate | OK | — |
| W14 | pluie H3, K R 40 m | 0.428 °/g | 0–2.5 | estimate | OK | — |
| W15 | pluie / slick sur sec, lat | 0.853 | 0.75–0.90 | sourced | OK | — |
| W16 | pluie, lat H4 / H2 à 80 km/h | 0.911 | 0.70–0.92 | estimate | OK | — |
| E1 | 0-100 km/h | 4.04 s | 3.2–3.9 | estimate | HORS(est) | +3.6 % |
| E2 | 0-200 km/h | 10.20 s | 8.5–11.0 | estimate | OK | — |
| E3 | 100-200 km/h | 6.17 s | 5.0–7.2 | estimate | OK | — |
| E4 | vitesse de pointe | 269.3 km/h | 255–285 | estimate | OK | — |
| E5 | décélération roue libre 200 km/h | non mesurée : la sortie `roue libre` donne SCx équivalent et résistance au roulement, pas cette décélération | 0.12–0.25 g | estimate | — | — |
| E6 | masse en ordre de course | 1293 kg (sortie « masse roulante ») | 1212–1288 kg | sourced | HORS | +0.4 % |
| T1-T10 | vitesses de passage par virage (Imola) | non mesurées : `LAP_QSS_ONLY` n'imprime que l'enveloppe, les vitesses par virage sont dans le CSV de profil (non lu) | voir contrat | estimate | — | — |
| F1 | couple colonne à 1 g | non mesuré (aucune sortie) | 5–25 N·m | estimate | — | — |
| F2 | couple colonne au pic | 52.1 N·m (ligne « couple de colonne max », banc de limite) | 25–55 N·m | estimate | OK | — |
| F3 | couple colonne, maximum sur un tour | non mesuré (prompt 18) | 25–60 N·m | estimate | — | — |
| L1 | dérive au pic | 8° av / 8° ar | 5–9 ° | estimate | OK | — |
| L2 | chute latérale Fy(2α)/Fy(α) | 0.845 av / 0.845 ar | 0.88–0.98 | estimate | HORS(est) | −4.0 % |
| L3 | pic de Mz / dérive au pic | 0.406 av / 0.406 ar | 0.35–0.65 | estimate | OK | — |
| L4 | Mz résiduel au pic | 0.184 av / 0.184 ar | 0.05–0.45 | estimate | OK | — |
| L5 | sensibilité à la charge | 0.941 av / 0.941 ar | 0.90–0.97 | estimate | OK | — |
| L6 | glissement au pic en traction | 0.150 av / 0.150 ar | 0.07–0.14 | estimate | HORS(est) | +7.1 % |
| L7 | chute longitudinale | 0.887 av / 0.887 ar | 0.85–0.97 | estimate | OK | — |
| L8 | a_y au max du couple / a_y max | 0.838 | 0.75–0.95 | estimate | OK | — |
| L9 | couple à a_y max / couple max | 0.732 | 0.40–0.90 | estimate | OK | — |
| L10 | angle de volant à 2α_pic | 140° | 10–60 ° | estimate | HORS(est) | +133 % |
| L11 | dérive AR max, freinage en virage | 1.93 ° | 0–8 ° | estimate | OK | — |
| L12 | dérive AR max, gaz en virage | 4.12 ° | 0–15 ° | estimate | OK | — |

## Mercedes-AMG GT3 (`mercedes_amg_gt3`)

| Id | Libellé | Mesure | Bande | Confiance | État | Écart |
|---|---|---|---|---|---|---|
| D1 | a_y max, R 40 m | 1.67 g | 1.45–1.75 | estimate | OK | — |
| D2 | a_y max, 150 km/h | 1.75 g | 1.65–2.05 | estimate | OK | — |
| D3 | décélération 220 km/h | 1.94 g | 1.70–2.10 | estimate | OK | — |
| D4 | décélération 80 km/h | 1.70 g | 1.35–1.70 | estimate | OK | — |
| D5 | distance 200-0 | 88.4 m | 82–95 | estimate | OK | — |
| D6 | gradient K, R 40 m | 0.318 °/g | 0.2–1.5 | estimate | OK | — |
| D7 | K, 150 km/h | 0.385 °/g | 0.2–1.5 | estimate | OK | — |
| D8 | échelon : T90 lacet | 0.109 s | 0.10–0.25 | estimate | OK | — |
| D9 | échelon : dépassement | 1.23 % | 0–20 | estimate | OK | — |
| D10 | échelon : T90 a_y − lacet | 0.075 s | 0–0.15 | estimate | OK | — |
| M1 | QSS Imola, sec, slick | 99.31 s | 99.0–103.5 | estimate | OK | — |
| W1 | slick H1, lat / frein | 0.869 / 0.801 | 0.70–0.95 | estimate | OK | — |
| W2 | pluie H1, lat / frein | 0.762 / 0.749 | 0.65–0.82 | estimate | OK | — |
| W3 | slick H2, lat / frein | 0.476 / 0.418 | 0.40–0.60 | estimate | OK | — |
| W4 | pluie H2, lat / frein | 0.559 / 0.624 | 0.55–0.78 | estimate | OK | — |
| W5 | slick H3, lat / frein | 0.373 / 0.335 | 0.30–0.50 | estimate | OK | — |
| W6 | pluie H3, lat / frein | 0.508 / 0.573 | 0.50–0.72 | estimate | OK | — |
| W7 | pluie H4, lat / frein | 0.498 / 0.494 | 0.25–0.65 | estimate | OK | — |
| W8 | pluie H2, ratio frein 220/80 | 1.06 | 0.80–1.10 | sourced | OK | — |
| W9 | pluie H3, ratio frein 220/80 | 0.899 | 0.70–0.96 | sourced | OK | — |
| W10 | pluie H4, ratio frein 220/80 | 0.70 | 0.40–1.20 | sourced | OK | — |
| W11 | slick H3, ratio frein 150/80 | 0.809 | 0–0.82 | sourced | OK | — |
| W12 | pluie H3, QSS mouillé/sec − 1 | 0.298 | 0.08–0.30 | estimate | OK | — |
| W13 | pluie H4, QSS mouillé/sec − 1 | 0.482 | 0.15–0.65 | estimate | OK | — |
| W14 | pluie H3, K R 40 m | 0.519 °/g | 0–2.5 | estimate | OK | — |
| W15 | pluie / slick sur sec, lat | 0.840 | 0.75–0.90 | sourced | OK | — |
| W16 | pluie, lat H4 / H2 à 80 km/h | 0.891 | 0.70–0.92 | estimate | OK | — |
| E1 | 0-100 km/h | 3.23 s | 3.0–3.8 | estimate | OK | — |
| E2 | 0-200 km/h | 9.02 s | 8.0–10.5 | estimate | OK | — |
| E3 | 100-200 km/h | 5.80 s | 4.5–6.8 | estimate | OK | — |
| E4 | vitesse de pointe | 270.7 km/h | 255–295 | estimate | OK | — |
| E5 | décélération roue libre 200 km/h | non mesurée (même raison que GT3 R) | 0.12–0.25 g | estimate | — | — |
| E6 | masse en ordre de course | 1329 kg (sortie « masse roulante ») | 1246–1323 kg | sourced | HORS | +0.5 % |
| T1-T10 | vitesses de passage par virage (Imola) | non mesurées (même raison que GT3 R) | voir contrat | estimate | — | — |
| F1 | couple colonne à 1 g | non mesuré | 5–25 N·m | estimate | — | — |
| F2 | couple colonne au pic | 48.7 N·m (couple de colonne max, banc de limite) | 25–55 N·m | estimate | OK | — |
| F3 | couple colonne, maximum sur un tour | non mesuré (prompt 18) | 25–60 N·m | estimate | — | — |
| L1 | dérive au pic | 8° av / 8° ar | 5–9 ° | estimate | OK | — |
| L2 | chute latérale | 0.844 av / 0.844 ar | 0.88–0.98 | estimate | HORS(est) | −4.1 % |
| L3 | pic de Mz / dérive au pic | 0.344 av / 0.344 ar | 0.35–0.65 | estimate | HORS(est) | −1.7 % |
| L4 | Mz résiduel au pic | 0.226 av / 0.226 ar | 0.05–0.45 | estimate | OK | — |
| L5 | sensibilité à la charge | 0.941 av / 0.941 ar | 0.90–0.97 | estimate | OK | — |
| L6 | glissement au pic en traction | 0.150 av / 0.150 ar | 0.07–0.14 | estimate | HORS(est) | +7.1 % |
| L7 | chute longitudinale | 0.887 av / 0.887 ar | 0.85–0.97 | estimate | OK | — |
| L8 | a_y au max du couple / a_y max | 0.844 | 0.75–0.95 | estimate | OK | — |
| L9 | couple à a_y max / couple max | 0.693 | 0.40–0.90 | estimate | OK | — |
| L10 | angle de volant à 2α_pic | 149° | 10–60 ° | estimate | HORS(est) | +148 % |
| L11 | dérive AR max, freinage en virage | 2.61 ° | 0–8 ° | estimate | OK | — |
| L12 | dérive AR max, gaz en virage | 4.54 ° | 0–15 ° | estimate | OK | — |

## Porsche 911 GT3 Cup (`porsche_992_gt3_cup`)

| Id | Libellé | Mesure | Bande | Confiance | État | Écart |
|---|---|---|---|---|---|---|
| D1 | a_y max, R 40 m | 1.55 g | 1.25–1.55 | estimate | OK | — |
| D2 | a_y max, 150 km/h | 1.57 g | 1.40–1.80 | estimate | OK | — |
| D3 | décélération 220 km/h | 1.56 g | 1.40–1.85 | estimate | OK | — |
| D4 | décélération 80 km/h | 1.35 g | 1.15–1.50 | estimate | OK | — |
| D5 | distance 200-0 | 110 m | 95–115 | estimate | OK | — |
| D6 | gradient K, R 40 m | 0.353 °/g | 0.2–1.5 | estimate | OK | — |
| D7 | K, 150 km/h | 0.689 °/g | 0.2–1.5 | estimate | OK | — |
| D8 | échelon : T90 lacet | 0.131 s | 0.10–0.25 | estimate | OK | — |
| D9 | échelon : dépassement | 1.33 % | 0–20 | estimate | OK | — |
| D10 | échelon : T90 a_y − lacet | 0.091 s | 0–0.15 | estimate | OK | — |
| C1 | QSS Cup / QSS GT3 R | 1.04 | 1.02–1.05 | estimate | OK | — |
| C2 | vitesse de pointe | 268 km/h | 265–295 | estimate | OK | — |
| P1 | QSS Imola, sec, Cup | 105.0 s | 101.0–106.5 | estimate | OK | — |
| W1 | slick H1, lat / frein | 0.942 / 0.807 | 0.70–0.95 | estimate | OK | — |
| W2 | pluie H1, lat / frein | 0.773 / 0.713 | 0.65–0.82 | estimate | OK | — |
| W3 | slick H2, lat / frein | 0.447 / 0.479 | 0.40–0.60 | estimate | OK | — |
| W4 | pluie H2, lat / frein | 0.605 / 0.619 | 0.55–0.78 | estimate | OK | — |
| W5 | slick H3, lat / frein | 0.326 / 0.401 | 0.30–0.50 | estimate | OK | — |
| W6 | pluie H3, lat / frein | 0.562 / 0.604 | 0.50–0.72 | estimate | OK | — |
| W7 | pluie H4, lat / frein | 0.553 / 0.277 | 0.25–0.65 | estimate | OK | — |
| W8 | pluie H2, ratio frein 220/80 | 1.06 | 0.80–1.10 | sourced | OK | — |
| W9 | pluie H3, ratio frein 220/80 | 0.863 | 0.70–0.96 | sourced | OK | — |
| W10 | pluie H4, ratio frein 220/80 | 1.15 | 0.40–1.20 | sourced | OK | — |
| W11 | slick H3, ratio frein 150/80 | 0.721 | 0–0.82 | sourced | OK | — |
| W12 | pluie H3, QSS mouillé/sec − 1 | 0.226 | 0.08–0.30 | estimate | OK | — |
| W13 | pluie H4, QSS mouillé/sec − 1 | 0.647 | 0.15–0.65 | estimate | OK | — |
| W14 | pluie H3, K R 40 m | 0.756 °/g | 0–2.5 | estimate | OK | — |
| W15 | pluie / slick sur sec, lat | 0.832 | 0.75–0.90 | sourced | OK | — |
| W16 | pluie, lat H4 / H2 à 80 km/h | 0.915 | 0.70–0.92 | estimate | OK | — |
| E1 | 0-100 km/h | 3.83 s | 3.5–4.3 | estimate | OK | — |
| E2 | 0-200 km/h | 10.49 s | 9.5–12.5 | estimate | OK | — |
| E3 | 100-200 km/h | 6.66 s | 6.0–8.5 | estimate | OK | — |
| E4 | vitesse de pointe | 268.2 km/h | 265–295 | estimate | OK | — |
| E5 | décélération roue libre 200 km/h | non mesurée (même raison que GT3 R) | 0.12–0.25 g | estimate | — | — |
| E6 | masse en ordre de course | 1377 kg (sortie « masse roulante ») | 1222–1298 kg | sourced | HORS | +6.1 % |
| T1-T10 | vitesses de passage par virage (Imola) | non mesurées (même raison que GT3 R) | voir contrat | estimate | — | — |
| F1 | couple colonne à 1 g | non mesuré | 5–25 N·m | estimate | — | — |
| F2 | couple colonne au pic | 32.3 N·m (couple de colonne max, banc de limite) | 25–55 N·m | estimate | OK | — |
| F3 | couple colonne, maximum sur un tour | non mesuré (prompt 18) | 25–60 N·m | estimate | — | — |
| L1 | dérive au pic | 8° av / 8° ar | 5–9 ° | estimate | OK | — |
| L2 | chute latérale | 0.846 av / 0.846 ar | 0.88–0.98 | estimate | HORS(est) | −3.9 % |
| L3 | pic de Mz / dérive au pic | 0.406 av / 0.406 ar | 0.35–0.65 | estimate | OK | — |
| L4 | Mz résiduel au pic | 0.183 av / 0.183 ar | 0.05–0.45 | estimate | OK | — |
| L5 | sensibilité à la charge | 0.941 av / 0.941 ar | 0.90–0.97 | estimate | OK | — |
| L6 | glissement au pic en traction | 0.150 av / 0.150 ar | 0.07–0.14 | estimate | HORS(est) | +7.1 % |
| L7 | chute longitudinale | 0.887 av / 0.887 ar | 0.85–0.97 | estimate | OK | — |
| L8 | a_y au max du couple / a_y max | 0.911 | 0.75–0.95 | estimate | OK | — |
| L9 | couple à a_y max / couple max | 0.75 | 0.40–0.90 | estimate | OK | — |
| L10 | angle de volant à 2α_pic | 157° | 10–60 ° | estimate | HORS(est) | +162 % |
| L11 | dérive AR max, freinage en virage | 2.36 ° | 0–8 ° | estimate | OK | — |
| L12 | dérive AR max, gaz en virage | 5.16 ° | 0–15 ° | estimate | OK | — |

## Valeurs du banc sans cible

| Mesure | GT3 R | AMG | Cup |
|---|---|---|---|
| Masse « roulante » (sortie `CAL`) | 1293 kg | 1329 kg | 1377 kg |
| Hauteurs au repos AV / AR | 58 / 83 mm | 54 / 86 mm | 52 / 78 mm |
| SCx à 150 / 200 / 250 km/h | 1.03 / 1.03 / 1.02 m² | 1.03 / 1.03 / 1.03 m² | 0.88 / 0.88 / 0.88 m² |
| SCz à 150 / 200 / 250 km/h | 1.96 / 1.88 / 1.79 m² | 1.92 / 1.85 / 1.66 m² | 1.63 / 1.57 / 1.42 m² |
| Balance aéro AV à 150 / 200 / 250 km/h | 43.3 / 44.1 / 44.6 % | 46.0 / 46.4 / 46.5 % | 37.7 / 38.0 / 37.9 % |
| Passages de rapports (`accélération`) | 85 / 124 / 160 / 198 / 233 km/h | 87 / 121 / 157 / 191 / 228 km/h | 34 / 40 / 83 / 116 / 149 / 185 / 223 km/h (sortie telle quelle) |
| Roue libre : SCx équivalent, résistance au roulement | 1.05 m², −0.0039 | 0.98 m², 0.0007 | 0.84 m², 0.0004 |
| ABS, 200-0 pédale 100 % : avec / sans | 91.8 m / 99.9 m | 91.3 m / 107.6 m | aucun ABS déclaré (freinage 80 km/h : 1.35 g, blocage 0 s) |
| TC sur sol mouillé, 30-100 km/h : avec / sans | 6.84 s / 9.57 s | 7.60 s / 10.86 s | non mesuré |

Enveloppe en g (accélération / décélération) tous les 20 km/h, sortie `LAP_QSS_ONLY` :

| km/h | GT3 R | AMG | Cup |
|---|---|---|---|
| 40 | 0.78 / 1.60 | 1.06 / 1.63 | 0.67 / 1.33 |
| 60 | 0.90 / 1.63 | 1.08 / 1.65 | 0.94 / 1.31 |
| 80 | 0.66 / 1.66 | 0.91 / 1.68 | 0.61 / 1.32 |
| 100 | 0.71 / 1.70 | 0.79 / 1.71 | 0.70 / 1.33 |
| 120 | 0.56 / 1.76 | 0.62 / 1.75 | 0.52 / 1.34 |
| 140 | 0.53 / 1.78 | 0.57 / 1.79 | 0.46 / 1.36 |
| 160 | 0.38 / 1.83 | 0.47 / 1.84 | 0.41 / 1.38 |
| 180 | 0.37 / 1.85 | 0.40 / 1.89 | 0.29 / 1.38 |
| 200 | 0.28 / 1.90 | 0.32 / 1.93 | 0.29 / 1.46 |
| 220 | 0.23 / 1.94 | 0.23 / 1.96 | 0.21 / 1.51 |
| 240 | 0.15 / 2.01 | 0.19 / 2.04 | 0.18 / 1.70 |
| 260 | 0.07 / 1.83 | 0.11 / 2.05 | 0.09 / 1.51 |

Temps quasi-statique (`LAP_QSS_ONLY`) : GT3 R 1:41.092 ; AMG 1:39.309 ; Cup 1:44.993.
