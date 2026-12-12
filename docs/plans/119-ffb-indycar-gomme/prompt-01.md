# Prompt 01 — Rapport « texture FFB » sur les quatre voitures

Modèle : Sonnet, thinking medium

Contrats à lire : [contrat-mesure-texture.md](contrat-mesure-texture.md).

- Objectif et périmètre : ajouter le rapport du contrat (une entrée par voiture) et relever les valeurs actuelles. Aucune modification de la physique, des manifestes ni des scénarios Porsche existants.
- Fichiers de départ : `src/RacingGame.Physics.Headless/Program.cs` (`RunFfbPhysics`, `ReferenceVehicle`, `VehicleManifest`, `LoadSpecs`), `src/RacingGame.Physics.Headless/FfbPhysicalScenarios.cs` (`RampToLimit`, `AlignmentTorqueAB`), `src/RacingGame.Physics.Headless/FfbReferenceScenarios.cs` (`PhysicsOnlyReferenceReport`, partie volant lâché), `src/RacingGame.Physics.Headless/FfbPhysicsScenarios.cs` (constructeur). Nouveau fichier conseillé : `src/RacingGame.Physics.Headless/FfbTextureReport.cs`. Le sous-agent ne cherche rien d'autre.
- Réutiliser les manœuvres existantes en les rendant paramétrables (véhicule, fréquence) sans changer leurs sorties pour la Porsche à 400 Hz.
- Scénarios d'itération : `RG_ONLY="texture FFB"` puis `RG_ONLY="Porsche 992 GT3 R : |Empreinte"` (non-régression) ; fin de prompt : headless complet (`AGENTS.md`).
- Critère de sortie : quatre lignes de rapport complètes (ou `n/a (raison)`), aucune sortie Porsche existante modifiée, empreintes inchangées.
- Acquis à proposer : le nom exact des contrôles et, par voiture, `R98`, `MzRatio`, `HF_sous`, `HF_ripage`, `H`, `f_HF`, `Lache50/150/243`.
