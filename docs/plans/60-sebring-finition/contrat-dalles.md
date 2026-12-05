# Contrat — joints de dalles béton

Lu par les prompts 08, 09, 10, 26. Un prompt peut ajouter, pas renommer.

## `content/stages/<id>/slabs.json` (facultatif, suivi par git)

```json
{"schemaVersion":1,"relaxMeters":2.0,"joints":[{"id":"j0001","stepMeters":0.004,"points":[[10.0,5.0],[10.0,15.0]]}]}
```

`points` : trace du joint, repère physique ISO (X, Y horizontaux), 2 au moins, espacés de 1 m au plus. La normale `n = (-ty, tx)` pointe dans le sens de roulage (le générateur ordonne les points pour cela). Bornes (sinon `InvalidDataException`) : `relaxMeters` 0,5 à 5 ; `|stepMeters|` ≤ 0,02 ; valeurs finies.

## Formules

- `d` : écart signé au joint le long de `n` ; `t` : abscisse le long de la trace ; `Len` sa longueur ; Δ = `stepMeters`, R = `relaxMeters`.
- Profil ponctuel : `h(d) = Δ·(1 − d/R)` si `0 < d < R`, sinon 0.
- Primitive : `H(d) = 0` si d ≤ 0 ; `Δ·(d − d²/(2R))` si 0 < d < R ; `Δ·R/2` sinon.
- Empreinte `2a × 2w`, θ angle entre cap et `n` : `q = a·|cos θ| + w·|sin θ|`.
- `hm = (H(d+q) − H(d−q))/(2q)` ; pente `g = (h(d+q) − h(d−q))/(2q)`. Si `q < 1e-6` : `hm = h(d)`, `g = −Δ/R` si 0 < d < R, sinon 0.
- Bouts : `e = S(t/0,3)·S((Len−t)/0,3)`, S = smoothstep borné ; hors `[0 ; Len]` : rien.
- Sortie d'un joint : `e·hm`, `e·g`. Plusieurs joints : somme des hauteurs et des vecteurs `g·n`.

## Valeurs de référence (Δ 0,004 ; R 2 ; a 0,10 ; w 0,12 ; joint droit `Len` 10, t = 5 ; tolérance 1e-6 m, pente 1e-5)

| Cas | Hauteur | Pente |
|---|---|---|
| cap = n, d −0,2 | 0 | 0 |
| cap = n, d 0 | 0,0019500 | 0,019000 |
| cap = n, d 0,15 | 0,0037000 | −0,002000 |
| cap = n, d 1,0 | 0,0020000 | −0,002000 |
| cap = n, d 2,5 | 0 | 0 |
| a = w = 0, d 1,0 | 0,0020000 | −0,002000 |
| cap ⟂ n, d 0 | 0,0019400 | 0,015667 |
| cap = n, d 1,0, t 0,15 | 0,0010000 | −0,001000 |
| Δ −0,004, cap = n, d 1,0 | −0,0020000 | 0,002000 |

## API (`RacingGame.Physics.Track`)

`SlabJointDefinition(string Id, float StepMeters, float[][] Points)`, `SlabsDefinition(int SchemaVersion, float RelaxMeters, SlabJointDefinition[] Joints)` ; `sealed class SlabJointField(SlabsDefinition definition)` ; `bool TrySample(Vector2 positionXY, Vector2 headingXY, float halfLength, float halfWidth, out SlabJointSample sample)` avec `SlabJointSample(float HeightMeters, Vector2 SlopeXY)` ; index en grille de 2 m, 0 allocation ; `interface ITrackSlabJoints { SlabJointField? SlabJoints { get; } }` porté par `ImportedTrack`, chargé par `StagePackage.Load`.

## Application au solveur

Au même endroit que les dents (fin de `TrySampleTireContact`, les deux branches) : hauteur ajoutée à `surface.HeightMeters` ; `n' = normalize(n − n.Z·(SlopeXY, 0))`. Sans `slabs.json` : identique au bit. Rugosité existante inchangée. Aucun joint sur les contacts de caisse.

## Relevé et amplitude

- Joints lus dans la texture de base des matériaux béton (lignes sombres en UV, reportées sur les triangles), gardés s'ils coupent la route à plus de 45° de sa tangente.
- Avant de choisir Δ : saut médian de `terrain.bin` à travers les joints (±0,3 m, pente retirée). Moins de 2 mm : `stepMeters` tiré dans ±[2 ; 4] mm (graine 20261205). Sinon le maillage porte déjà les marches : tirage ±[1 ; 2] mm.
