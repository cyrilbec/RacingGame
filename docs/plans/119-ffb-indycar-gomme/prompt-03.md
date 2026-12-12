# Prompt 03 — Porte C′ et scénarios de la masse de bande

Modèle : Sonnet, thinking medium

Contrats à lire : [contrat-mesure-texture.md](contrat-mesure-texture.md), [contrat-masse-bande.md](contrat-masse-bande.md).

- **Porte** : lire `H` de l'IndyCar dans « Acquis » du prompt 02. Si `H` ≥ 3 : ne rien faire et rendre `Bloqué (porte C′ : H = … ≥ 3, texture déjà présente)`.
- Objectif et périmètre : écrire les scénarios B1 à B6 du contrat, qui appellent directement `TangentDynamics.Step` avec `BeltDynamics`. Ils échouent tant que le calcul manque.
- Pour que tout compile : ajouter `CarcassState.Vx`, `CarcassState.Vy`, `BeltDynamics` et la nouvelle surcharge de `Step`, dont le corps délègue à la surcharge actuelle si `MassKg <= 0` et lève `NotImplementedException` sinon. Rien d'autre dans `src/RacingGame.Physics`.
- Fichiers de départ : `src/RacingGame.Physics/Simulation/TangentDynamics.cs` (`Step`, `CarcassState`, `CarcassStiffness`, `BrushCurve`), `src/RacingGame.Physics.Headless/PhysiqueModeleScenarios.cs` (enregistrement des scénarios `physique : `). Nouveau fichier : `src/RacingGame.Physics.Headless/BeltMassScenarios.cs`.
- Libellés : `physique : masse de bande B1 …` à `B6 …` (texte libre après l'identifiant). Pour B4 et B5, passages à zéro comptés sur `Fy` moins sa moyenne glissante de 0,1 s.
- Scénarios d'itération : `RG_ONLY="masse de bande"` (B1 réussit, B2 à B6 échouent par `NotImplementedException`) ; fin de prompt : headless complet, seuls B2 à B6 en échec.
- Critère de sortie : six scénarios enregistrés, valeurs attendues du contrat écrites telles quelles, empreintes inchangées.
- Acquis à proposer : noms exacts des six scénarios, fichier et signature ajoutée.
