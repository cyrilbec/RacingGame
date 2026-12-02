# Références de calibrage (plan 20)

Bandes codées dans `src/RacingGame.Physics.Headless/CalibrationTargets.cs` ; contrat : `docs/plans/archives/20-calibrage-physique/contrat-references.md`. Une source « est. » est une estimation non sourcée. Aucune bande n'a été modifiée au prompt 01 : la recherche web n'a pas pu être menée (outil indisponible), donc aucun écart à la bande provisoire. Aucune URL n'est inventée : les sources sont citées par titre et organisme.

## Sec, slick, classes GT3 et Cup (groupe `dry`)

| Id | Mesure | GT3 | Cup | Unité | Source |
|---|---|---|---|---|---|
| D1 | a_y max, R 40 m | 1,45-1,75 | 1,25-1,55 | g | est. classe |
| D2 | a_y max, 150 km/h | 1,65-2,05 | 1,40-1,80 | g | est. |
| D3 | décélération, 220 km/h | 1,70-2,10 | 1,40-1,85 | g | est. (pics réels GT3 1,7-2,0 g, télémétrie Imola, `docs/vehicle-calibration.md`) |
| D4 | décélération, 80 km/h | 1,35-1,70 | 1,15-1,50 | g | est. |
| D5 | 200-0 km/h | 82-95 | 95-115 | m | est. classe |
| D6 | K, R 40 m | 0,3-1,5 | 0,3-1,5 | °/g | Milliken, Race Car Vehicle Dynamics, chap. 5 ; bornes est. |
| D7 | K, 150 km/h | 0,2-1,5 | 0,2-1,5 | °/g | est. |
| D8 | T90 lacet, échelon 0,4 g | 0,10-0,25 | 0,10-0,25 | s | ISO 7401 ; bornes est. |
| D9 | dépassement du lacet | 0-20 | 0-20 | % | est. |
| D10 | T90 a_y - T90 lacet | 0-0,15 | 0-0,15 | s | ISO 7401 ; bornes est. |

Bornes Cup : celles de la GT3 à l'échelle du grip (x 0,86) et de l'appui (x 0,83) du `SPECIFICATIONS.md` de la Cup.

## Propres au véhicule

| Id | Véhicule | Groupe | Bande | Unité | Source |
|---|---|---|---|---|---|
| P1 | GT3 R | qss | 99,0-103,0 | s | WEC Imola 2024, pole LMGT3 1:42,365 (Malykhin) ; GTWC Europe 2022, 1:39,5-1:41 (cités dans `docs/vehicle-calibration.md`) |
| P2 | GT3 R | dry | 260-275 | km/h | est. (BoP 416 kW) |
| M1 | Mercedes | qss | 99,0-103,5 | s | est. (BoP voisine de la Porsche) |
| C1 | Cup | qss | 1,02-1,05 (ratio) | - | Carrera Cup Deutschland 2024, qualification 1:43,7 / pole GTWC Europe 1:40,3 = 1,034 |
| C2 | Cup | dry | 270-295 | km/h | est. (375 kW, traînée réduite) |

## Mouillé (H1 0,1 mm, H2 0,5 mm, H3 1,0 mm, H4 2,5 mm)

| Id | Pneu | Hauteur | Mesure | Bande | Source |
|---|---|---|---|---|---|
| W1 | slick | H1 | ratio lat et frein | 0,70-0,88 | est. ; Moore 1975 |
| W2 | pluie | H1 | idem | 0,65-0,82 | est. |
| W3 | slick | H2 | idem | 0,40-0,60 | est. |
| W4 | pluie | H2 | idem | 0,60-0,78 | est. |
| W5 | slick | H3 | idem | 0,30-0,50 | est. |
| W6 | pluie | H3 | idem | 0,55-0,72 | est. |
| W7 | pluie | H4 | idem | 0,45-0,65 | est. |
| W8 | pluie | H2 | frein 220 / frein 80 km/h | 0,80-0,95 | Persson 2005 ; Moore 1975 |
| W9 | pluie | H3 | idem | 0,70-0,90 | idem |
| W10 | pluie | H4 | idem | 0,40-0,75 | Horne 1963 (aquaplanage partiel) |
| W11 | slick | H3 | frein 150 / frein 80 km/h | 0-0,70 | Horne 1963 |
| W12 | pluie | H3 | QSS mouillé / QSS sec - 1 | 0,08-0,18 | est. |
| W13 | pluie | H4 | idem | 0,15-0,30 | est. |
| W14 | pluie | H3 | K, R 40 m (°/g) | 0-2,5 | est. |
| W15 | pluie | sec | lat pluie / slick | 0,75-0,90 | `docs/vehicle-calibration.md` (cible -10 % à -25 %) |
| W16 | pluie | H4 / H2 | ratio lat H4 / ratio lat H2 | 0,70-0,92 | fiche de cadrage ; bornes est. |

Prompt 17 (plan 31) : recherche web sur le rapport mouillé / sec d'un slick et d'un pneu pluie de compétition et sur l'aquaplanage (Horne et Dreher ; études sur slicks à 1-3 mm d'eau, par exemple Fichtinger et al., Obuda University) : résultats qualitatifs (le frottement chute avec la hauteur d'eau, vitesse d'aquaplanage en racine de la pression de gonflage), aucun rapport chiffré de compétition ; les bandes W estimées restent `estimate`, aucune modifiée.

Références citées sans URL vérifiée : Moore, The Friction of Pneumatic Tyres (1975) ; Persson et al., 2005 (frottement du caoutchouc sur surface mouillée) ; Horne et Dreher, NASA, 1963 (aquaplanage) ; Milliken, Race Car Vehicle Dynamics ; ISO 4138, ISO 7401.

## Constante d'eau `WetnessReferenceMeters` (H0)

Valeur finale : 0,28 mm (0,15 mm avant le plan 20, [0,15 ; 2] mm autorisé). Raison : le balayage de `mesures-depart.md` (GT3 R, `--wetness-ref-mm`) donne W16 = 0,975 à 0,15 mm (w saturé dès 0,5 mm, perte H4 / H2 nulle) et 0,824 à 0,5 mm ; entre les deux, 0,28 mm garde W16 dans [0,70 ; 0,92] (0,91 après calage) et donne w(H1) = 0,30, nécessaire pour W1 (slick à 0,1 mm, ratio lat 0,872 ≤ 0,88 ; 0,92 à 0,5 mm) avec un rapport pluie / slick mouillé de 1,445 (« pneus pluie » : 1,4 ± 0,05). Ordre de grandeur : la macrotexture de l'asphalte de piste est de 0,3 à 1 mm, l'eau qui la remplit sans la submerger fixe la transition humide / mouillé (Moore 1975, non vérifié ici) ; w = 1 - exp(-h / H0) atteint 63 % à 0,28 mm, 97 % à 1 mm, 100 % à 2,5 mm. H0 est lue aussi par l'IA (`WetGripField`) et le shader de piste (`RubberOverlay`).

## Écarts à la bande provisoire

Aucun.
