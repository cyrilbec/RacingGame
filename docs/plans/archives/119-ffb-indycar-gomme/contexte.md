# Chantier « FFB : allègement et texture de gomme » — contexte

Conception du plan : faits établis, constats, décisions. Jamais lu par un prompt. Cadrage (symptôme, « réussi si », options, pré-mortem) : [fiche décidée](../../etudes/cadrage-ffb-indycar-gomme.md), option A puis C′ ; il n'est pas recopié ici.

## Faits établis (2026-12-12)

- Les quatre voitures portent un bloc `physicsModel` : toutes passent par `VehicleSimulator.StepTangent` et `TangentDynamics.Step`, une seule voie de calcul à étendre.
- La carcasse est un premier ordre sans masse (`TangentDynamics.RelaxDeflection`), avec des amortissements à 0 en dur : sous la limite comme en ripage, aucun mode du pneu ne peut vibrer.
- `PhysicsModelParser` tient une liste fermée (contrat C6 du plan 107) ; `carcassLateralDampingRatio` y est un paramètre dérivé, refusé à la saisie.
- Les scénarios FFB sont figés sur la Porsche (`Program.RunFfbPhysics`, `ReferenceVehicle`) ; aucune mesure FFB n'existe pour la Cup, l'AMG ou l'IndyCar.
- L'empreinte au bit du solveur (`SolverFingerprintScenarios`, `RG_ONLY="Empreinte"`) couvre les quatre voitures ; `--update-fingerprints` est réservé aux changements de comportement voulus.

## Décisions de découpage

- **Toutes les voitures** (demande de l'utilisateur, 2026-12-12) : la mesure, les sources de A et la masse de bande de C′ couvrent les quatre voitures. L'IndyCar reste la voiture de l'essai au volant (Long Beach).
- **Mesure d'abord** (prompt 01) : rapport sans assertion, préfixe `texture FFB :` (le préfixe `gomme :` est déjà pris par le dépôt de gomme).
- **Porte C′** (prompt 03) : la masse de bande ne s'ajoute que si la bande haute en ripage de l'IndyCar reste sous 3 fois celle sous la limite après A. Sinon, le prompt 03 s'arrête en `Bloqué (porte C′ …)` et l'utilisateur décide.
- **Un seul paramètre saisi pour C′** : `beltMassKg` par essieu (masse de la bande de roulement, tirée de la masse publique du pneu). L'amortissement de bande se **dérive** du facteur de perte radial déjà saisi, `c = k_carcasse × radialDampingNsPerM / radialStiffnessNPerM` : hypothèse d'un matériau au même facteur de perte dans toutes les directions, à confirmer par la mesure. Cela respecte la liste fermée de C6.
- **Formulation de C′** : la bande de roulement est un élément visqueux saturable (`kv = Cs / (V + vn)`, déjà présent) qui pousse une ceinture de masse `m`, reliée à la jante par la raideur et l'amortissement de carcasse. Le régime établi est identique au modèle sans masse ; seule la dynamique change. Intégration d'Euler implicite (stable à l'arrêt, où `kv` est très grand).
- **Ce que C′ peut et ne peut pas donner** : en ripage, la chute de μ avec la vitesse de glissement réduit l'amortissement du mode de ceinture (environ 30 Hz pour l'IndyCar), qui répond alors aux variations de charge, aux bosses du maillage et aux vibreurs. Un stick-slip auto-entretenu n'est pas garanti. Si la mesure du prompt 06 reste sous le critère, la suite est l'option B de la fiche (rugosité de l'asphalte, un paramètre de classe ISO 8608), hors de ce plan.
- **Source unique du radial** (révision du 2026-12-13, audit `etudes/audit-physique-modulaire.md`) : l'amortissement de bande dérive de `physicsModel.radialDampingNsPerM`, que la dynamique verticale ne lit pas (elle lit `unsprungWheel`). Sur la 992 Cup, les deux divergent (1 300 et 1 400 contre 600 N·s/m). Le prompt 05 ajoute un refus au chargement en cas d'écart et arbitre la Cup ; sans source, il garde 600, la valeur lue par le solveur, pour changer le moins possible le comportement vertical.
- **Forme de chasse provisoire** (même révision) : `decayExponent` et `slidingTrailFraction` ne se tirent d'aucune donnée publique ; le prompt 02 les cale sur des bandes de référence et les marque comme tels. Un Mz calculé depuis l'état de la brosse les remplacera, dans un chantier séparé (la carcasse n'a aujourd'hui qu'une déflexion globale, sans forme le long de l'empreinte).
- **Taille de l'état** : la vitesse de ceinture s'ajoute à `PhysicsModelState` ; un scénario qui fige la taille de l'état en octets est la seule valeur attendue que le prompt 04 peut réajuster, en le signalant.

## Sources

- H. B. Pacejka, *Tire and Vehicle Dynamics*, 3e éd., 2012 : chap. 7 (relaxation), chap. 9 (anneau rigide, modèle SWIFT).
- P. W. A. Zegelaar, *The Dynamic Response of Tyres to Brake Torque Variations and Road Unevennesses*, thèse, TU Delft, 1998 : masse de ceinture et modes de l'anneau rigide.
