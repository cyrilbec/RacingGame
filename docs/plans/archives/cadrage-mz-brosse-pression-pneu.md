# Cadrage : Mz de brosse et pression du pneu

**Statut** : fait, plan 123 (3 : brosse discrétisée ; `pressureGrip` remplacé par la forme MF-Tyre 6.1)
**Date** : 2026-12-13

## Symptôme

- La forme de la chasse est calée, sans source possible : `decayExponent` est passé de 3 à 2 sur les quatre voitures au plan 119 (« calé, provisoire ») pour faire entrer MzRatio dans sa bande. Une brosse à carcasse rigide place le pic de Mz vers 0,25 de l'angle du pic de Fy ; il manque physiquement la souplesse de la carcasse et la répartition réelle du glissement dans l'empreinte.
- La pression n'a pas d'effet mécanique : ni la raideur radiale, ni l'empreinte, ni la raideur de dérive, ni la chasse n'en dépendent. Seul `pressureGrip`, un facteur linéaire ajouté à la main, agit sur μ.
- Au volant, l'allègement avant la limite et l'évolution du poids de la direction quand les pneus chauffent ne sonnent pas juste ; l'équilibre ne bouge pas avec la montée en pression.

## Réussi si

- Scénario / mesure :
  - Bandes du rapport « texture FFB » (plan 119 archivé) **sans clé de forme de chasse** pour les quatre voitures : `R98` de 75 à 92 %, `MzRatio` de 0,38 à 0,55. Les clés `decayExponent`, `slidingTrailFraction`, `nominalMeters` et `loadExponent` sont absentes des manifestes et refusées par le chargeur.
  - Pression : un scénario analytique vérifie qu'une hausse de pression augmente la raideur radiale selon la loi retenue, à 1e-6 près, raccourcit l'empreinte et réduit la chasse. À accélération latérale fixe, le couple de colonne `T` baisse quand la pression monte : contrôle de signe et d'ordre de grandeur.
  - Pas de bruit de discrétisation : `HF_sous` du rapport « texture FFB » au plus 1,2 fois sa valeur actuelle pour chaque voiture.
  - Cohérence entre cadences : 400, 1 000, 2 000 et 4 000 Hz dans les tolérances des scénarios existants de pneu et de FFB.
  - Coût : banc temps réel à 1 000 et 2 000 Hz sans `AVERT`, au repos et avec la grille d'adversaires.
- Essai en jeu : IndyCar à Long Beach et Porsche 992 GT3 R à Imola. La direction s'allège avant la limite avant, et devient plus légère à mesure que les pneus chauffent et que la pression monte.

## Priorité et hors périmètre

- Priorité : fidélité physique > ressenti > coût CPU > durée. Un écart aux bandes se corrige par la physique (carcasse, répartition de pression), jamais en réintroduisant un paramètre calé.
- Hors périmètre : réglage de pression à froid par le joueur (garage), masse de bande (abandonnée au plan 119), alimentation de la thermique par élément (la thermique garde ses entrées agrégées), lois de pneu propres à la terre ou à la neige.
- Ordre : après le plan des composants ([cadrage-refactorisation-composants-physiques.md](cadrage-refactorisation-composants-physiques.md)). La brosse discrétisée arrive comme une nouvelle variante du composant pneu (`Components/Tires`) ; c'est la première évolution indépendante qui met la modularité à l'épreuve.

## Contraintes dures

- Physique pure : aucun signal ajouté au couple ; toute ondulation vient d'un effort de contact.
- Zéro allocation dans le pas ; état de taille fixe, sauvé et relu (`Save`, `Load`) ; déterminisme au bit près à cadence égale.
- Comportement volontairement changé : `PhysicsModelRevision` incrémentée, `solver-m1.json` régénérée une fois par voiture basculée, en le signalant ; les rejeux antérieurs sont refusés.
- Une voiture sans la nouvelle variante reste identique au bit tant qu'elle n'est pas basculée.

## État existant (fichiers et symboles, sans numéros de ligne ; repris par /write-plan)

Les chemins sont ceux d'avant le plan des composants. `/write-plan` les reprendra dans `Components/Tires`.

- **Chaîne d'effort.** `VehicleSimulator.ComputeTireForces` → `StepTangent` (`VehicleSimulator.TangentForces`) → `TangentDynamics.Step`, une brosse combinée en forme close sur la carcasse d'état `CarcassState` (`Ex`, `Ey` ; `Psi` est déclaré mais inutilisé). La torsion vit dans `PhysicsModelState.CarcassTwistRadians`, mise à jour par `TangentDynamics.TorsionStep`, à l'avant seulement, et bornée à (2/3)·μ·Fz·r_e. Le relâchement hors contact passe par `ReleaseCarcass` (τ = 20 ms).
- **Grandeurs dérivées.** `ContactHalfLength` a = √(2 r ρ), avec ρ = Fz / `radialStiffnessNPerM` plafonné à 0,5 r ; `SlipStiffness` C = 2 c_p a² ; `NominalTrail` a/3 ; `RelaxationLength` C/c ; `SaturationTangent` ; `LoadSensitiveMu` ; `CamberMu` ; `CamberThrust` ; `ComplianceCornering`.
- **Clés d'essieu** (`physicsModel.front|rear`, lues par `PhysicsModelParser.AxleParameters` ; liste fermée `Derived` et `RejectKeys`) : `brushStiffnessLongitudinalNPerM2`, `brushStiffnessLateralNPerM2`, `carcassLongitudinalStiffnessNPerM`, `carcassLateralStiffnessNPerM`, `carcassTorsionalStiffnessNmPerRad`, `radialStiffnessNPerM`, `radialDampingNsPerM`. Toutes constantes.
- **Mz.** `AligningMoment = −t·Fy + TwistMoment`, avec t = a/3 × `ITireForceModel.TrailShape(saturation, DecayExponent, SlidingTrailFraction)`. `BrushTireModel.TrailShape` : λ = min(u, 1)^n, t/t0 = 3(1 − λ)³ / (3 − 3λ + λ²) + f·`SmoothUnit(u)`. L'aquaplanage multiplie la chasse nominale par 1 − `Aquaplaning.TrailLoss` (0,8) × la portance hydrodynamique. Ey n'entre pas dans Mz, et aucun terme Fx × Ey n'existe.
- **`PneumaticTrailSpec`** (`Contracts/VehicleComponentSpecs`, chargé par source-gen `PhysicsJsonContext`, bornes dans `IsValid`) : en mode `physicsModel`, seuls `DecayExponent` (2,0 sur les quatre voitures) et `SlidingTrailFraction` (−0,12, absent sur l'IndyCar) sont lus. `nominalMeters` et `loadExponent` sont des clés mortes.
- **Consommation de Mz.**
  - Moment au pivot : projection de `Normal × AligningMoment` sur `PivotAxis` (ou `RackMoment`) ; le bras `contactArm` est rigide.
  - `VehicleSimulator.SteeringCues.BuildSteeringOutput` : `ColumnTorque = WheelPerColumn ×` moment ; partition `LateralNm`, `VerticalNm`, `LongitudinalNm` de `ForceFeedbackOutput`.
  - Télémétrie : `PneumaticTrailMeters`, `AligningMomentNm`, `StaticTwistMomentNm`.
- **Pression.**
  - `TireSpatialState` : `StepThreeNodes` avec `GasPressureBar(ColdPressureBar, gasC)` (branche thermique), sinon `NominalPressureBar` × T/293,15 ; bornée de 0,5 à 5 bar ; fuite par `SetLeak` (`_airMass`).
  - Usages : `pressureGrip` = clamp(1 − |p − `NominalPressureBar`| × `PressureSensitivity`, 0,75, 1), dans `ComputeTireForces`, actif en mode `physicsModel` ; `Aquaplaning.Lift` (kPa) ; télémétrie `TirePressureBar` ; signal `tirePressureMaxBar`.
  - Manifestes : `coldPressureBar` 1,45 (IndyCar 1,40), `nominalPressureBar` 1,95 (IndyCar 1,65), `pressureSensitivity` 0,09 (IndyCar 0,08).
- **Radial.**
  - `physicsModel.radialStiffnessNPerM` sert à l'empreinte : 275/285 kN/m (GT3 R), 246/255 (Cup), 280/290 (AMG), 225/260 (IndyCar).
  - `unsprungWheel.tireRateNPerMeter` (égal sur les quatre voitures) sert à la dynamique verticale.
  - L'amortissement radial de la Cup diverge encore (1 300/1 400 contre 600) : à arbitrer dans le plan des composants.
- **Scénarios et rapports.**
  - Rapport « texture FFB » (`FfbTextureReport`, à 1 000 Hz) : `R98`, `MzRatio`, `HF_sous`, `HF_ripage`, `H`, `f_HF`, `Lache*`. Valeurs au plan 119 : R98 de 82,9 à 90,9 %, MzRatio de 0,458 à 0,526.
  - `FfbPhysicalScenarios.RampToLimit` et `AlignmentTorqueAB` (bornes `RefMz*`) ; ce dernier exige encore `DecayExponent == 3` pour la Porsche, alors que les manifestes portent 2 : contrôle probablement en échec, à vérifier au prompt 01.
  - Aucun scénario de pression.
- **Références du dépôt.**
  - `docs/force-feedback.md`, « Courbe de référence Mz(α) » : Pacejka 2012, Milliken 1995, Gillespie 1992, essais FSAE (TTC, Calspan, Hoosier R25B).
  - `docs/tire-model.md` : sections « Carcasse » et pression ; formule de Horne pour l'aquaplanage.
  - Les raideurs radiale et de carcasse de la GT3 R sont des estimations (±25 à 30 %) ; aucune cible de pression à chaud dans `docs/calibration-references.md`.

## Options

| Option | Gain sur « réussi si » | Coût (prompts, Sonnet) | Risque | Éliminée ? |
|---|---|---|---|---|
| 1. Nettoyage et pression seule (`TrailShape` gardé) | Pression oui ; Mz reste calé | ~4, surtout Haiku | Faible | Oui : `decayExponent` reste un calage |
| 2. Brosse à carcasse souple en forme close (Pacejka chap. 3, Romano et al. 2024) | Complet si la forme close atteint les bandes | ~7, Sonnet medium | Inconnue : MzRatio ≥ 0,38 sans calage | Non, écartée par choix de l'utilisateur |
| 3. Brosse discrétisée (type TreadSim) : N éléments le long de l'empreinte, carcasse en corde tendue, μ(v) par élément | Complet ; Mz, combinaison des glissements, Fx × déport et transitoires émergent | ~9, Sonnet medium à high | Coût CPU, basse vitesse, cadence, bruit de discrétisation | **Retenue** |

Pression, commune aux options 2 et 3, selon MF-Tyre 6.1 (Besselink, Schmeitz et Pacejka 2010) :
- dp = (p − p0)/p0, raideur radiale C_z = C_z0·(1 + p_fz1·dp) ;
- raideur latérale de carcasse fonction de dp ;
- μ fonction de dp sous forme quadratique (termes ppx3/ppx4 et ppy3/ppy4, valeur par défaut 0), qui remplace `pressureGrip`.

La raideur de dérive (∝ a²) et la chasse en découlent sans autre paramètre. Les coefficients sans source publique sont marqués « estimation », avec la valeur type de MF 6.1.

## Option retenue et pourquoi

**3, la brosse discrétisée**, choisie par l'utilisateur pour la fidélité maximale et la sensation du travail des pneus. Mz n'est plus une forme imposée : il résulte de la répartition des efforts des éléments dans l'empreinte déformée.

- La variante `TireModelKind.DiscreteBrush` s'ajoute à `BrushCarcass` dans le composant pneu ; les voitures basculent une par une après validation.
- La carcasse reste l'état existant (`Ex`, `Ey`, torsion), étendu en corde tendue si le prototype le justifie.
- La pression parabolique dans l'empreinte reste l'hypothèse de base ; une autre répartition n'est admise qu'avec une source.
- La pression suit le tableau ci-dessus.

## Mesures préalables (premier prompt du plan)

- **Prototype hors jeu** (Python dans `tools/`, sans build) de la brosse discrétisée sur les paramètres des quatre voitures :
  - R98 et MzRatio sans calage ;
  - choix de N (de 10 à 40 éléments) ;
  - ondulation de Mz due à l'entrée et à la sortie des éléments en fonction de N et de la vitesse ;
  - comportement à 0, 0,5, 5 et 90 m/s, et à 400 et 4 000 Hz ;
  - coût estimé par roue et par pas.

  Si les bandes ne sont pas atteintes avec une pression parabolique et les raideurs des manifestes, le plan s'arrête et l'écart remonte à l'utilisateur, avec les leviers physiques chiffrés.
- **Référence en jeu** : rapport « texture FFB », banc de coût et banc temps réel à 1 000 et 2 000 Hz, coût avec la grille d'adversaires, état de `AlignmentTorqueAB`.

## Pré-mortem : causes et contre-mesures

| Cause d'échec | Contre-mesure |
|---|---|
| Les bandes ne sont pas atteintes sans calage | Prototype du prompt 01 avant toute intégration ; arrêt et décision de l'utilisateur, jamais de paramètre de forme réintroduit |
| Ondulation de Mz à la fréquence d'entrée des éléments (texture artificielle au volant) | Pression nulle aux bords (parabolique) ; avancée exacte des éléments sur le pas ; critère `HF_sous` ≤ 1,2 × la valeur actuelle ; N choisi par le prototype |
| Dépendance à la cadence : à 90 m/s et 1 ms, un élément traverse l'empreinte (~0,2 m) en 2 à 3 pas | Mise à jour semi-analytique par élément (déflexion selon le temps passé dans l'empreinte), pas d'Euler sur la position ; scénarios de cohérence de 400 à 4 000 Hz |
| Instabilité ou dérive à l'arrêt et en marche arrière | Garder la régularisation `vn` et la torsion à l'arrêt existantes ; grille de finitude de type B6 (vitesses de 0 à 90 m/s, charges de 0 à 8 000 N, pas de 0,25 à 2,5 ms) |
| Coût CPU multiplié par la grille (jusqu'à 32 voitures) | Banc avec la grille ; si le seuil est dépassé, les adversaires gardent la variante `BrushCarcass` (choix par voiture, que permet la modularité) |
| Coefficients de pression sans source | Valeurs types de MF 6.1 marquées « estimation » ; validation par le signe et l'ordre de grandeur (chasse et couple en baisse avec la pression) |
| Double comptage de la pression (μ et raideurs) | Termes μ(dp) à 0 par défaut ; ne s'activent qu'avec une source |
| Ressenti modifié sans que les mesures le voient | Essai en jeu à chaque bascule de voiture (`— essai en jeu`) |
| Comparaison impossible après bascule | `BrushCarcass` reste disponible jusqu'à la finalisation ; son retrait, ou non, est une question ouverte |

## Questions ouvertes

- Une fois les quatre voitures basculées, faut-il retirer `BrushCarcass` et ses clés de forme de chasse, ou la garder comme variante de comparaison et de repli pour les adversaires ? Par défaut, la garder pour les adversaires si le banc l'exige, sinon la retirer.
- Faut-il étendre la carcasse en corde tendue (déflexion variable le long de l'empreinte) ou garder la carcasse globale actuelle ? À trancher par le prototype du prompt 01.

Sources : Pacejka, *Tire and Vehicle Dynamics*, 3e éd., 2012, chap. 3 (brosse, TreadSim) ; Besselink, Schmeitz, Pacejka, « An improved Magic Formula/Swift tyre model that can handle inflation pressure changes », *Vehicle System Dynamics* 48, 2010 ; Romano et al., « Transient tyre models with a flexible carcass », *Vehicle System Dynamics*, 2024 ; Romano et al., *Meccanica*, 2019 (brosse double).
