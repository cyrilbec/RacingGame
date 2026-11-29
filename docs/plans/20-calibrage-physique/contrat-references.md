# Contrat — bandes de référence

Lu par les prompts 01, 05, 06, 07, 08, 09. Le prompt 01 peut corriger une bande **seulement avec une source citée** (il remplace alors « est. » par la source) ; sans source, la bande provisoire reste. Il peut ajouter une ligne, pas renommer un identifiant.

## Format codé

`src/RacingGame.Physics.Headless/CalibrationTargets.cs`, `internal static class CalibrationTargets` :

- `internal readonly record struct Band(string Id, string Label, float Min, float Max, string Unit, string Source)` ; `bool Contains(float v) => v >= Min && v <= Max`.
- `internal static IReadOnlyList<Band> For(string vehicleFolder)` : bandes communes GT3 plus bandes propres au véhicule (`2024_porsche_992_gt3_r`, `mercedes_amg_gt3`).
- Ligne affichée : `REF <Id> <Label> : <valeur> <Unit> [<Min> ; <Max>] OK|HORS (<Source>)`, culture invariante, 3 chiffres significatifs.

Définitions des mesures : `contrat-banc.md`. « Ratio » = mesure mouillée / même mesure sur le sec avec le slick, même voiture, même vitesse.

## Sec, slick, GT3 (les deux voitures)

| Id | Mesure | Min | Max | Unité | Source |
|---|---|---|---|---|---|
| D1 | a_y max, rayon constant 40 m | 1,45 | 1,75 | g | est. classe GT3 |
| D2 | a_y max, vitesse constante 150 km/h | 1,65 | 2,05 | g | est. |
| D3 | décélération ABS à 220 km/h | 1,70 | 2,10 | g | est. (pics réels 1,7–2,0 g) |
| D4 | décélération ABS à 80 km/h | 1,35 | 1,70 | g | est. |
| D5 | distance 200-0 km/h | 82 | 95 | m | est. classe GT3 |
| D6 | gradient de sous-virage K, R 40 m | 0,3 | 1,5 | °/g | Milliken RCVD chap. 5 (voiture de course légèrement sous-vireuse), est. |
| D7 | K, vitesse constante 150 km/h | 0,2 | 1,5 | °/g | est. |
| D8 | échelon 100 km/h, 0,4 g : T90 lacet | 0,10 | 0,25 | s | ISO 7401, est. voiture de course |
| D9 | échelon : dépassement du lacet | 0 | 20 | % | est. |
| D10 | échelon : T90 a_y − T90 lacet | 0 | 0,15 | s | ISO 7401 (a_y suit le lacet), est. |

## Propres au véhicule

| Id | Véhicule | Mesure | Min | Max | Unité | Source |
|---|---|---|---|---|---|---|
| P1 | Porsche | QSS Imola, sec, slick | 99,0 | 103,0 | s | pole WEC 2024 102,365 s ; GTWC 2022 99,5–101 s |
| P2 | Porsche | vitesse de pointe | 260 | 275 | km/h | est. (BoP 416 kW) |
| M1 | Mercedes | QSS Imola, sec, slick | 99,0 | 103,5 | s | est. (BoP voisine de la Porsche) |

La Mercedes garde aussi ses `PerformanceBands` existantes (`Program.cs` ~l.362), inchangées.

## Mouillé (les deux voitures)

Hauteurs : H1 = 0,1 mm (humide), H2 = 0,5 mm (mouillé), H3 = 1,0 mm (très mouillé), H4 = 2,5 mm (détrempé). Ratio sur a_y max à vitesse constante 80 km/h (« lat ») et décélération ABS à 80 km/h (« frein »), sauf mention.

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
| W12 | pluie | H3 | QSS Imola ÷ P1/M1 mesuré − 1 | 0,08 | 0,18 | est. (écarts publiés sec/pluie en GT3) |
| W13 | pluie | H4 | idem | 0,15 | 0,30 | est. |
| W14 | pluie | H3 | K, R 40 m | 0 | 2,5 | est. (reste sous-vireuse) |
| W15 | pluie | sec | ratio lat (pluie sur sec ÷ slick sur sec) | 0,75 | 0,90 | `docs/vehicle-calibration.md` (cible « − 10 % à − 25 % ») |
