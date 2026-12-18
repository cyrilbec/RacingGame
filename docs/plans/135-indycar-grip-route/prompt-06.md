# Prompt 06 — Phase 5 · Appui et mouvement de caisse

Modèle : Sonnet, thinking medium

Contrats à lire : [contrat-physique.md](contrat-physique.md), [contrat-mesures.md](contrat-mesures.md).

Dans src/RacingGame.Physics, partir de Components/Aero/AerodynamicsModel.cs (AirFlow.At, AeroLoads.Add), VehicleSimulator.Kinematics.cs (TransferKinematicWheelForces) et VehicleSimulator.Suspension.cs (IntegrateSuspensionTravel). Protéger IndyGripRouteTests.cs, AeroInterpolationScenarios.cs et les seuils existants.

À caisse imposée, échantillonner les nœuds, milieux et bords de la carte de hauteurs, puis le lacet dans les deux sens. Vérifier appui total, position de la résultante, continuité et extrapolation bornée. Distinguer les efforts aérodynamiques de l’inertie, des masses non suspendues et des butées. Recalculer les écarts avec le même dénominateur.

Libérer ensuite la caisse. Comparer courbe rapide, freinage en appui, compression jusqu’aux butées et passage dans le sillage à vitesse proche. Examiner la séquence hauteur, appui, charge au sol, couple. Ne changer la carte que sur référence indépendante. Ni décrochage de fond plat fictif ni réduction de couple commandée par le sillage.

Itération sur unit avec AeroInterpolation, SuspensionKinematics et reference avec InvariantsAero, IndyGripRoute. Rejouer les témoins des phases 2 à 4 à charge égale puis à vitesse égale. Livrer résidus et domaine valide de la carte.
