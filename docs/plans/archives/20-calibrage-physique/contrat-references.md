# Contrat — bandes de référence

Lu par les prompts 01, 04, 05, 06, 07, 13, 08, 09. Le prompt 01 peut corriger une bande **seulement avec une source citée** (il remplace alors « est. » par la source) ; sans source, la bande provisoire reste. Il peut ajouter une ligne, pas renommer un identifiant.

Prompt 01 : aucune bande modifiée (pas de source nouvelle) ; sources détaillées dans `docs/calibration-references.md`, codées dans `CalibrationTargets.cs`.

Véhicules (`<véhicule>` = nom du dossier, partout dans le plan) : `2024_porsche_992_gt3_r` et `mercedes_amg_gt3` (classe `gt3`), `porsche_992_gt3_cup` (classe `cup`, sans ABS ni antipatinage).

## Format codé

`src/RacingGame.Physics.Headless/CalibrationTargets.cs`, `internal static class CalibrationTargets` :

- `internal readonly record struct Band(string Id, string Label, float Min, float Max, string Unit, string Source, string Group, bool Blocking)` ; `bool Contains(float v) => v >= Min && v <= Max`.
  - `Group` : `dry`, `wet` ou `qss` (colonne « Groupe » ci-dessous).
  - `Blocking` : vrai si la source ne commence pas par « est. », ou si la bande est un critère de la fiche de cadrage (W16). Seule une bande `Blocking` hors bloque le plan (prompt 09).
- `internal static string ClassOf(string vehicleFolder)` : `gt3` ou `cup` ; autre dossier : `ArgumentException`.
- `internal static IReadOnlyList<Band> For(string vehicleFolder)` : bandes D de la classe, bandes propres au véhicule, bandes W.
- `internal static readonly HashSet<(string Vehicle, string Id)> Informative` : vide jusqu'au prompt 09 ; une bande listée est affichée mais plus exigée par le scénario.
- Ligne affichée : `REF <Id> <Label> : <valeur> <Unit> [<Min> ; <Max>] <état> (<Source>)`, culture invariante, 3 chiffres significatifs. États : `OK`, `HORS` (bande `Blocking`), `HORS(est)` (les autres).

Définitions des mesures : `contrat-banc.md`. « Ratio » = mesure mouillée / même mesure sur le sec avec le slick, même voiture, même vitesse. « Freinage maximal » = pédale à fond avec ABS, freinage au seuil sans ABS.

## Sec, slick (groupe `dry`)

| Id | Mesure | GT3 min | GT3 max | Cup min | Cup max | Unité | Source |
|---|---|---|---|---|---|---|---|
| D1 | a_y max, rayon constant 40 m | 1,45 | 1,75 | 1,25 | 1,55 | g | est. classe |
| D2 | a_y max, vitesse constante 150 km/h | 1,65 | 2,05 | 1,40 | 1,80 | g | est. |
| D3 | décélération, freinage maximal à 220 km/h | 1,70 | 2,10 | 1,40 | 1,85 | g | est. (pics réels GT3 1,7–2,0 g) |
| D4 | décélération, freinage maximal à 80 km/h | 1,35 | 1,70 | 1,15 | 1,50 | g | est. |
| D5 | distance 200-0 km/h, freinage maximal | 82 | 95 | 95 | 115 | m | est. classe |
| D6 | gradient de sous-virage K, R 40 m | 0,3 | 1,5 | 0,3 | 1,5 | °/g | Milliken RCVD chap. 5 (voiture de course légèrement sous-vireuse), est. |
| D7 | K, vitesse constante 150 km/h | 0,2 | 1,5 | 0,2 | 1,5 | °/g | est. |
| D8 | échelon 100 km/h, 0,4 g : T90 lacet | 0,10 | 0,25 | 0,10 | 0,25 | s | ISO 7401, est. voiture de course |
| D9 | échelon : dépassement du lacet | 0 | 20 | 0 | 20 | % | est. |
| D10 | échelon : T90 a_y − T90 lacet | 0 | 0,15 | 0 | 0,15 | s | ISO 7401 (a_y suit le lacet), est. |

Bornes Cup provisoires : celles de la GT3 à l'échelle du grip (× 0,86) et de l'appui (× 0,83) du `SPECIFICATIONS.md` de la Cup.

## Propres au véhicule

| Id | Véhicule | Groupe | Mesure | Min | Max | Unité | Source |
|---|---|---|---|---|---|---|---|
| P1 | GT3 R | qss | QSS Imola, sec, slick | 99,0 | 103,0 | s | pole WEC 2024 102,365 s ; GTWC 2022 99,5–101 s |
| P2 | GT3 R | dry | vitesse de pointe | 260 | 275 | km/h | est. (BoP 416 kW) |
| M1 | Mercedes | qss | QSS Imola, sec, slick | 99,0 | 103,5 | s | est. (BoP voisine de la Porsche) |
| C1 | Cup | qss | QSS Imola Cup ÷ QSS Imola GT3 R mesuré (sec, slick) | 1,02 | 1,05 | — | Carrera Cup Deutschland 2024, qualification 1'43"7 ÷ pole GTWC Europe 1'40"3 = 1,034 |
| C2 | Cup | dry | vitesse de pointe | 270 | 295 | km/h | est. (375 kW, traînée réduite) |

La Mercedes garde aussi ses `PerformanceBands` existantes (`Program.cs` ~l.391), inchangées.

## Mouillé (les trois voitures, groupe `wet` sauf W12 et W13 : `qss`)

Hauteurs : H1 = 0,1 mm (humide), H2 = 0,5 mm (mouillé), H3 = 1,0 mm (très mouillé), H4 = 2,5 mm (détrempé). Ratio sur a_y max à vitesse constante 80 km/h (« lat ») et décélération au freinage maximal à 80 km/h (« frein »), sauf mention.

| Id | Pneu | Hauteur | Mesure | Min | Max | Source |
|---|---|---|---|---|---|---|
| W1 | slick | H1 | ratio lat et frein | 0,70 | 0,88 | est. ; Moore 1975 (film mince, zone d'adhésion conservée) |
| W2 | pluie | H1 | ratio lat et frein | 0,65 | 0,82 | est. |
| W3 | slick | H2 | ratio lat et frein | 0,40 | 0,60 | est. |
| W4 | pluie | H2 | ratio lat et frein | 0,60 | 0,78 | est. |
| W5 | slick | H3 | ratio lat et frein | 0,30 | 0,50 | est. |
| W6 | pluie | H3 | ratio lat et frein | 0,55 | 0,72 | est. |
| W7 | pluie | H4 | ratio lat et frein | 0,45 | 0,65 | est. |
| W8 | pluie | H2 | ratio frein 220 km/h ÷ ratio frein 80 km/h | 0,80 | 0,95 | Persson 2005, Moore 1975 (μ mouillé décroît avec la vitesse) |
| W9 | pluie | H3 | idem | 0,70 | 0,90 | idem |
| W10 | pluie | H4 | idem | 0,40 | 0,75 | Horne 1963 (aquaplanage partiel) |
| W11 | slick | H3 | ratio frein 150 km/h ÷ ratio frein 80 km/h | 0 | 0,70 | Horne 1963 |
| W12 | pluie | H3 | QSS Imola mouillé ÷ QSS Imola sec slick de la même voiture − 1 | 0,08 | 0,18 | est. (écarts publiés sec/pluie en GT3) |
| W13 | pluie | H4 | idem | 0,15 | 0,30 | est. |
| W14 | pluie | H3 | K, R 40 m | 0 | 2,5 | est. (reste sous-vireuse) |
| W15 | pluie | sec | ratio lat (pluie sur sec ÷ slick sur sec) | 0,75 | 0,90 | `docs/vehicle-calibration.md` (cible « − 10 % à − 25 % ») |
| W16 | pluie | H4 ÷ H2 | ratio lat H4 ÷ ratio lat H2, 80 km/h | 0,70 | 0,92 | fiche de cadrage (perte progressive avec la hauteur d'eau) ; bornes est. |

W16 existe parce que W4, W6 et W7 se recouvrent : sans elle, un modèle identique de 0,5 à 2,5 mm passerait toutes les bandes.
