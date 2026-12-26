# RacingGame.AI

Module de pilotage virtuel, indépendant de Godot, de toute voiture et de tout circuit. Il dépend de `RacingGame.Session` (donc de `Physics`) et rien ne dépend de lui hors de `RacingGame.Host` (qui câble les pilotes des adversaires) et des essais headless. Un pilote est une `IDriverCommandSource` : la session le traite comme un volant ou un rejeu.

## Pièces

| Type | Rôle |
| --- | --- |
| `DrivableCorridor` | Ruban roulable d'un `StageSetup`, échantillonné à pas régulier : axe, limites gauche/droite (décalages signés vers la droite), pente. Une boucle (arrivée = départ) est détectée automatiquement ; sinon la spéciale est ouverte et commence au point d'apparition. |
| `CorridorOptions` | `SpacingMeters` (5 m), `MaxHalfWidthMeters` (14 m par côté), `EdgeMarginMeters` (0 m ; négatif = une roue peut dépasser), `DrivableMaterials` (`Asphalt` et `Curb` ; le gravier, l'herbe, etc. bornent le couloir). |
| `RacingLine` | Un décalage latéral par nœud, borné au couloir ; la ligne à décalage constant sert de départ (emplacement de grille, voie d'évitement), `LineOptimizer` en fournit une autre. Courbure signée sur cordes de 10 m. |
| `DriverCapability` | Ce que le véhicule sait faire sur asphalte sec : accélération et freinage par tranche de 2 m/s, adhérence latérale (`LateralBaseG` en g, `LateralPerSpeedSqG` en g par (m/s)² pour l'appui) et vitesse maximale. Elle se **mesure sur le solveur** (`CalibrationScenarios.MeasureEnvelope` côté headless) ; le module ne la devine pas à partir des caractéristiques. |
| `SpeedProfile` | Vitesse cible par nœud : limite en virage, freinage propagé vers l'arrière et accélération vers l'avant, chacun dans l'adhérence restante (ellipse de frottement), pente comprise. `pace` ∈ (0, 1] est la part de la limite de virage demandée ; un tableau optionnel de **coefficients par nœud** multiplie cette limite (au-delà de 1 là où la voiture a de la marge). Boucle refermée sur elle-même ; spéciale ouverte lancée de l'arrêt. |
| `AiDriver` | `IDriverCommandSource` : suit la ligne (courbure anticipée, cap, écart latéral, amortissement du lacet, tolérance de sous-virage apprise : décalage en m par m/s² d'accélération latérale que la boucle proportionnelle laisse dans un virage, ajouté à l'écart lu par le volant ; `UnderSteerMetersPerMps2`, `UnderSteerLearnRate`), recule quand la voiture reste arrêtée (moteur calé relancé, marche arrière ; tant que la boîte la refuse parce que les roues motrices tournent dans l'autre sens, il lève le pied et freine), régule gaz et frein sur le profil (avec les coefficients par nœud, argument optionnel `speedScale`) et change de rapport. Il ne lit que `DriverObservation.Kinematics` (pose, vitesse, lacet), jamais le solveur. Il expose pour l'apprentissage `OffLineMeters`, `HeadingErrorRad`, `YawErrorRadPerSec`, `TargetSpeedMps`, `Line` et `SpeedScale`. |
| `TrackLimits` | Règle de limites de piste du mode chrono optimal : `Strict`, `Curbs` (défaut) ou `Free`, traduite en `CorridorOptions` (voir [Limites de piste](#limites-de-piste)). |
| `LineOptimizer` | Ligne au chrono : minimise le temps du profil à la limite (`pace` 1) en déplaçant un décalage à la fois dans le couloir (voir [Ligne au chrono](#ligne-au-chrono)). |
| `LapSimulation` | Fait rouler un `AiDriver` dans une vraie `PhysicsSession`, chronomètre un tour par les portes du circuit (tour lancé après échauffement sur une boucle) et rend un `LapRun` : validité, temps, écart de ligne, températures de pneus et mesures par nœud. |
| `OptimalLapSearch` | Cherche le meilleur tour valide dans un budget (`OptimalLapOptions`) et rend un `OptimalLapResult` rejouable (voir [Chrono optimal](#chrono-optimal)). |

## Contrat `DriverObservation`

`DriverObservation` porte `Kinematics` (`DriverKinematics` : position, orientation, vitesse linéaire du monde, vitesse de lacet), renseigné par `PhysicsSession`. Il est `null` pour une observation construite à la main ; `AiDriver` la refuse alors. Les autres sources de commandes l'ignorent.

## Utilisation

```csharp
DrivableCorridor corridor = new(stage);                       // StageSetup d'un circuit quelconque
RacingLine line = RacingLine.Constant(corridor, 0f);          // 0 m = axe ; +2,5 = 2,5 m à droite
DriverCapability capability = /* mesurée sur le solveur pour ce véhicule */;
AiDriver driver = new(in specs, line, capability, pace: .85f);
PhysicsSession session = new(simulator, driver, stage.Course, stage.Terrain);
VehicleSpawn spawn = stage.GetSpawn(in specs, out _);
session.Reset(in spawn);
```

### Exemple du mode optimal

```csharp
DriverCapability capability = /* mesurée sur le solveur pour ce véhicule */;
OptimalLapResult best = OptimalLapSearch.Run(stage, in specs, capability);   // options par défaut : Curbs, 1 tour d'échauffement
// best.LapSeconds, best.RegularSeconds, best.GainSeconds, best.Valid, best.StopReason...
AiDriver again = best.CreateDriver(stage, in specs);                         // même ligne, mêmes coefficients, même rythme
LapRun lap = best.Replay(stage, in specs);                                   // refait le tour : même temps à l'identique
```

## Braquage continu

Le volant doit bouger comme une main, pas par paliers. `AiDriver` lit donc la ligne **à la position exacte de la voiture** entre deux nœuds : direction (tangentes interpolées), écart latéral, courbure anticipée et vitesse cible sont interpolés en un indice de nœud fractionnaire (`FractionalNode`), au lieu d'être pris au nœud le plus proche. Une valeur lue au nœud le plus proche changerait par paliers tous les 5 m, et le rapport de direction (≈ 15) transformerait chaque palier en saut du volant.

| Propriété d'`AiDriver` | Rôle | Unité | Défaut |
| --- | --- | --- | --- |
| `MaxWheelRateRadPerSec` | Vitesse maximale de variation de l'angle de volant commandé ; 0 supprime la limite. Une main tourne un volant à ≈ 4 rad/s, la valeur par défaut est plus large pour suivre une voiture qui tourne vite, mais supprime les sauts qu'une bosse ou un vibreur provoquerait. La première commande d'un essai n'est pas limitée. | rad/s (au volant) | 16 |
| `YawDampingFilterSeconds` | Constante de temps du filtre sur l'erreur de vitesse de lacet qui alimente l'amortissement : le rapport de direction multiplie les vibrations des vibreurs sur cette mesure. | s | 0,04 |

Mesures (Porsche 992) : sur l'ovale, plus grand saut 0,008 rad par pas et écart quadratique 0,001 ; à Imola, plus grand saut 0,04 rad par pas (la limite), avec 0,12 % des pas à la limite, dans les chicanes.

## Limites de piste

`TrackLimits` fixe les matériaux roulables et la **marge de bord** de `CorridorOptions` :

| Règle | `DrivableMaterials` | `EdgeMarginMeters` | Sens |
| --- | --- | --- | --- |
| `Strict` | asphalte | demi-largeur de la voiture | Toute la voiture reste sur l'asphalte. Un vibreur est hors limites. |
| `Curbs` (défaut du mode optimal) | asphalte, vibreurs | demi-largeur de la voiture | Toute la voiture reste sur l'asphalte ou les vibreurs. |
| `Free` | asphalte, vibreurs | 0 m | Le centre de la voiture peut atteindre le bord : les roues extérieures peuvent le dépasser. C'est le comportement du pilote régulier (valeurs par défaut de `CorridorOptions`). |

La **demi-largeur de la voiture** (`TrackLimitsExtensions.CarHalfWidthMeters`) se déduit des caractéristiques : la moitié de la plus large des deux voies (`frontTrackMeters`, `rearTrackMeters`) plus la moitié de la largeur du pneu (`tireWidthMeters`, ou 0,64 rayon de roue si le véhicule n'en donne pas) ; 0,97 m pour la Porsche 992. Le couloir est ainsi rétréci de cette valeur de chaque côté : tant que le centre de la voiture suit une ligne du couloir, la face extérieure du pneu extérieur ne dépasse pas le bord. La surface est jugée par matériau lu sur le terrain, pas par la géométrie du circuit : une zone d'asphalte hors piste (échappatoire, voie des stands à côté de la piste) reste roulable tant qu'elle est de niveau avec la route et sans obstacle.

La **validité** d'un tour (`LapRun.LimitsRespected`) mesure la position du centre de la voiture dans le couloir de la règle, à `LapRunOptions.LimitToleranceMeters` près (0,25 m, l'erreur de suivi de ligne du pilote), sur le tour chronométré seul.

## Ligne au chrono

`LineOptimizer.Optimize(corridor, capability, options)` part de la ligne centrée et minimise `SpeedProfile.LapSeconds` du profil à la limite. La descente est par coordonnées, du grossier au fin : des points de contrôle tous les 16 nœuds (80 m) puis 8, 4, 2 et 1 ; un point est déplacé de ±1 m, ±0,5 m, ±0,25 m, ±0,125 m s'il raccourcit le tour (au moins 0,1 ms), les nœuds entre deux points suivant par interpolation linéaire. Une boucle est refermée (indices modulo), une spéciale ouverte garde son premier nœud sur l'axe, là où la voiture est posée. Déterministe : ordre fixe, ni horloge ni aléa.

| Option (`LineOptimizerOptions`) | Rôle | Valeur par défaut |
| --- | --- | --- |
| `MaxOffsetSlope` | Variation maximale du décalage le long de la ligne (m/m), pour qu'elle reste conduisible | 0,25 |
| `InsetMeters` | Distance gardée des limites du couloir (m) : le pilote suit sa ligne à quelques décimètres près | 0,3 |
| `CoarsestStrideNodes` | Espacement des points de contrôle les plus grossiers, en nœuds | 16 |
| `InitialStepMeters` / `MinStepMeters` | Déplacement essayé, divisé par deux jusqu'au minimum (m) | 1 / 0,125 |
| `MaxPassesPerStep` | Balayages par niveau et par pas | 6 |
| `MinGainSeconds` | Gain minimal pour garder un déplacement (s) | 0,0001 |
| `MaxEvaluations` | Plafond d'évaluations du profil (déterministe, indépendant de la machine) | 400 000 |

Coût mesuré : 0,4 s sur l'ovale (4 500 évaluations), 6 s à Imola (67 000). Le profil est celui du modèle quasi-statique : la ligne qu'il trouve n'est pas forcément celle que la voiture suit le mieux (à Imola, la ligne complète n'a jamais donné un tour valide ; un mélange à 60 % avec le centre est le meilleur de ceux essayés). C'est pourquoi la recherche en boucle fermée essaie plusieurs mélanges.

## Chrono optimal

`OptimalLapSearch.Run` cherche le **meilleur tour valide trouvé dans un budget**, de façon déterministe, et jamais plus lent que le tour régulier du même couple (voiture, circuit). Ce n'est pas un optimum prouvé : la référence quasi-statique (`QuasiStaticSeconds`) est un repère sur le même modèle simplifié que le pilote, pas une borne (la spéciale en ligne synthétique la bat de 1,5 s).

#### Déroulement de la recherche

1. **Tour régulier** : ligne centrée, `RegularPace` (85 %) de la limite de virage, mesuré avec le même protocole que les tours suivants. C'est la référence du gain et le repli.
2. **Lignes** : la ligne centrée et les mélanges de la ligne au chrono avec le centre (`LineBlends` : 100 %, 60 %, 30 %) sont chacun une *piste*, apprise indépendamment et en parallèle.

3. **Apprentissage en boucle fermée** : à chaque tour simulé, `LapSimulation` relève par nœud l'écart de ligne maximal, l'écart de lacet (vitesse de lacet moins celle que demande la trajectoire), le rapport vitesse réelle sur vitesse cible, l'utilisation d'adhérence des pneus (télémétrie du solveur) et le dépassement des limites. Là où la voiture a gardé sa ligne (écart < 2 m) et atteint sa cible (rapport ≥ 0,9), le coefficient du nœud croît de 3 %

- là où elle glisse (écart > 2,8 m, ou rapport < 0,88 avec les pneus près du pic) ou sort des limites, il perd 3 % sur ±2 nœuds
- un tour perdu (sortie de ligne de plus de 4 m, tête-à-queue, temps écoulé) coupe les 12 nœuds qui précèdent l'échec et les 2 qui le suivent (3 % la première fois, plus à chaque tour perdu de suite). Le profil de vitesse propage ensuite chaque coupure vers l'arrière, dans les freinages. Une piste s'arrête après 3 itérations sans gain de plus de 0,02 s, ou 3 tours perdus de suite. Le meilleur tour valide, toutes pistes confondues, est gardé quoi qu'il arrive ensuite.

4. **Tour d'échauffement** : sur une boucle, le pilote roule `WarmupLaps` (1) tour préparatoire avec la même ligne et les mêmes coefficients, puis le tour retenu est un tour lancé. La chronométrie de la session (`StageTiming`) s'arrête à la première arrivée : le tour est donc chronométré par un second `StageTiming`, armé 40 m avant la ligne de départ une fois que `AiDriver.LoopsCompleted` a atteint le nombre de tours d'échauffement. Les portes (départ, points de passage dans l'ordre, arrivée) valident le tour. Sur l'ovale, le tour du départ arrêté finit à 28 °C, le tour lancé au rythme régulier à 32 °C et au rythme appris jusqu'à 45 °C

- l'échauffement fait gagner 1,1 s sur le tour régulier (30,51 s lancé, 31,60 s du départ arrêté)
- un deuxième tour d'échauffement n'a rien changé au chrono mesuré (30,51 s contre 30,51 s à 85 %, 28,11 s contre 28,10 s à 100 %), d'où la valeur par défaut. Une spéciale ouverte n'a pas d'échauffement : le tour est celui de la spéciale, de l'arrêt, pneus froids.

5. **Budget et reproductibilité** : mêmes voiture, circuit et options → même tour à l'identique, que les simulations tournent en parallèle ou non. Chaque simulation a son propre solveur et ne partage que le terrain en lecture seule (aucun état statique modifiable dans la physique) ; un contrôle le vérifie (parallèle = séquentiel). Seule la durée maximale rend le résultat dépendant de la machine, et seulement si elle est atteinte.

#### Options

| Option (`OptimalLapOptions`) | Rôle | Valeur par défaut |
| --- | --- | --- |
| `Limits` | Règle de limites de piste | `Curbs` |
| `Corridor`, `Line`, `Run` | Échantillonnage du couloir, `LineOptimizerOptions`, `LapRunOptions` (distance d'échec 4 m, tolérance aux limites 0,25 m, durée simulée maximale) | par défaut des types |
| `WarmupLaps` | Tours préparatoires avant le tour chronométré (boucle) | 1 |
| `RegularPace` / `StartPace` | Rythme du tour régulier / de départ de l'apprentissage | 0,85 / `RegularPace` |
| `LineBlends` | Parts de la ligne au chrono essayées (0 est le centre, toujours essayé) | 1, 0,6, 0,3 |
| `SpeedCeiling` | Plafond de la vitesse demandée, en part de la limite de virage (rythme × coefficient) | 1,04 |
| `GrowthPerIteration` | Croissance relative du coefficient avec de la marge | 3 % |
| `FailureReduction` | Réduction relative du coefficient là où la voiture glisse ou sort | 3 % |
| `StaleIterationsToStop` | Itérations sans gain avant d'arrêter une piste | 3 |
| `MinGainSeconds` | Gain minimal pour compter comme un progrès | 0,02 s |
| `MaxLostLapsInARow` | Tours perdus de suite avant d'abandonner une piste | 3 |
| `StressOffLineMeters`, `HeadroomOffLineMeters` | Écart de ligne au-delà duquel un nœud glisse / en deçà duquel il peut gagner | 2,8 m / 2 m |
| `StressSpeedRatio`, `HeadroomSpeedRatio`, `NearPeakGrip` | Rapport vitesse réelle / cible sous lequel un nœud glisse / au-dessus duquel il peut gagner ; adhérence moyenne à partir de laquelle les pneus sont près du pic | 0,88 / 0,9 / 0,9 |
| `MaxIterations` | Itérations d'apprentissage (un tour par piste encore active et par candidat) ; 0 rend le tour régulier | 30 |
| `MaxSeconds` | Durée réelle après laquelle aucune itération ne démarre | 120 s |
| `Clock` | Horloge de `MaxSeconds` et d'`ElapsedSeconds` ; les contrôles headless injectent une horloge virtuelle pour que l'arrêt ne dépende pas de la machine | horloge réelle |
| `Seed` | Graine des variantes de candidats (voir `CandidatesPerIteration`) | 0 |
| `CandidatesPerIteration` | Candidats par piste et par itération : le premier applique la mise à jour simple, les autres multiplient la croissance par un facteur aléatoire (graine) par tronçon de 16 nœuds ; le résultat dépend de ce nombre, jamais du degré de parallélisme | 1 |
| `MaxParallelism` | Simulations simultanées (0 = tous les cœurs) ; ne change que la durée | 0 |

L'outil `--lap` de `RacingGame.DevTools` (`LapDriver`) n'utilise pas `OptimalLapSearch` : il apprend avec sa propre boucle simplifiée (croissance de 1 %, plafond de 1,04, gain minimal de 0,05 s, réduction de 10 % autour d'un échec, arrêt après 3 itérations sans gain).

Si le budget est épuisé (`StopReason` « iterations » ou « time »), le résultat est le meilleur tour valide déjà trouvé, au minimum le tour régulier, qui est toujours roulé (une durée maximale ne l'interrompt pas, et la recherche de ligne, bornée par `MaxEvaluations`, n'est pas interrompue non plus).

#### Résultat

**Résultat** (`OptimalLapResult`) : `LapSeconds`, `RegularSeconds`, `GainSeconds`, `QuasiStaticSeconds` (profil de la ligne retenue à la limite) et `CentreQuasiStaticSeconds`, `GapToQuasiStaticSeconds`, `Iterations`, `Evaluations`, `StopReason`, `ElapsedSeconds`, validité (`Valid`, `GatesInOrder`, `LimitsRespected`), `MaxOffLineMeters` (plus grand écart à la ligne), `MaxLimitExcessMeters` (dépassement des limites ; négatif = marge restante), `MaxFrontTireC` / `MaxRearTireC`, `History` (chaque tour simulé), et de quoi **rejouer exactement le tour** : `LineOffsets`, `SpeedScale`, `Pace`, `WarmupLaps`, `Options`, `CorridorOptions`, `Capability`. `CreateDriver(stage, specs)` reconstruit l'`AiDriver` ; `Replay(stage, specs, wrap)` refait le tour dans une session neuve (`wrap` place un enregistreur de commandes entre la session et le pilote) et rend le même `LapRun` à l'identique.

### Mesures (Porsche 992 GT3 R, machine à 16 cœurs)

| Circuit | Tour régulier (85 %, lancé) | Tour optimal | Gain | Recherche complète |
| --- | --- | --- | --- | --- |
| Ovale synthétique (boucle, 1 165 m) | 30,51 s | 27,86 s | 8,7 % | 42 tours simulés en 11 s, 15 itérations |
| Spéciale en ligne synthétique (chicane) | 18,96 s | 18,06 s | 4,8 % | 38 tours simulés en 2,3 s |
| Imola, recherche réduite du contrôle (un mélange, 5 itérations) | 154,05 s | 129,96 s | 15,6 % | 12 tours simulés en 66 s |
| Imola, options par défaut | 154,05 s | 128,13 s | 16,8 % | 37 tours simulés en 107 s, 10 itérations |

Un tour simulé coûte 0,3 s (ovale, sans échauffement) à 3,5 s (Imola), soit 40 à 90 fois le temps réel ; un tour chronométré avec son échauffement coûte le double. La recherche en parallèle gagne un facteur 3 (chicane : 6,2 s en séquentiel contre 2,3 s). Le budget par défaut (30 itérations, 120 s) laisse l'ovale et la chicane converger largement et ramène Imola à la limite sur 16 cœurs : sur moins de cœurs, la durée maximale arrêtera la recherche avant la convergence, sans conséquence sur la validité. Le gain à Imola est grand parce que le couloir y est large (jusqu'à 14 m de chaque côté, selon l'asphalte contigu) et que la ligne centrée est loin d'être la plus rapide ; il vaut pour le modèle simulé, pas pour un tour réel.

## Adhérence variable (eau sur la piste)

- `WetGripField` lit l'eau (`TrackWaterState`) sous la ligne : par nœud, la moyenne de `(1 − w) + w · ratio` sur trois points à ± 1 m de la ligne (`w` = humidité de la profondeur, `ratio` = adhérence latérale du profil mouillé du composé monté sur son profil sec, `WetGripField.WetRatioOf`), et une vitesse plafonnée à 0,9 fois le début d'aquaplanage (`Aquaplaning.OnsetSpeed`) là où le film dépasse 1 mm.
- `new AiDriver(..., wetGrip: champ)` relit l'eau à la première commande puis toutes les 5 s de temps simulé, hors du pas du solveur, et refait le profil en place (`SpeedProfile.Fill`, tableaux préalloués) : le grip latéral (base et appui) et le freinage sont multipliés par le facteur, la poussée est bornée à ce facteur fois la poussée maximale du sec.
- La capacité reste mesurée sur le sec avec le composé monté.
- Sans `wetGrip`, le profil est celui du sec au bit près (tour d'Imola sec : 157,035257 s).
- Imola, Porsche, I 50 à l'équilibre, pace 0,8 : slick +65 % sur le sec (le slick ne garde que 31 % de son adhérence latérale sur mouillé), pneus pluie 16 % plus rapides que le slick (219 s contre 259 s).
- Pas de trajectoire « pluie » distincte.

## Rythme des adversaires

- **Ligne apprise** (`LearnedLine`, `LearnedLineFile`) : 20 couples circuit/véhicule livrés, appris hors ligne par la recherche de tour optimal (au moins 17 itérations par couple). À l'exécution, `AiLineSource` lit le fichier de contenu, puis le cache (`AiLineCacheDirectory`), sinon repli calculé (0,6 × `LineOptimizer` à 0,9). `LearnedLine.CreateDriver` passe `BrakeFraction` 0,85. 10 couples sur 20 ont une ligne ; les autres passent par le repli (Imola, Daytona sauf GT3 R, Sebring IndyCar, Road Atlanta Mercedes et Cup). Détail : `docs/mesures/ia-lignes.md`.
- **Style** (`DriverStyle`, `AiDriver.Style`) : zones de freinage sur le profil de base, `LapFactor` par tour, erreur ×1,03 tirée à l'entrée de zone, eau lue au Reset (`IsWet` via `WetGripField.MeanGrip`). Sans style, le calcul est identique au bit près.
- **Niveau** (`AiLevel`, 0 à 100) : `LapTimeSensitivity` = 0,55 (Sebring, Cup, physique révision 22) ; le niveau 100 est le plus rapide, 80 par défaut côté hôte.
- **Personnalités** (`DriverPersonality`, `AiRandom`) : déterministes à partir de la graine (`aiSeed`) ; la même grille à chaque course avec la même graine.
- **Pluie** : `AiDriver.BindsWetGrip` lit l'eau sous la ligne ; les IA roulent plus lentement sous la pluie (Sebring, 50 mm/h : ×1,76 sur un tour, sans perte).
- Mesures : `docs/mesures/ia-rythme-sebring.md`, tests `IaRythmeTests`, `StyleTests`, `LignesApprisesTests`.

## Pilote à la limite

`AiDriver.Limit` (facultatif, nul par défaut : le pilote historique est inchangé) remplace la conduite par `LimitControl`, dossier `Limit/` :

- `LimitEnvelope` : ce que la voiture tient en virage selon la vitesse et l'effort longitudinal (g-g-v), avec l'angle de roue, la dérive et la pédale de chaque point. Mesurée par `LimitEnvelopeProbe` (Harness), dans la configuration roulée (gomme, carburant, pneus à mi-fenêtre).
- `LimitPath`, `LimitProfile`, `LimitLineOptimizer` : ligne à courbure continue, vitesse quasi statique sur l'enveloppe, recherche de la ligne la plus rapide. `LimitUse` dose l'enveloppe : virage, freinage droit, freinage en virage, gaz.
- `LimitControl` : volant par anticipation de l'état établi puis correction sur la direction de déplacement, pédales tenues au glissement utile par `SlipRegulator` à partir de `DriverObservation.WheelSpeedsRadPerSec`. Aucune allocation, environ 0,7 µs par pas.
- `CornerConfidence` : d'un tour à l'autre, part de la vitesse prévue que le pilote garde dans chaque virage ; elle baisse quand la voiture glisse, puis remonte. Quand les freins chauffent et que la pédale ne donne plus la décélération prévue, le point de freinage recule (profils précalculés à 85, 70, 55 et 40 % du freinage). C'est ce qui fait tenir un relais de 10 tours.
- `LimitTuning`, `LimitRefiner`, `LimitLapWatch` : ligne, vitesse et freinage appris hors ligne dans la vraie simulation, tronçon par tronçon, murs et limites de piste compris. Déterministe, quel que soit le nombre de fils.
- `CorridorOptions` : `KeepEdges`, `MaxStepMeters`, `MaxCurbHeightMeters` et `ObstacleGapMeters` écartent la ligne des trottoirs et des vibreurs hauts, qui font décoller la voiture.

Banc : `--limit-lab` et `--limit-probe` de `RacingGame.DevTools`. Mesures : `docs/mesures/ia-rythme-reel.md`.

### Dans le jeu (plan 143)

- **Trois niveaux de repli** (`AiLineSource.ResolveLimit`, `LimitPlan`, `AiRoster`) : cran 1, ligne affinée hors ligne (bloc `limit` de type `Refined` livré) ; cran 2, ligne optimisée (bloc `Optimized` livré, sinon calculée sur place en 3 à 10 s aux parts communes `LimitLevel.CommonUse` et gardée dans `<cache>/<circuit>/<véhicule>.limit.json`) ; cran 3, pilote historique (spéciale ouverte, enveloppe ou ligne impossible, verdict de génération à jour, pluie sans bloc `WetValidated`). Un bloc de contenu puis de cache est refusé sans exception et avec un avertissement (statut, révision en cause, commande de régénération) dès que `LimitLine.Check` n'est pas `Usable` : schéma (tailles, valeurs finies, parts, glissement, énergie hybride, tours validés), révisions, physique, circuit, enveloppe, gomme et masse.
- **Ce qui périme une IA** (`DrivingSource`) : seuls `physicsModel` et `physics` de `vehicle.json` comptent, moins les clés de `DrivingSource.NeutralVehiclePaths` (dégâts, limiteur de stand, poids du volant, bornes du répartiteur, alarmes et jauge de l'écran de bord), et `stage.json` moins `displayName` et `visual`. Son, visuel, écran de bord, feux, bornes du garage, ordre des clés et mise en forme ne périment rien ; une clé nouvelle périme par défaut. Ajouter un chemin neutre exige que `EmpreinteNeutreTests` passe : solveur identique au bit près.
- **Fichiers livrés** : bloc `limit` de `content/stages/<circuit>/ai/<véhicule>.line.json` (ligne version 2) et enveloppes `content/vehicles/<véhicule>/ai/<gomme>.envelope.json` (`LimitEnvelopeSource` : contenu, cache, mesure). `LimitRevisions` (sonde, optimiseur, pilote) et le test de garde `LimitRevisionTests` obligent à régénérer quand le résultat change. `tools/godot/export-godot.ps1` copie ces dossiers `ai/` à côté de l'exécutable et refuse un export où l'un manque.
- **Deux parts** : ρ (`LimitControl.DriverShare` : niveau, personnalité, erreur à l'entrée de chaque virage, retour sur la ligne) ne change que la vitesse visée ; μ (`LimitControl.TrackGrip` : eau et pneus froids) change aussi la commande par similitude du pneu. Les profils (7 rangées d'adhérence × 5 de freinage) sont dans un `LimitCourse` immuable partagé par les IA du couple : rien n'est recalculé dans le pas.
- **Pluie** (`LimitWet`) : adhérence des 150 m qui suivent chaque nœud et plafond d'aquaplanage propagé vers l'arrière, relus toutes les 5 s dans des tableaux alloués une fois ; piste sèche liée = commandes identiques au bit. **Pneus froids** : `ColdTirePlateau` (palier par voiture, 0,99 pour l'IndyCar). **Hybride** : `HybridPlan` répartit 245 kJ par tour (cran 2 et génération) sur les stations où un joule fait gagner le plus ; zéro sans hybride.
- **Hors de la ligne** : `LimitControl.Impose` (décalage et plafond de vitesse imposés par le plan 142), états `Drive`, `Slide` et `Turn` (tête-à-queue, demi-tour en plusieurs manœuvres), moteur calé relancé, reculs successifs bornés ; `LimitCapability` donne à `AiDriver` une vraie `DriverCapability` lue dans l'enveloppe.
- **Génération** : `--ai-recompute` enchaîne `--ai-lines`, `--ai-envelopes` et `--ai-limit` en sautant ce qui est à jour (`--status` le dit) ; `--ai-limit` seul (relançable, plusieurs heures de calcul, relais de pluie à 50 mm/h qui pose `WetValidated`).
- **Voir l'apprentissage** : `--ai-limit` relève chaque génération (`LimitRefineOptions.Observer`, sans effet sur le résultat) ; la fenêtre `tools/atelier-ia.cmd` les montre, en direct (`Live`) ou après coup ([README](../../tools/ai_learning/README.md)). `--ai-limit --observe [--generations N]` apprend de zéro sans rien livrer.
- **Reste à valider** : les essais en jeu ; au banc, la cadence à 31 IA n'est pas tenue (plans 142 à 144, clos le 25 décembre 2026) ; `PneusFroids` (IndyCar) et L2 échouent. Repli historique : IndyCar à Sebring et à Daytona (réservoir vide avant la fin des tours de validation). Crans et temps : `docs/mesures/ia-pilote-limite.md`.

## Perception et course (plans 142 et 144)

- **Vue de course** : `RaceView` (`Session/Race`) est un tableau de voitures dans le repère de la route (abscisse, décalage positif à gauche, vitesses, demi-dimensions, âge et incertitude) et de données de course (drapeaux, distance, rang). `RaceViewBuilder` (`Race.Server`) l'écrit avant le pas des IA à partir des états du serveur (IA exactes, humains extrapolés avec leur âge) ; les pilotes ne font que la lire (`IDriverCommandSource.UsesRaceView` et `BindRaceView`).
- **Planificateurs** : `TacticalPlanner` (plan 142) suit à distance sûre et s'écarte d'une voiture lente ou à côté (décalage de ligne et plafond de vitesse) ; `RacecraftPlanner` (plan 144) y ajoute dépassement, défense, côte à côte, drapeaux, départ et retour en piste (`RacecraftMode`). Ils se branchent sur `AiDriver.Tactics` et `AiDriver.Racecraft` ; le pilote à la limite les reçoit par `LimitControl.Impose`. `AiRoster.Avoidance` les active ; sans `Tactics`, aucune vue n'est construite et la sortie reste identique au bit.
- **État** : évitement et course actifs (`AiRoster.Avoidance`, vrai par défaut) ; C1 à C5 et R1 à R8 passent (`--ai-race-report`, option `--trace` pour les 5 s qui précèdent chaque contact ou perte ; seuils dans `IaCourseTests.Thresholds`). Sans `Tactics`, le pas ne change pas. Non tenu : la cadence à 31 IA au banc.

## Limites actuelles

- Sans `Tactics` ni `Racecraft`, le pilote suit sa ligne sans voir les autres voitures (voir [Perception et course](#perception-et-course-plans-142-et-144)).
- Les adversaires locaux et ceux du serveur dédié roulent avec le pilote à la limite quand le couple a un bloc livré, en cache ou calculable (voir [Pilote à la limite](#pilote-à-la-limite)), sinon sur une ligne apprise (voir [Rythme des adversaires](#rythme-des-adversaires)).
- `AiDriver` suit la ligne qu'on lui donne à un rythme régulier ; le mode [chrono optimal](#chrono-optimal) fournit la ligne, les coefficients et l'échauffement, mais reste une recherche dans un budget : l'optimum n'est pas prouvé.
- Le mode optimal ne tient compte ni de l'usure ni du carburant, et l'échauffement ne couvre qu'une boucle. Les mélanges de lignes et les seuils d'apprentissage sont réglés sur la Porsche 992, l'ovale, la chicane et Imola ; une autre voiture peut demander d'autres valeurs.
- Un `OptimalLapResult` ne se rejoue que sur le même solveur, la même capacité et les mêmes options.
- La capacité se mesure dans le projet headless (`CalibrationScenarios.MeasureEnvelope`) ; le module ne sait pas la mesurer, l'appelant la fournit (`HostOptions.OpponentCapability` pour l'hôte).
- Asphalte sec ou eau lue sous la ligne (voir adhérence variable) ; pas de reprise après une sortie de piste.
- Le module n'enregistre rien lui-même : le résultat optimal est rejouable en recréant le pilote (`OptimalLapResult.Replay`), et `Replay` accepte un `wrap` pour y poser un `ReplayRecorder` (`RacingGame.DevTools` écrit ainsi un `.rgreplay` avec `--ai-lap … --ai-mode optimal --record`, voir [replay.md](../../docs/replay.md)).

## Vérification

Scénarios de [`AiDriverScenarios`](../RacingGame.Harness/AiDriverScenarios.cs) et, pour le mode optimal, d'[`src/RacingGame.Harness/OptimalLapScenarios.cs`](../RacingGame.Harness/OptimalLapScenarios.cs) (limites de piste, coefficients de vitesse, ligne au chrono, ovale et spéciale en ligne, déterminisme et budget, limites strictes, Imola) (pistes de [`SyntheticStage`](../RacingGame.Harness/SyntheticStage.cs), construites en mémoire par le vrai lecteur de package) : couloir, profil de vitesse, tours d'ovale par véhicule, déterminisme, rythme, ligne décalée, spéciale en ligne, variante alourdie, puis le tour d'Imola avec `--stage imola_2024`. Détails dans le [README du projet headless](../../tests/README.md).
