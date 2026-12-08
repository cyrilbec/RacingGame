# Contrat — trafic et comportement en course

Lu par les prompts 07, 08, 09, 10. Un prompt peut ajouter, pas renommer.

## Instantané (`src/RacingGame.Session/Race/TrafficSnapshot.cs`)

- `public readonly record struct TrafficCar(Vector3 PositionMeters, Vector3 VelocityMps, float HeadingRad, float StationMeters, float LateralMeters, float LengthMeters, float WidthMeters, float LongitudinalAccelMps2, byte Flags)` ; `Flags` : 1 actif, 2 arrivé, 4 abandon. `LateralMeters` positif à gauche de l'axe de la route.
- `public sealed class TrafficSnapshot` : `int Count`, `ReadOnlySpan<TrafficCar> Cars`, `float LoopLengthMeters` (0 si ouvert), `RacePhase Phase`, `double GreenSeconds`, `double SimulatedSeconds`. Rempli une fois par pas, **au début** de `AdvanceCore`, à partir des états du pas précédent (stations du `RaceTracker`), sans allocation ; lu seulement pendant le pas.
- `DriverObservation` gagne `TrafficSnapshot? Traffic = null, int CarIndex = -1`. Joueur : `CarIndex 0` ; adversaire `i` : `i + 1`. Sans adversaire, `Traffic` est null.

## Couche tactique (`src/RacingGame.AI/RaceCraft.cs`, `LaneProfiles.cs`)

- **Couloirs** : `LaneProfiles` calcule au constructeur les profils de vitesse (`SpeedProfile.ComputeInto`) de la ligne décalée de `d ∈ {−4, −2, 0, +2, +4}` m (décalage relatif à la ligne apprise, borné au couloir moins la demi-largeur de la voiture). Vitesse cible à un décalage quelconque : interpolation linéaire entre les deux couloirs voisins.
- **Décision** toutes les 0,05 s de temps simulé (cumul de `DeltaSeconds`) : candidats `d` de −4 à +4 m par 0,5 m, bornés. Coût `J(d) = Δt_ligne(d) + 2 · Σ_j risque_j(d) + 0,05 · |d − d_courant| / 1 m`, où `Δt_ligne` = perte de temps sur 200 m devant (Σ (1/v_d − 1/v_0)·Δs) et `risque_j = max(0, 1 − TTC_j / 3 s)` pour une voiture `j` devant dont l'emprise latérale (largeurs + 0,5 m) recouvre `d`, `TTC = écart / vitesse de rapprochement` (∞ si ≤ 0). Changement seulement si le gain dépasse 0,15 (hystérésis).
- **Largeur de voiture** (contrainte dure) : une voiture `j` à moins d'une longueur (chevauchement longitudinal) interdit les `d` dont l'emprise recouvre la sienne ; l'IA garde au moins une largeur de voiture à l'autre jusqu'à la sortie du virage.
- **Défense** : voiture derrière à moins de 0,8 s qui se rapproche et virage à moins de 250 m : un seul déplacement vers l'intérieur (≤ 2 m) par ligne droite, interdit si l'autre chevauche déjà ; probabilité `Aggression`.
- **Suivi** : `v_cap = v_j + (écart − v · MinTimeGapSeconds) / 1 s` pour la voiture devant dans l'emprise ; si elle freine (< −3 m/s²), `v_cap ≤ v_j`. Vitesse cible = min(profil du couloir, `v_cap`).
- **Transition latérale** : décalage visé limité à 0,06 m par mètre parcouru.
- **Départ** : avant le vert, frein 1 ; après le vert + `ReactionSeconds`, lancement ; sur les 300 premiers mètres, `MinTimeGapSeconds × 1,5` et décalage visé partant de la colonne de grille vers 0.
- Déterminisme : aucune lecture hors de l'observation ; ordre de calcul fixe ; résultat identique en séquentiel et en parallèle.
