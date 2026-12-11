# Décision — architecture de la physique, cadence et contrats (plan 107, prompt 02)

Décision prise le 2026-12-11 à partir de [reference.md](reference.md) (mesures du solveur historique) et de [conception.md](conception.md) (réponse au prompt de conception). Les contrats techniques ci-dessous sont figés et joints aux prompts des plans 108 et 109.

## Décision d'architecture

**Extension structurée** du solveur actuel : tables cinématiques et travaux virtuels conservés, pneu à brosse analytique conservé, adhérence statique remplacée par des états de carcasse, ajouts bornés (trains liés, pompage, compliance, thermique à couches), mode historique conservé au bit près. L'utilisateur n'a pas tranché cette option explicitement : elle est retenue parce qu'elle est la recommandation de la conception et la seule dont le retour arrière est gratuit ; elle reste révisable à la finalisation du plan 107 (prompt 03) si un contrat se révèle intenable.

| Critère | Extension structurée (retenue) | Nouveau couple écrit de zéro | Référence multicorps (Chrono) |
| --- | --- | --- | --- |
| Fidélité | Trajectoire de roue, carrossage, pincement, anti émergents ; carcasse valide à l'arrêt | Équivalente, après réécriture complète | Élevée (inertie des bras, silentblocs) |
| Données publiques | Cotes, BoP, étiquette pneu, Pacejka/NBS : suffisantes (contrat de calibrage) | Mêmes données, plus de paramètres à identifier | Masses de bras et raideurs de silentblocs rarement publiques |
| Temps réel | 25 à 40 µs par pas et par voiture, 0 allocation | Inconnu, à mesurer ; risque de régression sur 31 adversaires | Contraintes itératives : hors budget |
| Réversibilité | Bloc de manifeste absent = historique ; bascule par voiture | Idem, mais deux solveurs complets à maintenir | Hors ligne seulement |
| Verdict | Retenue | Écartée (coût sans gain mesurable) | Référence hors ligne (bancs virtuels, comparaison d'identifiabilité) |

## Décisions de l'utilisateur

| # | Décision | Chiffres à l'appui | Contrat |
| --- | --- | --- | --- |
| 1 | Cadence : joueur à 1 000 Hz, adversaires à 550 Hz | Peloton de 31 sur circuit mouillé à 2 000 Hz : 161 à 218 % du budget de lot (reference.md). Coût par pas et par adversaire 26 à 35 µs. À 550 Hz : 17,05 adversaires par tick (16 à 18), soit 0,44 à 0,60 ms en série, 0,15 à 0,25 ms avec 2 travailleurs | [C2](contrat-etat-cadence.md) |
| 2 | États de carcasse à la place de l'adhérence statique | Coût estimé ±0,5 µs ; `staticGripMultiplier`, mélange 0,25–0,75 m/s et relaxation en distance retirés du mode nouveau | [C4](contrat-tangent-ffb.md) |
| 3 | Thermique, usure, plats et salissure à 250 Hz | Thermique actuelle 6,9 µs par pas et par voiture ; −4 µs estimés à 1/4 | [C2](contrat-etat-cadence.md), [C5](contrat-phenomenes.md) |
| 4 | Recette en pente à Road Atlanta, stations 2 450 à 2 480 m | Pente moyenne +6,7 % (route.json, courbure maximale 0,002 m⁻¹) ; Sebring est plat | [C2](contrat-etat-cadence.md), [C4](contrat-tangent-ffb.md) |
| 5 | Points durs de l'IndyCar : photos, modèles 3D, plans de règlement ; incertitude consignée | Seule voiture sans bloc `kinematics` | [C6](contrat-calibrage.md) |

Précisions qui lèvent les ambiguïtés de la décision 1 :

- 550 Hz s'applique aux adversaires **du nouveau mode**. Un adversaire historique garde le pas du joueur (bits inchangés). La fréquence d'un adversaire est `min(550, fréquence du joueur)`.
- Le joueur reste à 1 000 Hz par défaut. 2 000 Hz reste sélectionnable (solo, énergie, stabilité) mais n'est plus un critère d'acceptation du peloton.
- Nombre de travailleurs inchangé (`DefaultOpponentWorkers` = `clamp(P/2 − 2, 0, 6)`, soit 2 sur 8 processeurs logiques). Machine minimale pour 31 adversaires : 8 processeurs logiques ; en dessous, la grille est limitée à 24 adversaires (série : 24 × 0,55 × 45 µs ≈ 0,6 ms par tick).

## Repris, adapté, remplacé, avec scénario

Les identifiants de cas (V, T, C, P, K) sont définis dans les contrats ; les familles de scénarios existent déjà ou sont créées par les prompts 01 des plans 108 et 109.

| Phénomène | Sort | Scénario existant ou famille | Cas du contrat |
| --- | --- | --- | --- |
| Tables de cinématique, travaux virtuels | Repris, nouveaux producteurs (109) | cinématique intégrée | V2, K1 |
| Roue coulissante | Reprise (mode historique) | Empreinte du solveur | H1 |
| Intégration de la roue non suspendue | Adaptée (linéairement implicite) | vibreurs, énergie passive | V1 à V4 |
| Pompage, roulis, barre, butée | Ajoutés | à créer (109-01) | V5, V6 |
| Trains liés, compliance | Ajoutés | à créer (109-01) | K2 à K4, T4 |
| Brosse combinée, post-pic, sensibilité à la charge | Reprise, `α*` et `κ*` dérivés | glissement combiné | T5, T6 |
| Adhérence statique, relaxation | Remplacées par la carcasse | arrêt, carcasse | T1 à T3 |
| Thermique, pression | Adaptée (couches, gaz, météo, 250 Hz) | thermique | P1 à P3 |
| Usure, plats, salissure, émissions | Reprises à 250 Hz | usure, plats, émissions | P4 |
| Eau, aquaplanage | Adaptés (sculptures) | aquaplanage, pluie | P5 |
| Sol meuble | Adapté (cisaillement) | sol | P6 |
| FFB par travail virtuel, assistance | Repris, assistance par courbe | FfbPhysics, FfbPurity, SteeringRack | T7, T8 |
| Aéro (hauteurs, assiette) | Repris, lecture de la pose de début de pas | aéro, 110 | V7 |
| Peloton | Adapté (550 Hz) | adversaires : charge, parallèles | S1 à S3 |

## Aéro du plan 110

Validé tel quel : sillage analytique lié à la traînée du meneur, écoulement transversal, vent advecté. Ordre 107 → 108 → 110 → 109 conservé. Les essais A1 à A6 de `docs/plans/110-aero-sillage/contrat-calibrage-aero.md` entrent dans [C6](contrat-calibrage.md) ; la résistance au roulement du pneu est figée avant A1, la raideur de pompage et les hauteurs statiques avant A3. Le pilote 108 utilise l'aéro actuelle ; l'assiette sous appui avec le sillage est vérifiée au plan 109 (étape 3 du contrat de parc).

## Pré-mortem, avec essai d'acceptation

| Risque | Essai |
| --- | --- |
| Double comptage des efforts au moyeu | C4 T7 (couple colonne par travail virtuel, une seule contribution), K4 |
| Interaction compliance et carcasse | T4 : gain `C_α/(1+C_t C_α)` à 1 % ; aucun état partagé |
| Données non identifiables | C6 : paramètre sans essai unique refusé au chargement du manifeste |
| Rejeux et caches invalidés | C1 H2 à H6 : signature de modèle, refus explicite |
| Banc solo trop favorable | S2, S3 : peloton de 31 à 550 Hz sur circuit mouillé |
| Instabilité verticale | V3 : facteur d'amplitude `1/√(1+(ω dt)²)` à 400, 1 000 et 2 000 Hz |

## Contrats techniques figés

1. [C1 Chargement, versions, rejeu](contrat-chargement.md)
2. [C2 États, Reset, ordre du pas, cadence](contrat-etat-cadence.md)
3. [C3 Verticale et aéro](contrat-vertical-aero.md)
4. [C4 Tangent et retour de force](contrat-tangent-ffb.md)
5. [C5 Phénomènes étendus](contrat-phenomenes.md)
6. [C6 Calibrage séparateur](contrat-calibrage.md)

Jointure : prompts 108-01 à 108-09 et 109-01 à 109-12 citent les contrats utiles sous leur ligne `Contrats à lire`.

## Rejouer les essais

- Historique : `RG_ONLY="Empreinte du solveur|révision du solveur|pas léger"` (empreintes `fingerprints/solver.json` inchangées, `SolverRevision.Current` = 10).
- Mesures de référence : commandes de [reference.md](reference.md).
- Cas des contrats : un scénario par identifiant, libellé `physique : <identifiant> …`, exécutés par `RG_ONLY="physique : "`. Nouveau mode : empreintes dans `fingerprints/solver-m1.json`, séparées de `solver.json`.

## Points ouverts consignés

- Incertitude de départ des points durs de l'IndyCar : ±10 mm par coordonnée (hypothèse, à confirmer par le prompt 05 du plan 109 contre les gains de carrossage publiés).
- Publication des adversaires à 550 Hz : maintien du dernier état (pas d'extrapolation) ; écart de position au plus `v × 2 ms` (0,16 m à 80 m/s) ; à confirmer à la recette en jeu du prompt 06 du plan 108.
- Mesures AOT et p50/p95/charge CPU/allocations GC : à instrumenter (reference.md) ; échéances dans C2.
