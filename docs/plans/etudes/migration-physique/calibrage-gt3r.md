# Calibrage de la variante GT3 R (plan 108, prompt 06)

Passe 1 du calibrage du mode nouveau sur la Porsche 992 GT3 R, selon l'ordre de [C6](contrat-calibrage.md). Variante : `src/RacingGame.Physics.Headless/variants/2024_porsche_992_gt3_r.physicsmodel.json`. Le manifeste livré reste sans bloc (mode historique, 80 empreintes de `solver.json` inchangées).

## A/B reproductible

- Headless : le même contrôle se lance sans, puis avec `RG_PHYSICS_MODEL=<chemin absolu de la variante>` (voir `PhysicsModelVariant`). Variable posée : la Porsche 992 GT3 R est lue avec le bloc ; les autres voitures restent historiques. Mêmes commandes, mêmes réglages, mêmes états initiaux.
- En jeu : `./tools/content/physics-model-variant.ps1 -On` pose le bloc dans `vehicle.json`, `-Off` le retire (retour au mode historique à la composition suivante). Ne pas commiter le manifeste avec le bloc.
- Contrôle durable : `RG_ONLY="physique : P6"` (bloc chargé, `C_α/Fz`, `C_κ/Fz`, `σ` à 4 500 N dans les plages de la littérature, virage et miroir à 400, 1 000 et 2 000 Hz, 0 octet).

## Paramètres (passe 1)

Aucun paramètre n'est identifié par une observable de voiture complète. Ordre de C6 : pneu seul (E1), puis train (tables de cinématique existantes), puis contrôle sur les bandes `dry`, `limit`, `wet`.

| Paramètre | Valeur AV / AR | Source | Incertitude | Essai | Confiance |
| --- | --- | --- | --- | --- | --- |
| Raideur radiale `k_z0` | 275 / 285 kN/m | manifeste (rayon sous charge, ETRTO) | ±10 % | E0 | `derived` |
| Amortissement radial `c_z` | 1 300 / 1 400 N·s/m | manifeste (Pacejka) | ±30 % | E1 | `estimate` |
| Masse non suspendue | 37 / 40 kg | manifeste | ±10 % | E0 | `estimate` |
| Brosse latérale `c_py` | 7,9 / 8,2 MN/m² | `C_α/Fz` = 40 /rad à 4 500 N (Pacejka, plage 25 à 50) | ±25 % | E1 | `estimate` |
| Brosse longitudinale `c_px` | 6,3 / 6,6 MN/m² | `C_κ/Fz` = 32 (docs/vehicle-calibration.md : slick 20 à 30 pour le gain historique ; Pacejka jusqu'à 40) | ±25 % | E1 | `estimate` |
| Carcasse `c_y`, `c_x` | 515 / 480 kN/m | `σ` ≈ 0,35 m latéral, 0,30 m longitudinal (Pacejka, 0,2 à 0,6 m) | ±30 % | E1 | `estimate` |
| Torsion `c_ψ` | 600 N·m/rad | ordre de grandeur de l'essai du contrat (T9) | ±50 % | E7 | `estimate` |
| `brakeMount` | outboard | étriers sur les porte-fusées (photos) | — | E0 | `derived` |

Non saisis (défaut) : `radialNonlinearityPerM`, paramètres de carrossage (aucune donnée de manufacturier ; le chemin historique garde sa poussée de 0,3 rad⁻¹), amortissements de carcasse (non saisissables : 0). Données réservées (jamais ajustées) : temps au tour, a_y maximal, distances de freinage de la fiche.

## Résultats (mode historique | variante)

| Mesure | Historique | Variante | Bande | Note |
| --- | --- | --- | --- | --- |
| D1 a_y R 40 m (g) | 1,62 | 1,58 | 1,45 à 1,75 | |
| D2 a_y 150 km/h (g) | 1,80 | 1,78 | 1,65 à 2,05 | |
| D6 / D7 K (°/g) | 0,208 / 0,356 | 0,220 / 0,318 | 0,2 à 1,5 | |
| D8 / D9 / D10 | 0,111 s / 1,24 % / 0,077 s | 0,115 s / 1,46 % / 0,086 s | | |
| D3 / D4 (g) | 1,93 / 1,68 | 1,96 / 1,66 | | |
| D5 200-0 km/h (m) | 90,4 | 90,8 | 82 à 95 | |
| P2 pointe (km/h) | 272 | 271 | 260 à 275 | |
| L8 / L10 / F1 / F2 | 0,968 / 144 / 37,8 / 52,9 | 0,952 / 145 / 36,2 / 50,3 | | L8, L10, F1 hors bande `estimate` dans les deux modes |
| L9 / L11 / L12 | 0,886 / 1,99 / 3,65 | 0,82 / 2,46 / 4,08 | | dans leurs bandes |
| W8 pluie H2 220/80 | 1,06 | 1,12 | 0,8 à 1,1 (`sourced`) | hors bande |
| W9 pluie H3 220/80 | 0,959 | 0,974 | 0,7 à 0,96 (`sourced`) | hors bande |

Balayage de `c_px` (×0,55 à ×1,3) : D4 et D5 suivent `C_κ`, W8 reste entre 1,09 et 1,24 ; ×0,7 ramène W8 (1,09) et W9 (0,94) dans leurs bandes mais allonge D5 à 98,3 m (hors bande `estimate`). Cause retenue : l'ABS vise un glissement de 0,12 (`driverAids.abs.targetSlipRatio`, hors bloc) réglé pour le pic historique ; le pic dérivé `κ* = 3 μ / (C_κ/Fz)` s'en écarte dans le mouillé. Valeur conservée : milieu de la plage estimée (×1,0), qui garde tout le sec dans ses bandes.

## Écarts ouverts (issue à donner avant la fermeture du chantier, prompt 08)

Avec la variante seulement (la suite sans variable reste verte, 0 `ECART`) :

- `calibrage réel : … : wet` : W8 et W9 (bloquantes), chiffres ci-dessus. Issue proposée : atteint, en réglant la cible de glissement de l'ABS sur le pic dérivé (plan 109, aides) ; sinon réexprimé.
- `Porsche 992 GT3 R : écrêtage du couple FFB en virage rapide` : pic demandé 23,6 N·m (historique 11,2) et sortie du cercle à 18,1 m/s (historique 37,9 m/s, couple physique brut 74,9 contre 52,0 N·m). À analyser au prompt 07 (couple colonne par travail virtuel à haute charge latérale).
- `couple FFB en virage lent sur asphalte mouillé` : sous-virage non observé (rayon 23,80 → 23,97 m pour 0,25 m exigés), reprise 7,3 N·m contre 12,1 en établi.
- Invariants `Run` en échec avec la variante : `alignement Mz(α)` (Mz à l'angle du pic d'effort 43 % du pic, borne 40 %) ; `composantes verticale et longitudinale immobiles voiture arrêtée` (0,080 N·m, borne 0,05, historique 0,0012). Valeurs de référence propres au profil historique : à réexprimer par mode au prompt 07, pas modifiées ici.

## Cadence (banc, `--bench`, variante posée, 1 000 et 2 000 Hz)

Aucun `AVERT`. Pilote Sebring 1 000 Hz : 999,7 à 1 000,0 pas/s, p99 0,8 à 0,9 ms, 0 abandon, 0 octet ; 2 000 Hz : 2 000,0 pas/s, p99 0,1 ms. Pire cas du retard à 1 000 Hz : p99 0,7 ms (historique 1,0). Fréquences par défaut 1 000 Hz et FFB 360 Hz tenues. Peloton de 31 sur circuit (2 000 Hz joueur, adversaires du mode nouveau à 550 Hz) : 69 % du budget en peloton, 78 % réparti (historique 97 % et 112 %) ; charge à 1 000 Hz 28,8 % (37,4 %). Reset, grille mixte et série/parallèle : `physique : H5, H8, S1 à S4` verts.

## Reste à valider en jeu

Vibreur de Sebring (délestage et reprise du contact), freinage dégressif braqué, couple au volant à Sebring (cohérence avec la charge, voir écart ci-dessus), arrêt et redémarrage en pente à Road Atlanta (stations 2 450 à 2 480 m), publication des adversaires à 550 Hz. Validation en jeu avant tout déploiement.
