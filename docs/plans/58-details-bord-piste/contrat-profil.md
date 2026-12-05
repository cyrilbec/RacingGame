# Contrat — profil des dents de vibreur

Lu par les prompts 02, 03, 04, 05, 11. Un prompt peut ajouter, pas renommer.

## `content/stages/<id>/kerbs.json` (facultatif, suivi par git)

```json
{"schemaVersion":1,"strips":[{"id":"s1000a","halfWidthMeters":0.45,"pitchMeters":0.30,
 "heightMeters":0.008,"phaseMeters":0.0,"points":[[10.0,5.0],[11.0,5.0]]}]}
```

`points` : axe de la bande, repère physique ISO (X, Y horizontaux, mètres), au moins 2, espacés de 1 m au plus. `s` : longueur horizontale cumulée depuis le premier point, `Len` la longueur totale. `d` : écart latéral signé, positif à gauche du sens de la bande, normale `n = (-ty, tx)` pour la tangente `t`.
Bornes (sinon `InvalidDataException`) : pas 0,05 à 2 ; hauteur 0 à 0,05 ; demi-largeur ]0 ; 3] ; valeurs finies.

## Formules (λ pas, H hauteur, φ phase, W demi-largeur)

- Profil ponctuel (visuel) : `h(s) = H·(1 − cos(2π(s+φ)/λ))/2`, toujours ≥ 0, ajouté à la surface existante.
- `sinc(x) = sin(πx)/(πx)`, `sinc(0) = 1`. Empreinte : rectangle `2a × 2w` orienté par le cap, θ angle entre cap et `t`.
- `k = sinc(2a·|cos θ|/λ) · sinc(2w·|sin θ|/λ)` (peut être négatif).
- `hm(s) = H/2·(1 − k·cos(2π(s+φ)/λ))` ; pente `g(s) = H·k·(π/λ)·sin(2π(s+φ)/λ)`.
- Bouts : `e(s) = S(s/λ)·S((Len−s)/λ)`, `S(x)` = smoothstep de x borné à [0, 1] (`x²(3−2x)`).
- Couverture latérale : `q = a·|sin θ| + w·|cos θ|` ; `c = borne((min(d+q, W) − max(d−q, −W))/(2q), 0, 1)` ; si `q < 1e-6` : `c = |d| ≤ W ? 1 : 0`.
- Sortie : hauteur `c·e·hm(s)`, pente `c·e·g(s)` (dérivées de `c` et `e` négligées).
- Recherche : segment le plus proche, projection bornée au segment ; avant `s = 0` ou après `Len` : rien. Plusieurs bandes : couverture maximale, puis `|d|` minimal.

## Valeurs de référence (λ 0,30 ; H 0,008 ; φ 0 ; W 0,45 ; bande droite `Len` 10 ; a 0,10 ; w 0,12 ; tolérance 1e-6 m, pente 1e-5)

| Cas | Hauteur | Pente |
|---|---|---|
| aligné, d 0, s 1,50 | 0,0023460 | 0 |
| aligné, d 0, s 1,575 | 0,0040000 | 0,034641 |
| aligné, d 0, s 1,65 | 0,0056540 | 0 |
| a = w = 0, s 1,65 | 0,0080000 | 0 |
| aligné, d 0,45, s 1,65 (c 0,5) | 0,0028270 | 0 |
| aligné, d 0,57 | 0 (c 0) | 0 |
| aligné, d 0, s 0,15 (e 0,5) | 0,0028270 | 0 |
| cap perpendiculaire, d 0, s 1,65 | 0,0049355 | 0 |

## API C# (`RacingGame.Physics.Track`)

- `KerbStripDefinition(string Id, float HalfWidthMeters, float PitchMeters, float HeightMeters, float PhaseMeters, float[][] Points)`, `KerbTeethDefinition(int SchemaVersion, KerbStripDefinition[] Strips)` : records.
- `sealed class KerbTeethField(KerbStripDefinition[] strips)` ; `bool TrySample(Vector2 positionXY, Vector2 headingXY, float halfLength, float halfWidth, out KerbTeethSample sample)` ; index en grille construit au constructeur, 0 allocation à la requête.
- `readonly record struct KerbTeethSample(float HeightMeters, float Slope, Vector2 AlongXY, float Coverage)` ; faux si couverture nulle.
- `interface ITrackKerbTeeth { KerbTeethField? KerbTeeth { get; } }`, porté par `ImportedTrack`.

## Application dans le solveur

- Référence concrète lue par `SetTrackQuery` (`trackQuery is ITrackKerbTeeth`), comme `ITireContactPolicy`.
- À la fin de `TrySampleTireContact` (les deux branches) : un seul échantillon au centre, cap horizontal de la roue, `a`/`w` = demi-empreinte (0 sans bande de roulement). Hauteur ajoutée à `surface.HeightMeters` ; normale `n' = normalize(n − n.Z·pente·(AlongXY, 0))`.
- Couverture mémorisée par roue (comme `_wheelRoad`) ; la rugosité sinus existante est multipliée par `(1 − couverture)`.
- Sans `kerbs.json` : résultat identique au bit. Aucune dent sur les contacts de caisse.
