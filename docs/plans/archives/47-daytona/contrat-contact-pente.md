# Contrat — patch de pneu sur un dévers

Lu par les prompts 03, 04 et 05. Repère monde : Z vers le haut, mètres.

## Interface

- `public interface ITireContactPolicy { bool TirePatchFollowsSlope { get; } }`, fichier `src/RacingGame.Physics/Track/ITireContactPolicy.cs`. `ImportedTrack` l'implémente ; `ImportedTrack.Read` reçoit un dernier paramètre `bool tirePatchFollowsSlope = false`.
- `StagePackage` : `public bool TirePatchFollowsSlope { get; init; }` (clé JSON `tirePatchFollowsSlope`), transmis à `ImportedTrack.Read`.
- `VehicleSimulator.SetTrackQuery` mémorise `_tirePatchFollowsSlope = track is ITireContactPolicy { TirePatchFollowsSlope: true }`.
- Sonde de test : `internal bool ProbeTireContact(Vector3 center, Vector3 wheelForward, bool frontAxle, out float heightMeters, out Vector3 normal)`, qui appelle `TrySampleTireContact` avec un patch vide et `sampleTread: true`.

## Algorithme (dans `TrySampleTireContact`)

L'échantillon 0 (centre) est interrogé le premier. Drapeau actif : si sa requête réussit et que sa normale normalisée `n` vérifie `n.Z > 0.5`, on garde `n` comme plan tangent. Pour chaque autre point de décalage `d = offsets[i]` :

`slopeRise = −(n.X·d.X + n.Y·d.Y) / n.Z`
`heights[i] = samples[i].HeightMeters − rise − slopeRise`

Sans drapeau, ou sans plan tangent : calcul actuel **inchangé au bit** (`HeightMeters − rise`, sans soustraire un zéro supplémentaire). Poids, mélange des normales, `surface.HeightMeters = highest` : inchangés. Aucune allocation.

## Cas de référence (911 Cup `porsche_992_gt3_cup`, centre (0, 0, 0,3), tolérance 1e-4 m)

Plan `hauteur = bank · Y`, normale `normalize(0, −bank, 1)`. Montée de bande = `r − √(r² − a²)`, r = 0,355 arrière / 0,325 avant, a = 0,12 latéral / 0,10 longitudinal.

| Cas | Sol | `wheelForward` | Drapeau | Hauteur arrière | Hauteur avant |
|---|---|---|---|---|---|
| A | bank = tan 31° | (1,0,0) | non | 0,051207 | 0,049138 |
| B | bank = tan 31° | (1,0,0) | oui | 0 | 0 |
| C1 | bank = tan 31° | (0,1,0) | non | 0,045711 | 0,044319 |
| C2 | bank = tan 31° | (0,1,0) | oui | 0 | 0 |
| D | bank = tan 5° | (1,0,0) | oui et non | 0 | 0 |
| E | plat, +0,03 là où Y > 0,05, normale +Z | (1,0,0) | oui et non | 0,009103 | 0,007035 |

Cas B : normale rendue (0 ; −0,515038 ; 0,857167) à 1e-4.
