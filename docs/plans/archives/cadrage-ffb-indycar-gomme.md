# Cadrage : FFB IndyCar, allègement à la limite et texture de gomme

**Statut** : décidé (A, puis C′ selon les mesures de A)
**Date** : 2026-12-12

## Symptôme

Au volant (Moza R12 V2, Godot), le FFB de l'IndyCar ne laisse pas « sentir la gomme travailler » comme l'IndyCar de rFactor 2 : on ne lit ni la montée puis la chute du couple à l'approche de la limite, ni le ripage de l'avant. Le profil de l'utilisateur avait une coupure des détails à 1 Hz, corrigée à 25 Hz avec un gain de 1,5 le 2026-12-12 ; le symptôme est attribué au signal physique. Aucune mesure FFB n'existe sur l'IndyCar.

## Réussi si

- Scénario / mesure (chacune des quatre voitures, physique seule, poids et gains à 1) :
  - rampe à rayon constant jusqu'à la saturation de l'essieu avant : couple de colonne à 98 % du pic latéral, rapporté au maximum de la rampe, dans la bande sourcée de 75 à 92 %, et position du pic de Mz dans la bande de 0,38 à 0,55 fois l'angle du pic d'effort ;
  - ripage établi de l'avant (sous-virage tenu) : énergie du couple de colonne au-dessus de 20 Hz nettement supérieure à celle du même virage sous la limite (seuil à fixer après la mesure préalable), sans source autre qu'un effort de contact ;
  - non-régression : volant lâché stable à 50, 150 et 243 km/h ; sortie identique au bit pour les véhicules sans les nouveaux blocs.
- Essai en jeu : IndyCar à Long Beach, virage rapide en appui et épingle lente ; l'allègement avant le sous-virage et le frottement de l'avant qui ripe doivent se sentir, au même effort établi que la référence actuelle.

## Priorité et hors périmètre

Priorité : **fidélité physique** (ne changer que ce qui est sourcé ; le ressenti suit). **Toutes les voitures en profitent** (demande de l'utilisateur, 2026-12-12) : les mesures de A et le modèle de C′ couvrent la Porsche 992 GT3 R, la Porsche 992 GT3 Cup, la Mercedes-AMG GT3 et l'IndyCar, chacune avec ses paramètres sourcés et les gardes de sa fiche cible. Les quatre manifestes portent un bloc `physicsModel` : C′ n'a qu'une voie de calcul à modifier (`TangentDynamics`). L'IndyCar reste la voiture de l'essai au volant. Aucune donnée de référence externe (iRacing, rF2) disponible pour l'instant : références publiques seulement.

## Contraintes dures

Physique pure (`docs/force-feedback.md`, « Principe ») : aucun oscillateur, aucun couple dérivé d'un indicateur d'état. Tenue à 2 000 Hz et du FFB temps réel (banc obligatoire si le coût du pas change). Sortie identique au bit quand un nouveau bloc du manifeste est absent.

Nombre de paramètres minimal : le modèle de pneu à brosses a été choisi parce que ses quelques paramètres se tirent de données publiques. Toute extension ajoute au plus deux paramètres par essieu, chacun sourcé ou borné par une bande publiée.

## État existant (fichiers et symboles, sans numéros de ligne ; repris par /write-plan)

- **Mz de l'IndyCar** (mode nouveau, `physicsModel` révision 1) : `VehicleSimulator.StepTangent` (`VehicleSimulator.TangentForces.cs`) calcule `Mz = −chasse × Fy + moment de torsion`, avec une chasse `TangentDynamics.NominalTrail` = a/3 (demi-longueur d'empreinte tirée de la compression radiale) × `BrushTireModel.TrailShape(saturation, decayExponent, slidingTrailFraction)`. `pneumaticTrail.nominalMeters` et `loadExponent` ne servent qu'à la voie historique (`VehicleSimulator.TireForces.cs`) ; en mode nouveau, la présence du bloc ne fait qu'activer la chasse.
- **Carcasse** : `TangentDynamics.Step` / `RelaxDeflection`, relaxation du premier ordre (raideurs `carcassLateral/LongitudinalStiffnessNPerM`, torsion 350 N·m/rad) ; amortissements `DampingX`, `DampingY` et amortissement de torsion passés à 0 en dur, non lus du manifeste. Pas de masse de ceinture ni de mode propre : aucun mécanisme de vibration du pneu.
- **Glissement** : chute de μ avec la vitesse de glissement en excès (`TangentDynamics.Step`, `SlidingVelocityScaleMps` 4 m/s, fractions `LateralSlidingGripFraction`, `LockedGripFraction`, `SpinningGripFraction`) ; pas de stick-slip possible faute de masse de bande.
- **Surface** : `VehicleSimulator.SampleTireSupport` / `TrySampleTireContact` (empreinte en 5 points). Asphalte sans rugosité physique (rugosité 0) ; la seule texture d'asphalte est visuelle (`AsphaltDetail.gdshaderinc`, client Godot). Rugosité de sol meuble seulement : `VehicleSimulator.SoilTextureAt` (sinusoïde, `content/surfaces/surfaces.json`). Vibreurs : `KerbTeethField` (`Track/KerbTeeth.cs`).
- **Chasse mécanique** : tables cinématiques (`KinematicPose.CasterRadians`, `MechanicalTrailMeters`) issues des rotules `suspension.front.kinematics` ; IndyCar : chasse 12,4°, environ 45 mm de chasse mécanique, estimation ± 25 mm en X (`SPECIFICATIONS.md`, « Mode nouveau (plan 109, prompt 05) »).
- **Couple de colonne** : `VehicleSimulator.BuildSteeringOutput` (`VehicleSimulator.SteeringCues.cs`), `SteeringDynamics.ColumnTorque`, `VehicleSimulator.RackMoment` (travail virtuel) ; partition `LateralNm` / `VerticalNm` / `LongitudinalNm` (`Contracts/ForceFeedbackOutput.cs`) ; assistance désactivée.
- **Mécanique de direction de l'IndyCar** : `physics.steering.system` identique à la Porsche (0,02 kg·m², 0,5 N·m, 0,7 N·m·s/rad), non sourcé pour cette voiture.
- **Scénarios FFB** : `FfbPhysicalScenarios.AlignmentTorqueAB` / `RampToLimit` (rayon 24 m), `FfbReferenceScenarios.PhysicsOnlyReferenceReport`, `FfbLongitudinalScenarios` ; véhicule figé sur la Porsche dans `Program.RunFfbPhysics` (`ReferenceVehicle`), aucune option CLI. `FfbLongitudinalScenarios.LongitudinalPhysicalFelt` et `FfbMeter` acceptent un `VehicleSpecs`. IndyCar : `--calibrate indycar_2026_road` (D1–D7, `ParcIndyCar`, `IndyCarSteeringScenarios`), `--limit`, `--calibrate-real`.

## Options

| Option | Gain sur « réussi si » | Coût (prompts, Sonnet) | Risque | Éliminée ? |
| --- | --- | --- | --- | --- |
| A. Mesurer et sourcer l'IndyCar : scénarios FFB paramétrés par véhicule, mesure IndyCar, chasse mécanique resserrée (rotules), mécanique de direction propre, `decayExponent` / `slidingTrailFraction` dans la bande Mz(α) | Allègement : oui si l'écart vient des paramètres. Texture : aucune | 3 à 4, tous Sonnet | Faible ; fiche cible D1 à revérifier | Non |
| B. A + rugosité physique de l'asphalte (profil de route déterministe selon la position, densité spectrale ISO 8608 classe A, filtrée par l'empreinte) | Texture de route et variation de charge en virage ; ripage encore lisse (pas de mode de pneu) | 6 à 7, Sonnet | Moyen : choix de classe sans relevé de piste, double compte avec le relief du maillage | Non |
| C. A + B + carcasse à anneau rigide complète (masse et inertie de ceinture, raideurs et amortissements de flanc dans trois directions ; Zegelaar et Pacejka, *Tire and Vehicle Dynamics*, chap. 9, modèle SWIFT) | Texture au ripage et réponse transitoire « caoutchouteuse » ; la référence du domaine | 9 à 10, dont 1 à 2 délicats | Élevé : stabilité, coût du pas, recalage des quatre fiches cibles | **Oui** : une dizaine de paramètres par pneu, non disponibles en données publiques |
| C′. A + masse de bande sur la carcasse existante : la relaxation du premier ordre devient un second ordre (raideur de carcasse déjà au manifeste, plus `masse de bande` et `taux d'amortissement`) | Mode latéral près de 30 Hz pour l'IndyCar (√(304 000 / ~7 kg) / 2π) ; stick-slip physique au ripage par la chute de μ existante, sans paramètre de plus | 5 à 6, dont 1 délicat | Moyen : texture perçue non garantie, recalage possible des transitoires (12,5 ms à 90 % de Mz) | Non |

Les options A, B et C′ restent physiques, optionnelles par bloc du manifeste et compatibles avec la sortie au bit. C est écartée par la contrainte sur le nombre de paramètres.

## Option retenue et pourquoi

Décision de l'utilisateur (2026-12-12) : **A comme premier incrément, puis C′ au vu de ses mesures**. A est nécessaire à B et C (mesure paramétrable, paramètres sourcés) et peut suffire pour l'allègement. Si la mesure du ripage confirme une bande haute quasi nulle, enchaîner sur **C′** plutôt que B : avec la priorité à la fidélité, la texture au ripage doit venir d'un mode du pneu, que C′ obtient avec deux paramètres par essieu. La rugosité de l'asphalte (B, un paramètre : la classe ISO 8608) reste une suite possible, non la cause du ressenti recherché.

## Mesures préalables (premier prompt du plan)

1. Rendre `RunFfbPhysics` paramétrable par véhicule (`--vehicle` ou `--ffb-vehicle`) sans changer la sortie de la Porsche.
2. Chacune des quatre voitures, physique seule : rampe jusqu'à la limite (98 % du pic, position du pic de Mz), sous-virage tenu (énergie au-dessus de 20 Hz contre le même virage sous la limite), part de la chasse mécanique dans le couple au pic.
3. Essai en jeu de l'utilisateur à Long Beach, avec les détails à 3 et une coupure à 25 Hz : si rien ne change en ripage, la bande haute est vide et confirme le besoin d'un mode de pneu.

## Pré-mortem : causes et contre-mesures

- La chasse mécanique corrigée (± 25 mm) change la direction et D1 : relever la fiche cible avant et après, et accepter le recalage sourcé.
- L'allègement entre dans la bande, mais le ressenti reste plat parce que la base ou Pit House filtre : l'essai à Long Beach se fait avec les filtres de Pit House à zéro (`docs/force-feedback.md`, « Réglages de Pit House »).
- La mécanique de direction propre à l'IndyCar n'a pas de source publique : la marquer « estimation » et garder la stabilité du volant lâché comme garde.
- C′ : le mode de bande existe, mais le stick-slip ne s'amorce pas (amortissement trop fort, chute de μ trop douce) ou s'amorce sous la limite : mesurer l'énergie au-dessus de 20 Hz sous la limite et en ripage, sur toute la bande publiée de l'amortissement, avant de figer la valeur.
- Les seuils sont tirés de courbes génériques de slick et non de l'IndyCar : les présenter comme une bande de forme, avec une confiance moyenne.

## Questions ouvertes

- L'IndyCar de route a-t-elle une assistance de direction ? À sourcer avant de fixer `physics.steering.system`.
- Quel virage de Long Beach sert d'essai rapide en appui ? À désigner par l'utilisateur au moment de l'essai.
- Profil Unreal de l'utilisateur : la coupure des détails y est encore à 1 Hz.
