# Chantier « Aéro : sillage, vol et calibrage » — contexte

Conception du plan : faits établis, constats, décisions. Jamais lu par un prompt. La demande d’origine est `docs/todo/evolution-modele-aero.md`.

## Faits établis (2026-12-11)

- Le modèle aéro couvre déjà : carrosserie 6 DDL avec polaire de lacet sur ±180°, éléments, carte de hauteurs avec roulis et braquage, décrochage à hystérésis (constantes distinctes), flexion, refroidissement, aéro active, dégâts et amortissement en rotation (`docs/aerodynamics.md`, `AerodynamicsModel`).
- `VehicleSimulator.Step(dt, command, AeroWake)` accepte un sillage global (`DragScale`, `DownforceScale`), mais **aucune session ne le calcule** : seuls `AeroScenarios` l’utilisent. En jeu, il n’y a ni aspiration ni air sale.
- Le vent à rafales existe (`Weather/WindModel`, `PhysicsSession.ConfigureWind`, `IWindReceiver.SetWind`), mais il est uniforme sur la piste : toutes les voitures reçoivent le même vecteur au même instant.
- La carrosserie n’a pas de polaire en tangage : l’appui « perd continûment » à forte incidence verticale, sans effort d’écoulement transversal. En saut ou à plat sur le toit, la chute n’est pas freinée par la surface vue de dessus.
- Les quatre voitures livrées ont une carte aéro ; aucune n’a d’aéro active.
- Méthodes publiques de données aéro déjà documentées : GLB, Vmax, carte synthétique, télémétrie, OpenFOAM (`docs/aerodynamics.md`, « Comment calculer… »).

## Fiche de cadrage

- **Symptôme** : peloton sans sillage, ni aspiration en ligne droite ni perte d’appui derrière une voiture.
- **Réussi si** : scénarios du contrat de sillage tenus (déficit, partage avant/arrière, air libre au bit près, coût), et en jeu à Sebring, GT3 R derrière un adversaire : gain de vitesse en aspiration dans la ligne droite et sous-virage ressenti en virage rapide en air sale ; IndyCar à Road Atlanta pour l’effet de sol en air sale.
- **Périmètre** : sillage avant/arrière, écoulement transversal et vol, vent advecté par voiture, calibrage séparateur aéro.
- **Hors périmètre** : aéroélasticité au-delà de la flexion actuelle, dégâts aéro (déjà couverts), carte de sillage CFD, aéro active des voitures livrées, réaction de l’IA à l’aspiration.

## Options du sillage

| Option | Verdict |
| --- | --- |
| Facteurs selon la distance, avec les deux échelles globales existantes | Écartée : pas de partage avant/arrière, pas de lien avec la traînée du meneur |
| **Sillage analytique auto-similaire lié à la traînée du meneur** | **Retenue** (choix de l’utilisateur, 2026-12-11) |
| Cartes de sillage CFD (OpenFOAM) | Écartée pour le temps réel : données lourdes ; peut plus tard alimenter les mêmes paramètres |

Fondement : le bilan de quantité de mouvement relie le déficit intégré du sillage à la traînée (`D = ρU² ∫ Δu/U dA` au premier ordre). Le sillage lointain d’un corps 3D s’élargit en `x^(1/3)` et son déficit central décroît en `x^(−2/3)` (Tennekes et Lumley, *A First Course in Turbulence* ; Schlichting, *Boundary-Layer Theory*). Plusieurs sillages se combinent en somme quadratique (règle de Katić, issue de l’éolien). La perte d’appui supplémentaire due à la turbulence est calée sur les chiffres publics de la FIA (perte d’appui en suivant une monoplace à 10 et 20 m, règlements 2021 et 2022).

## Écoulement transversal et vent

- Vol et ±180° en tangage : principe de l’écoulement transversal (Hoerner, *Fluid-Dynamic Drag*). La surface vue de dessus, relevée dans le GLB, et un coefficient de plaque d’environ 1,1 à 1,2 suffisent ; la polaire de lacet existante couvre déjà le plan horizontal.
- Vent : turbulence figée de Taylor, la rafale vue par une voiture est celle du point amont décalé de la projection de sa position sur la direction du vent moyen. Ce choix est peu coûteux et garde le modèle de rafales existant.

## Ordre des plans

Ordre retenu par l’utilisateur : 107 (décision commune, aéro comprise) → 108 (pilote GT3, aéro actuelle) → **110** → 109. La migration du parc calibre ainsi l’IndyCar et l’AMG sur l’aéro finale, et le calibrage aéro s’appuie sur la résistance au roulement et la raideur de pompage déjà fixées par 107 et 108.

## Pré-mortem

| Cause d’échec plausible | Parade |
| --- | --- |
| Air libre modifié par le nouveau code | Scénario au bit près solo et empreintes (prompts 01, 03, 04) |
| Coût du sillage à 32 voitures et 2 000 Hz | Calcul O(N²) borné, mesuré au banc ; sous-cadence prévue par le contrat si le seuil est dépassé (prompt 04) |
| Non-déterminisme en parallèle | Sillage calculé en phase série avant les adversaires, depuis l’état du pas précédent (prompt 04) |
| Sensibilité à la turbulence perçue comme effet synthétique | Paramètre physique documenté, valeur et source dans la fiche (prompt 07) |
| Traînée confondue avec la résistance au roulement en roue libre | Résistance au roulement figée par le pneu avant l’essai (contrat de calibrage) |
| Aspiration imperceptible en jeu | Recette chiffrée à Sebring (prompt 07, essai en jeu) |

## Décisions

- 2026-12-11 : sillage analytique lié à la traînée du meneur ; vent advecté par voiture ; écoulement transversal sans polaire de tangage ; ordre 107 → 108 → 110 → 109.
