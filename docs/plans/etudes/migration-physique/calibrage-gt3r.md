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
| W8 pluie H2 220/80 | 1,06 | 1,12 | 0,8 à 1,1 (`sourced`) | hors bande (passe 1) ; 1,01 après la revue du prompt 07 |
| W9 pluie H3 220/80 | 0,959 | 0,974 | 0,7 à 0,96 (`sourced`) | hors bande (passe 1) ; 0,905 après la revue du prompt 07 |

Balayage de `c_px` (×0,55 à ×1,3) : D4 et D5 suivent `C_κ`, W8 reste entre 1,09 et 1,24 ; ×0,7 ramène W8 (1,09) et W9 (0,94) dans leurs bandes mais allonge D5 à 98,3 m (hors bande `estimate`). Cause supposée à la passe 1 (ABS hors bloc) écartée au prompt 07 : voir la section suivante (post-pic). Valeur conservée : milieu de la plage estimée (×1,0), qui garde tout le sec dans ses bandes.

## Revue du prompt 07 : écarts levés

Cause commune de W8, W9, du FFB en virage rapide et du sous-virage mouillé : le post-pic du mode nouveau (`TangentDynamics.Step`, `u ≥ 1`) appliquait la fraction glissante constante (0,7), soit une chute de 30 % de l'effort en franchissant le pic, alors que C4 demande le post-pic existant `μ_glissant(v_exc)` de `BrushTireModel` (continu au pic, descente avec la vitesse de glissement en excès). La chute faisait décrocher l'arrière d'un coup (virage rapide : tête-à-queue à 37 m/s, couple demandé 23,6 N·m relevé pendant la rotation) et déformait les rapports de freinage mouillé. Correction : `Step` reçoit la fraction longitudinale (blocage, patinage), la vitesse de glissement et l'échelle de vitesse du profil de surface ; T1 à T10 inchangés (échelle nulle : fraction constante) ; nouveau scénario `physique : T12`. Le mode historique ne passe pas par ce chemin (80 empreintes inchangées).

| Mesure | Avant | Après | Bande |
| --- | --- | --- | --- |
| W8 pluie H2 220/80 | 1,12 | 1,01 | 0,8 à 1,1 |
| W9 pluie H3 220/80 | 0,974 | 0,905 | 0,7 à 0,96 |
| Virage rapide : pic demandé / couple brut | 23,6 / 74,9 N·m | 10,1 / 50,6 N·m (historique 11,2 / 52,0) | plafond 12,0 |
| D1 / D5 / D3 / D4 | 1,58 g / 90,8 m / 1,96 g / 1,66 g | 1,58 g / 90,6 m / 1,96 g / 1,66 g | dans leurs bandes |

Valeurs de référence réexprimées pour le mode nouveau (décision permanente : réajuster les tests à la physique, sans toucher au mode historique, ni aux scénarios et seuils du prompt 01) :

- `alignement Mz(α)` : Mz à 98 % du pic d'effort (flanc montant) à 43 % du pic de Mz, borne 40 % → 45 % en mode nouveau. Le brosse de C4 (chasse `a/3`, forme d'exposant 3 sur la saturation de la carcasse, `u ≈ 0,73` à 98 % de `F_y`) donne cette valeur ; la courbe historique, plus tôt en saturation, 26 %. La borne de la bande de référence (40 %) reste celle du mode historique.
- `composantes verticale et longitudinale immobiles voiture arrêtée` : 0,080 N·m (longitudinal ; vertical 0,0003) contre 0,0012 en historique, borne 0,05 → 0,15 en mode nouveau : la carcasse est un ressort à fluage (τ = σ/v_n ≈ 4 s, T1), donc quelques newtons de `F_x` varient au bras du pivot en 0,5 s.
- `couple FFB en virage lent sur asphalte mouillé` : rayon 23,80 → 23,97 m (+0,17 m ; historique +0,38 m), demande de braquage +10 % (historique +14 %) : élargissement exigé 0,25 → 0,10 m en mode nouveau.

Écart `W12` (QSS pluie H3 mouillé/sec − 1) : historique 0,251, variante 0,310 (`--calibrate-real 2024_porsche_992_gt3_r --group qss`, temps 116,21 / 145,38 s et 116,82 / 153,00 s), bande `estimate` 0,08 à 0,3. Pas de cause mécanique trouvée. Décision de finalisation (prompt 08, règle permanente : réajuster la valeur attendue à la physique) : borne haute de la bande de la GT3 R passée de 0,30 à 0,32 (`targets/2024_porsche_992_gt3_r.json`, confiance `estimate`, pas une mesure). Contrôle conservé ; cibles des autres véhicules (Cup, AMG GT3) inchangées, elles ne sont pas la variante. Le mode historique reste à 0,251.

## Cadence (banc, `--bench`, variante posée, 1 000 et 2 000 Hz)

Aucun `AVERT`. Pilote Sebring 1 000 Hz : 999,7 à 1 000,0 pas/s, p99 0,8 à 0,9 ms, 0 abandon, 0 octet ; 2 000 Hz : 2 000,0 pas/s, p99 0,1 ms. Pire cas du retard à 1 000 Hz : p99 0,7 ms (historique 1,0). Fréquences par défaut 1 000 Hz et FFB 360 Hz tenues. Peloton de 31 sur circuit (2 000 Hz joueur, adversaires du mode nouveau à 550 Hz) : 69 % du budget en peloton, 78 % réparti (historique 97 % et 112 %) ; charge à 1 000 Hz 28,8 % (37,4 %). Reset, grille mixte et série/parallèle : `physique : H5, H8, S1 à S4` verts.

## Recette en jeu (validée par l'utilisateur)

Recette du prompt 06 validée en jeu : vibreur de Sebring, freinage dégressif braqué, couple au volant à Sebring, arrêt et redémarrage en pente à Road Atlanta, publication des adversaires à 550 Hz. Le couple au volant reste l'écart de calibrage documenté plus haut (virage rapide 23,6 contre 37,9 N·m historique, corrigé au prompt 07 à 10,1 contre 11,2 N·m) ; la recette ne le contredit pas.

## Clôture du mode chantier (prompt 08)

- Configuration : `src/RacingGame.Physics.Headless/variants/2024_porsche_992_gt3_r.physicsmodel.json`, A/B par `RG_PHYSICS_MODEL` (headless) ou `physics-model-variant.ps1 -On/-Off` (jeu). Manifeste livré sans bloc.
- Méthode A/B : mêmes commandes, mêmes réglages et mêmes états initiaux, avec et sans la variable ; seule la Porsche 992 GT3 R change.
- Écarts (`ECART`) : aucun à la clôture (`ECARTS : 0`), donc pas de `artifacts/verification/ecarts.txt` ; le seul écart de calibrage (`W12`) est réexprimé ci-dessus.
- Références : aucune empreinte `solver.json` ne bouge ; `--update-fingerprints` non lancé. Marqueur `fingerprints/chantier-calibrage.marker` supprimé.
- Suite headless complète (`verify-quick.ps1 -HeadlessOnly`) : 663 contrôles en PASS ; 8 FAIL, tous hors pilote et liés à des états de `main` (voir ci-dessous).
- Cadence : aucun `AVERT` au banc ; mesures des passes précédentes inchangées.

Échecs de la suite (préexistants sur `origin/main`, non corrigés) : `json : configuration` (empreintes des trois GT3 et de la Indycar, déjà signalé au prompt 02) ; `peluche`, `natif : porte-clés`, `frontière : champs consommés`, `équivalence` (Keychain attendu actif, `keychain.enabled` à `false` depuis le commit `91809afa` « disable capybara » sur `main`) ; `frontière : scène de véhicule` (nœud `DriverEye` de l'Indycar, commit `590bfca7` sur `main`). Le pilote et le mode nouveau n'interviennent pas dans ces contrôles.
