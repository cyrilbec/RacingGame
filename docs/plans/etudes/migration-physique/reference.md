# Référence — solveur historique (plan 107, prompt 01)

Mesures sans modifier le solveur, ses seuils, ses empreintes ni les manifestes. Les temps CPU sont informatifs, jamais des assertions CI.

## Environnement

| Élément | Valeur |
|---|---|
| SHA | `29482bcb70c9e64d11e671cfd4ec4b2680cdef65` (branche `feature/reference-physique`, arbre propre) |
| SDK / config | .NET SDK 10.0.405, `-c Release`, JIT (`RacingGame.Physics.Headless`) ; AOT non mesuré ici (`tools/native/run-bench.ps1` compare l'empreinte JIT/AOT, non relancé) |
| OS / CPU | Windows 11 Pro 10.0.26300, AMD Ryzen 7 5700X (8 c / 16 lp) |
| Fréquences | 400 et 1 000 Hz (empreintes), 1 000 et 2 000 Hz (charge, bancs) ; FFB 360 Hz (physique 1 000 Hz) / 1 000 Hz (physique 2 000 Hz) |
| Véhicule | Porsche 992 GT3 R (`2024_porsche_992_gt3_r`) pour charge, adversaires, bancs ; Cup pour l'empreinte native ; 4 manifestes pour les empreintes |
| Circuit / météo | Sebring ; charge circuit : gomme et eau sous pluie, 31 adversaires, 2 000 Hz |
| Entrées | version 2 du schéma `fingerprints/solver.json`, `solverRevision` 10, dix manœuvres par véhicule |

## Commandes exactes (depuis la racine)

Base : `dotnet run --project src/RacingGame.Physics.Headless -c Release -- --vehicles content/vehicles`. Libellés : `RG_LIST=1` (611 lignes `LIST`).

- Déterministe : `RG_ONLY="cinématique intégrée|Empreinte du solveur|pas léger|révision du solveur|adversaires : charge|adversaires parallèles|Fréquence physique 2 000|vibreurs : Porsche|aquaplanage gradué|adhérence mouillée|pneus pluie"` -> 26 PASS, 0 FAIL, 0 AVERT.
- Charge au repos : `RG_JOBS=1 RG_ONLY="adversaires : charge"` (le run déterministe parallèle fausse les temps : 209 %/141 % puis 958 %/741 %, non retenus).
- Banc (`--bench`, séparé) : `RG_ONLY="Fréquence physique 2 000 Hz temps réel|pire cas du retard|Fréquences temps réel par défaut|Fréquence FFB temps réel|pilote Sebring" ... --bench` -> 8 PASS, aucun `AVERT`.

Les sept fragments demandés sélectionnent bien des contrôles : `cinématique intégrée` (4), `empreinte` (insensible à la casse : 4 empreintes du solveur, `natif : empreinte`, pas léger, barrières/mobiles/preuve), `adversaires : charge` (3), `adversaires parallèles` (4), `cadence` (trafic, 400 Hz, boucle, runtime DirectInput ; les bancs de cadence ont pour fragments `Fréquence …`), `vibreur` (`vibreurs : Porsche…`, `chocs de roue`, Sebring), `aquaplanage` (`aquaplanage gradué`, `adhérence mouillée`, `pneus pluie`). Libellés complets : `RG_LIST=1`.

## Empreintes (`fingerprints/solver.json`)

88 entrées (22 par véhicule, 400 et 1 000 Hz) pour `2024_porsche_992_gt3_r`, `mercedes_amg_gt3`, `porsche_992_gt3_cup`, `indycar_2026_road` : toutes identiques au bit, inchangées. `révision du solveur` PASS. Empreinte native (Cup, Sebring, 20 000 pas) : `74881a6366c85633`, appel direct et export identiques.

Coût informatif par pas (empreinte, en parallèle donc bruité) : GT3 R 28,3 µs (400 Hz) / 24,9 (1 000) ; Mercedes 109,3 / 38,7 ; Cup 45,2 / 81,3 ; IndyCar 32,6 / 14,7.

## Résultats déterministes relevés

- Cinématique intégrée (Porsche) : égalité avec manifeste sans bloc, centre de roulis/anti-plongée, énergie 400/2 000 Hz, crémaillère (42,8 µs/pas) ; 4 000 pas à 2 000 Hz : 105,1 µs/pas roues guidées, 107,1 µs guide coulissant.
- Pneus pluie (verdicts de réglage, PASS) Porsche : I 50, R 30 m slick 0,806 g, pluie 1,033 g (+28 %) ; sec 1,662 vs 1,417 g (-14,7 %) ; 1,5 mm à 200 km/h λ slick 0,55, pluie 0,44 ; aquaplanage neuf 98 km/h, usé 92 km/h. Mercedes : 0,701/0,872 g (+24 %), sec 1,650/1,367 g (-17,1 %), mêmes λ et seuils.
- Vibreur Sebring (Porsche) : lacet max 0,10 à 0,25 rad/s selon réglage/vitesse, charge AR mini 0,00x sur vibreur, saturation AR 1,00 ; passe sur 6 réglages amortisseur/ressort.
- Adversaires parallèles : identiques au bit à la série (30 et 31 IA, dont hors route), 0 octet/lot à 4 travailleurs, défaillance au plus petit indice.

## Matrice de cadence (Porsche 992 GT3 R, Sebring, au repos)

| Mesure | 1 000 Hz | 2 000 Hz |
|---|---|---|
| Pilote Sebring, référence | 34,55 µs/pas, p99 0,1 ms, 0 abandon, 0 alloc | 29,66 µs/pas, p99 0,2 ms |
| Pilote Sebring, chargé | 41,68 µs/pas, p99 0,1 ms | 33,83 µs/pas, p99 0,1 ms |
| 31 adversaires, plat (budget lot) | 525,2 µs/lot, 52,5 % | 594,0 µs/lot, 59,4 % |
| 31 adversaires circuit, gomme+eau, réparti | non mesuré | 2 182,5 µs/lot, 218,3 % (série 1 pas) |
| 31 adversaires circuit, gomme+eau, en peloton | non mesuré | 1 608,6 µs/lot, 160,9 % |
| Temps réel solo | 1 000 Hz : p99 0,1 ms, max 0,806 ms, 0 abandon, 0 octet ; défaut 1 000,0 à 1 001,5 pas/s | 2 000 pas/s, lots 1 000/s, calcul 0,032 moy / 1,657 ms max, 0 abandonné |
| FFB | 360 envois/s (359 DirectInput simulé) | 1 000 envois/s, un par lot |

Aucun `AVERT`. Lecture : le peloton de 31 adversaires sur circuit mouillé dépasse le budget de lot à 2 000 Hz (160 à 218 %) même au repos ; série/parallèle : le mode « en peloton » est plus rapide que « réparti » (4 000 vs 3 999 pas parallèles). Pas de seuil dans ces contrôles : informatif, pas acceptation. Le coût de ce peloton sur le CPU de test est donc la base à battre pour la décision (prompt 02).

## Manques du harnais (à instrumenter, non mesurés)

- Pas de banc de cadence à 31 adversaires à 1 000 Hz sur circuit (le circuit n'est mesuré qu'à 2 000 Hz) ni solo à 2 000 Hz sec/mouillé comparés ; p50/p95 non produits (seul p99 pour le pilote) ; charge CPU en %, allocations GC hors « 0 octet » : non exposées.
- Fz, débattement, contact, hauteurs d'assiette, Fx/Fy/Mz, couple crémaillère, dérive à l'arrêt, états pneus : pas d'extraction à état fixe A/B sur GT3 R/Sebring et IndyCar/Road Atlanta ; seuls des agrégats de scénario sont affichés. Preuve : aucun scénario `RG_LIST` ne sort ces observables ; à instrumenter.
- Matrice des montes des quatre manifestes (chargement/montage) : non relancée dans ce prompt (hors des contrôles ciblés) ; les empreintes couvrent les 4 manifestes avec leur monte par défaut.
- AOT : non mesuré ; à lancer via `tools/native/run-bench.ps1`.
