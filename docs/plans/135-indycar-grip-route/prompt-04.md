# Prompt 04 — Phase 3 · Relief sous l’empreinte

Modèle : Sonnet, thinking medium

Contrats à lire : [contrat-mesures.md](contrat-mesures.md), [contrat-physique.md](contrat-physique.md).

Dans src/RacingGame.Physics, partir de VehicleSimulator.Tires.cs (TrySampleTireContact), VehicleSimulator.Soil.cs (RoadProfileHeight, RoadProfileAt) et VehicleSimulator.Suspension.cs (SampleWheel). Ne modifier ni IndyGripRouteTests.cs ni les seuils de TireContactSlopeScenarios et KerbTeethReviewScenarios.

1. Mesurer la périodicité du profil à trois ondes, la couverture effective des points et la part du maillage sur deux secteurs. Construire un témoin plat, une onde analytique et un raccord localisé.
2. Tester séparément l’intégration sur empreinte et le profil fixe multibande du contrat. Résoudre les raccords entre matériaux par pondération continue. Conserver le même relief au même point pour les deux essieux, indépendamment de la voiture. La gomme et la charge modulent la réponse. Préserver la géométrie des vibreurs et le chemin des sols meubles.
3. Vérifier convergence, absence de saut aux limites de grille, symétrie gauche/droite et retour à zéro hors contact. Sur piste sans relevé, qualifier le profil d’estimation et ne pas activer un relief arbitraire par défaut. Ne pas additionner deux fois la même bande.

Itération sur unit avec TireContactSlope, KerbTeeth et reference avec IndyGripRoute. Livrer les écarts R1 et R2, spectre par distance, coût et origine des profils. N’activer que les variantes validées.
