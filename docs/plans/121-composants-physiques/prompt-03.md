# Prompt 03 — Déplacement des composants existants

Modèle : Haiku, thinking medium

Contrats à lire : [contrat-composants.md](contrat-composants.md).

- Objectif : `Simulation/` disparaît ; ses fichiers vont sous `Components/<Domaine>/` (tableau du contrat) avec leur nouvel espace de noms. Aucun changement de code hors `namespace` et `using`.
- Fichiers de départ : `src/RacingGame.Physics/Simulation/*.cs`, les `using RacingGame.Physics.Simulation;` (grep sur `src/` et `tools/`, une cinquantaine de fichiers dont le projet headless), `src/RacingGame.Analyzers/PhysicsDirectionAnalyzer.cs` et `SourceTextAnalyzer.cs` (retrait du préfixe `Simulation/`, `MinimumComponents`), `src/RacingGame.Physics.Headless/ArchitectureScenarios.cs`, `tools/rg-only-map.txt`.
- Étapes : `git mv` par domaine ; `namespace RacingGame.Physics.Components.<Domaine>;` ; dans chaque fichier qui nommait un type déplacé, ajouter le `using` du domaine (et retirer `RacingGame.Physics.Simulation`) ; build de `src/RacingGame.Physics.Headless` sans avertissement nouveau. Un type public qui dépendrait d'un client : `Bloqué (type public : <nom>)`.
- Analyseurs : retirer `Simulation/` de RG2007 ; relever `MinimumComponents` et la valeur du cas « moins de N composants » au nombre réel de `*Model` non publics de `Components.*` (grep, pas de supposition).
- Carte `tools/rg-only-map.txt` : remplacer la ligne `src/RacingGame.Physics/Simulation/**` par `src/RacingGame.Physics/Components/**` (même fragment `*`).
- Nouveau scénario `architecture : composants (dossier = espace de noms)` dans `ArchitectureScenarios` : pour chaque `.cs` sous `Components/<D>/`, `namespace RacingGame.Physics.Components.<D>;` ; pour chaque `.cs` à la racine de `Components/`, `RacingGame.Physics.Components` ; le dossier `Simulation/` n'existe pas.
- Scénarios d'itération : `RG_ONLY="Empreinte du mode nouveau|caractérisation des composants|architecture|composant référence VehicleSimulator|GearboxKind dans le pas|solveur appelle une classe de présentation|présentation atteint le solveur|instantané"`.
- Critère de sortie : `git status` ne montre que des renommages, des `namespace`/`using` et les fichiers listés ; empreintes inchangées ; `grep -r "RacingGame.Physics.Simulation" src tools` vide. Acquis : nombre de composants comptés, dépendances inter-domaines relevées.
