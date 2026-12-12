# Prompt 06 — Moteur électrique hybride

Modèle : Sonnet, thinking medium

Contrats à lire : [contrat-hybride.md](contrat-hybride.md), [contrat-commandes.md](contrat-commandes.md).

- Objectif : implémenter le contrat hybride : `T_mgu` ajouté au couple net avant l’embrayage, énergie `E` en `double`, bornes au prorata, redémarrage par le MGU, Reset et sauvegarde. Ajouter `DriverInputs.HybridDeploy` et `HybridRegen` ; publier `E` et la puissance dans `PhysicsTelemetry`.
- Fichiers de départ : `src/RacingGame.Physics/Simulation/PowertrainModel.cs` (`UpdateEngineCombustion` ~101, démarreur ~176, `CompleteEngineStep` ~245), `Simulation/PowertrainModel.Drivetrain.cs` (`StepDrivetrain` ~56), `Contracts/DriverInputs.cs`, `Contracts/PhysicsTelemetry.cs`.
- Bloc absent : chemin historique inchangé ; 0 allocation par pas.
- Ne pas modifier les scénarios du Prompt 01 ni leurs seuils ; un seuil faux = `Bloqué (échec : …)`.
- Scénarios d’itération : `RG_ONLY=hybride|calage|transmission|empreinte|sauvegarde`.
- Critère de sortie : H1 à H6 verts, empreintes identiques.
