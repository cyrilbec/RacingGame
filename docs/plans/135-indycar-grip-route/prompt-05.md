# Prompt 05 — Phase 4 · Transmission dans la direction

Modèle : Sonnet, thinking medium

Contrats à lire : [contrat-physique.md](contrat-physique.md), [contrat-mesures.md](contrat-mesures.md).

Dans src/RacingGame.Physics/Components/Steering, suivre SteeringModel.cs (FrontWheel, ColumnOutput) et SteeringDynamics.cs (ColumnTorque). Contrôler src/RacingGame.ForceFeedback/ForceFeedbackProcessor.cs (Update). Garder intacts IndyGripRouteTests.cs, IndyCarSteeringScenarios.cs et leurs seuils.

Imposer la même histoire de forces aux deux roues. Balayer braquage, compression et détente. Séparer moments latéral, longitudinal, vertical, chasse mécanique et couple d’auto-alignement. Vérifier le rapport local par différence centrée avec deux pas décroissants. Tester le déport au freinage dissymétrique, les jeux de signes en miroir et la conservation du travail.

Identifier frottement lors des inversions lentes, amortissement lors de retours à vitesses distinctes et inertie à accélération connue. Inventorier ce que la base fournit déjà. Ne retenir de souplesse supplémentaire qu’avec mesure de torsion indépendante et bilan d’énergie vérifié. Contrôler les lâchers simulés à 50 et 150 km/h, sans exiger une oscillation particulière.

Itération sur unit avec IndyCarSteering et reference avec FfbColumn, IndyGripRoute. Préserver les gardes 15:1 ±5 % et 9–17 N·m à 1 g. Publier effort par charge, sens de rappel, dissipation et réglages justifiés.
