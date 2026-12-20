# Contrat — mesures

Lu par les prompts 01, 03, 04 et 05. Un prompt peut ajouter une mesure, pas en renommer ni en changer le seuil.

## Montage commun

- Harnais : nouveau fichier `src/RacingGame.Harness/IndyGripRouteScenarios.cs`, partie de `FfbPhysicsScenarios`. Réutiliser `Trial`, `CircleStep`, `StaticSpawn`, `PassOver`, `TriangulatedStrip`, `WithoutSyntheticRoughness`, `TireStartConditions.Optimal(in specs, 20f)`. Ne modifier ni `FfbColumnReport.cs` ni `FfbReliefScenarios.cs` (au plus, rendre `TriangulatedStrip` capable d'une origine et d'un cap, sans changer ses sorties actuelles).
- Tests : `tests/RacingGame.Reference.Tests/Lents/IndyGripRouteTests.cs`, classe `IndyGripRouteTests`, un `[Fact]` par cas : `GripIndicator`, `ReliefResponse`, `ReliefInCorner`, `SyntheticRoughness`. Construction : `new FfbPhysicsScenarios(TestVehicles.Specs("indycar_2026_road"), null, 1000)`. Filtre : `IndyGripRoute`.
- Sortie console : une ligne par mesure, préfixe `135 `, invariants (`FormattableString.Invariant`), unités SI dans le nom (`_Nm`, `_s`, `_N`, `_Nms`).
- Pas de pas : 1 000 Hz (`Dt`), et 2 000 Hz (`Dt * .5f`) pour la convergence.

## Cas et grandeurs

| Cas | Commande | Grandeurs imprimées |
|---|---|---|
| G1 | Montée de `ColumnReport` recopiée : cercle 24 m, départ 11,5 m/s, +0,6 m/s², arrêt après `Hz/2` pas à `FrontAxleUtilization ≥ 0,985`, puis ouverture linéaire du volant en 1 s | `ratio98`, `delay98_s`, `recovery_s`, `maxError_Nm` |
| R1 | Ligne droite, bosse arrondie (cosinus, comme `SmallRelief.Rounded`) de 5 puis 10 mm sur 0,4 m, à 15 puis 30 m/s, sous AVG, AVD puis les deux | `peak_Nm` signé, `impulse_Nms`, `rms_Nm`, `delay_s` (charge→couple), `settle_s` |
| R2 | Montée G1 ; bosse 10 mm sur 0,4 m sous la roue avant extérieure, placée là où le témoin plat atteint 90 % de son effort latéral avant maximal | mêmes grandeurs que R1, plus `ratio98` et `delay98_s` avec et sans bosse |
| R3 | Ligne droite sur `FlatTrack(SurfaceType.TarmacDry)` à 30 m/s, rugosité synthétique conservée contre retirée, 2 s | `rms_Nm` et maximum absolu du résidu de colonne, `rms_N` du résidu de charge AVG |

Définitions, sur la colonne signée `trial.Torque` et l'effort latéral avant `|Fy_AVG| + |Fy_AVD|` :

- `ratio98` = |couple| au premier pas où l'effort latéral avant ≥ 0,98 × son maximum sur la montée, divisé par le maximum de |couple| sur les pas antérieurs inclus. Exemple : 9 N·m après un maximum de 10 → 0,90. Maximum nul ou franchissement absent : imprimer `indisponible` et faire échouer le test.
- `delay98_s` = temps du franchissement moins temps de ce maximum de couple (≥ 0).
- `recovery_s` = pendant l'ouverture, premier instant où `FrontAxleUtilization < 0,90`, mesuré depuis le début de l'ouverture.
- Résidu = trace avec relief moins trace témoin plate à commande, départ et pas identiques. `impulse_Nms` = Σ résidu × dt ; `rms_Nm` et le pic sur la fenêtre de `PassOver` (0,58 s) ; `settle_s` = dernier instant où |résidu| > 0,05 × |pic|, depuis le pic.

## Exigences (valables pour l'état actuel du code)

- G1 : `ratio98` disponible et < 1 ; somme des sources = colonne à 0,001 N·m (même contrôle que `ColumnReport`) ; deux exécutions identiques au bit.
- R1 : pic sur la roue exposée (`ExcitedWheelIsTarget`) ; AVG et AVD de signes opposés, avec un rapport des |pic| ≥ 0,8 (marge pour un réglage asymétrique) ; deux roues : |pic| < 0,5 N·m ; 1 000 et 2 000 Hz comparables avec la fonction `Comparable` à 0,60 sur le pic et l'impulsion.
- R2 : bosse visible (|pic| > 0,01 N·m) sur la roue extérieure ; les autres grandeurs sont rapportées sans seuil.
- R3 : nombres finis ; rapportés sans seuil (base d'avant/après du prompt 02).
