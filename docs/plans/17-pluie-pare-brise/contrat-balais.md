# Contrat — eau poussée par les balais

Lu par les prompts 02 et 03. Un prompt peut ajouter, pas renommer. Fichier : `src/RacingGame.Physics/Presentation/WindscreenWater.cs` (après le prompt 01).

## État ajouté (tableaux alloués au constructeur)

- `_load[bladeCount]` : eau portée par la lame, de 0 à 1.
- `_direction[bladeCount]` : +1 si l'angle croît, −1 sinon ; +1 au départ ; inchangé si l'angle ne bouge pas.
- `_edge[bladeCount * 2]` : eau déposée hors course, côté `sweepMin` (indice 2b) et côté `sweepMax` (2b + 1), de 0 à 1.
- `_sinceWipe[bladeCount * sectors]` : temps depuis le dernier passage (s), de 0 à 10, 10 au départ.
- `Reset` remet le tout à l'état de départ.

## Règles, dans la boucle actuelle des balais

1. Avant le `MathF.Min` d'essuyage d'un secteur traversé : `_load[b]` += max(0, couverture − ResidualAfterWipe)·0,25, puis `_sinceWipe[k]` = 0. Borner `_load[b]` à 1 (le surplus est perdu).
2. Inversion du sens (signe de angle − angle précédent opposé à `_direction[b]`) : le côté est `sweepMax` si l'ancien sens était +1, sinon `sweepMin`. Faire `_edge[côté]` = min(1, `_edge[côté]` + `_load[b]`), puis `_load[b]` = 0 et changer `_direction[b]`.
3. Angle inchangé (balai garé) : `_load[b]` *= exp(−dt/2).
4. Pour chaque pas : `_sinceWipe` += dt (borné à 10) avant l'essuyage ; `_edge` *= exp(−dt/6) ; au-dessus de `BlowOffSpeedMps`, `_edge` −= 0,25·(vitesse/blow − 1)·dt (comme `_unswept`), borné à 0.
5. Remplissage par l'écoulement, après l'essuyage et le calcul de `_unswept` : pour chaque secteur, `_coverage[k]` += min(max(0, `_unswept` − `_coverage[k]`), |DropVelocityGlass|·`_unswept`·dt/0,6). Le film n'est pas touché.

## Lectures

- `ReadOnlySpan<float> SinceWipe(int blade)` : `_sectors` valeurs.
- `float BladeLoad(int blade)` et `float BladeDirection(int blade)` : 0 hors bornes.
- `float EdgeWater(int blade, bool maxSide)`.

`Coverage`, `UnsweptCoverage` et `WetnessUnderBlade` gardent leur définition.
