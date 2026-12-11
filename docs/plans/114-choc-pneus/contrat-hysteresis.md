# Contrat — hystérésis des barrières de pneus

Lu par les prompts 02 et 03. Repère ISO 8855, SI. Compression `c` en m, positive vers l'intérieur de la barrière ; force normale ≥ 0, appliquée selon `Normal`.

## Données

- Profil `tireBarrier` du manifeste : champ optionnel `unloadEnergyFraction` (η), réel, `0 < η ≤ 0,5`. Absent : chemin actuel, au bit près (aucune autre différence de comportement ni d'état).
- `TireBarrierDefinition` : paramètre de constructeur optionnel `float unloadEnergyFraction = 0` (0 = chemin actuel ; hors `(0, 0,5]` et ≠ 0 : `InvalidDataException`), propriété `UnloadEnergyFraction`. Lecture dans `TireBarrierManifest.Load` (`src/RacingGame.Session/TireBarrierManifest.cs`, construction ~88-104) ; valeur invalide = manifeste rejeté comme les autres erreurs de profil.

## Modèle (η > 0)

État par barrière : `c` (compression) et `p` (pic de compression du cycle), tous deux dans `[0, StrokeMeters]`, `c ≤ p`.

- `FL(x)` = `ForceNewtons(x)`, `EL(x)` = `EnergyJoules(x)` (courbe de charge actuelle).
- Résiduel : `r(p) = FL(p) > 0 ? p - 2·η·EL(p)/FL(p) : 0`, borné à `[0, p]`.
- Force statique : `c ≥ p` → `FL(c)` ; `c < p` → `FU(c) = FL(p) · max(0, (c - r)/(p - r))` (si `p - r < 1e-6` : 0).
- Énergie restituée d'un déchargement complet = `0,5·FL(p)·(p - r) = η·EL(p)` : passif par construction.
- Force moyenne sur `[start, end]` (remplace `AverageForceNewtons` dans le solveur) : intégrale exacte de la force statique divisée par `end - start` ; partie `< p` sur la droite `FU` (intégrale d'un affine tronqué à 0 sous `r`), partie `≥ p` par `EL(b) - EL(a)` ; si `|end - start| < 1e-5` : force statique au milieu. Méthode `TireBarrierDefinition.HysteresisAverageForceNewtons(float start, float end, float peak)`.
- Amortissement : inchangé (`CompressionNsPerM` si `(end - start)/dt ≥ 0`, sinon `ReturnNsPerM`), force totale `max(0, moyenne + amortissement)`.
- Pas avec contact (`PhysicsSession.AdvanceTireBarriers`, `src/RacingGame.Session/PhysicsSession.TireBarriers.cs:30-72`) : `free = r(p)` ; bisection inchangée avec la force ci-dessus ; `end` borné à `[free, StrokeMeters]` ; puis `c = end`, `p = max(p, end)`.
- Pas sans contact (`deepest ≤ free`) : `p ← p·exp(-dt/RecoverySeconds)`, `c ← r(p)`.
- État sauvegardé : `c` puis `p` (tableau `float[]` préalloué, taille `2·n` seulement si une barrière a η > 0 ; sinon format actuel inchangé). Contrôle au chargement : finis, `0 ≤ c ≤ p ≤ StrokeMeters`.
- Zéro allocation dans `Step`.

## Cas numériques de référence (à 1e-3 relatif)

Barrière : course 1 m, courbe `(0, 0)`, `(1, 100 000 N)`, η = 0,1, `RecoverySeconds` 2 s.

| Entrée | Attendu |
|---|---|
| `r(0,5)` | 0,45 m |
| `FU(0,475)` avec `p = 0,5` | 25 000 N |
| moyenne `[0,5 → 0,45]`, `p = 0,5` | 25 000 N |
| moyenne `[0,45 → 0,6]`, `p = 0,5` | 45 000 N |
| moyenne `[0,40 → 0,45]`, `p = 0,5` | 0 N |
| énergie restituée de `p = 0,5` à `r` | 1 250 J (= 0,1 × 12 500 J) |
| un pas sans contact, dt = 0,0005 s, `p = 0,5` | `p` = 0,499875, `c` = 0,4498875 |
| η = 0,6 ou η = -0,1 | `InvalidDataException` |

## Scénarios (prompt 02, fichier `src/RacingGame.Physics.Headless/TireBarrierHysteresisScenarios.cs`)

- `TireBarrierHysteresisCases` : le tableau ci-dessus.
- `TireBarrierHysteresisPassive` : 20 cycles charge-décharge imposés (compression sinusoïdale 0 → 0,8 m) : énergie restituée ≤ η × énergie de charge de chaque cycle, `c ≤ p` à chaque pas.
- `TireBarrierHysteresisLegacy` : impact à 28 m/s sur une barrière sans η (définition de `TireBarrierScenarios.Definition`), empreinte `BitHasher` de 2 000 pas égale à une constante relevée sur le code d'avant le prompt (écrire d'abord le scénario, relever l'empreinte, puis modifier le solveur). `TireBarrierScenarios.cs` inchangé et vert.
