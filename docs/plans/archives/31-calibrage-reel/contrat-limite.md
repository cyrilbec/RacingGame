# Contrat — banc de limite (lisibilité du décrochage)

Lu par les prompts 06, 09, 11, 18. Un prompt peut ajouter, pas renommer.

Mesure ce qui rend la limite lisible : forme des courbes du pneu après le pic, allègement du volant avant la perte d'adhérence, progressivité et rattrapage du décrochage. Toutes les bandes ci-dessous partent en `estimate` (contrat-cibles) ; le prompt 04 cherche des sources, le prompt 11 les valide en jeu.

## Conventions

- Repère ISO 8855, unités SI ; angles affichés en degrés. α : dérive ; κ : glissement longitudinal ; Fz0 : `nominalLoadNewtons` de l'essieu.
- Pneu slick à température et pression de fonctionnement (milieu de la fenêtre du composé), surface `TarmacDry`, carrossage du manifeste, 100 km/h.
- Les efforts passent par le chemin du solveur (`BrushTireForceModel`, `BrushTireModel.Evaluate` l.27, `TrailShape` l.56, carcasse comprise). Aucune formule recopiée dans le banc.
- Couple au volant : couple physique de colonne calculé par `VehicleSimulator.Steering.cs`, avant tout traitement de `RacingGame.ForceFeedback`.

## Pneu isolé (essieu avant et essieu arrière, même bande)

Balayage α de 0 à 20° par pas de 0,25° à κ = 0, puis κ de 0 à 0,30 par pas de 0,005 à α = 0, à Fz0.

| Id | Mesure | Formule | Bande initiale |
|---|---|---|---|
| L1 | dérive au pic | α_pic = argmax Fy(α) | 5-9 ° |
| L2 | chute latérale | Fy(2·α_pic) / Fy(α_pic) | 0,88-0,98 |
| L3 | position du pic de Mz | argmax Mz(α) / α_pic | 0,35-0,65 |
| L4 | Mz résiduel au pic | Mz(α_pic) / max Mz | 0,05-0,45 |
| L5 | sensibilité à la charge | μy(1,5·Fz0) / μy(Fz0), μy = max Fy / Fz | 0,90-0,97 |
| L6 | glissement au pic | κ_pic = argmax Fx(κ) en traction | 0,07-0,14 |
| L7 | chute longitudinale | Fx(2·κ_pic) / Fx(κ_pic) | 0,85-0,97 |

## Voiture complète

| Id | Manœuvre | Mesure | Bande initiale |
|---|---|---|---|
| L8 | `HandlingBench.UndersteerConstantRadius` (l.22), R 80 m, vitesse croissante jusqu'à la perte ; couple de colonne lissé sur 0,5 s | a_y au maximum du couple / a_y max | 0,75-0,95 |
| L9 | même essai | couple à a_y max / couple maximal | 0,40-0,90 |
| L10 | `HandlingBench.UndersteerConstantSpeed` (l.49), 120 km/h, rampe de 10 °/s au volant | angle de volant entre « a_y = 0,95·a_y max » et « une dérive d'essieu = 2·α_pic » | 10-60 ° |
| L11 | `CalibrationScenarios.TrailBrake` (l.450) en boucle fermée (conducteur correcteur de `CAL_TRAIL_CLOSED`), 1,1 g, frein 0,3 | dérive arrière maximale | 0-8 ° |
| L12 | cercle R 40 m tenu à 0,9·a_y max, rapport dont le régime est le plus proche du couple maximal, gaz de l'équilibre à 70 % en 0,6 s, aides du manifeste, même conducteur correcteur | dérive arrière maximale ; lacet cumulé < 90° sinon mesure = 90 | 0-15 ° |

Sens physique visé : L3, L4, L8 et L9 font s'alléger le volant avant le pic de grip (chute de la chasse pneumatique : Pacejka, Tire and Vehicle Dynamics, chap. 1 et 3) ; L2, L7 et L10 donnent un plateau après le pic plutôt qu'une falaise ; L11 et L12 vérifient qu'un conducteur qui corrige rattrape la voiture.

## Sortie du banc

- `HandlingBench` gagne `TireLimit(...)` (L1-L7, par essieu) et `VehicleLimit(...)` (L8-L12), qui renvoient des structures de valeurs ; aucune assertion dans le banc.
- Contrôle : `RunTuned($"banc de limite : {id}", …)` pour les trois voitures, qui compare aux cibles du groupe `limit` et affiche une ligne par mesure : `L3 av 0,48 [0,35-0,65] OK`.
- Invariants (`Run`) : le banc est déterministe (deux exécutions identiques au bit) ; sur un pneu synthétique à courbe connue, `TireLimit` retrouve α_pic à 0,25° près.
