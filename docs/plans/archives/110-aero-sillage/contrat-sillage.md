# Contrat — Sillage multi-voitures

Lu par les prompts 01, 02, 03, 04 et 07. Un prompt peut ajouter un membre, pas en renommer.

## Champ de sillage (fonction pure, `RacingGame.Physics`)

Repère monde ISO 8855, SI. Pour un meneur `j` connu par son état du **pas précédent** :

- `p_j` position du centre de masse, `a_j = v_j − vent` vitesse air (m/s), `ê = a_j / |a_j|`. Pas de sillage si `|a_j| < MinSpeedMps`.
- `A_j` = `body.areaM2` ; `SCx_j` = surface de traînée effective du pas précédent, `F_traînée / q` (m²), publiée par le solveur (voir « Solveur »).
- Pour un point d’échantillonnage `s` : `Δ = s − p_j`, `x = Δ · ê`, `r² = |Δ|² − x²`.
- `σ0 = WidthFactor · √A_j`, `x0 = VirtualOriginFactor · √A_j`, `σ(x) = σ0 (1 + x/x0)^(1/3)`.
- Déficit central `d_c(x) = SCx_j / (4π σ(x)²)` (bilan de quantité de mouvement, profil gaussien).
- `d_j(s) = smoothstep(0, OnsetMeters, x) · d_c(x) · exp(−r² / (2σ(x)²))` pour `0 < x ≤ RangeMeters`, sinon 0. `smoothstep(a, b, x) = t²(3 − 2t)`, `t = clamp((x − a)/(b − a), 0, 1)`.
- Combinaison : `d(s) = min(MaxDeficit, √(Σ_{j≠i} d_j(s)²))`.

`AeroWakeSettings` (record struct, défauts) : `WidthFactor` 0,5 ; `VirtualOriginFactor` 4 ; `OnsetMeters` 2 ; `RangeMeters` 150 ; `MaxDeficit` 0,9 ; `MinSpeedMps` 5. Seul `VirtualOriginFactor` est calibré (prompt 07) ; les scénarios passent leurs réglages explicitement.

Points d’échantillonnage du suiveur `i`, depuis son état du pas précédent : centre de l’essieu avant, centre de masse, centre de l’essieu arrière, à la hauteur du centre de masse.

## Cas numériques (`SCx` = 0,8 m², `A` = 2 m², réglages par défaut, ε = 1e-4)

| x (m) | r (m) | σ (m) | d |
| --- | --- | --- | --- |
| 10 | 0 | 0,99280 | 0,06459 |
| 20 | 0 | 1,17049 | 0,04647 |
| 20 | 1 | 1,17049 | 0,03226 |
| 40 | 0 | 1,41837 | 0,03164 |
| 100 | 0 | 1,87610 | 0,01809 |

Deux meneurs, l’un à x = 20, r = 0 et l’autre à x = 40, r = 0,5 : d = √(0,04647² + 0,02974²) = 0,05517. Point à x ≤ 0 ou au-delà de 150 m : 0 exactement.

## Contrat solveur

- `AeroWake` devient `AeroWake(float DragScale, float DownforceScale, float FrontDeficit = 0, float CenterDeficit = 0, float RearDeficit = 0)` ; `CleanAir` garde tous les déficits à 0. Validation : déficits dans [0, 0,9].
- Déficit d’un élément à l’abscisse caisse `x_e` : `d_e = lerp(d_arrière, d_avant, t)`, `t = clamp((x_e − x_essieu_arrière)/(x_essieu_avant − x_essieu_arrière), 0, 1)`.
- Pression : facteur `(1 − d)²` sur traînée, appui et effort latéral. Carrosserie : `d = CenterDeficit`.
- Turbulence : l’appui d’un élément est aussi multiplié par `max(0, 1 − s_e d_e)`, avec `s_e` = `elements[].wakeSensitivity`.
- Carte aéro : appui avant `L·b·(1 − d_av)²·(1 − s_av d_av)`, appui arrière `L·(1 − b)·(1 − d_ar)²·(1 − s_ar d_ar)`, traînée de la carte `(1 − d_c)²`. `s_av` et `s_ar` = `aeroMap.wakeSensitivityFront` et `wakeSensitivityRear`.
- Manifeste : `wakeSensitivity*` dans [0, 20], défaut 0. Schéma et validateur mis à jour.
- Cas : `d` = 0,04647 et `s_e` = 4 donnent un facteur d’appui de 0,74022 (ε = 1e-4).
- **Air libre** : tous les déficits nuls font sauter les multiplications (branche) ; résultat identique au bit près à l’existant, empreintes inchangées.
- Le solveur publie `VehicleStepResult.DragAreaM2` (m², `F_traînée / q` du pas, 0 sous 5 m/s), aussi en pas léger (`IVehicleStepSource`).

## Contrat session

- `PhysicsSession` calcule les sillages **en phase série**, au début de chaque pas, avant le joueur et les adversaires, depuis `_playerStep` et `_opponentResults` du pas précédent. Ordre fixe par indice : joueur puis adversaires.
- Tableaux préalloués à la composition (`AeroWake[]` par voiture, constantes par voiture : `A`, abscisses d’essieux). 0 allocation par pas.
- Sans adversaire : `CleanAir`, aucun calcul, résultat identique au bit près.
- Le pas léger reçoit le sillage par une surcharge de `IVehicleStepSource.Advance` ; l’ancienne signature passe `CleanAir`.
- Coût : `~` mesure informative de `ComputeWakes` pour 32 voitures. Au-delà de 10 µs par pas sur la machine de référence du plan 107, calcul en sous-cadence de 250 Hz (phase 0, indice de pas de la session), sillage retenu entre deux calculs.
- Rejeu et caches : politique de révision de la décision 107. Une grille multi-voitures existante change de résultat, une session solo non.
